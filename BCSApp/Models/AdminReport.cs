using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BCSApp.Models
{
    public class AdminReport
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;
        
        [Required]
        [StringLength(5000)]
        public string Description { get; set; } = string.Empty;
        
        [Required]
        [StringLength(50)]
        public string ReportType { get; set; } = "General"; // General, Financial, Performance, Maintenance, Projects
        
        [Column(TypeName = "nvarchar(max)")]
        public string? ReportData { get; set; } // JSON data for charts/graphs
        
        [StringLength(1000)]
        public string? FilePath { get; set; }
        
        [StringLength(200)]
        public string? FileName { get; set; }
        
        [Required]
        public string CreatedById { get; set; } = string.Empty;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? GeneratedAt { get; set; }
        
        // Navigation properties
        public virtual ApplicationUser CreatedBy { get; set; } = null!;
    }
}


