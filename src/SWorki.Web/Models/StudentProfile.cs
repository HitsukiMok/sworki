using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SWorki.Web.Models
{
    public class StudentProfile
    {
        [Key]
        public int StudentID { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey("UserId")]
        public ApplicationUser User { get; set; } = null!;

        [Required]
        public string StudentNumber { get; set; } = string.Empty;
        [Required]
        public string DegreeProgram { get; set; } = string.Empty;
        [Required]
        public int YearLevel { get; set; } 

        public TimeOnly EarliestWorkTime { get; set; } = new TimeOnly(8, 0);
        public TimeOnly LatestWorkTime { get; set; } = new TimeOnly(18, 0);

        public ICollection<ClassBlock> ClassBlocks { get; set; } = new List<ClassBlock>();
        public ICollection<StudentSkill> StudentSkills { get; set; } = new List<StudentSkill>();
        public ICollection<JobApplication> JobApplications { get; set; } = new List<JobApplication>();
    }
}