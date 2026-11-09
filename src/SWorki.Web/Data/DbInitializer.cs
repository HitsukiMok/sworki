using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SWorki.Web.Models;

namespace SWorki.Web.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IConfiguration configuration,
            ILogger logger)
        {
            // 1. Seed FSD §7.2 Approved School Domain
            string approvedDomain = "iskolarngbayan.pup.edu.ph";
            if (!await context.ApprovedSchoolDomains.AnyAsync(d => d.Domain == approvedDomain))
            {
                context.ApprovedSchoolDomains.Add(new ApprovedSchoolDomain
                {
                    Domain = approvedDomain,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("Seeded approved school domain: {Domain}", approvedDomain);
                }
            }

            // 2. Seed Identity Roles
            string[] roles = { "Admin", "Student", "Employer" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 3. Seed Admin Account (NFR-02 Compliance: No hardcoded fallback password)
            var adminEmail = "admin@sworki.local";
            var adminPassword = configuration["AdminSettings:Password"];

            if (string.IsNullOrEmpty(adminPassword))
            {
                throw new InvalidOperationException("AdminSettings:Password is not configured in user-secrets.");
            }

            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    Full_Name = "System Administrator",
                    EmailConfirmed = true,
                    Is_Active = true,
                    Login_Email_Verified_At = DateTime.UtcNow
                };

                var result = await userManager.CreateAsync(adminUser, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                    logger.LogInformation("Successfully seeded default Admin account.");
                }
                else
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed admin user: {errors}");
                }
            }
        }
    }
}