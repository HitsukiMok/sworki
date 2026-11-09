using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class ClassBlock
    {
        [Key]
        public int Block_ID { get; set; }
        public int Student_ID { get; set; }
        public StudentProfile StudentProfile { get; set; } = null!;
        public string Course_Code { get; set; } = string.Empty;
        public string Day_Of_Week { get; set; } = string.Empty;
        public TimeSpan Start_Time { get; set; }
        public TimeSpan End_Time { get; set; }
    }
}