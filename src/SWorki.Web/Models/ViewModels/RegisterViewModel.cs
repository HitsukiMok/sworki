using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models.ViewModels
{
    // FR-01 sign-up form; FR-02-AC1 role; NFR-05 consent
    public class RegisterViewModel
    {
        [Required]
        [Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        [Display(Name = "Confirm password")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // FR-02-AC1: only Student or Employer; checked in AccountController
        [Required]
        public string Role { get; set; } = string.Empty;

        // NFR-05: sign-up is refused without consent; checked in AccountController
        [Display(Name = "I consent to the processing of my schedule and documents")]
        public bool Consent { get; set; }
    }
}
