using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema; 

namespace SWorki.Web.Models
{
    public class EmployerProfile
    {
        [Key]
        public int EmployerID { get; set; }

        [Required]
        public string UserID { get; set; } = string.Empty;

        [ForeignKey("UserID")]
        public ApplicationUser User { get; set; } = null!;

        [Required]
        public string CompanyName { get; set; } = string.Empty;
        public string BusinessType { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string BusinessAddress { get; set; } = string.Empty;

        public ICollection<JobListing> JobListings { get; set; } = new List<JobListing>();
    }
}