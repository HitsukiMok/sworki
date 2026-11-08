using Microsoft.AspNetCore.Identity;

namespace SWorki.Web.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = "Student"; // Student, Employer, Admin
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public StudentProfile? StudentProfile { get; set; }
        public EmployerProfile? EmployerProfile { get; set; }
    }
}