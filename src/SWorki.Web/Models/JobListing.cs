using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class JobListing
    {
        [Key]
        public int Job_ID { get; set; }
        public int Employer_ID { get; set; }
        public EmployerProfile EmployerProfile { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Hourly_Rate { get; set; }
        public string Work_Mode { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public int Openings { get; set; }
        public string Schedule_Type { get; set; } = string.Empty;
        public int Min_Shifts { get; set; }
        public string Status { get; set; } = "Active";
        public DateTime Created_At { get; set; } = DateTime.UtcNow;
    }
}