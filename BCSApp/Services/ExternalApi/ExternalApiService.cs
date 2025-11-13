
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BCSApp.Models.External;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BCSApp.Services.ExternalApi
{
    public class ExternalApiService : IExternalApiService
    {
        private readonly HttpClient _http;
        private readonly ILogger<ExternalApiService> _logger;

        public ExternalApiService(HttpClient http, ILogger<ExternalApiService> logger, IConfiguration config)
        {
            _http = http;
            _logger = logger;

            var baseUrl = config.GetSection("ApiSettings:BaseUrl").Value;
            if (!string.IsNullOrWhiteSpace(baseUrl))
            {
                _http.BaseAddress = new Uri(baseUrl);
            }
            if (int.TryParse(config.GetSection("ApiSettings:TimeoutSeconds").Value, out var timeout))
            {
                _http.Timeout = TimeSpan.FromSeconds(timeout);
            }
        }

        private static JsonSerializerOptions JsonOpts => new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        // Invoices
        public async Task<Invoice> CreateInvoiceAsync(Invoice invoice)
        {
            var res = await _http.PostAsJsonAsync("/api/invoices/create", invoice);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<Invoice>(JsonOpts))!;
        }

        public async Task<IReadOnlyList<Invoice>> GetAllInvoicesAsync()
        {
            var res = await _http.GetAsync("/api/invoices/all");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<Invoice>>(JsonOpts))!;
        }

        public async Task<Invoice?> GetInvoiceByIdAsync(string id)
        {
            var res = await _http.GetAsync($"/api/invoices/{id}");
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<Invoice>(JsonOpts);
        }

        public async Task<Invoice> UpdateInvoiceStatusAsync(string id, Invoice invoice)
        {
            var res = await _http.PutAsJsonAsync($"/api/invoices/update/{id}", invoice);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<Invoice>(JsonOpts))!;
        }

        public async Task<bool> DeleteInvoiceAsync(string id)
        {
            var res = await _http.DeleteAsync($"/api/invoices/delete/{id}");
            return res.IsSuccessStatusCode;
        }

        // PayPal
        private record PaypalOrderCreate(decimal amount, string currency);
        private record PaypalOrderCreateResult(string id);
        public async Task<string> CreatePaypalOrderAsync(decimal amount, string currency = "USD")
        {
            var res = await _http.PostAsJsonAsync("/api/invoices/paypal/create-order", new PaypalOrderCreate(amount, currency));
            res.EnsureSuccessStatusCode();
            var data = await res.Content.ReadFromJsonAsync<PaypalOrderCreateResult>(JsonOpts);
            return data?.id ?? string.Empty;
        }

        public async Task<bool> CapturePaypalPaymentAsync(string orderId)
        {
            var res = await _http.PostAsJsonAsync("/api/invoices/paypal/capture-payment", new { orderId });
            return res.IsSuccessStatusCode;
        }

        // Maintenance
        public async Task<MaintenanceRequest> CreateMaintenanceAsync(MaintenanceRequest req)
        {
            var res = await _http.PostAsJsonAsync("/api/maintenance/create", req);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<MaintenanceRequest>(JsonOpts))!;
        }

        public async Task<MaintenanceRequest> AssignContractorAsync(string id, string contractorId)
        {
            var res = await _http.PatchAsync($"/api/maintenance/assign/{id}",
                JsonContent.Create(new { contractorId }));
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<MaintenanceRequest>(JsonOpts))!;
        }

        public async Task<MaintenanceRequest> UpdateMaintenanceStatusAsync(string id, string status)
        {
            var res = await _http.PatchAsync($"/api/maintenance/update/{id}",
                JsonContent.Create(new { status }));
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<MaintenanceRequest>(JsonOpts))!;
        }

        public async Task<IReadOnlyList<MaintenanceRequest>> GetAllMaintenanceAsync()
        {
            var res = await _http.GetAsync("/api/maintenance/all");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<MaintenanceRequest>>(JsonOpts))!;
        }

        // Messages
        public async Task<MessageDto> SendMessageAsync(MessageDto message)
        {
            var res = await _http.PostAsJsonAsync("/api/messages/send", message);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<MessageDto>(JsonOpts))!;
        }

        public async Task<IReadOnlyList<MessageDto>> GetUserMessagesAsync(string userId)
        {
            var res = await _http.GetAsync($"/api/messages/user/{userId}");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<MessageDto>>(JsonOpts))!;
        }

        public async Task<MessageDto> MarkMessageReadAsync(string messageId)
        {
            var res = await _http.PutAsJsonAsync($"/api/messages/read/{messageId}", new { });
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<MessageDto>(JsonOpts))!;
        }
    }
}
