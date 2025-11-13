# Firestore Integration Guide

## Overview
The application now automatically syncs data to Firestore for the following collections:
- **Users** - User profiles with UID as document ID
- **maintenanceRequests** - Maintenance requests
- **Messages** - Messages between users
- **reports** - Contractor reports
- **AdminReports** - Admin-generated reports

## Configuration

### 1. Update appsettings.json
Make sure your `appsettings.json` has the Firestore configuration:

```json
"Firestore": {
  "ProjectId": "your-project-id",
  "JsonPath": "path\\to\\your\\firebase-service-account-key.json"
}
```

### 2. Firebase Service Account Key
Ensure you have a valid Firebase service account JSON key file and update the path in `appsettings.json`.

## How It Works

### Users Collection
- **Document ID**: Uses the user's Identity User ID (e.g., `1ch9ONh4kicjeueE5ncecjbqI2P2`)
- **Fields**:
  - `email` (string)
  - `name` (string) - Full name: "FirstName LastName"
  - `role` (string) - "Client", "Contractor", "ProjectManager", or "Admin"

**When synced**: Automatically when a new user is registered (Admin only)

### maintenanceRequests Collection
- **Document ID**: Maintenance request ID (integer as string)
- **Fields**: Title, Description, Status, Priority, Location, ClientId, AssignedToId, CreatedAt, UpdatedAt

**When synced**: 
- When a maintenance request is created
- When a maintenance request is updated
- When status is changed

### Messages Collection
- **Document ID**: Message ID (integer as string)
- **Fields**: Subject, Content, SenderId, RecipientId, IsRead, CreatedAt, ReadAt

**When synced**: 
- When a message is marked as read
- Read status updates are synced to Firestore

### reports Collection
- **Document ID**: Report ID (integer as string)
- **Fields**: MaintenanceRequestId, ContractorId, Title, Description, Status, CreatedAt, UpdatedAt

**When synced**: 
- When a contractor creates a report
- When a report is submitted/updated

### AdminReports Collection
- **Document ID**: Admin Report ID (integer as string)
- **Fields**: Title, Description, ReportType, CreatedById, CreatedAt

**When synced**: When an admin creates a report

## Error Handling

The Firestore sync operations are wrapped in try-catch blocks. If Firestore sync fails, the operation in SQL Server will still succeed. This ensures your application continues to work even if Firestore is temporarily unavailable.

## Testing the Integration

1. **Test User Sync**:
   - Register a new user (as Admin)
   - Check Firestore Users collection - should see document with UID as document ID

2. **Test Maintenance Request Sync**:
   - Create a maintenance request (as Client)
   - Check Firestore maintenanceRequests collection

3. **Test Message Sync**:
   - Mark a message as read
   - Check Firestore Messages collection for updated read status

4. **Test Report Sync**:
   - Create a report (as Contractor)
   - Check Firestore reports collection

5. **Test Admin Report Sync**:
   - Create an admin report
   - Check Firestore AdminReports collection

## Important Notes

1. **UID Format**: The Users collection uses the Identity User ID directly as the document ID. This matches your Firestore structure where UID is the document ID.

2. **Data Consistency**: The application uses SQL Server as the primary database. Firestore acts as a secondary sync target. If there's a sync failure, the SQL Server data remains intact.

3. **Timestamps**: All timestamps are converted to UTC before syncing to Firestore using Firestore's Timestamp type.

4. **Collection Names**: The collection names match exactly what you specified:
   - `Users` (capital U)
   - `maintenanceRequests` (camelCase)
   - `Messages` (capital M)
   - `reports` (lowercase)
   - `AdminReports` (capital A and R)

## Troubleshooting

If data is not syncing to Firestore:

1. Check the application logs for Firestore errors
2. Verify the Firebase service account key path is correct
3. Ensure the Firebase project ID matches your Firestore project
4. Check that the service account has proper permissions in Firebase Console
5. Verify network connectivity to Firebase


