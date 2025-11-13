
using System;
using System.Text.Json.Serialization;

namespace BCSApp.Models.External
{
    public class MaintenanceRequest
    {
        [JsonPropertyName("_id")]
        public string? Id { get; set; }
        [JsonPropertyName("clientName")]
        public string? ClientName { get; set; }
        [JsonPropertyName("description")]
        public string? Description { get; set; }
        [JsonPropertyName("status")]
        public string? Status { get; set; }
        [JsonPropertyName("contractorId")]
        public string? ContractorId { get; set; }
        [JsonPropertyName("createdAt")]
        public DateTime? CreatedAt { get; set; }
        [JsonPropertyName("updatedAt")]
        public DateTime? UpdatedAt { get; set; }
    }
}
