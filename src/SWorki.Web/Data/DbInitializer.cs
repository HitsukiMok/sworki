using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SWorki.Web.Models;

namespace SWorki.Web.Data
{
    public static class DbInitializer
    {
        private const string DemoApprovedDomain = "demo.iskolarngbayan.edu.ph";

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

            // 2. Seed a starter list of FSD §7.2 Skill Tags for the student profile (FR-02-AC2) and job posts (FR-04)
            string[] skillNames =
            {
                "Cashiering", "Customer Service", "Data Entry", "Event Assistance", "Food Service",
                "Graphic Design", "Inventory", "Social Media", "Tutoring", "Writing"
            };
            var existingSkills = await context.SkillTags.Select(s => s.Name).ToListAsync();
            var newSkills = skillNames.Except(existingSkills).Select(n => new SkillTags { Name = n }).ToList();
            if (newSkills.Count > 0)
            {
                context.SkillTags.AddRange(newSkills);
                await context.SaveChangesAsync();
                logger.LogInformation("Seeded {Count} skill tags.", newSkills.Count);
            }

            // 3. Seed Identity Roles
            string[] roles = { "Admin", "Student", "Employer" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 4. Seed Admin Account (NFR-02 Compliance: No hardcoded fallback password)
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

            // 5. Opt-in synthetic demo seed (BE-S3-01 / FSD §8.2; RA 10173 synthetic data only)
            if (!configuration.GetValue<bool>("DemoSeed:Enabled"))
            {
                return;
            }

            var demoPassword = configuration["DemoSeed:Password"];
            if (string.IsNullOrEmpty(demoPassword))
            {
                throw new InvalidOperationException("DemoSeed:Password is not configured when DemoSeed:Enabled is true.");
            }

            await SeedSyntheticDemoDataAsync(context, userManager, demoPassword, logger);
        }

