using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BCSApp.Data;
using BCSApp.Models;
using BCSApp.Models.Firestore;
using BCSApp.Services.FirestoreService;
using Newtonsoft.Json;
using Google.Cloud.Firestore;

namespace BCSApp.Controllers
{
    [Authorize]
    public class MaintenanceController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFirestoreSyncService _firestoreSync;
        private readonly FirestoreServices _firestore;

        public MaintenanceController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IFirestoreSyncService firestoreSync, FirestoreServices firestore)
        {
            _context = context;
            _userManager = userManager;
            _firestoreSync = firestoreSync;
            _firestore = firestore;
        }

        // GET: Maintenance
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            IQueryable<MaintenanceRequest> query = _context.MaintenanceRequests
                .Include(m => m.Client)
                .Include(m => m.AssignedTo)
                .Include(m => m.Project)
                .Include(m => m.Attachments);

            // Role-based filtering
            if (user.Role == "Client")
            {
                // Clients can only see their own requests
                query = query.Where(m => m.ClientId == user.Id);
            }
            else if (user.Role == "Contractor")
            {
                // Contractors can only see requests assigned to them
                query = query.Where(m => m.AssignedToId == user.Id);
            }
            // Project Managers and Admins can see all requests - no filter needed

            var requests = await query
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();

            // For Project Managers, also fetch from Firestore and merge
            if (user.Role == "ProjectManager" || user.Role == "Admin")
            {
                try
                {
                    // Get all documents from Firestore collection with their IDs
                    var firestoreRequests = await _firestore.GetAllDocumentsWithIdsAsync<FirestoreMaintenanceRequest>("maintenanceRequests");
                    
                    // Get IDs of SQL requests to avoid duplicates
                    var sqlRequestIds = requests.Select(r => r.Id.ToString()).ToHashSet();
                    
                    var firestoreOnlyRequests = new List<MaintenanceRequest>();
                    
                    foreach (var kvp in firestoreRequests)
                    {
                        // Document ID is the maintenance request ID
                        if (int.TryParse(kvp.Key, out int docId) && !sqlRequestIds.Contains(kvp.Key))
                        {
                            var firestoreRequest = kvp.Value;
                            
                            // Load Client and AssignedTo if they exist
                            ApplicationUser? client = null;
                            ApplicationUser? assignedTo = null;
                            
                            if (!string.IsNullOrEmpty(firestoreRequest.ClientId))
                            {
                                client = await _userManager.FindByIdAsync(firestoreRequest.ClientId);
                            }
                            
                            if (!string.IsNullOrEmpty(firestoreRequest.AssignedToId))
                            {
                                assignedTo = await _userManager.FindByIdAsync(firestoreRequest.AssignedToId);
                            }
                            
                            var maintenanceRequest = new MaintenanceRequest
                            {
                                Id = docId,
                                Title = firestoreRequest.Title,
                                Description = firestoreRequest.Description,
                                Status = firestoreRequest.Status,
                                Priority = firestoreRequest.Priority,
                                Location = firestoreRequest.Location,
                                ClientId = firestoreRequest.ClientId,
                                AssignedToId = firestoreRequest.AssignedToId,
                                CreatedAt = firestoreRequest.CreatedAt.ToDateTime(),
                                UpdatedAt = firestoreRequest.UpdatedAt.ToDateTime(),
                                Client = client,
                                AssignedTo = assignedTo
                            };
                            
                            firestoreOnlyRequests.Add(maintenanceRequest);
                        }
                    }
                    
                    // Merge SQL and Firestore requests
                    requests = requests.Concat(firestoreOnlyRequests)
                        .OrderByDescending(m => m.CreatedAt)
                        .ToList();
                }
                catch (Exception ex)
                {
                    // Log error but don't fail - continue with SQL data only
                    // You can add logging here if needed
                }
            }

            return View(requests);
        }

        // GET: Maintenance/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var request = await _context.MaintenanceRequests
                .Include(m => m.Client)
                .Include(m => m.AssignedTo)
                .Include(m => m.Project)
                .Include(m => m.Attachments)
                .Include(m => m.Tasks)
                .Include(m => m.Updates)
                    .ThenInclude(u => u.UpdatedBy)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (request == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (!CanAccessMaintenanceRequest(request, user)) return Forbid();

            return View(request);
        }

        // GET: Maintenance/Create
        [Authorize(Roles = "Client")]
        public async Task<IActionResult> Create()
        {
            var user = await _userManager.GetUserAsync(User);
            var projects = await _context.Projects
                .Where(p => p.ClientId == user.Id)
                .ToListAsync();

            ViewBag.Projects = projects;
            return View();
        }

        // POST: Maintenance/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Client")]
        public async Task<IActionResult> Create([Bind("Title,Description,Location,PropertyType,ProjectId,Priority,DueDate")] MaintenanceRequest request)
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.GetUserAsync(User);
                request.ClientId = user.Id;
                request.CreatedAt = DateTime.Now;
                request.UpdatedAt = DateTime.Now;
                request.Status = "Pending";

                _context.Add(request);
                await _context.SaveChangesAsync();

                // Sync to Firestore
                try
                {
                    await _firestoreSync.SyncMaintenanceRequestToFirestoreAsync(request);
                }
                catch (Exception ex)
                {
                    // Log error but don't fail the operation
                }

                // Log the action
                await LogAuditAction("MaintenanceRequest", request.Id, "Create", user.Id, null, JsonConvert.SerializeObject(request));

                // Send notification to project managers
                await SendNotificationToProjectManagers(request);

                return RedirectToAction(nameof(Index));
            }

            var currentUser = await _userManager.GetUserAsync(User);
            var projects = await _context.Projects
                .Where(p => p.ClientId == currentUser.Id)
                .ToListAsync();

            ViewBag.Projects = projects;
            return View(request);
        }

        // GET: Maintenance/Edit/5
        [Authorize(Roles = "Admin,ProjectManager")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var request = await _context.MaintenanceRequests.FindAsync(id);
            if (request == null) return NotFound();

            var contractors = await _userManager.GetUsersInRoleAsync("Contractor");
            ViewBag.Contractors = contractors;

            return View(request);
        }

        // POST: Maintenance/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,ProjectManager")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Title,Description,Location,PropertyType,Status,Priority,AssignedToId,EstimatedCost,DueDate")] MaintenanceRequest request)
        {
            if (id != request.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    var user = await _userManager.GetUserAsync(User);
                    var oldRequest = await _context.MaintenanceRequests.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);
                    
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
                        // Log error but don't fail the operation
                    }

                    // Log the action
                    await LogAuditAction("MaintenanceRequest", request.Id, "Update", user.Id, 
                        JsonConvert.SerializeObject(oldRequest), JsonConvert.SerializeObject(request));

                    // Send notification to assigned contractor
                    if (request.AssignedToId != null)
                    {
                        await SendNotificationToContractor(request);
                    }
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!MaintenanceRequestExists(request.Id))
                        return NotFound();
                    else
                        throw;
                }
                return RedirectToAction(nameof(Index));
            }

            var contractors = await _userManager.GetUsersInRoleAsync("Contractor");
            ViewBag.Contractors = contractors;

            return View(request);
        }

        // POST: Maintenance/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status, string description)
        {
            var request = await _context.MaintenanceRequests.FindAsync(id);
            if (request == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Contractors can only update status of requests assigned to them
            if (user.Role == "Contractor" && request.AssignedToId != user.Id)
            {
                return Forbid();
            }

            if (!CanUpdateMaintenanceRequest(request, user)) return Forbid();

            var oldStatus = request.Status;
            request.Status = status;
            request.UpdatedAt = DateTime.Now;

            if (status == "Completed")
            {
                request.CompletedAt = DateTime.Now;
            }

            _context.Update(request);
            await _context.SaveChangesAsync();

            // Sync to Firestore
            try
            {
                await _firestoreSync.SyncMaintenanceRequestToFirestoreAsync(request);
            }
            catch (Exception ex)
            {
                // Log error but don't fail the operation
            }

            // Add update record
            var update = new MaintenanceUpdate
            {
                MaintenanceRequestId = id,
                UpdatedById = user.Id,
                StatusChange = $"{oldStatus} → {status}",
                Description = description,
                CreatedAt = DateTime.Now
            };

            _context.Add(update);
            await _context.SaveChangesAsync();

            // Log the action
            await LogAuditAction("MaintenanceRequest", request.Id, "StatusUpdate", user.Id, 
                oldStatus, status);

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Maintenance/UploadAttachment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadAttachment(int maintenanceRequestId, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Please select a file to upload.";
                return RedirectToAction(nameof(Details), new { id = maintenanceRequestId });
            }

            var request = await _context.MaintenanceRequests.FindAsync(maintenanceRequestId);
            if (request == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (!CanAccessMaintenanceRequest(request, user)) return Forbid();

            try
            {
                var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "maintenance");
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
                    FilePath = $"/uploads/maintenance/{fileName}",
                    FileType = Path.GetExtension(file.FileName).ToLower(),
                    FileSize = file.Length,
                    DocumentType = "MaintenanceAttachment",
                    MaintenanceRequestId = maintenanceRequestId,
                    UploadedById = user.Id,
                    CreatedAt = DateTime.Now
                };

                _context.Add(document);
                await _context.SaveChangesAsync();

                // Log the action
                await LogAuditAction("Document", document.Id, "Upload", user.Id, null, JsonConvert.SerializeObject(document));

                TempData["Success"] = "File uploaded successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error uploading file: {ex.Message}";
            }

            return RedirectToAction(nameof(Details), new { id = maintenanceRequestId });
        }

        // GET: Maintenance/AllRequests
        [Authorize(Roles = "ProjectManager,Admin")]
        public async Task<IActionResult> AllRequests(string? status = null, string? priority = null, string? assignedTo = null)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            IQueryable<MaintenanceRequest> query = _context.MaintenanceRequests
                .Include(m => m.Client)
                .Include(m => m.AssignedTo)
                .Include(m => m.Project)
                .Include(m => m.Attachments);

            // Apply filters
            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(m => m.Status == status);
            }

            if (!string.IsNullOrEmpty(priority))
            {
                query = query.Where(m => m.Priority == priority);
            }

            if (!string.IsNullOrEmpty(assignedTo))
            {
                query = query.Where(m => m.AssignedToId == assignedTo);
            }

            var requests = await query
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();

            // Also fetch from Firestore and merge
            try
            {
                // Get all documents from Firestore collection with their IDs
                var firestoreRequests = await _firestore.GetAllDocumentsWithIdsAsync<FirestoreMaintenanceRequest>("maintenanceRequests");
                
                // Get IDs of SQL requests to avoid duplicates
                var sqlRequestIds = requests.Select(r => r.Id.ToString()).ToHashSet();
                
                var firestoreOnlyRequests = new List<MaintenanceRequest>();
                
                foreach (var kvp in firestoreRequests)
                {
                    // Document ID is the maintenance request ID
                    if (int.TryParse(kvp.Key, out int docId) && !sqlRequestIds.Contains(kvp.Key))
                    {
                        var firestoreRequest = kvp.Value;
                        
                        // Apply filters to Firestore requests
                        if (!string.IsNullOrEmpty(status) && firestoreRequest.Status != status)
                            continue;
                        if (!string.IsNullOrEmpty(priority) && firestoreRequest.Priority != priority)
                            continue;
                        if (!string.IsNullOrEmpty(assignedTo) && firestoreRequest.AssignedToId != assignedTo)
                            continue;
                        
                        // Load Client and AssignedTo if they exist
                        ApplicationUser? client = null;
                        ApplicationUser? assignedToUser = null;
                        
                        if (!string.IsNullOrEmpty(firestoreRequest.ClientId))
                        {
                            client = await _userManager.FindByIdAsync(firestoreRequest.ClientId);
                        }
                        
                        if (!string.IsNullOrEmpty(firestoreRequest.AssignedToId))
                        {
                            assignedToUser = await _userManager.FindByIdAsync(firestoreRequest.AssignedToId);
                        }
                        
                        var maintenanceRequest = new MaintenanceRequest
                        {
                            Id = docId,
                            Title = firestoreRequest.Title,
                            Description = firestoreRequest.Description,
                            Status = firestoreRequest.Status,
                            Priority = firestoreRequest.Priority,
                            Location = firestoreRequest.Location,
                            ClientId = firestoreRequest.ClientId,
                            AssignedToId = firestoreRequest.AssignedToId,
                            CreatedAt = firestoreRequest.CreatedAt.ToDateTime(),
                            UpdatedAt = firestoreRequest.UpdatedAt.ToDateTime(),
                            Client = client,
                            AssignedTo = assignedToUser
                        };
                        
                        firestoreOnlyRequests.Add(maintenanceRequest);
                    }
                }
                
                // Merge SQL and Firestore requests
                requests = requests.Concat(firestoreOnlyRequests)
                    .OrderByDescending(m => m.CreatedAt)
                    .ToList();
            }
            catch (Exception ex)
            {
                // Log error but don't fail - continue with SQL data only
                // You can add logging here if needed
            }

            // Get filter options
            ViewBag.Statuses = new[] { "Pending", "In Progress", "Completed", "Cancelled" };
            ViewBag.Priorities = new[] { "Low", "Medium", "High", "Critical" };
            ViewBag.Contractors = await _userManager.GetUsersInRoleAsync("Contractor");
            ViewBag.CurrentStatus = status;
            ViewBag.CurrentPriority = priority;
            ViewBag.CurrentAssignedTo = assignedTo;

            return View(requests);
        }

        // GET: Maintenance/ClientRequests
        [Authorize(Roles = "Client")]
        public async Task<IActionResult> ClientRequests()
        {
            var user = await _userManager.GetUserAsync(User);
            var requests = await _context.MaintenanceRequests
                .Include(m => m.AssignedTo)
                .Include(m => m.Project)
                .Include(m => m.Attachments)
                .Where(m => m.ClientId == user.Id)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();

            return View(requests);
        }

        private bool MaintenanceRequestExists(int id)
        {
            return _context.MaintenanceRequests.Any(e => e.Id == id);
        }

        private bool CanAccessMaintenanceRequest(MaintenanceRequest request, ApplicationUser user)
        {
            return user.Role == "Admin" || 
                   user.Role == "ProjectManager" ||
                   request.ClientId == user.Id ||
                   request.AssignedToId == user.Id;
        }

        private bool CanUpdateMaintenanceRequest(MaintenanceRequest request, ApplicationUser user)
        {
            return user.Role == "Admin" || 
                   user.Role == "ProjectManager" ||
                   request.AssignedToId == user.Id;
        }

        private async System.Threading.Tasks.Task LogAuditAction(string entityType, int entityId, string action, string userId, string? oldValues, string? newValues)
        {
            var auditLog = new AuditLog
            {
                EntityType = entityType,
                EntityId = entityId,
                Action = action,
                UserId = userId,
                OldValues = oldValues,
                NewValues = newValues,
                IPAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = HttpContext.Request.Headers["User-Agent"].ToString(),
                CreatedAt = DateTime.Now
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();
        }

        private async System.Threading.Tasks.Task SendNotificationToProjectManagers(MaintenanceRequest request)
        {
            var projectManagers = await _userManager.GetUsersInRoleAsync("ProjectManager");
            
            foreach (var pm in projectManagers)
            {
                var notification = new Notification
                {
                    Title = "New Maintenance Request",
                    Message = $"A new maintenance request '{request.Title}' has been submitted by {request.Client.FirstName} {request.Client.LastName}.",
                    Type = "InApp",
                    RecipientId = pm.Id,
                    Status = "Pending",
                    MaintenanceRequestId = request.Id,
                    CreatedAt = DateTime.Now
                };

                _context.Notifications.Add(notification);
            }

            await _context.SaveChangesAsync();
        }

        private async System.Threading.Tasks.Task SendNotificationToContractor(MaintenanceRequest request)
        {
            if (request.AssignedToId == null) return;

            var notification = new Notification
            {
                Title = "Maintenance Request Assigned",
                Message = $"You have been assigned to maintenance request '{request.Title}'.",
                Type = "InApp",
                RecipientId = request.AssignedToId,
                Status = "Pending",
                MaintenanceRequestId = request.Id,
                CreatedAt = DateTime.Now
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
        }
    }
}