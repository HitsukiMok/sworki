using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SWorki.Web.Models
{
    public class JobApplication
    {
        [Key]
        public int ApplicationId { get; set; }

        [Required]
        public int JobId { get; set; }
        [ForeignKey("JobId")]
        public JobListing JobListing { get; set; } = null!;

        [Required]
        public int StudentId { get; set; }
        [ForeignKey("StudentId")]
        public StudentProfile StudentProfile { get; set; } = null!;

        public string Status { get; set; } = "Pending";
        public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public ICollection<ApplicationShift> ApplicationShifts { get; set; } = new List<ApplicationShift>();
    }

    public class ApplicationShift
    {
        public int ApplicationId { get; set; }
        public JobApplication JobApplication { get; set; } = null!;

        public int ShiftId { get; set; }
        public JobShift JobShift { get; set; } = null!;
    }
}