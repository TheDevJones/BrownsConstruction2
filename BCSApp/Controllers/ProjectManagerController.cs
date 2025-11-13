using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Services.FirestoreService;

namespace BCSApp.Controllers
{
    [Authorize(Roles = "ProjectManager")]
    public class ProjectManagerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;

        public ProjectManagerController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
        }

        // GET: ProjectManager/PMDashboard
        public async Task<IActionResult> PMDashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var dashboardData = new
            {
                User = user,
                TotalProjects = await _context.Projects.Where(p => p.ProjectManagerId == user.Id).CountAsync(),
                ActiveProjects = await _context.Projects.Where(p => p.ProjectManagerId == user.Id && p.Status == "In Progress").CountAsync(),
                TotalMaintenanceRequests = await _context.MaintenanceRequests.CountAsync(),
                PendingMaintenanceRequests = await _context.MaintenanceRequests.Where(m => m.Status == "Pending").CountAsync(),
                TotalTasks = await _context.Tasks.CountAsync(),
                OverdueTasks = await _context.Tasks.Where(t => t.DueDate < DateTime.Now && t.Status != "Completed").CountAsync(),
                RecentProjects = await _context.Projects
                    .Include(p => p.Client)
                    .Where(p => p.ProjectManagerId == user.Id)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(5)
                    .ToListAsync(),
                RecentMaintenanceRequests = await _context.MaintenanceRequests
                    .Include(m => m.Client)
                    .Include(m => m.AssignedTo)
                    .OrderByDescending(m => m.CreatedAt)
                    .Take(5)
                    .ToListAsync()
            };

            ViewBag.DashboardData = dashboardData;
            return View();
        }

        // GET: ProjectManager/TimelineView
        public async Task<IActionResult> TimelineView()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var projects = await _context.Projects
                .Include(p => p.Phases)
                .Include(p => p.Client)
                .Where(p => p.ProjectManagerId == user.Id)
                .OrderBy(p => p.StartDate)
                .ToListAsync();

            return View(projects);
        }

        // GET: ProjectManager/ContractorTracker
        public async Task<IActionResult> ContractorTracker()
        {
            var contractors = await _userManager.GetUsersInRoleAsync("Contractor");
            
            var contractorData = new List<object>();
            foreach (var contractor in contractors)
            {
                var assignedTasks = await _context.Tasks
                    .Where(t => t.AssignedToId == contractor.Id)
                    .CountAsync();
                
                var completedTasks = await _context.Tasks
                    .Where(t => t.AssignedToId == contractor.Id && t.Status == "Completed")
                    .CountAsync();

                var assignedMaintenance = await _context.MaintenanceRequests
                    .Where(m => m.AssignedToId == contractor.Id)
                    .CountAsync();

                contractorData.Add(new
                {
                    Contractor = contractor,
                    AssignedTasks = assignedTasks,
                    CompletedTasks = completedTasks,
                    AssignedMaintenance = assignedMaintenance,
                    CompletionRate = assignedTasks > 0 ? (completedTasks * 100.0 / assignedTasks) : 0
                });
            }

            ViewBag.ContractorData = contractorData;
            return View();
        }

        // GET: ProjectManager/FileReview
        public async Task<IActionResult> FileReview()
        {
            var documents = await _context.Documents
                .Include(d => d.UploadedBy)
                .Include(d => d.Project)
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();

            return View(documents);
        }

        // POST: ProjectManager/ApproveDocument/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveDocument(int id)
        {
            var document = await _context.Documents.FindAsync(id);
            if (document == null) return NotFound();

            
            TempData["Success"] = "Document approved successfully.";
            return RedirectToAction(nameof(FileReview));
        }

        // GET: ProjectManager/ContractorReports
        public async Task<IActionResult> ContractorReports(string? status = null, string? contractorId = null)
        {
            // Get all submitted reports (not drafts)
            var query = _context.Reports
                .Include(r => r.MaintenanceRequest)
                    .ThenInclude(m => m.Client)
                .Include(r => r.Contractor)
                .Where(r => r.Status != "Draft");

            // Apply filters
            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(r => r.Status == status);
            }

            if (!string.IsNullOrEmpty(contractorId))
            {
                query = query.Where(r => r.ContractorId == contractorId);
            }

            var reports = await query
                .OrderByDescending(r => r.SubmittedAt ?? r.CreatedAt)
                .ToListAsync();

            // Get filter options
            ViewBag.Statuses = new[] { "Submitted", "Approved", "Rejected" };
            ViewBag.Contractors = await _userManager.GetUsersInRoleAsync("Contractor");
            ViewBag.CurrentStatus = status;
            ViewBag.CurrentContractorId = contractorId;

            return View(reports);
        }

        // GET: ProjectManager/ViewReport/{id}
        public async Task<IActionResult> ViewReport(int? id)
        {
            if (id == null) return NotFound();

            var report = await _context.Reports
                .Include(r => r.MaintenanceRequest)
                    .ThenInclude(m => m.Client)
                .Include(r => r.Contractor)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report == null) return NotFound();

            return View(report);
        }

        // POST: ProjectManager/ApproveReport/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveReport(int id)
        {
            var report = await _context.Reports.FindAsync(id);
            if (report == null) return NotFound();

            report.Status = "Approved";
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

            TempData["Success"] = "Report approved successfully.";
            return RedirectToAction(nameof(ContractorReports));
        }

        // POST: ProjectManager/RejectReport/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectReport(int id)
        {
            var report = await _context.Reports.FindAsync(id);
            if (report == null) return NotFound();

            report.Status = "Rejected";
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

            TempData["Success"] = "Report rejected.";
            return RedirectToAction(nameof(ContractorReports));
        }
    }
}


