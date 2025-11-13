using Google.Cloud.Firestore;

namespace BCSApp.Models.Firestore
{
    [FirestoreData]
    public class FirestoreAdminReport
    {
        [FirestoreProperty("title")]
        public string Title { get; set; } = string.Empty;

        [FirestoreProperty("description")]
        public string Description { get; set; } = string.Empty;

        [FirestoreProperty("reportType")]
        public string ReportType { get; set; } = "General";

        [FirestoreProperty("createdById")]
        public string CreatedById { get; set; } = string.Empty;

        [FirestoreProperty("createdAt")]
        public Timestamp CreatedAt { get; set; }
    }
}


