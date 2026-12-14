using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SWorki.Web.Controllers;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;
using SWorki.Web.Services;
using System.Security.Claims;

namespace SWorki.Tests
{
    // BE-S2-03: NFR-05 (RA 10173) student account and data deletion, NFR-02 ownership. Synthetic data only.
    public class BeS203AccountDeletionTests : IAsyncLifetime
    {
        private const string StuUserId = "synthetic-stu-delete";
        private const string OtherStuUserId = "synthetic-stu-other";
        private const string EmpUserId = "synthetic-emp-delete";
        private const string ExpectedDeletionWarning =
            "Deleting your account permanently removes your profile, schedule and all your job applications. Employers you applied to will no longer see your applications. This cannot be undone.";

        private ApplicationDbContext _db = null!;
        private int _studentId;
        private int _otherStudentId;
        private int _employerId;

        public async Task InitializeAsync()
        {
            var dbName = $"SWorki_BeS203_{Guid.NewGuid():N}";
            var envConn = Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION");
            var connStr = !string.IsNullOrWhiteSpace(envConn)
                ? new SqlConnectionStringBuilder(envConn) { InitialCatalog = dbName }.ConnectionString
                : $"Server=(localdb)\\mssqllocaldb;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

            _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connStr, sql => sql.EnableRetryOnFailure())
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .Options);
            await _db.Database.EnsureCreatedAsync();

            foreach (var id in new[] { StuUserId, OtherStuUserId, EmpUserId })
            {
                _db.Users.Add(new ApplicationUser
                {
                    Id = id,
                    Full_Name = $"Synthetic {id}",
                    UserName = $"{id}@example.com",
                    NormalizedUserName = $"{id.ToUpperInvariant()}@EXAMPLE.COM",
                    Email = $"{id}@example.com",
                    NormalizedEmail = $"{id.ToUpperInvariant()}@EXAMPLE.COM",
                    PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(null!, "Pass@12345")
                });
            }

            var empProfile = new EmployerProfile
            {
                UserId = EmpUserId,
                Company_Name = "Synthetic Employer",
                Business_Address = "Manila"
            };
            _db.EmployerProfiles.Add(empProfile);

            var stuProfile = new StudentProfile
            {
                UserId = StuUserId,
                Student_ID_Number = "2023-99201-MN-0",
                College = "CCIS",
                Year_Level = "3",
                Earliest_Work_Time = new TimeSpan(7, 0, 0),
                Latest_Work_Time = new TimeSpan(22, 0, 0),
                Travel_Buffer_Minutes = 0,
                Max_Hours_Per_Week = 20,
                Location_Preference = "Either"
            };
            var otherStuProfile = new StudentProfile
            {
                UserId = OtherStuUserId,
                Student_ID_Number = "2023-99202-MN-0",
                College = "CAS",
                Year_Level = "2",
                Earliest_Work_Time = new TimeSpan(7, 0, 0),
                Latest_Work_Time = new TimeSpan(22, 0, 0),
                Travel_Buffer_Minutes = 0,
                Max_Hours_Per_Week = 20,
                Location_Preference = "Either"
            };

            _db.StudentProfiles.AddRange(stuProfile, otherStuProfile);
            await _db.SaveChangesAsync();

