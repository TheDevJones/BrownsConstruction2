using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Services.FirestoreService;
using Newtonsoft.Json;

namespace BCSApp.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
        }

        // GET: Admin/AdminDashboard
        public async Task<IActionResult> AdminDashboard()
        {
            var stats = new
            {
                TotalUsers = await _context.Users.CountAsync(),
                TotalProjects = await _context.Projects.CountAsync(),
                TotalMaintenanceRequests = await _context.MaintenanceRequests.CountAsync(),
                TotalTasks = await _context.Tasks.CountAsync(),
                ActiveProjects = await _context.Projects.Where(p => p.Status == "In Progress").CountAsync(),
                PendingMaintenance = await _context.MaintenanceRequests.Where(m => m.Status == "Pending").CountAsync(),
                UsersByRole = await _context.Users
                    .GroupBy(u => u.Role)
                    .Select(g => new { Role = g.Key, Count = g.Count() })
                    .ToListAsync(),
                ProjectsByStatus = await _context.Projects
                    .GroupBy(p => p.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync(),
                MaintenanceByStatus = await _context.MaintenanceRequests
                    .GroupBy(m => m.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync(),
                MaintenanceByPriority = await _context.MaintenanceRequests
                    .GroupBy(m => m.Priority)
                    .Select(g => new { Priority = g.Key, Count = g.Count() })
                    .ToListAsync()
            };

            ViewBag.Stats = stats;
            return View();
        }

        // GET: Admin/Users
        public async Task<IActionResult> Users()
        {
            var users = await _context.Users
                .OrderBy(u => u.LastName)
                .ThenBy(u => u.FirstName)
                .ToListAsync();

            return View(users);
        }

        // GET: Admin/AssignmentManager
        public async Task<IActionResult> AssignmentManager()
        {
            var unassignedMaintenance = await _context.MaintenanceRequests
                .Include(m => m.Client)
                .Where(m => m.AssignedToId == null)
                .ToListAsync();

            var contractors = await _userManager.GetUsersInRoleAsync("Contractor");
            var projectManagers = await _userManager.GetUsersInRoleAsync("ProjectManager");

            ViewBag.UnassignedMaintenance = unassignedMaintenance;
            ViewBag.Contractors = contractors;
            ViewBag.ProjectManagers = projectManagers;
            return View();
        }

        // POST: Admin/AssignContractor
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignContractor(int maintenanceRequestId, string contractorId)
        {
            var request = await _context.MaintenanceRequests.FindAsync(maintenanceRequestId);
            if (request == null) return NotFound();

            request.AssignedToId = contractorId;
            request.UpdatedAt = DateTime.Now;
            _context.Update(request);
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

            TempData["Success"] = "Contractor assigned successfully.";
            return RedirectToAction(nameof(AssignmentManager));
        }

        // GET: Admin/Reports (Reports Panel)
        public async Task<IActionResult> Reports()
        {
            var reports = await _context.AdminReports
                .Include(r => r.CreatedBy)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return View(reports);
        }

        // GET: Admin/CreateReport
        public IActionResult CreateReport()
        {
            return View();
        }

        // POST: Admin/CreateReport
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateReport([Bind("ReportType,Title,Description")] AdminReport report)
        {
            // Get the current user first
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Set server-side fields before validation
            report.CreatedById = user.Id;
            report.CreatedAt = DateTime.Now;
            report.GeneratedAt = DateTime.Now;

            // Remove validation errors for fields we set programmatically
            ModelState.Remove(nameof(AdminReport.CreatedById));
            ModelState.Remove(nameof(AdminReport.CreatedBy));
            ModelState.Remove(nameof(AdminReport.CreatedAt));
            ModelState.Remove(nameof(AdminReport.GeneratedAt));

            if (ModelState.IsValid)
            {
                
                // Generate default title if not provided
                if (string.IsNullOrWhiteSpace(report.Title))
                {
                    report.Title = $"{report.ReportType} Report - {DateTime.Now:yyyy-MM-dd}";
                }
                
                // Generate default description if not provided
                if (string.IsNullOrWhiteSpace(report.Description))
                {
                    report.Description = $"Automatically generated {report.ReportType} report created on {DateTime.Now:MMMM dd, yyyy}.";
                }
                
                // Generate report data based on type
                object reportData;
                switch (report.ReportType)
                {
                    case "UserActivity":
                        var usersByRole = await _context.Users
                            .GroupBy(u => u.Role)
                            .Select(g => new { Role = g.Key, Count = g.Count() })
                            .ToListAsync();
                        reportData = new Dictionary<string, object>
                        {
                            ["TotalUsers"] = await _context.Users.CountAsync(),
                            ["UsersByRole"] = usersByRole
                        };
                        break;
                    case "ProjectOverview":
                        var projectsByStatus = await _context.Projects
                            .GroupBy(p => p.Status)
                            .Select(g => new { Status = g.Key, Count = g.Count() })
                            .ToListAsync();
                        reportData = new Dictionary<string, object>
                        {
                            ["TotalProjects"] = await _context.Projects.CountAsync(),
                            ["ProjectsByStatus"] = projectsByStatus
                        };
                        break;
                    case "MaintenanceSummary":
                        var maintenanceByStatus = await _context.MaintenanceRequests
                            .GroupBy(m => m.Status)
                            .Select(g => new { Status = g.Key, Count = g.Count() })
                            .ToListAsync();
                        reportData = new Dictionary<string, object>
                        {
                            ["TotalMaintenance"] = await _context.MaintenanceRequests.CountAsync(),
                            ["MaintenanceByStatus"] = maintenanceByStatus
                        };
                        break;
                    default:
                        // Use GenerateReportData for other report types
                        reportData = await GenerateReportData(report.ReportType);
                        break;
                }
                
                report.ReportData = System.Text.Json.JsonSerializer.Serialize(reportData);

                _context.Add(report);
                await _context.SaveChangesAsync();

                // Sync to Firestore
                try
                {
                    await _firestoreSync.SyncAdminReportToFirestoreAsync(report);
                }
                catch (Exception ex)
                {
                    // Log error but don't fail the operation
                }

                TempData["Success"] = "Report created successfully.";
                return RedirectToAction(nameof(Reports));
            }

            return View(report);
        }

        // GET: Admin/ViewReport/5
        public async Task<IActionResult> ViewReport(int? id)
        {
            if (id == null) return NotFound();

            var report = await _context.AdminReports
                .Include(r => r.CreatedBy)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report == null) return NotFound();

            if (!string.IsNullOrEmpty(report.ReportData))
            {
                ViewBag.ReportData = JsonConvert.DeserializeObject(report.ReportData);
            }

            return View(report);
        }

        // GET: Admin/Graphs
        public async Task<IActionResult> Graphs()
        {
            var stats = new
            {
                UsersByRole = await _context.Users
                    .GroupBy(u => u.Role)
                    .Select(g => new { Role = g.Key, Count = g.Count() })
                    .ToListAsync(),
                ProjectsByStatus = await _context.Projects
                    .GroupBy(p => p.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync(),
                MaintenanceByStatus = await _context.MaintenanceRequests
                    .GroupBy(m => m.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync(),
                MaintenanceByPriority = await _context.MaintenanceRequests
                    .GroupBy(m => m.Priority)
                    .Select(g => new { Priority = g.Key, Count = g.Count() })
                    .ToListAsync(),
                TasksByStatus = await _context.Tasks
                    .GroupBy(t => t.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync()
            };

            ViewBag.Stats = stats;
            return View();
        }

        private async Task<object> GenerateReportData(string reportType)
        {
            return reportType switch
            {
                "Financial" => new
                {
                    TotalBudget = await _context.Projects.SumAsync(p => p.Budget),
                    TotalActual = await _context.Projects.SumAsync(p => p.ActualCost),
                    TotalInvoices = await _context.Invoices.CountAsync(),
                    TotalPayments = await _context.Payments.SumAsync(p => p.Amount)
                },
                "Performance" => new
                {
                    CompletedProjects = await _context.Projects.Where(p => p.Status == "Completed").CountAsync(),
                    ActiveProjects = await _context.Projects.Where(p => p.Status == "In Progress").CountAsync(),
                    CompletedTasks = await _context.Tasks.Where(t => t.Status == "Completed").CountAsync(),
                    CompletedMaintenance = await _context.MaintenanceRequests.Where(m => m.Status == "Completed").CountAsync()
                },
                "Maintenance" => new
                {
                    TotalRequests = await _context.MaintenanceRequests.CountAsync(),
                    Pending = await _context.MaintenanceRequests.Where(m => m.Status == "Pending").CountAsync(),
                    InProgress = await _context.MaintenanceRequests.Where(m => m.Status == "In Progress").CountAsync(),
                    Completed = await _context.MaintenanceRequests.Where(m => m.Status == "Completed").CountAsync(),
                    ByPriority = await _context.MaintenanceRequests
                        .GroupBy(m => m.Priority)
                        .Select(g => new { Priority = g.Key, Count = g.Count() })
                        .ToListAsync()
                },
                "Projects" => new
                {
                    Total = await _context.Projects.CountAsync(),
                    ByStatus = await _context.Projects
                        .GroupBy(p => p.Status)
                        .Select(g => new { Status = g.Key, Count = g.Count() })
                        .ToListAsync(),
                    BudgetSummary = new
                    {
                        TotalBudget = await _context.Projects.SumAsync(p => p.Budget),
                        TotalActual = await _context.Projects.SumAsync(p => p.ActualCost)
                    }
                },
                _ => new
                {
                    TotalUsers = await _context.Users.CountAsync(),
                    TotalProjects = await _context.Projects.CountAsync(),
                    TotalMaintenanceRequests = await _context.MaintenanceRequests.CountAsync(),
                    TotalTasks = await _context.Tasks.CountAsync()
                }
            };
        }
    }
}

