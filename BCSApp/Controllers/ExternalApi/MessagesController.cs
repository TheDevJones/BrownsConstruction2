
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using BCSApp.Services.ExternalApi;
using BCSApp.Services.FirestoreService;
using BCSApp.Models.External;
using BCSApp.Models;
using BCSApp.Data;
using Microsoft.EntityFrameworkCore;

namespace BCSApp.Controllers.ExternalApi
{
    [Route("api/external/messages")]
    [Authorize]
    public class MessagesController : Controller
    {
        private readonly IExternalApiService _api;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly IFirestoreSyncService _firestoreSync;

        public MessagesController(IExternalApiService api, UserManager<ApplicationUser> userManager, ApplicationDbContext context, IFirestoreSyncService firestoreSync)
        {
            _api = api;
            _userManager = userManager;
            _context = context;
            _firestoreSync = firestoreSync;
        }

        // POST: api/external/messages/send
        // Admins can send messages
        [HttpPost("send")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Send([FromBody] MessageDto msg)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            // Set user ID to current user (External API uses UserId instead of SenderId)
            msg.UserId = user.Id;
            var created = await _api.SendMessageAsync(msg);
            return Ok(created);
        }

        // GET: api/external/messages/user/{userId}
        // Users can view their own messages, Admins can view all
        [HttpGet("user/{userId}")]
        public async Task<IActionResult> UserMessages(string userId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            // Users can only view their own messages unless they're Admin
            if (user.Role != "Admin" && user.Id != userId)
            {
                return Forbid("You can only view your own messages.");
            }

            var list = await _api.GetUserMessagesAsync(userId);
            return Ok(list);
        }

        // PUT: api/external/messages/read/{messageId}
        // Users can mark their own messages as read, Admins can see read status
        [HttpPut("read/{messageId}")]
        public async Task<IActionResult> Read(string messageId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            // Verify the message belongs to the user (as recipient) unless Admin
            int? parsedMessageId = null;
            if (user.Role != "Admin")
            {
                if (int.TryParse(messageId, out int msgId))
                {
                    parsedMessageId = msgId;
                    var message = await _context.Messages.FindAsync(msgId);
                    if (message == null || message.RecipientId != user.Id)
                    {
                        return Forbid("You can only mark your own messages as read.");
                    }
                }
            }
            else if (int.TryParse(messageId, out int adminMsgId))
            {
                parsedMessageId = adminMsgId;
            }

            var item = await _api.MarkMessageReadAsync(messageId);
            
            // Sync message read status to Firestore
            if (parsedMessageId.HasValue)
            {
                try
                {
                    var message = await _context.Messages.FindAsync(parsedMessageId.Value);
                    if (message != null)
                    {
                        await _firestoreSync.UpdateMessageReadStatusInFirestoreAsync(parsedMessageId.Value, message.IsRead, message.ReadAt);
                    }
                }
                catch (Exception ex)
                {
                    // Log error but don't fail the operation
                }
            }
            
            return Ok(item);
        }

        // GET: api/external/messages/viewed/{messageId}
        // Admins can check if a message has been viewed
        [HttpGet("viewed/{messageId}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CheckViewed(string messageId)
        {
            if (int.TryParse(messageId, out int msgId))
            {
                var message = await _context.Messages
                    .Include(m => m.Recipient)
                    .FirstOrDefaultAsync(m => m.Id == msgId);
                if (message == null) return NotFound();

                return Ok(new
                {
                    MessageId = message.Id,
                    IsRead = message.IsRead,
                    ReadAt = message.ReadAt,
                    RecipientId = message.RecipientId,
                    RecipientName = $"{message.Recipient.FirstName} {message.Recipient.LastName}"
                });
            }

            return BadRequest("Invalid message ID");
        }
    }
}
