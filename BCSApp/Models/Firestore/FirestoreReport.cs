using Google.Cloud.Firestore;

namespace BCSApp.Models.Firestore
{
    [FirestoreData]
    public class FirestoreReport
    {
        [FirestoreProperty("maintenanceRequestId")]
        public int MaintenanceRequestId { get; set; }

        [FirestoreProperty("contractorId")]
        public string ContractorId { get; set; } = string.Empty;

        [FirestoreProperty("title")]
        public string Title { get; set; } = string.Empty;

        [FirestoreProperty("description")]
        public string Description { get; set; } = string.Empty;

        [FirestoreProperty("status")]
        public string Status { get; set; } = "Draft";

        [FirestoreProperty("createdAt")]
        public Timestamp CreatedAt { get; set; }

        [FirestoreProperty("updatedAt")]
        public Timestamp UpdatedAt { get; set; }
    }
}


