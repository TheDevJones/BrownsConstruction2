using Google.Cloud.Firestore;

namespace BCSApp.Models.Firestore
{
    [FirestoreData]
    public class FirestoreUser
    {
        [FirestoreProperty("email")]
        public string Email { get; set; } = string.Empty;

        [FirestoreProperty("name")]
        public string Name { get; set; } = string.Empty;

        [FirestoreProperty("role")]
        public string Role { get; set; } = string.Empty;
    }
}


