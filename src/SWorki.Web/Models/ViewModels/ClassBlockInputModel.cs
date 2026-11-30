using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models.ViewModels
{
    public class ClassBlockInputModel
    {
        public int? BlockId { get; set; }

        [Required(ErrorMessage = "Course code is required.")]
        [StringLength(30)]
        [Display(Name = "Course code")]
        public string CourseCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Day of week is required.")]
        [Display(Name = "Day of week")]
        public string DayOfWeek { get; set; } = string.Empty;

        [Required(ErrorMessage = "Start time is required.")]
        [Display(Name = "Start time")]
        public TimeSpan StartTime { get; set; }

        [Required(ErrorMessage = "End time is required.")]
        [Display(Name = "End time")]
        public TimeSpan EndTime { get; set; }
    }
}