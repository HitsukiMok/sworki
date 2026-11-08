using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;

namespace SWorki.Web.Models
{
    public class ClassBlock
    {
        [Key]
        public int BlockId { get; set; }

        [Required]
        public int StudentId { get; set; }

        [ForeignKey("StudentId")]
        public StudentProfile Student { get; set; } = null!;

        [Required]
        public string CourseCode { get; set; } = string.Empty;

        [Required]
        public string DayOfWeek { get; set; } = string.Empty; // mon to sat

        [Required]
        public TimeOnly StartTime { get; set; }

        [Required]
        public TimeOnly EndTime { get; set; }
    }
}
