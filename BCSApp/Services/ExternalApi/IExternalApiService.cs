
using System.Collections.Generic;
using System.Threading.Tasks;
using BCSApp.Models.External;

namespace BCSApp.Services.ExternalApi
{
    public interface IExternalApiService
    {
        // Invoices
        Task<Invoice> CreateInvoiceAsync(Invoice invoice);
        Task<IReadOnlyList<Invoice>> GetAllInvoicesAsync();
        Task<Invoice?> GetInvoiceByIdAsync(string id);
        Task<Invoice> UpdateInvoiceStatusAsync(string id, Invoice invoice);
        Task<bool> DeleteInvoiceAsync(string id);

        // PayPal
        Task<string> CreatePaypalOrderAsync(decimal amount, string currency = "USD");
        Task<bool> CapturePaypalPaymentAsync(string orderId);

        // Maintenance
        Task<MaintenanceRequest> CreateMaintenanceAsync(MaintenanceRequest req);
        Task<MaintenanceRequest> AssignContractorAsync(string id, string contractorId);
        Task<MaintenanceRequest> UpdateMaintenanceStatusAsync(string id, string status);
        Task<IReadOnlyList<MaintenanceRequest>> GetAllMaintenanceAsync();

        // Messages
        Task<MessageDto> SendMessageAsync(MessageDto message);
        Task<IReadOnlyList<MessageDto>> GetUserMessagesAsync(string userId);
        Task<MessageDto> MarkMessageReadAsync(string messageId);
    }
}
