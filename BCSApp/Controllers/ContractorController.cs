using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Services.FirestoreService;

namespace BCSApp.Controllers
{
    [Authorize(Roles = "Contractor")]
    public class ContractorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;

        public ContractorController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
        }

        // GET: Contractor/ContractorDashboard
        public async Task<IActionResult> ContractorDashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var dashboardData = new
            {
                User = user,
                AssignedTasks = await _context.Tasks.Where(t => t.AssignedToId == user.Id).CountAsync(),
                CompletedTasks = await _context.Tasks.Where(t => t.AssignedToId == user.Id && t.Status == "Completed").CountAsync(),
                PendingTasks = await _context.Tasks.Where(t => t.AssignedToId == user.Id && t.Status == "Pending").CountAsync(),
                AssignedMaintenance = await _context.MaintenanceRequests.Where(m => m.AssignedToId == user.Id).CountAsync(),
                RecentTasks = await _context.Tasks
                    .Include(t => t.CreatedBy)
                    .Include(t => t.ProjectPhase)
                    .Where(t => t.AssignedToId == user.Id)
                    .OrderByDescending(t => t.CreatedAt)
                    .Take(5)
                    .ToListAsync()
            };

            ViewBag.DashboardData = dashboardData;
            return View();
        }

        // GET: Contractor/TaskList (Contractor's Task List)
        public async Task<IActionResult> TaskList()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var tasks = await _context.Tasks
                .Include(t => t.CreatedBy)
                .Include(t => t.ProjectPhase)
                    .ThenInclude(p => p.Project)
                .Include(t => t.MaintenanceRequest)
                .Where(t => t.AssignedToId == user.Id)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            return View(tasks);
        }

        // GET: Contractor/UploadCenter
        public async Task<IActionResult> UploadCenter()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var tasks = await _context.Tasks
                .Where(t => t.AssignedToId == user.Id)
                .ToListAsync();

            var maintenanceRequests = await _context.MaintenanceRequests
                .Where(m => m.AssignedToId == user.Id)
                .ToListAsync();

            ViewBag.Tasks = tasks;
            ViewBag.MaintenanceRequests = maintenanceRequests;
            return View();
        }

        // POST: Contractor/UploadFile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadFile(int? taskId, int? maintenanceRequestId, IFormFile file, string description)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Please select a file to upload.";
                return RedirectToAction(nameof(UploadCenter));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            try
            {
                var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "contractor");
                if (!Directory.Exists(uploadsPath))
                {
                    Directory.CreateDirectory(uploadsPath);
                }

                var fileName = $"{Guid.NewGuid()}_{file.FileName}";
                var filePath = Path.Combine(uploadsPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var document = new Document
                {
                    Name = file.FileName,
                    FileName = fileName,
                    FilePath = $"/uploads/contractor/{fileName}",
                    FileType = Path.GetExtension(file.FileName).ToLower(),
                    FileSize = file.Length,
                    Description = description ?? string.Empty,
                    DocumentType = "ContractorUpload",
                    TaskId = taskId,
                    MaintenanceRequestId = maintenanceRequestId,
                    UploadedById = user.Id,
                    CreatedAt = DateTime.Now
                };

                _context.Add(document);
                await _context.SaveChangesAsync();

                TempData["Success"] = "File uploaded successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error uploading file: {ex.Message}";
            }

            return RedirectToAction(nameof(UploadCenter));
        }

        // GET: Contractor/CompletionReportForm
        public async Task<IActionResult> CompletionReportForm(int? taskId, int? maintenanceRequestId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (taskId.HasValue)
            {
                var task = await _context.Tasks
                    .Include(t => t.ProjectPhase)
                    .FirstOrDefaultAsync(t => t.Id == taskId && t.AssignedToId == user.Id);
                ViewBag.Task = task;
            }

            if (maintenanceRequestId.HasValue)
            {
                var maintenanceRequest = await _context.MaintenanceRequests
                    .FirstOrDefaultAsync(m => m.Id == maintenanceRequestId && m.AssignedToId == user.Id);
                ViewBag.MaintenanceRequest = maintenanceRequest;
            }

            return View();
        }

        // POST: Contractor/CompletionReportForm
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompletionReportForm([Bind("MaintenanceRequestId,Title,Description")] Report report, IFormFile? file)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (ModelState.IsValid)
            {
                report.ContractorId = user.Id;
                report.Status = "Submitted";
                report.CreatedAt = DateTime.Now;
                report.UpdatedAt = DateTime.Now;
                report.SubmittedAt = DateTime.Now;

                if (file != null && file.Length > 0)
                {
                    var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "reports");
                    if (!Directory.Exists(uploadsPath))
                    {
                        Directory.CreateDirectory(uploadsPath);
                    }

                    var fileName = $"{Guid.NewGuid()}_{file.FileName}";
                    var filePath = Path.Combine(uploadsPath, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await file.CopyToAsync(stream);
                    }

                    report.FileName = file.FileName;
                    report.FilePath = $"/uploads/reports/{fileName}";
                }

                _context.Add(report);
                await _context.SaveChangesAsync();

                // Sync to Firestore
                try
                {
                    await _firestoreSync.SyncReportToFirestoreAsync(report);
                }
                catch (Exception ex)
                {
                    // Log error but don't fail
                }

                TempData["Success"] = "Completion report submitted successfully.";
                return RedirectToAction(nameof(ContractorDashboard));
            }

            return View(report);
        }
    }
}