            _studentId = stuProfile.StudentId;
            _otherStudentId = otherStuProfile.StudentId;
            _employerId = empProfile.Employer_ID;
        }

        public async Task DisposeAsync()
        {
            await _db.Database.EnsureDeletedAsync();
            await _db.DisposeAsync();
        }

        private sealed class FakeSignInManager : SignInManager<ApplicationUser>
        {
            public bool SignedOut { get; private set; }

            public FakeSignInManager(
                UserManager<ApplicationUser> userManager,
                IHttpContextAccessor contextAccessor,
                IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory)
                : base(
                    userManager,
                    contextAccessor,
                    claimsFactory,
                    new OptionsWrapper<IdentityOptions>(new IdentityOptions()),
                    NullLogger<SignInManager<ApplicationUser>>.Instance,
                    new FakeSchemeProvider(),
                    new DefaultUserConfirmation<ApplicationUser>())
            {
            }

            public override Task SignOutAsync()
            {
                SignedOut = true;
                return Task.CompletedTask;
            }
        }

        private sealed class FakeSchemeProvider : IAuthenticationSchemeProvider
        {
            public Task<AuthenticationScheme?> GetDefaultAuthenticateSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
            public Task<AuthenticationScheme?> GetDefaultChallengeSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
            public Task<AuthenticationScheme?> GetDefaultForbidSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
            public Task<AuthenticationScheme?> GetDefaultSignInSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
            public Task<AuthenticationScheme?> GetDefaultSignOutSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
            public Task<IEnumerable<AuthenticationScheme>> GetRequestHandlerSchemesAsync() => Task.FromResult<IEnumerable<AuthenticationScheme>>(Array.Empty<AuthenticationScheme>());
            public Task<IEnumerable<AuthenticationScheme>> GetAllSchemesAsync() => Task.FromResult<IEnumerable<AuthenticationScheme>>(Array.Empty<AuthenticationScheme>());
            public Task<AuthenticationScheme?> GetSchemeAsync(string name) => Task.FromResult<AuthenticationScheme?>(null);
            public Task SetDefaultAuthenticateSchemeAsync(string name) => Task.CompletedTask;
            public Task SetDefaultChallengeSchemeAsync(string name) => Task.CompletedTask;
            public Task SetDefaultForbidSchemeAsync(string name) => Task.CompletedTask;
            public Task SetDefaultSignInSchemeAsync(string name) => Task.CompletedTask;
            public Task SetDefaultSignOutSchemeAsync(string name) => Task.CompletedTask;
            public void AddScheme(AuthenticationScheme scheme) { }
            public void RemoveScheme(string name) { }
        }

        private (StudentController Controller, FakeSignInManager SignInManager, UserManager<ApplicationUser> UserManager) CreateStudentController(string actingUserId)
        {
            var userStore = new UserStore<ApplicationUser>(_db);
            var userManager = new UserManager<ApplicationUser>(
                userStore,
                new OptionsWrapper<IdentityOptions>(new IdentityOptions()),
                new PasswordHasher<ApplicationUser>(),
                Array.Empty<IUserValidator<ApplicationUser>>(),
                Array.Empty<IPasswordValidator<ApplicationUser>>(),
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null!,
                NullLogger<UserManager<ApplicationUser>>.Instance);

            var claimsFactory = new UserClaimsPrincipalFactory<ApplicationUser>(
                userManager,
                new OptionsWrapper<IdentityOptions>(new IdentityOptions()));

            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, actingUserId),
                        new Claim(ClaimTypes.Role, "Student")
                    },
                    "TestAuth"))
            };

            var accessor = new HttpContextAccessor { HttpContext = httpContext };
            var signInManager = new FakeSignInManager(userManager, accessor, claimsFactory);
            var matchingService = new MatchingService(new OptionsWrapper<MatchingOptions>(new MatchingOptions()));

            var controller = new StudentController(userManager, signInManager, _db, matchingService)
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, new FakeTempDataProvider())
            };

            return (controller, signInManager, userManager);
        }

        private EmployerController CreateEmployerController(string actingUserId)
        {
            var userStore = new UserStore<ApplicationUser>(_db);
            var userManager = new UserManager<ApplicationUser>(
                userStore,
                new OptionsWrapper<IdentityOptions>(new IdentityOptions()),
                new PasswordHasher<ApplicationUser>(),
                Array.Empty<IUserValidator<ApplicationUser>>(),
                Array.Empty<IPasswordValidator<ApplicationUser>>(),
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null!,
                NullLogger<UserManager<ApplicationUser>>.Instance);

            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, actingUserId),
                        new Claim(ClaimTypes.Role, "Employer")
                    },
                    "TestAuth"))
            };

            return new EmployerController(_db, userManager)
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, new FakeTempDataProvider())
            };
        }

        private sealed class FakeTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
            public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
        }

        [Fact]
        public async Task NFR05_DeleteAccount_RemovesAllStudentRowsAndRole_SignsOutAndPreventsLogin()
        {
            var skill = new SkillTags { Name = "C#" };
            _db.SkillTags.Add(skill);
            _db.Roles.Add(new IdentityRole { Id = "role-student", Name = "Student", NormalizedName = "STUDENT" });
            await _db.SaveChangesAsync();

            _db.UserRoles.Add(new IdentityUserRole<string> { UserId = StuUserId, RoleId = "role-student" });
            _db.StudentSkills.Add(new StudentSkill { Student_ID = _studentId, Skill_ID = skill.Skill_ID });

            var job1 = new JobListing { Employer_ID = _employerId, Title = "Job 1", Hourly_Rate = 120m, Work_Mode = "Remote", Openings = 2, Schedule_Type = "Flexible", Min_Shifts = 1, Status = "Active" };
            var job2 = new JobListing { Employer_ID = _employerId, Title = "Job 2", Hourly_Rate = 130m, Work_Mode = "Remote", Openings = 2, Schedule_Type = "Fixed", Min_Shifts = 1, Status = "Active" };
            _db.JobListings.AddRange(job1, job2);
            await _db.SaveChangesAsync();

            var shift1 = new JobShift { Job_ID = job1.Job_ID, Day_Of_Week = "Monday", Start_Time = new TimeSpan(14, 0, 0), End_Time = new TimeSpan(16, 0, 0) };
            _db.JobShifts.Add(shift1);
            _db.ClassBlocks.Add(new ClassBlock { Student_ID = _studentId, Course_Code = "CS101", Day_Of_Week = "Monday", Start_Time = new TimeSpan(9, 0, 0), End_Time = new TimeSpan(11, 0, 0) });
            await _db.SaveChangesAsync();

            var app1 = new JobApplication { Job_ID = job1.Job_ID, Student_ID = _studentId, Status = "Pending" };
            var app2 = new JobApplication { Job_ID = job2.Job_ID, Student_ID = _studentId, Status = "Pending" };
            _db.JobApplications.AddRange(app1, app2);
            await _db.SaveChangesAsync();

            _db.ApplicationShifts.Add(new ApplicationShift { Application_ID = app1.Application_ID, Shift_ID = shift1.Shift_ID });
            await _db.SaveChangesAsync();

            var (controller, signInManager, userManager) = CreateStudentController(StuUserId);
            var result = await controller.DeleteAccountConfirmed();

            Assert.IsType<RedirectToActionResult>(result);
            Assert.True(signInManager.SignedOut);
            Assert.Empty(await _db.ClassBlocks.Where(c => c.Student_ID == _studentId).ToListAsync());
            Assert.Empty(await _db.JobApplications.Where(a => a.Student_ID == _studentId).ToListAsync());
            Assert.Empty(await _db.ApplicationShifts.Where(s => s.Application_ID == app1.Application_ID || s.Application_ID == app2.Application_ID).ToListAsync());
            Assert.Empty(await _db.StudentSkills.Where(s => s.Student_ID == _studentId).ToListAsync());
            Assert.Empty(await _db.UserRoles.Where(r => r.UserId == StuUserId).ToListAsync());
            Assert.Null(await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == _studentId));
            Assert.Null(await userManager.FindByIdAsync(StuUserId));
        }

        [Fact]
        public async Task NFR02_DeleteAccount_ScopedToLoggedInStudent_DoesNotDeleteOtherStudent()
        {
            var (controller, _, userManager) = CreateStudentController(StuUserId);
            await controller.DeleteAccountConfirmed();

            Assert.NotNull(await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == _otherStudentId));
            Assert.NotNull(await userManager.FindByIdAsync(OtherStuUserId));
        }

        [Fact]
        public async Task NFR05_DeleteAccountGet_DisplaysWarningBeforeConfirming()
        {
            var (controller, _, _) = CreateStudentController(StuUserId);
            var result = await controller.DeleteAccount();

            var viewResult = Assert.IsType<ViewResult>(result);
            Assert.Equal(ExpectedDeletionWarning, viewResult.ViewData["DeletionWarning"]);
        }

        [Fact]
        public async Task NFR05_DeleteAccount_RemovesStudentFromEmployerApplicantListAndCount()
        {
            var job = new JobListing { Employer_ID = _employerId, Title = "Campus Assistant", Hourly_Rate = 110m, Work_Mode = "Remote", Openings = 3, Schedule_Type = "Fixed", Min_Shifts = 1, Status = "Active" };
            _db.JobListings.Add(job);
            await _db.SaveChangesAsync();

            _db.JobApplications.AddRange(
                new JobApplication { Job_ID = job.Job_ID, Student_ID = _studentId, Status = "Pending" },
                new JobApplication { Job_ID = job.Job_ID, Student_ID = _otherStudentId, Status = "Pending" });
            await _db.SaveChangesAsync();

            var (studentController, _, _) = CreateStudentController(StuUserId);
            await studentController.DeleteAccountConfirmed();

            var employerController = CreateEmployerController(EmpUserId);
            var indexResult = Assert.IsType<ViewResult>(await employerController.Index());
            var summaries = Assert.IsAssignableFrom<IReadOnlyList<EmployerJobSummaryItem>>(indexResult.Model);
            var jobSummary = Assert.Single(summaries, s => s.JobId == job.Job_ID);
            Assert.Equal(1, jobSummary.ApplicantCount);

            var applicantsResult = Assert.IsType<ViewResult>(await employerController.Applicants(job.Job_ID));
            var applicantsVm = Assert.IsType<EmployerApplicantsViewModel>(applicantsResult.Model);
            var applicant = Assert.Single(applicantsVm.Applicants);
            Assert.Equal("Synthetic synthetic-stu-other", applicant.StudentName);
        }
    }
}