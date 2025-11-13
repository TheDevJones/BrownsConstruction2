using Google.Cloud.Firestore;

namespace BCSApp.Models.Firestore
{
    [FirestoreData]
    public class FirestoreMessage
    {
        [FirestoreProperty("subject")]
        public string Subject { get; set; } = string.Empty;

        [FirestoreProperty("content")]
        public string Content { get; set; } = string.Empty;

        [FirestoreProperty("senderId")]
        public string SenderId { get; set; } = string.Empty;

        [FirestoreProperty("recipientId")]
        public string RecipientId { get; set; } = string.Empty;

        [FirestoreProperty("isRead")]
        public bool IsRead { get; set; }

        [FirestoreProperty("createdAt")]
        public Timestamp CreatedAt { get; set; }

        [FirestoreProperty("readAt")]
        public Timestamp? ReadAt { get; set; }
    }
}