        private static async Task SeedSyntheticDemoDataAsync(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            string demoPassword,
            ILogger logger)
        {
            // Demo-only synthetic approved domain so demo student emails stay synthetic and satisfy domain lookup
            if (!await context.ApprovedSchoolDomains.AnyAsync(d => d.Domain == DemoApprovedDomain))
            {
                context.ApprovedSchoolDomains.Add(new ApprovedSchoolDomain
                {
                    Domain = DemoApprovedDomain,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }

            var demoStudent1 = await EnsureDemoUserAsync(
                userManager,
                $"demo.student1@{DemoApprovedDomain}",
                "Demo Student One",
                "Student",
                demoPassword);

            var demoStudent2 = await EnsureDemoUserAsync(
                userManager,
                $"demo.student2@{DemoApprovedDomain}",
                "Demo Student Two",
                "Student",
                demoPassword);

            var demoEmployer1 = await EnsureDemoUserAsync(
                userManager,
                "demo.employer1@demo.sworki.local",
                "Demo Employer One",
                "Employer",
                demoPassword);

            var demoEmployer2 = await EnsureDemoUserAsync(
                userManager,
                "demo.employer2@demo.sworki.local",
                "Demo Employer Two",
                "Employer",
                demoPassword);

            var studentProfile1 = await EnsureStudentProfileAsync(
                context,
                demoStudent1.Id,
                "2024-00001-DM-0",
                "CCIS",
                "3",
                "Either",
                20);

            var studentProfile2 = await EnsureStudentProfileAsync(
                context,
                demoStudent2.Id,
                "2024-00002-DM-0",
                "CBA",
                "2",
                "Remote",
                16);

            var employerProfile1 = await EnsureEmployerProfileAsync(
                context,
                demoEmployer1.Id,
                "Fake Remote Desk Co.",
                "Demo Services",
                "000-0000",
                "123 Synthetic Ave., Demo City");

            var employerProfile2 = await EnsureEmployerProfileAsync(
                context,
                demoEmployer2.Id,
                "Fake Campus Hub Ltd.",
                "Demo Services",
                "000-0000",
                "456 Mock St., Sample Town");

            // Class block on Monday 09:00-11:00 so matching has both fitting and conflicting shifts
            if (!await context.ClassBlocks.AnyAsync(c => c.Student_ID == studentProfile1.StudentId && c.Course_Code == "DEMO101"))
            {
                context.ClassBlocks.Add(new ClassBlock
                {
                    Student_ID = studentProfile1.StudentId,
                    Course_Code = "DEMO101",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(11, 0, 0)
                });
                await context.SaveChangesAsync();
            }

            var skillMap = await context.SkillTags.ToDictionaryAsync(s => s.Name, s => s.Skill_ID);
            if (skillMap.TryGetValue("Data Entry", out var dataEntryId) &&
                !await context.StudentSkills.AnyAsync(s => s.Student_ID == studentProfile1.StudentId && s.Skill_ID == dataEntryId))
            {
                context.StudentSkills.Add(new StudentSkill
                {
                    Student_ID = studentProfile1.StudentId,
                    Skill_ID = dataEntryId
                });
                await context.SaveChangesAsync();
            }

            if (skillMap.TryGetValue("Customer Service", out var csId) &&
                !await context.StudentSkills.AnyAsync(s => s.Student_ID == studentProfile2.StudentId && s.Skill_ID == csId))
            {
                context.StudentSkills.Add(new StudentSkill
                {
                    Student_ID = studentProfile2.StudentId,
                    Skill_ID = csId
                });
                await context.SaveChangesAsync();
            }

            // Job A: Remote, Flexible, Mon 14:00-16:00 (no conflict with Mon 09:00-11:00 class; student 2 holds Pending app here)
            var fittingJob = await EnsureJobListingAsync(
                context,
                employerProfile1.Employer_ID,
                "Demo Remote Data Assistant",
                "Synthetic remote data encoding shift for demo flow.",
                125m,
                "Remote",
                null,
                3,
                "Flexible",
                1,
                "Active");

            // Job B: Hidden / conflicting (On-site, Fixed, Mon 09:30-11:30 - overlaps Mon 09:00-11:00 class)
            await EnsureJobListingAsync(
                context,
                employerProfile2.Employer_ID,
                "Demo Onsite Desk Conflict",
                "Synthetic on-site shift overlapping Monday morning class.",
                140m,
                "On-site",
                "456 Mock St., Sample Town",
                2,
                "Fixed",
                1,
                "Active");

            // Job C: On-site, Flexible, Wed 13:00-15:00
            var onsiteFlexJob = await EnsureJobListingAsync(
                context,
                employerProfile2.Employer_ID,
                "Demo Onsite Event Helper",
                "Synthetic on-site flexible shift for status coverage.",
                115m,
                "On-site",
                "456 Mock St., Sample Town",
                2,
                "Flexible",
                1,
                "Active");

            // Job D: Shown / fitting (Remote, Fixed, Thu 15:00-17:00 - student 1 has no application on this job)
            var remoteFixedJob = await EnsureJobListingAsync(
                context,
                employerProfile1.Employer_ID,
                "Demo Remote Support Shift",
                "Synthetic remote fixed shift for status coverage.",
                130m,
                "Remote",
                null,
                2,
                "Fixed",
                1,
                "Active");

            var conflictingJob = await context.JobListings.FirstAsync(j =>
                j.Employer_ID == employerProfile2.Employer_ID &&
                j.Title == "Demo Onsite Desk Conflict");

            var fittingShift = await EnsureJobShiftAsync(context, fittingJob.Job_ID, "Monday", new TimeSpan(14, 0, 0), new TimeSpan(16, 0, 0));
            await EnsureJobShiftAsync(context, conflictingJob.Job_ID, "Monday", new TimeSpan(9, 30, 0), new TimeSpan(11, 30, 0));
            var flexShift = await EnsureJobShiftAsync(context, onsiteFlexJob.Job_ID, "Wednesday", new TimeSpan(13, 0, 0), new TimeSpan(15, 0, 0));
            var fixedShift = await EnsureJobShiftAsync(context, remoteFixedJob.Job_ID, "Thursday", new TimeSpan(15, 0, 0), new TimeSpan(17, 0, 0));

            // Applications across all statuses: Pending, Shortlisted, Hired, Declined, Withdrawn
            var pendingApp = await EnsureJobApplicationAsync(context, fittingJob.Job_ID, studentProfile2.StudentId, "Pending");
            await EnsureApplicationShiftAsync(context, pendingApp.Application_ID, fittingShift.Shift_ID);

            var shortlistedApp = await EnsureJobApplicationAsync(context, onsiteFlexJob.Job_ID, studentProfile1.StudentId, "Shortlisted");
            await EnsureApplicationShiftAsync(context, shortlistedApp.Application_ID, flexShift.Shift_ID);

            var hiredApp = await EnsureJobApplicationAsync(context, remoteFixedJob.Job_ID, studentProfile2.StudentId, "Hired");
            await EnsureApplicationShiftAsync(context, hiredApp.Application_ID, fixedShift.Shift_ID);

            await EnsureJobApplicationAsync(context, onsiteFlexJob.Job_ID, studentProfile2.StudentId, "Declined");
            await EnsureJobApplicationAsync(context, fittingJob.Job_ID, studentProfile1.StudentId, "Withdrawn");

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Synthetic demo seed data verified/applied.");
            }
        }

        private static async Task<ApplicationUser> EnsureDemoUserAsync(
            UserManager<ApplicationUser> userManager,
            string email,
            string fullName,
            string role,
            string password)
        {
            var existing = await userManager.FindByEmailAsync(email);
            if (existing != null)
            {
                if (!await userManager.IsInRoleAsync(existing, role))
                {
                    await userManager.AddToRoleAsync(existing, role);
                }
                return existing;
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Full_Name = fullName,
                EmailConfirmed = true,
                Is_Active = true,
                Login_Email_Verified_At = DateTime.UtcNow,
                Created_At = DateTime.UtcNow
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to seed demo user '{email}': {errors}");
            }

            await userManager.AddToRoleAsync(user, role);
            return user;
        }

        private static async Task<StudentProfile> EnsureStudentProfileAsync(
            ApplicationDbContext context,
            string userId,
            string studentNumber,
            string college,
            string yearLevel,
            string locationPreference,
            int maxHours)
        {
            var profile = await context.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile != null)
            {
                return profile;
            }

            profile = new StudentProfile
            {
                UserId = userId,
                Student_ID_Number = studentNumber,
                College = college,
                Year_Level = yearLevel,
                Earliest_Work_Time = new TimeSpan(7, 0, 0),
                Latest_Work_Time = new TimeSpan(21, 0, 0),
                Travel_Buffer_Minutes = 30,
                Max_Hours_Per_Week = maxHours,
                Location_Preference = locationPreference,
                Verification_Status = "Verified"
            };

            context.StudentProfiles.Add(profile);
            await context.SaveChangesAsync();
            return profile;
        }

