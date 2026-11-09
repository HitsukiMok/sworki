using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models
{
    public class EmployerProfile
    {
        [Key]
        public int Employer_ID { get; set; }
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser User { get; set; } = null!;

        public string Company_Name { get; set; } = string.Empty;
        public string Business_Type { get; set; } = string.Empty;
        public string Contact_Number { get; set; } = string.Empty;
        public string Business_Address { get; set; } = string.Empty;
    }
}