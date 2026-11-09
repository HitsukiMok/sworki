using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class ApprovedSchoolDomain
    {
        [Key]
        public int Domain_ID { get; set; }
        public string School_Name { get; set; } = string.Empty;
        public string Domain { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}