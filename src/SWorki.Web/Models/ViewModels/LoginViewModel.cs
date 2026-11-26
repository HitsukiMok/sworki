using System.ComponentModel.DataAnnotations;

namespace SWorki.Web.Models.ViewModels
{
    // FR-01 login form
    public class LoginViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
