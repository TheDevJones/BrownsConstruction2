using BCSApp.Models;
using System.Threading.Tasks;

namespace BCSApp.Services.FirestoreService
{
    public interface IFirestoreSyncService
    {
        // User operations
        System.Threading.Tasks.Task SyncUserToFirestoreAsync(ApplicationUser user);
        System.Threading.Tasks.Task SyncUserFromFirestoreAsync(string uid, ApplicationUser user);

        // Maintenance Request operations
        System.Threading.Tasks.Task SyncMaintenanceRequestToFirestoreAsync(MaintenanceRequest request);
        System.Threading.Tasks.Task DeleteMaintenanceRequestFromFirestoreAsync(int requestId);

        // Message operations
        System.Threading.Tasks.Task SyncMessageToFirestoreAsync(Message message);
        System.Threading.Tasks.Task UpdateMessageReadStatusInFirestoreAsync(int messageId, bool isRead, DateTime? readAt);

        // Report operations
        System.Threading.Tasks.Task SyncReportToFirestoreAsync(Report report);
        System.Threading.Tasks.Task DeleteReportFromFirestoreAsync(int reportId);

        // Admin Report operations
        System.Threading.Tasks.Task SyncAdminReportToFirestoreAsync(AdminReport report);
        System.Threading.Tasks.Task DeleteAdminReportFromFirestoreAsync(int reportId);
    }
}

