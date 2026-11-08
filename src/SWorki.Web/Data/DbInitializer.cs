using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Models;

namespace SWorki.Web.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider, IConfiguration configuration)
        {
            using var context = new ApplicationDbContext(
                serviceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>());
    
            await context.Database.EnsureCreatedAsync();

            if (!await context.ApprovedSchoolDomains.AnyAsync(d => d.EmailDomain == "pup.edu.ph"))
            {
                context.ApprovedSchoolDomains.Add(new ApprovedSchoolDomain
                {
                    SchoolName = "Polytechnic University of the Philippines",
                    EmailDomain = "pup.edu.ph",
                    IsActive = true
                });
                await context.SaveChangesAsync();
            }

            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            string adminEmail = configuration["AdminSettings:Email"] ?? "admin@sworki.local";
            string adminPassword = configuration["AdminSettings:Password"] ?? "AdminDefaultPass123!";
            string adminName = configuration["AdminSettings:FullName"] ?? "System Administrator";

            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = adminName,
                    Role = "Admin",
                    EmailConfirmed = true,
                    CreatedAt = DateTime.UtcNow
                };

                var result = await userManager.CreateAsync(adminUser, adminPassword);
                if (!result.Succeeded)
                {
                    throw new Exception("Failed to create default admin account: " + string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}