        private static async Task<EmployerProfile> EnsureEmployerProfileAsync(
            ApplicationDbContext context,
            string userId,
            string companyName,
            string businessType,
            string contactNumber,
            string address)
        {
            var profile = await context.EmployerProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile != null)
            {
                return profile;
            }

            profile = new EmployerProfile
            {
                UserId = userId,
                Company_Name = companyName,
                Business_Type = businessType,
                Contact_Number = contactNumber,
                Business_Address = address
            };

            context.EmployerProfiles.Add(profile);
            await context.SaveChangesAsync();
            return profile;
        }

        private static async Task<JobListing> EnsureJobListingAsync(
            ApplicationDbContext context,
            int employerId,
            string title,
            string description,
            decimal hourlyRate,
            string workMode,
            string? address,
            int openings,
            string scheduleType,
            int minShifts,
            string status)
        {
            var existing = await context.JobListings.FirstOrDefaultAsync(j => j.Employer_ID == employerId && j.Title == title);
            if (existing != null)
            {
                return existing;
            }

            var job = new JobListing
            {
                Employer_ID = employerId,
                Title = title,
                Description = description,
                Hourly_Rate = hourlyRate,
                Work_Mode = workMode,
                Address = address ?? string.Empty,
                Openings = openings,
                Schedule_Type = scheduleType,
                Min_Shifts = minShifts,
                Status = status,
                Created_At = DateTime.UtcNow
            };

            context.JobListings.Add(job);
            await context.SaveChangesAsync();
            return job;
        }

        private static async Task<JobShift> EnsureJobShiftAsync(
            ApplicationDbContext context,
            int jobId,
            string dayOfWeek,
            TimeSpan startTime,
            TimeSpan endTime)
        {
            var existing = await context.JobShifts.FirstOrDefaultAsync(s =>
                s.Job_ID == jobId &&
                s.Day_Of_Week == dayOfWeek &&
                s.Start_Time == startTime &&
                s.End_Time == endTime);

            if (existing != null)
            {
                return existing;
            }

            var shift = new JobShift
            {
                Job_ID = jobId,
                Day_Of_Week = dayOfWeek,
                Start_Time = startTime,
                End_Time = endTime
            };

            context.JobShifts.Add(shift);
            await context.SaveChangesAsync();
            return shift;
        }

        private static async Task<JobApplication> EnsureJobApplicationAsync(
            ApplicationDbContext context,
            int jobId,
            int studentId,
            string status)
        {
            var existing = await context.JobApplications.FirstOrDefaultAsync(a => a.Job_ID == jobId && a.Student_ID == studentId);
            if (existing != null)
            {
                return existing;
            }

            var now = DateTime.UtcNow;
            var app = new JobApplication
            {
                Job_ID = jobId,
                Student_ID = studentId,
                Status = status,
                Applied_At = now,
                Updated_At = now
            };

            context.JobApplications.Add(app);
            await context.SaveChangesAsync();
            return app;
        }

        private static async Task EnsureApplicationShiftAsync(
            ApplicationDbContext context,
            int applicationId,
            int shiftId)
        {
            var exists = await context.ApplicationShifts.AnyAsync(s =>
                s.Application_ID == applicationId &&
                s.Shift_ID == shiftId);

            if (!exists)
            {
                context.ApplicationShifts.Add(new ApplicationShift
                {
                    Application_ID = applicationId,
                    Shift_ID = shiftId
                });
                await context.SaveChangesAsync();
            }
        }
    }
}