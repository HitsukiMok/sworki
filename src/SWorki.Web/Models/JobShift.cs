using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class JobShift
    {
        [Key]
        public int Shift_ID { get; set; }
        public int Job_ID { get; set; }
        public JobListing JobListing { get; set; } = null!;

        public string Day_Of_Week { get; set; } = string.Empty;
        public TimeSpan Start_Time { get; set; }
        public TimeSpan End_Time { get; set; }
    }
}