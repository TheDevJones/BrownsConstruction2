
# External API Integration

This project integrates the Brown Construction Services API endpoints with typed HttpClient via `IExternalApiService`.

## Quick start

1. Ensure .NET 7 SDK and Visual Studio 2022 are installed.
2. Restore packages and run the app.
3. API base URL is configured in `appsettings.json > ApiSettings`.

## Test the proxies

- GET `/api/external/invoices/all`
- POST `/api/external/invoices/create`
- GET `/api/external/maintenance/all`
- POST `/api/external/messages/send`

See `Services/ExternalApi/ExternalApiService.cs` for details.
