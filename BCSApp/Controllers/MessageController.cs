using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Services.FirestoreService;

namespace BCSApp.Controllers
{
    [Authorize]
    public class MessageController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;

        public MessageController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
        }

        // GET: Message/Index (Inbox - received messages)
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Get received messages for the current user
            var receivedMessages = await _context.Messages
                .Include(m => m.Sender)
                .Include(m => m.Recipient)
                .Where(m => m.RecipientId == user.Id)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();

            // For Admin, also show sent messages
            if (user.Role == "Admin")
            {
                var sentMessages = await _context.Messages
                    .Include(m => m.Sender)
                    .Include(m => m.Recipient)
                    .Where(m => m.SenderId == user.Id)
                    .OrderByDescending(m => m.CreatedAt)
                    .ToListAsync();

                ViewBag.SentMessages = sentMessages;
            }

            ViewBag.Users = await _context.Users.Where(u => u.Id != user.Id).ToListAsync();
            return View(receivedMessages);
        }

        // GET: Message/Create
        public async Task<IActionResult> Create()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            ViewBag.Users = await _context.Users.Where(u => u.Id != user.Id).ToListAsync();
            return View();
        }

        // POST: Message/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Subject,Content,RecipientId")] Message message)
        {
            // Get the current user first
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Validate RecipientId is provided
            if (string.IsNullOrEmpty(message.RecipientId))
            {
                ModelState.AddModelError("RecipientId", "Please select a recipient.");
                ViewBag.Users = await _context.Users.Where(u => u.Id != user.Id).ToListAsync();
                return View(message);
            }

            // Verify recipient exists
            var recipient = await _userManager.FindByIdAsync(message.RecipientId);
            if (recipient == null)
            {
                ModelState.AddModelError("RecipientId", "Selected recipient does not exist.");
                ViewBag.Users = await _context.Users.Where(u => u.Id != user.Id).ToListAsync();
                return View(message);
            }

            // Set server-side fields before validation
            message.SenderId = user.Id;
            message.CreatedAt = DateTime.Now;
            message.IsRead = false;
            message.MessageType = "General";

            // Remove validation errors for fields we set programmatically
            ModelState.Remove(nameof(Message.SenderId));
            ModelState.Remove(nameof(Message.Sender));
            ModelState.Remove(nameof(Message.CreatedAt));
            ModelState.Remove(nameof(Message.IsRead));
            ModelState.Remove(nameof(Message.MessageType));
            ModelState.Remove(nameof(Message.Recipient));

            if (ModelState.IsValid)
            {
                try
                {
                    // Create a new message entity to ensure clean state
                    var newMessage = new Message
                    {
                        Subject = message.Subject,
                        Content = message.Content,
                        SenderId = user.Id,
                        RecipientId = message.RecipientId,
                        CreatedAt = DateTime.Now,
                        IsRead = false,
                        MessageType = "General"
                    };

                    _context.Messages.Add(newMessage);
                    await _context.SaveChangesAsync();

                    // Reload the message to ensure we have the ID
                    await _context.Entry(newMessage).ReloadAsync();

                    // Sync to Firestore
                    try
                    {
                        await _firestoreSync.SyncMessageToFirestoreAsync(newMessage);
                    }
                    catch (Exception ex)
                    {
                        // Log error but don't fail - message is already saved
                    }

                    TempData["Success"] = $"Message sent successfully to {recipient.FirstName} {recipient.LastName}.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"An error occurred while sending the message: {ex.Message}";
                    ViewBag.Users = await _context.Users.Where(u => u.Id != user.Id).ToListAsync();
                    return View(message);
                }
            }

            // If validation fails, show errors
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            TempData["Error"] = string.Join("; ", errors);
            ViewBag.Users = await _context.Users.Where(u => u.Id != user.Id).ToListAsync();
            return View(message);
        }

        // GET: Message/Sent (Sent messages)
        [Authorize(Roles = "Admin,ProjectManager")]
        public async Task<IActionResult> Sent()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var sentMessages = await _context.Messages
                .Include(m => m.Sender)
                .Include(m => m.Recipient)
                .Where(m => m.SenderId == user.Id)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();

            return View(sentMessages);
        }

        // GET: Message/Details/{id} (View message details and mark as read)
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var message = await _context.Messages
                .Include(m => m.Sender)
                .Include(m => m.Recipient)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (message == null) return NotFound();

            // Users can only view messages they sent or received
            if (message.SenderId != user.Id && message.RecipientId != user.Id && user.Role != "Admin")
            {
                return Forbid();
            }

            // If this is a received message and not read, mark it as read
            if (message.RecipientId == user.Id && !message.IsRead)
            {
                message.IsRead = true;
                message.ReadAt = DateTime.Now;
                _context.Update(message);
                await _context.SaveChangesAsync();

                // Sync to Firestore
                try
                {
                    await _firestoreSync.UpdateMessageReadStatusInFirestoreAsync(message.Id, true, message.ReadAt);
                }
                catch (Exception ex)
                {
                    // Log error but don't fail
                }
            }

            return View(message);
        }

        // POST: Message/MarkAsRead/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var message = await _context.Messages.FindAsync(id);
            if (message == null) return NotFound();

            // Users can only mark their own received messages as read
            if (message.RecipientId != user.Id && user.Role != "Admin")
            {
                return Forbid();
            }

            if (!message.IsRead)
            {
                message.IsRead = true;
                message.ReadAt = DateTime.Now;
                _context.Update(message);
                await _context.SaveChangesAsync();

                // Sync to Firestore
                try
                {
                    await _firestoreSync.UpdateMessageReadStatusInFirestoreAsync(message.Id, true, message.ReadAt);
                }
                catch (Exception ex)
                {
                    // Log error but don't fail
                }
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Message/ViewStatus/{id} (Admin only - view message status)
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ViewStatus(int? id)
        {
            if (id == null) return NotFound();

            var message = await _context.Messages
                .Include(m => m.Sender)
                .Include(m => m.Recipient)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (message == null) return NotFound();

            return View(message);
        }
    }
}


