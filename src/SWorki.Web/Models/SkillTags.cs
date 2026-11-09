using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class SkillTags
    {
        [Key]
        public int Skill_ID { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    // FSD §7.2 Student_Skill (Student_ID, Skill_ID)
    public class StudentSkill
    {
        public int Student_ID { get; set; }
        public StudentProfile StudentProfile { get; set; } = null!;

        public int Skill_ID { get; set; }
        public SkillTags SkillTag { get; set; } = null!;
    }

    // FSD §7.2 Job_Skill (Job_ID, Skill_ID)
    public class JobSkill
    {
        public int Job_ID { get; set; }
        public JobListing JobListing { get; set; } = null!;

        public int Skill_ID { get; set; }
        public SkillTags SkillTag { get; set; } = null!;
    }
}