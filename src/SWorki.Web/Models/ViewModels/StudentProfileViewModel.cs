using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models.ViewModels
{
    // FR-02-AC2 student profile
    public class StudentProfileViewModel
    {
        [Required]
        [Display(Name = "Student number")]
        public string StudentIdNumber { get; set; } = string.Empty;

        [Required]
        public string College { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Year level")]
        public string YearLevel { get; set; } = string.Empty;

        public List<int> SkillIds { get; set; } = new();

        // Options for the checkbox list; filled by the controller, not posted.
        public List<SkillTags> AvailableSkills { get; set; } = new();
    }
}
