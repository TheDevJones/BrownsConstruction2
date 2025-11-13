
using System;
using System.Text.Json.Serialization;

namespace BCSApp.Models.External
{
    public class MessageDto
    {
        [JsonPropertyName("_id")]
        public string? Id { get; set; }
        [JsonPropertyName("userId")]
        public string? UserId { get; set; }
        [JsonPropertyName("text")]
        public string? Text { get; set; }
        [JsonPropertyName("isRead")]
        public bool IsRead { get; set; }
        [JsonPropertyName("createdAt")]
        public DateTime? CreatedAt { get; set; }
    }
}
