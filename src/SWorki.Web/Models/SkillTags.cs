using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class SkillTags
    {
        [Key]
        public int Skill_ID { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}