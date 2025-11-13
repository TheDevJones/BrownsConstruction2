using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BCSApp.Models
{
    public class Report
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        public int MaintenanceRequestId { get; set; }
        
        [Required]
        public string ContractorId { get; set; } = string.Empty;
        
        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;
        
        [Required]
        [StringLength(5000)]
        public string Description { get; set; } = string.Empty;
        
        [StringLength(50)]
        public string Status { get; set; } = "Draft"; // Draft, Submitted, Approved, Rejected
        
        [StringLength(1000)]
        public string? FilePath { get; set; }
        
        [StringLength(200)]
        public string? FileName { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public DateTime? SubmittedAt { get; set; }
        
        // Navigation properties
        public virtual MaintenanceRequest MaintenanceRequest { get; set; } = null!;
        public virtual ApplicationUser Contractor { get; set; } = null!;
    }
}


