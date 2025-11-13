using BCSApp.Models;
using BCSApp.Models.Firestore;
using Google.Cloud.Firestore;
using System.Threading.Tasks;

namespace BCSApp.Services.FirestoreService
{
    public class FirestoreSyncService : IFirestoreSyncService
    {
        private readonly FirestoreServices _firestore;
        private readonly ILogger<FirestoreSyncService> _logger;

        public FirestoreSyncService(FirestoreServices firestore, ILogger<FirestoreSyncService> logger)
        {
            _firestore = firestore;
            _logger = logger;
        }

        // User operations
        public async System.Threading.Tasks.Task SyncUserToFirestoreAsync(ApplicationUser user)
        {
            try
            {
                var firestoreUser = new FirestoreUser
                {
                    Email = user.Email ?? string.Empty,
                    Name = $"{user.FirstName} {user.LastName}",
                    Role = user.Role
                };

                // Use the user's ID (which should be the UID) as the document ID
                await _firestore.AddDocumentAsync("Users", user.Id, firestoreUser);
                _logger.LogInformation($"Synced user {user.Id} to Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error syncing user {user.Id} to Firestore");
                throw;
            }
        }

        public async System.Threading.Tasks.Task SyncUserFromFirestoreAsync(string uid, ApplicationUser user)
        {
            try
            {
                var firestoreUser = await _firestore.GetDocumentAsync<FirestoreUser>("Users", uid);
                if (firestoreUser != null)
                {
                    user.Email = firestoreUser.Email;
                    var nameParts = firestoreUser.Name.Split(' ', 2);
                    user.FirstName = nameParts.Length > 0 ? nameParts[0] : string.Empty;
                    user.LastName = nameParts.Length > 1 ? nameParts[1] : string.Empty;
                    user.Role = firestoreUser.Role;
                    _logger.LogInformation($"Synced user {uid} from Firestore");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error syncing user {uid} from Firestore");
                throw;
            }
        }

        // Maintenance Request operations
        public async System.Threading.Tasks.Task SyncMaintenanceRequestToFirestoreAsync(MaintenanceRequest request)
        {
            try
            {
                var firestoreRequest = new FirestoreMaintenanceRequest
                {
                    Title = request.Title,
                    Description = request.Description,
                    Status = request.Status,
                    Priority = request.Priority,
                    Location = request.Location,
                    ClientId = request.ClientId,
                    AssignedToId = request.AssignedToId,
                    CreatedAt = Timestamp.FromDateTime(request.CreatedAt.ToUniversalTime()),
                    UpdatedAt = Timestamp.FromDateTime(request.UpdatedAt.ToUniversalTime())
                };

                await _firestore.AddDocumentAsync("maintenanceRequests", request.Id.ToString(), firestoreRequest);
                _logger.LogInformation($"Synced maintenance request {request.Id} to Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error syncing maintenance request {request.Id} to Firestore");
                throw;
            }
        }

        public async System.Threading.Tasks.Task DeleteMaintenanceRequestFromFirestoreAsync(int requestId)
        {
            try
            {
                await _firestore.DeleteDocumentAsync("maintenanceRequests", requestId.ToString());
                _logger.LogInformation($"Deleted maintenance request {requestId} from Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting maintenance request {requestId} from Firestore");
                throw;
            }
        }

        // Message operations
        public async System.Threading.Tasks.Task SyncMessageToFirestoreAsync(Message message)
        {
            try
            {
                var firestoreMessage = new FirestoreMessage
                {
                    Subject = message.Subject,
                    Content = message.Content,
                    SenderId = message.SenderId,
                    RecipientId = message.RecipientId,
                    IsRead = message.IsRead,
                    CreatedAt = Timestamp.FromDateTime(message.CreatedAt.ToUniversalTime()),
                    ReadAt = message.ReadAt.HasValue ? Timestamp.FromDateTime(message.ReadAt.Value.ToUniversalTime()) : null
                };

                await _firestore.AddDocumentAsync("Messages", message.Id.ToString(), firestoreMessage);
                _logger.LogInformation($"Synced message {message.Id} to Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error syncing message {message.Id} to Firestore");
                throw;
            }
        }

        public async System.Threading.Tasks.Task UpdateMessageReadStatusInFirestoreAsync(int messageId, bool isRead, DateTime? readAt)
        {
            try
            {
                var updateData = new Dictionary<string, object>
                {
                    { "isRead", isRead }
                };

                if (readAt.HasValue)
                {
                    updateData["readAt"] = Timestamp.FromDateTime(readAt.Value.ToUniversalTime());
                }

                await _firestore.UpdateDocumentAsync("Messages", messageId.ToString(), updateData);
                _logger.LogInformation($"Updated message {messageId} read status in Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating message {messageId} read status in Firestore");
                throw;
            }
        }

        // Report operations
        public async System.Threading.Tasks.Task SyncReportToFirestoreAsync(Report report)
        {
            try
            {
                var firestoreReport = new FirestoreReport
                {
                    MaintenanceRequestId = report.MaintenanceRequestId,
                    ContractorId = report.ContractorId,
                    Title = report.Title,
                    Description = report.Description,
                    Status = report.Status,
                    CreatedAt = Timestamp.FromDateTime(report.CreatedAt.ToUniversalTime()),
                    UpdatedAt = Timestamp.FromDateTime(report.UpdatedAt.ToUniversalTime())
                };

                await _firestore.AddDocumentAsync("reports", report.Id.ToString(), firestoreReport);
                _logger.LogInformation($"Synced report {report.Id} to Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error syncing report {report.Id} to Firestore");
                throw;
            }
        }

        public async System.Threading.Tasks.Task DeleteReportFromFirestoreAsync(int reportId)
        {
            try
            {
                await _firestore.DeleteDocumentAsync("reports", reportId.ToString());
                _logger.LogInformation($"Deleted report {reportId} from Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting report {reportId} from Firestore");
                throw;
            }
        }

        // Admin Report operations
        public async System.Threading.Tasks.Task SyncAdminReportToFirestoreAsync(AdminReport report)
        {
            try
            {
                var firestoreReport = new FirestoreAdminReport
                {
                    Title = report.Title,
                    Description = report.Description,
                    ReportType = report.ReportType,
                    CreatedById = report.CreatedById,
                    CreatedAt = Timestamp.FromDateTime(report.CreatedAt.ToUniversalTime())
                };

                await _firestore.AddDocumentAsync("AdminReports", report.Id.ToString(), firestoreReport);
                _logger.LogInformation($"Synced admin report {report.Id} to Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error syncing admin report {report.Id} to Firestore");
                throw;
            }
        }

        public async System.Threading.Tasks.Task DeleteAdminReportFromFirestoreAsync(int reportId)
        {
            try
            {
                await _firestore.DeleteDocumentAsync("AdminReports", reportId.ToString());
                _logger.LogInformation($"Deleted admin report {reportId} from Firestore");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting admin report {reportId} from Firestore");
                throw;
            }
        }
    }
}

