using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class JobApplication
    {
        [Key]
        public int Application_ID { get; set; }
        public int Job_ID { get; set; }
        public JobListing JobListing { get; set; } = null!;

        public int Student_ID { get; set; }
        public StudentProfile StudentProfile { get; set; } = null!;

        public string Status { get; set; } = "Pending";
        public DateTime Applied_At { get; set; } = DateTime.UtcNow;
        public DateTime Updated_At { get; set; } = DateTime.UtcNow;
    }
}