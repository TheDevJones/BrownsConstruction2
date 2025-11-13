using Google.Cloud.Firestore;

namespace BCSApp.Models.Firestore
{
    [FirestoreData]
    public class FirestoreMaintenanceRequest
    {
        [FirestoreProperty("title")]
        public string Title { get; set; } = string.Empty;

        [FirestoreProperty("description")]
        public string Description { get; set; } = string.Empty;

        [FirestoreProperty("status")]
        public string Status { get; set; } = "Pending";

        [FirestoreProperty("priority")]
        public string Priority { get; set; } = "Medium";

        [FirestoreProperty("location")]
        public string Location { get; set; } = string.Empty;

        [FirestoreProperty("clientId")]
        public string ClientId { get; set; } = string.Empty;

        [FirestoreProperty("assignedToId")]
        public string? AssignedToId { get; set; }

        [FirestoreProperty("createdAt")]
        public Timestamp CreatedAt { get; set; }

        [FirestoreProperty("updatedAt")]
        public Timestamp UpdatedAt { get; set; }
    }
}


