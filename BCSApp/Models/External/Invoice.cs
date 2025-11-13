
using System;
using System.Text.Json.Serialization;

namespace BCSApp.Models.External
{
    public class Invoice
    {
        [JsonPropertyName("_id")]
        public string? Id { get; set; }
        [JsonPropertyName("clientName")]
        public string? ClientName { get; set; }
        [JsonPropertyName("amount")]
        public decimal Amount { get; set; }
        [JsonPropertyName("status")]
        public string? Status { get; set; }
        [JsonPropertyName("createdAt")]
        public DateTime? CreatedAt { get; set; }
        [JsonPropertyName("updatedAt")]
        public DateTime? UpdatedAt { get; set; }
    }
}
