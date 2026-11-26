using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models.ViewModels
{
    // FR-02-AC3 employer profile
    public class EmployerProfileViewModel
    {
        [Required]
        [Display(Name = "Company name")]
        public string CompanyName { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Business type")]
        public string BusinessType { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Contact number")]
        public string ContactNumber { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Business address")]
        public string BusinessAddress { get; set; } = string.Empty;
    }
}
