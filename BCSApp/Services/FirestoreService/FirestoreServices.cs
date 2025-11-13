using Google.Cloud.Firestore;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BCSApp.Services.FirestoreService
{
    public class FirestoreServices
    {
        private readonly FirestoreDb _firestoreDb;

        public FirestoreServices(string projectId, string jsonPath)
        {
            // Set environment variable for authentication
            Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", jsonPath);

            // Initialize Firestore
            _firestoreDb = FirestoreDb.Create(projectId);
            Console.WriteLine("Firestore connected.");
        }

        // Add or update a document to a collection (uses SetAsync which creates or updates)
        public async Task AddDocumentAsync<T>(string collectionName, string documentId, T data)
        {
            DocumentReference docRef = _firestoreDb.Collection(collectionName).Document(documentId);
            await docRef.SetAsync(data);
        }

        // Add a document to a collection (only if it doesn't exist)
        public async Task<bool> AddDocumentIfNotExistsAsync<T>(string collectionName, string documentId, T data)
        {
            DocumentReference docRef = _firestoreDb.Collection(collectionName).Document(documentId);
            DocumentSnapshot snapshot = await docRef.GetSnapshotAsync();
            
            if (!snapshot.Exists)
            {
                await docRef.SetAsync(data);
                return true;
            }
            return false;
        }

        // Get a document by ID
        public async Task<T> GetDocumentAsync<T>(string collectionName, string documentId)
        {
            DocumentReference docRef = _firestoreDb.Collection(collectionName).Document(documentId);
            DocumentSnapshot snapshot = await docRef.GetSnapshotAsync();

            if (snapshot.Exists)
            {
                return snapshot.ConvertTo<T>();
            }
            else
            {
                return default;
            }
        }

        // Get all documents in a collection
        public async Task<List<T>> GetAllDocumentsAsync<T>(string collectionName)
        {
            CollectionReference colRef = _firestoreDb.Collection(collectionName);
            QuerySnapshot snapshot = await colRef.GetSnapshotAsync();

            var results = new List<T>();
            foreach (var doc in snapshot.Documents)
            {
                results.Add(doc.ConvertTo<T>());
            }

            return results;
        }

        // Get all documents in a collection with their document IDs
        public async Task<Dictionary<string, T>> GetAllDocumentsWithIdsAsync<T>(string collectionName)
        {
            CollectionReference colRef = _firestoreDb.Collection(collectionName);
            QuerySnapshot snapshot = await colRef.GetSnapshotAsync();

            var results = new Dictionary<string, T>();
            foreach (var doc in snapshot.Documents)
            {
                results[doc.Id] = doc.ConvertTo<T>();
            }

            return results;
        }

        // Update a document
        public async Task UpdateDocumentAsync<T>(string collectionName, string documentId, T data)
        {
            DocumentReference docRef = _firestoreDb.Collection(collectionName).Document(documentId);
            await docRef.SetAsync(data, SetOptions.MergeAll);
        }

        // Update a document with dictionary (for partial updates)
        public async Task UpdateDocumentAsync(string collectionName, string documentId, Dictionary<string, object> data)
        {
            DocumentReference docRef = _firestoreDb.Collection(collectionName).Document(documentId);
            await docRef.UpdateAsync(data);
        }

        // Delete a document
        public async Task DeleteDocumentAsync(string collectionName, string documentId)
        {
            DocumentReference docRef = _firestoreDb.Collection(collectionName).Document(documentId);
            await docRef.DeleteAsync();
        }
    }
}