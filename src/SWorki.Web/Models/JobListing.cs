using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SWorki.Web.Models
{
    public class JobListing
    {
        [Key]
        public int JobId { get; set; }

        [Required]
        public int EmployerId { get; set; }
        [ForeignKey("EmployerId")]
        public EmployerProfile EmployerProfile { get; set; } = null!;

        [Required]
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal HourlyRate { get; set; }
        public string WorkMode { get; set; } = "On-site";
        public string Address { get; set; } = string.Empty;
        public int Openings { get; set; } = 1;
        public string ScheduleType { get; set; } = "Fixed";
        public int MinShifts { get; set; } = 1;
        public string Status { get; set; } = "Active";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<JobShift> JobShifts { get; set; } = new List<JobShift>();
        public ICollection<JobSkill> JobSkills { get; set; } = new List<JobSkill>();
        public ICollection<JobApplication> JobApplications { get; set; } = new List<JobApplication>();
    }

    public class JobShift
    {
        [Key]
        public int ShiftId { get; set; }

        [Required]
        public int JobId { get; set; }
        [ForeignKey("JobId")]
        public JobListing JobListing { get; set; } = null!;

        [Required]
        public string DayOfWeek { get; set; } = string.Empty;
        [Required]
        public TimeOnly StartTime { get; set; }
        [Required]
        public TimeOnly EndTime { get; set; }

        public ICollection<ApplicationShift> ApplicationShifts { get; set; } = new List<ApplicationShift>();
    }
}