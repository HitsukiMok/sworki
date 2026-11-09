using Microsoft.AspNetCore.Identity;

namespace SWorki.Web.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string Full_Name { get; set; } = string.Empty;
        public DateTime? Login_Email_Verified_At { get; set; }
        public string? Personal_Email { get; set; }
        public bool Personal_Email_Verified { get; set; }
        public bool Is_Active { get; set; } = true;
        public DateTime Created_At { get; set; } = DateTime.UtcNow;
    }
}