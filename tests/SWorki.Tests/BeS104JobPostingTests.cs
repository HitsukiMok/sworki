using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SWorki.Web.Controllers;
using SWorki.Web.Data;
using SWorki.Web.Models;
using Xunit;

namespace SWorki.Tests
{
    public class BeS104JobPostingTests : IAsyncLifetime
    {
        private readonly string _dbName = $"SWorki_BeS104_{Guid.NewGuid():N}";
        private readonly string _connectionString;
        private readonly WebApplicationFactory<Program> _factory;
        private string? _currentTestUserId;

        public BeS104JobPostingTests()
        {
            var envConn = Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION");
            if (!string.IsNullOrWhiteSpace(envConn))
            {
                var builder = new SqlConnectionStringBuilder(envConn)
                {
                    InitialCatalog = _dbName
                };
                _connectionString = builder.ConnectionString;
            }
            else
            {
                _connectionString =
                    $"Server=(localdb)\\mssqllocaldb;Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";
            }

            var baseFactory = new WebApplicationFactory<Program>();
            _factory = baseFactory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
                builder.UseSetting("https_port", "443");

                builder.ConfigureTestServices(services =>
                {
                    var dbDescriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
                    if (dbDescriptor is not null)
                    {
                        services.Remove(dbDescriptor);
                    }

                    services.AddSingleton<IInterceptor, ShadowEmployerFkInterceptor>();
                    services.AddDbContext<ApplicationDbContext>((sp, options) =>
                    {
                        options.UseSqlServer(_connectionString);
                        options.AddInterceptors(sp.GetRequiredService<IInterceptor>());
                    });

                    services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = "TestAuth";
                        options.DefaultChallengeScheme = "TestAuth";
                        options.DefaultSignInScheme = "TestAuth";
                    })
                        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestAuth", _ => { });

                    services.AddSingleton<ITestUserAccessor>(_ => new TestUserAccessor(() => _currentTestUserId));
                });
            });
        }

        public async Task InitializeAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.MigrateAsync();
        }

        public async Task DisposeAsync()
        {
            try
            {
                using var scope = _factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await db.Database.EnsureDeletedAsync();
            }
            finally
            {
                await _factory.DisposeAsync();
            }
        }

        [Fact]
        public async Task FR04_AC1_RateZero_Refused()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-rate0", "RateZero Co");

            var input = BuildInputModel(
                title: "Barista Assistant",
                description: "Morning shift support",
                hourlyRate: 0m,
                workMode: "Remote",
                address: "",
                openings: 2,
                scheduleType: "Fixed",
                minShifts: 1,
                shifts: [("Monday", new TimeSpan(9, 0, 0), new TimeSpan(12, 0, 0))]);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var controller = CreateEmployerController(db, "emp-rate0");

            var result = await controller.Create(input);
            Assert.IsType<ViewResult>(result);

            var count = await db.JobListings.CountAsync(j => j.Employer_ID == employerId);
            Assert.Equal(0, count);
        }

        [Fact]
        public async Task FR04_AC1_OverlappingShifts_Refused()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-overlap", "Overlap Co");

            var input = BuildInputModel(
                title: "Desk Support",
                description: "Overlapping test shifts",
                hourlyRate: 120m,
                workMode: "Remote",
                address: "",
                openings: 1,
                scheduleType: "Fixed",
                minShifts: 1,
                shifts:
                [
                    ("Monday", new TimeSpan(9, 0, 0), new TimeSpan(12, 0, 0)),
                    ("Monday", new TimeSpan(11, 0, 0), new TimeSpan(13, 0, 0))
                ]);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var controller = CreateEmployerController(db, "emp-overlap");

            var result = await controller.Create(input);
            Assert.IsType<ViewResult>(result);

            var count = await db.JobListings.CountAsync(j => j.Employer_ID == employerId);
            Assert.Equal(0, count);
        }

        [Fact]
        public async Task FR04_AC1_ValidJob_SavedAsActive()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-valid", "Valid Co");

            var input = BuildInputModel(
                title: "Data Entry Associate",
                description: "Part-time encoder",
                hourlyRate: 110.50m,
                workMode: "Remote",
                address: "",
                openings: 3,
                scheduleType: "Fixed",
                minShifts: 1,
                shifts:
                [
                    ("Monday", new TimeSpan(9, 0, 0), new TimeSpan(12, 0, 0)),
                    ("Wednesday", new TimeSpan(13, 0, 0), new TimeSpan(16, 0, 0))
                ]);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var controller = CreateEmployerController(db, "emp-valid");

            var result = await controller.Create(input);
            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            var job = await db.JobListings.FirstOrDefaultAsync(j => j.Employer_ID == employerId && j.Title == "Data Entry Associate");
            Assert.NotNull(job);
            Assert.Equal("Active", job!.Status);

            var savedShifts = await db.JobShifts.Where(s => s.Job_ID == job.Job_ID).ToListAsync();
            Assert.Equal(2, savedShifts.Count);
        }

        [Fact]
        public async Task FR04_AC2_OnsiteWithoutAddress_Refused_And_RemoteWithoutAddress_Saved()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-mode", "Mode Co");

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var onsiteController = CreateEmployerController(db, "emp-mode");
            var onsiteInput = BuildInputModel(
                title: "Campus Cashier",
                description: "On-site role missing address",
                hourlyRate: 100m,
                workMode: "On-site",
                address: "",
                openings: 1,
                scheduleType: "Fixed",
                minShifts: 1,
                shifts: [("Tuesday", new TimeSpan(8, 0, 0), new TimeSpan(11, 0, 0))]);

            var onsiteResult = await onsiteController.Create(onsiteInput);
            Assert.IsType<ViewResult>(onsiteResult);
            Assert.False(await db.JobListings.AnyAsync(j => j.Employer_ID == employerId && j.Title == "Campus Cashier"));

            var remoteController = CreateEmployerController(db, "emp-mode");
            var remoteInput = BuildInputModel(
                title: "Virtual Tutor",
                description: "Remote role without physical address",
                hourlyRate: 150m,
                workMode: "Remote",
                address: "",
                openings: 2,
                scheduleType: "Fixed",
                minShifts: 1,
                shifts: [("Thursday", new TimeSpan(14, 0, 0), new TimeSpan(17, 0, 0))]);

            var remoteResult = await remoteController.Create(remoteInput);
            var redirect = Assert.IsType<RedirectToActionResult>(remoteResult);
            Assert.Equal("Index", redirect.ActionName);

            var saved = await db.JobListings.FirstOrDefaultAsync(j => j.Employer_ID == employerId && j.Title == "Virtual Tutor");
            Assert.NotNull(saved);
            Assert.Equal("Active", saved!.Status);
        }

        [Fact]
        public async Task FR04_AC3_FlexibleSavesMinShifts_And_FixedRequiresEveryShift()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-sched", "Schedule Co");

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var controller = CreateEmployerController(db, "emp-sched");

            var flexInput = BuildInputModel(
                title: "Flexible QA Tester",
                description: "Pick at least 2 shifts",
                hourlyRate: 130m,
                workMode: "Remote",
                address: "N/A",
                openings: 2,
                scheduleType: "Flexible",
                minShifts: 2,
                shifts:
                [
                    ("Monday", new TimeSpan(9, 0, 0), new TimeSpan(11, 0, 0)),
                    ("Wednesday", new TimeSpan(9, 0, 0), new TimeSpan(11, 0, 0)),
                    ("Friday", new TimeSpan(9, 0, 0), new TimeSpan(11, 0, 0))
                ]);

            var flexResult = await controller.Create(flexInput);
            Assert.IsType<RedirectToActionResult>(flexResult);

            var fixedInput = BuildInputModel(
                title: "Fixed Lab Assistant",
                description: "All 2 shifts required",
                hourlyRate: 125m,
                workMode: "On-site",
                address: "Sta. Mesa, Manila",
                openings: 1,
                scheduleType: "Fixed",
                minShifts: 1,
                shifts:
                [
                    ("Tuesday", new TimeSpan(13, 0, 0), new TimeSpan(15, 0, 0)),
                    ("Thursday", new TimeSpan(13, 0, 0), new TimeSpan(15, 0, 0))
                ]);

            var fixedResult = await controller.Create(fixedInput);
            Assert.IsType<RedirectToActionResult>(fixedResult);

            var flexJob = await db.JobListings.FirstAsync(j => j.Employer_ID == employerId && j.Title == "Flexible QA Tester");
            Assert.Equal("Flexible", flexJob.Schedule_Type);
            Assert.Equal(2, flexJob.Min_Shifts);

            var fixedJob = await db.JobListings.FirstAsync(j => j.Employer_ID == employerId && j.Title == "Fixed Lab Assistant");
            var fixedShiftCount = await db.JobShifts.CountAsync(s => s.Job_ID == fixedJob.Job_ID);
            Assert.Equal("Fixed", fixedJob.Schedule_Type);
            Assert.Equal(2, fixedShiftCount);
            Assert.Equal(fixedShiftCount, fixedJob.Min_Shifts);
        }

        [Fact]
        public async Task FR04_AC4_CloseOwnJob_SetsClosed_And_EditOtherEmployerJob_Refused()
        {
            var (_, empAId) = await SeedEmployerAsync("emp-a", "Employer A");
            await SeedEmployerAsync("emp-b", "Employer B");

            int jobAId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var jobA = new JobListing
                {
                    Employer_ID = empAId,
                    Title = "Original Title A",
                    Description = "Desc A",
                    Hourly_Rate = 140m,
                    Work_Mode = "Remote",
                    Address = "N/A",
                    Openings = 2,
                    Schedule_Type = "Fixed",
                    Min_Shifts = 1,
                    Status = "Active"
                };
                db.JobListings.Add(jobA);
                await db.SaveChangesAsync();

                db.JobShifts.Add(new JobShift
                {
                    Job_ID = jobA.Job_ID,
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(11, 0, 0)
                });
                await db.SaveChangesAsync();
                jobAId = jobA.Job_ID;
            }

            using (var scopeB = _factory.Services.CreateScope())
            {
                var dbB = scopeB.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var controllerB = CreateEmployerController(dbB, "emp-b");
                var editOtherInput = BuildInputModel(
                    title: "Hijacked Title",
                    description: "Unauthorized edit",
                    hourlyRate: 999m,
                    workMode: "Remote",
                    address: "N/A",
                    openings: 5,
                    scheduleType: "Fixed",
                    minShifts: 1,
                    shifts: [("Monday", new TimeSpan(9, 0, 0), new TimeSpan(11, 0, 0))]);

                var editResult = await controllerB.Edit(jobAId, editOtherInput);
                Assert.IsType<ForbidResult>(editResult);

                var unchanged = await dbB.JobListings.FirstAsync(j => j.Job_ID == jobAId);
                Assert.Equal("Original Title A", unchanged.Title);
                Assert.Equal(140m, unchanged.Hourly_Rate);
            }

            using var scopeA = _factory.Services.CreateScope();
            var dbA = scopeA.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var controllerA = CreateEmployerController(dbA, "emp-a");

            var closeResult = await controllerA.Close(jobAId);
            var closeRedirect = Assert.IsType<RedirectToActionResult>(closeResult);
            Assert.Equal("Index", closeRedirect.ActionName);

            var closed = await dbA.JobListings.FirstAsync(j => j.Job_ID == jobAId);
            Assert.Equal("Closed", closed.Status);
        }

        [Fact]
        public async Task FR04_AC5_JobWithTwoApplications_EmployerListShowsApplicantCountTwo()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-count", "Count Co");
            var student1Id = await SeedStudentAsync("stu-1", "2023-00001-MN-0");
            var student2Id = await SeedStudentAsync("stu-2", "2023-00002-MN-0");

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var job = new JobListing
                {
                    Employer_ID = employerId,
                    Title = "Campus Library Aide",
                    Description = "Shelving and catalog support",
                    Hourly_Rate = 105m,
                    Work_Mode = "On-site",
                    Address = "PUP Main Campus",
                    Openings = 2,
                    Schedule_Type = "Fixed",
                    Min_Shifts = 1,
                    Status = "Active"
                };
                db.JobListings.Add(job);
                await db.SaveChangesAsync();

                db.JobApplications.AddRange(
                    new JobApplication { Job_ID = job.Job_ID, Student_ID = student1Id, Status = "Pending" },
                    new JobApplication { Job_ID = job.Job_ID, Student_ID = student2Id, Status = "Pending" });
                await db.SaveChangesAsync();
            }

            using var testScope = _factory.Services.CreateScope();
            var dbContext = testScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var controller = CreateEmployerController(dbContext, "emp-count");

            var result = await controller.Index();
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsAssignableFrom<IReadOnlyList<EmployerJobSummaryItem>>(viewResult.Model);
            var item = Assert.Single(model, m => m.Title == "Campus Library Aide");
            Assert.Equal(2, item.ApplicantCount);
        }

        private sealed class ShadowEmployerFkInterceptor : SaveChangesInterceptor
        {
            public override InterceptionResult<int> SavingChanges(
                DbContextEventData eventData,
                InterceptionResult<int> result)
            {
                PopulateShadowFk(eventData.Context);
                return base.SavingChanges(eventData, result);
            }

            public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                PopulateShadowFk(eventData.Context);
                return base.SavingChangesAsync(eventData, result, cancellationToken);
            }

            private static void PopulateShadowFk(DbContext? db)
            {
                if (db is null)
                {
                    return;
                }

                foreach (var entry in db.ChangeTracker.Entries<JobListing>())
                {
                    if (entry.State is EntityState.Added or EntityState.Modified)
                    {
                        var shadowProp = entry.Metadata.FindProperty("EmployerProfileEmployer_ID");
                        if (shadowProp is not null)
                        {
                            entry.Property("EmployerProfileEmployer_ID").CurrentValue = entry.Entity.Employer_ID;
                        }
                    }
                }
            }
        }

        private static EmployerController CreateEmployerController(ApplicationDbContext dbContext, string userId)
        {
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Name, $"{userId}@example.com"),
                    new Claim(ClaimTypes.Role, "Employer")
                ], "TestAuth"))
            };

            return new EmployerController(dbContext)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = httpContext
                },
                TempData = new TempDataDictionary(httpContext, new DummyTempDataProvider())
            };
        }

        private sealed class DummyTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
            public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
        }

        private static JobPostingInputModel BuildInputModel(
            string title,
            string description,
            decimal hourlyRate,
            string workMode,
            string address,
            int openings,
            string scheduleType,
            int minShifts,
            IReadOnlyList<(string Day, TimeSpan Start, TimeSpan End)> shifts)
        {
            return new JobPostingInputModel
            {
                Title = title,
                Description = description,
                HourlyRate = hourlyRate,
                WorkMode = workMode,
                Address = address,
                Openings = openings,
                ScheduleType = scheduleType,
                MinShifts = minShifts,
                Shifts = shifts.Select(s => new JobShiftInputModel
                {
                    DayOfWeek = s.Day,
                    StartTime = s.Start,
                    EndTime = s.End
                }).ToList()
            };
        }

        private async Task<(string UserId, int EmployerId)> SeedEmployerAsync(string userId, string companyName)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            if (!await roleManager.RoleExistsAsync("Employer"))
            {
                await roleManager.CreateAsync(new IdentityRole("Employer"));
            }

            var user = new ApplicationUser
            {
                Id = userId,
                UserName = $"{userId}@example.com",
                Email = $"{userId}@example.com",
                EmailConfirmed = true,
                Is_Active = true
            };
            db.Users.Add(user);

            var employerRoleId = await db.Roles
                .Where(r => r.Name == "Employer")
                .Select(r => r.Id)
                .FirstAsync();
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = employerRoleId });

            var profile = new EmployerProfile
            {
                UserId = userId,
                Company_Name = companyName,
                Business_Address = "Manila"
            };
            db.EmployerProfiles.Add(profile);
            await db.SaveChangesAsync();

            return (userId, profile.Employer_ID);
        }

        private async Task<int> SeedStudentAsync(string userId, string studentNo)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            if (!await roleManager.RoleExistsAsync("Student"))
            {
                await roleManager.CreateAsync(new IdentityRole("Student"));
            }

            var user = new ApplicationUser
            {
                Id = userId,
                UserName = $"{userId}@iskolarngbayan.pup.edu.ph",
                Email = $"{userId}@iskolarngbayan.pup.edu.ph",
                EmailConfirmed = true,
                Is_Active = true
            };
            db.Users.Add(user);

            var studentRoleId = await db.Roles
                .Where(r => r.Name == "Student")
                .Select(r => r.Id)
                .FirstAsync();
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = studentRoleId });

            var profile = new StudentProfile
            {
                UserId = userId,
                Student_ID_Number = studentNo,
                College = "CCIS",
                Year_Level = "3",
                Earliest_Work_Time = new TimeSpan(8, 0, 0),
                Latest_Work_Time = new TimeSpan(17, 0, 0),
                Travel_Buffer_Minutes = 30,
                Max_Hours_Per_Week = 20,
                Location_Preference = "Either"
            };
            db.StudentProfiles.Add(profile);
            await db.SaveChangesAsync();

            return profile.StudentId;
        }

        private interface ITestUserAccessor
        {
            string? CurrentUserId { get; }
        }

        private sealed class TestUserAccessor : ITestUserAccessor
        {
            private readonly Func<string?> _getUserId;
            public TestUserAccessor(Func<string?> getUserId) => _getUserId = getUserId;
            public string? CurrentUserId => _getUserId();
        }

        private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
        {
            private readonly ITestUserAccessor _userAccessor;

            public TestAuthHandler(
                IOptionsMonitor<AuthenticationSchemeOptions> options,
                ILoggerFactory logger,
                UrlEncoder encoder,
                ITestUserAccessor userAccessor)
                : base(options, logger, encoder)
            {
                _userAccessor = userAccessor;
            }

            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                var userId = _userAccessor.CurrentUserId;
                if (string.IsNullOrWhiteSpace(userId))
                {
                    return Task.FromResult(AuthenticateResult.NoResult());
                }

                var role = userId.StartsWith("emp", StringComparison.OrdinalIgnoreCase) ? "Employer" : "Student";
                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Name, $"{userId}@example.com"),
                    new Claim(ClaimTypes.Role, role)
                };
                var identity = new ClaimsIdentity(claims, "TestAuth");
                var principal = new ClaimsPrincipal(identity);
                var ticket = new AuthenticationTicket(principal, "TestAuth");
                return Task.FromResult(AuthenticateResult.Success(ticket));
            }
        }
    }
}