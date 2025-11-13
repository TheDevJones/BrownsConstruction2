using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Services.FirestoreService;

namespace BCSApp.Controllers
{
    [Authorize(Roles = "Client")]
    public class ClientController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;

        public ClientController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
        }

        // GET: Client/ClientDashboard
        public async Task<IActionResult> ClientDashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var dashboardData = new
            {
                User = user,
                TotalProjects = await _context.Projects.Where(p => p.ClientId == user.Id).CountAsync(),
                ActiveProjects = await _context.Projects.Where(p => p.ClientId == user.Id && p.Status == "In Progress").CountAsync(),
                TotalMaintenanceRequests = await _context.MaintenanceRequests.Where(m => m.ClientId == user.Id).CountAsync(),
                PendingMaintenanceRequests = await _context.MaintenanceRequests.Where(m => m.ClientId == user.Id && m.Status == "Pending").CountAsync(),
                RecentProjects = await _context.Projects
                    .Include(p => p.ProjectManager)
                    .Where(p => p.ClientId == user.Id)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(5)
                    .ToListAsync(),
                RecentMaintenanceRequests = await _context.MaintenanceRequests
                    .Include(m => m.AssignedTo)
                    .Where(m => m.ClientId == user.Id)
                    .OrderByDescending(m => m.CreatedAt)
                    .Take(5)
                    .ToListAsync(),
                UnreadNotifications = await _context.Notifications
                    .Where(n => n.RecipientId == user.Id && n.Status == "Pending")
                    .CountAsync()
            };

            ViewBag.DashboardData = dashboardData;
            return View();
        }

        // GET: Client/RequestForm (Maintenance Request Form)
        public async Task<IActionResult> RequestForm()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var projects = await _context.Projects
                .Where(p => p.ClientId == user.Id)
                .ToListAsync();

            ViewBag.Projects = projects;
            return View();
        }

        // POST: Client/RequestForm
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestForm([Bind("Title,Description,Location,PropertyType,ProjectId,Priority,DueDate")] MaintenanceRequest request)
        {
            // Get the current user first
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Set server-side fields before validation
            request.ClientId = user.Id;
            request.CreatedAt = DateTime.Now;
            request.UpdatedAt = DateTime.Now;
            request.Status = "Pending";

            // Remove validation errors for fields we set programmatically
            ModelState.Remove(nameof(MaintenanceRequest.ClientId));
            ModelState.Remove(nameof(MaintenanceRequest.Client));
            ModelState.Remove(nameof(MaintenanceRequest.CreatedAt));
            ModelState.Remove(nameof(MaintenanceRequest.UpdatedAt));
            ModelState.Remove(nameof(MaintenanceRequest.Status));

            if (ModelState.IsValid)
            {
                _context.Add(request);
                await _context.SaveChangesAsync();

                // Sync to Firestore
                try
                {
                    await _firestoreSync.SyncMaintenanceRequestToFirestoreAsync(request);
                }
                catch (Exception ex)
                {
                    // Log error but don't fail
                }

                TempData["Success"] = "Maintenance request submitted successfully.";
                return RedirectToAction(nameof(ClientDashboard));
            }

            // If validation fails, show errors
            var projects = await _context.Projects
                .Where(p => p.ClientId == user.Id)
                .ToListAsync();
            ViewBag.Projects = projects;
            
            // Add validation error messages to TempData for display
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            TempData["Error"] = string.Join("; ", errors);
            
            return View(request);
        }

        // GET: Client/NotificationPanel
        public async Task<IActionResult> NotificationPanel()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var notifications = await _context.Notifications
                .Include(n => n.Project)
                .Include(n => n.MaintenanceRequest)
                .Where(n => n.RecipientId == user.Id)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            return View(notifications);
        }

        // POST: Client/MarkNotificationRead/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkNotificationRead(int id)
        {
            var notification = await _context.Notifications.FindAsync(id);
            if (notification == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (notification.RecipientId != user.Id) return Forbid();

            notification.Status = "Read";
            _context.Update(notification);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(NotificationPanel));
        }
    }
}


