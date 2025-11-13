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
    public class ReportController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;

        public ReportController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
        }

        // GET: Report/Index
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var reports = await _context.Reports
                .Include(r => r.MaintenanceRequest)
                    .ThenInclude(m => m.Client)
                .Where(r => r.ContractorId == user.Id)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return View(reports);
        }

        // GET: Report/Create
        public async Task<IActionResult> Create(int? maintenanceRequestId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Get maintenance requests assigned to this contractor
            // Exclude completed and cancelled requests as they typically don't need reports
            var maintenanceRequests = await _context.MaintenanceRequests
                .Where(m => m.AssignedToId == user.Id && m.Status != "Completed" && m.Status != "Cancelled")
                .OrderByDescending(m => m.CreatedAt)
                .ThenBy(m => m.Priority == "High" ? 0 : m.Priority == "Medium" ? 1 : 2)
                .ToListAsync();

            ViewBag.MaintenanceRequests = maintenanceRequests;
            ViewBag.SelectedMaintenanceRequestId = maintenanceRequestId;

            if (!maintenanceRequests.Any())
            {
                TempData["Info"] = "You don't have any active maintenance requests assigned to you. Please contact an administrator or project manager to have a maintenance request assigned to you.";
            }

            return View();
        }

        // POST: Report/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("MaintenanceRequestId,Title,Description")] Report report, IFormFile? file)
        {
            // Get the current user first
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Verify the maintenance request is assigned to this contractor
            var maintenanceRequest = await _context.MaintenanceRequests
                .FirstOrDefaultAsync(m => m.Id == report.MaintenanceRequestId && m.AssignedToId == user.Id);

            if (maintenanceRequest == null)
            {
                ModelState.AddModelError("MaintenanceRequestId", "You can only create reports for maintenance requests assigned to you.");
                var maintenanceRequests = await _context.MaintenanceRequests
                    .Where(m => m.AssignedToId == user.Id && m.Status != "Completed" && m.Status != "Cancelled")
                    .OrderByDescending(m => m.CreatedAt)
                    .ToListAsync();
                ViewBag.MaintenanceRequests = maintenanceRequests;
                return View(report);
            }

            // Set server-side fields before validation
            report.ContractorId = user.Id;
            report.Status = "Draft";
            report.CreatedAt = DateTime.Now;
            report.UpdatedAt = DateTime.Now;

            // Remove validation errors for fields we set programmatically
            ModelState.Remove(nameof(Report.ContractorId));
            ModelState.Remove(nameof(Report.Contractor));
            ModelState.Remove(nameof(Report.MaintenanceRequest));
            ModelState.Remove(nameof(Report.Status));
            ModelState.Remove(nameof(Report.CreatedAt));
            ModelState.Remove(nameof(Report.UpdatedAt));

            if (ModelState.IsValid)
            {

                // Handle file upload if provided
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
                    // Log error but don't fail the operation
                }

                TempData["Success"] = "Report created successfully.";
                return RedirectToAction(nameof(Index));
            }

            var maintenanceRequestsList = await _context.MaintenanceRequests
                .Where(m => m.AssignedToId == user.Id)
                .ToListAsync();
            ViewBag.MaintenanceRequests = maintenanceRequestsList;

            return View(report);
        }

        // GET: Report/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var report = await _context.Reports
                .Include(r => r.MaintenanceRequest)
                    .ThenInclude(m => m.Client)
                .Include(r => r.Contractor)
                .FirstOrDefaultAsync(r => r.Id == id && r.ContractorId == user.Id);

            if (report == null) return NotFound();

            return View(report);
        }

        // POST: Report/Submit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var report = await _context.Reports
                .FirstOrDefaultAsync(r => r.Id == id && r.ContractorId == user.Id);

            if (report == null) return NotFound();

            report.Status = "Submitted";
            report.SubmittedAt = DateTime.Now;
            report.UpdatedAt = DateTime.Now;

            _context.Update(report);
            await _context.SaveChangesAsync();

            // Sync to Firestore
            try
            {
                await _firestoreSync.SyncReportToFirestoreAsync(report);
            }
            catch (Exception ex)
            {
                // Log error but don't fail the operation
            }

            TempData["Success"] = "Report submitted successfully.";
            return RedirectToAction(nameof(Index));
        }
    }
}

