using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class SkillTags
    {
        [Key]
        public int SkillTagId { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public ICollection<StudentSkill> StudentSkills { get; set; } = new List<StudentSkill>();
        public ICollection<JobSkill> JobSkills { get; set; } = new List<JobSkill>();
    }

    public class StudentSkill 
    {
        public int StudentId { get; set; }
        public StudentProfile StudentProfile { get; set; } = null!;

        public int SkillTagId { get; set; }
        public SkillTags SkillTag { get; set; } = null!;
    }

    public class JobSkill
    {
        public int JobId { get; set; }
        public JobListing JobListing { get; set; } = null!;
        public int SkillTagId { get; set; }
        public SkillTags SkillTag { get; set; } = null!;
    }
}