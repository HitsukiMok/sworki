using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class ApprovedSchoolDomain
    {
        [Key]
        public int DomainId { get; set; }

        [Required]
        public string SchoolName { get; set; } = string.Empty;

        [Required]
        public string EmailDomain { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }
}