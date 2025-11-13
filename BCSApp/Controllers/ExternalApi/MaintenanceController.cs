
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using BCSApp.Services.ExternalApi;
using BCSApp.Models.External;
using BCSApp.Models;
using BCSApp.Data;

namespace BCSApp.Controllers.ExternalApi
{
    [Route("api/external/maintenance")]
    [Authorize]
    public class MaintenanceController : Controller
    {
        private readonly IExternalApiService _api;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public MaintenanceController(IExternalApiService api, UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _api = api;
            _userManager = userManager;
            _context = context;
        }

        // GET: api/external/maintenance/all
        // Project Managers and Admins can view all maintenance requests
        [HttpGet("all")]
        [Authorize(Roles = "ProjectManager,Admin")]
        public async Task<IActionResult> All() => Ok(await _api.GetAllMaintenanceAsync());

        // POST: api/external/maintenance/create
        // Clients can create maintenance requests
        [HttpPost("create")]
        [Authorize(Roles = "Client")]
        public async Task<IActionResult> Create([FromBody] BCSApp.Models.External.MaintenanceRequest req)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            // Set client name from authenticated user
            req.ClientName = $"{user.FirstName} {user.LastName}";
            var created = await _api.CreateMaintenanceAsync(req);
            return Ok(created);
        }

        // PATCH: api/external/maintenance/assign/{id}
        // Project Managers and Admins can assign contractors
        [HttpPatch("assign/{id}")]
        [Authorize(Roles = "ProjectManager,Admin")]
        public async Task<IActionResult> Assign(string id, [FromBody] AssignDto dto)
        {
            var updated = await _api.AssignContractorAsync(id, dto.ContractorId);
            return Ok(updated);
        }

        // PATCH: api/external/maintenance/update/{id}
        // Contractors can update status of their assigned requests
        [HttpPatch("update/{id}")]
        [Authorize(Roles = "Contractor,ProjectManager,Admin")]
        public async Task<IActionResult> Update(string id, [FromBody] UpdateStatusDto dto)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            // If contractor, verify the request is assigned to them
            if (user.Role == "Contractor")
            {
                // Try to find the maintenance request in the database
                if (int.TryParse(id, out int requestId))
                {
                    var request = await _context.MaintenanceRequests.FindAsync(requestId);
                    if (request == null || request.AssignedToId != user.Id)
                    {
                        return Forbid("You can only update maintenance requests assigned to you.");
                    }
                }
            }

            var updated = await _api.UpdateMaintenanceStatusAsync(id, dto.Status);
            return Ok(updated);
        }

        public class AssignDto { public string ContractorId { get; set; } = string.Empty; }
        public class UpdateStatusDto { public string Status { get; set; } = string.Empty; }
    }
}
