using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;
using SWorki.Web.Services;

namespace SWorki.Tests
{
    // xUnit made a new instance per test; keep that so each test gets its own factory and database.
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class BeS103ScheduleTests
    {
        private readonly string _dbName = $"SWorki_BeS103_{Guid.NewGuid():N}";
        private readonly string _connectionString;
        private readonly WebApplicationFactory<Program> _factory;
        private string? _currentTestUserId;

        public BeS103ScheduleTests()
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

                    services.AddDbContext<ApplicationDbContext>(options =>
                        options.UseSqlServer(_connectionString));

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

        [SetUp]
        public async Task InitializeAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.MigrateAsync();
        }

        [TearDown]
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

        [Test]
        public void TouchingClassBlocks_OnSameDay_AreAllowed()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 1,
                    Student_ID = 10,
                    Course_Code = "CS101",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                }
            };

            var touchingNext = new ClassBlockInputModel
            {
                CourseCode = "MATH101",
                DayOfWeek = "Monday",
                StartTime = new TimeSpan(10, 30, 0),
                EndTime = new TimeSpan(12, 0, 0)
            };

            var error = ClassBlockValidator.Validate(touchingNext, existing);

            Assert.That(error, Is.Null);
        }

        [Test]
        public void EqualStartAndEndTime_IsRejected()
        {
            var input = new ClassBlockInputModel
            {
                CourseCode = "PHYS101",
                DayOfWeek = "Tuesday",
                StartTime = new TimeSpan(10, 0, 0),
                EndTime = new TimeSpan(10, 0, 0)
            };

            var error = ClassBlockValidator.Validate(input, Array.Empty<ClassBlock>());

            Assert.That(error, Is.Not.Null);
        }

        [Test]
        public void OverlappingClassBlock_OnSameDay_IsRejected()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 2,
                    Student_ID = 10,
                    Course_Code = "IT201",
                    Day_Of_Week = "Wednesday",
                    Start_Time = new TimeSpan(10, 30, 0),
                    End_Time = new TimeSpan(12, 0, 0)
                }
            };

            var overlapping = new ClassBlockInputModel
            {
                CourseCode = "ENG101",
                DayOfWeek = "Wednesday",
                StartTime = new TimeSpan(10, 0, 0),
                EndTime = new TimeSpan(11, 0, 0)
            };

            var error = ClassBlockValidator.Validate(overlapping, existing);

            Assert.That(error, Is.Not.Null);
        }

        [Test]
        public void SameTimeOnDifferentDay_IsAllowed()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 3,
                    Student_ID = 10,
                    Course_Code = "CS102",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                }
            };

            var tuesdaySameTime = new ClassBlockInputModel
            {
                CourseCode = "CS102",
                DayOfWeek = "Tuesday",
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(10, 30, 0)
            };

            var error = ClassBlockValidator.Validate(tuesdaySameTime, existing);

            Assert.That(error, Is.Null);
        }

        [Test]
        public void NormalizeDay_MondayThroughSaturday_NormalizesCasing_AndRejectsSunday()
        {
            Assert.That(ClassBlockValidator.NormalizeDay("  monday "), Is.EqualTo("Monday"));
            Assert.That(ClassBlockValidator.NormalizeDay("SATURDAY"), Is.EqualTo("Saturday"));
            Assert.That(ClassBlockValidator.NormalizeDay("Sunday"), Is.Null);
        }

        [Test]
        public void ClassBlockValidator_IgnoresSelfWhenEditingBlock()
        {
            var existing = new[]
            {
                new ClassBlock
                {
                    Block_ID = 5,
                    Student_ID = 10,
                    Course_Code = "CS101",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                }
            };

            var editedSameSlot = new ClassBlockInputModel
            {
                BlockId = 5,
                CourseCode = "CS101-LAB",
                DayOfWeek = "Monday",
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(10, 30, 0)
            };

            var error = ClassBlockValidator.Validate(editedSameSlot, existing, ignoreBlockId: 5);

            Assert.That(error, Is.Null);
        }

        [Test]
        public async Task FR03_AC3_TravelBuffer45_IsRefused()
        {
            var (_, profileId) = await SeedStudentAsync("ac3-45", "2023-00045-MN-0", travelBuffer: 60);
            _currentTestUserId = "ac3-45";

            var client = CreateClient();
            var token = await GetAntiforgeryTokenAsync(client);

            var form = new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["earliestWorkTime"] = "08:00:00",
                ["latestWorkTime"] = "17:00:00",
                ["travelBufferMinutes"] = "45",
                ["maxHoursPerWeek"] = "20",
                ["locationPreference"] = "On-site"
            };

            var response = await client.PostAsync("/Schedule/SavePreferences", new FormUrlEncodedContent(form));
            Assert.That(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found, Is.True);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var saved = await db.StudentProfiles.FirstAsync(p => p.StudentId == profileId);
            Assert.That(saved.Travel_Buffer_Minutes, Is.EqualTo(60));
        }

        [Test]
        public async Task FR03_AC3_TravelBuffer30WithPreferences_StoresAll()
        {
            var (_, profileId) = await SeedStudentAsync("ac3-30", "2023-00030-MN-0", travelBuffer: 0);
            _currentTestUserId = "ac3-30";

            var client = CreateClient();
            var token = await GetAntiforgeryTokenAsync(client);

            var form = new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["earliestWorkTime"] = "07:30:00",
                ["latestWorkTime"] = "18:30:00",
                ["travelBufferMinutes"] = "30",
                ["maxHoursPerWeek"] = "24",
                ["locationPreference"] = "Either"
            };

            var response = await client.PostAsync("/Schedule/SavePreferences", new FormUrlEncodedContent(form));
            Assert.That(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found, Is.True);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var saved = await db.StudentProfiles.FirstAsync(p => p.StudentId == profileId);
            Assert.That(saved.Earliest_Work_Time, Is.EqualTo(new TimeSpan(7, 30, 0)));
            Assert.That(saved.Latest_Work_Time, Is.EqualTo(new TimeSpan(18, 30, 0)));
            Assert.That(saved.Travel_Buffer_Minutes, Is.EqualTo(30));
            Assert.That(saved.Max_Hours_Per_Week, Is.EqualTo(24));
            Assert.That(saved.Location_Preference, Is.EqualTo("Either"));
        }

        [Test]
        public async Task FR03_AC3_CrossStudentEditClassBlock_IsRefusedAndTargetBlockUnchanged()
        {
            var (_, profileAId) = await SeedStudentAsync("student-a", "2023-0000A-MN-0", travelBuffer: 30);
            await SeedStudentAsync("student-b", "2023-0000B-MN-0", travelBuffer: 0);

            int targetBlockId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var block = new ClassBlock
                {
                    Student_ID = profileAId,
                    Course_Code = "INTE 201",
                    Day_Of_Week = "Monday",
                    Start_Time = new TimeSpan(9, 0, 0),
                    End_Time = new TimeSpan(10, 30, 0)
                };
                db.ClassBlocks.Add(block);
                await db.SaveChangesAsync();
                targetBlockId = block.Block_ID;
            }

            _currentTestUserId = "student-b";
            var client = CreateClient();
            var token = await GetAntiforgeryTokenAsync(client);

            var form = new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["BlockId"] = targetBlockId.ToString(),
                ["CourseCode"] = "HACK 999",
                ["DayOfWeek"] = "Tuesday",
                ["StartTime"] = "13:00:00",
                ["EndTime"] = "15:00:00"
            };

            var response = await client.PostAsync("/Schedule/EditClassBlock", new FormUrlEncodedContent(form));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));

            using var verifyScope = _factory.Services.CreateScope();
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var unchanged = await verifyDb.ClassBlocks.FirstAsync(b => b.Block_ID == targetBlockId);
            Assert.That(unchanged.Course_Code, Is.EqualTo("INTE 201"));
            Assert.That(unchanged.Day_Of_Week, Is.EqualTo("Monday"));
            Assert.That(unchanged.Start_Time, Is.EqualTo(new TimeSpan(9, 0, 0)));
            Assert.That(unchanged.End_Time, Is.EqualTo(new TimeSpan(10, 30, 0)));
            Assert.That(unchanged.Student_ID, Is.EqualTo(profileAId));
        }

        private HttpClient CreateClient() =>
            _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true
            });

        private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
        {
            var html = await client.GetStringAsync("/Account/Login");
            var match = Regex.Match(
                html,
                @"name=""__RequestVerificationToken""\s+type=""hidden""\s+value=""([^""]+)""",
                RegexOptions.IgnoreCase);
            Assert.That(match.Success, Is.True, "Could not locate __RequestVerificationToken on /Account/Login.");
            return WebUtility.HtmlDecode(match.Groups[1].Value);
        }

        private async Task<(string UserId, int ProfileId)> SeedStudentAsync(string userId, string studentNo, int travelBuffer)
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
                Travel_Buffer_Minutes = travelBuffer,
                Max_Hours_Per_Week = 20,
                Location_Preference = "Either"
            };
            db.StudentProfiles.Add(profile);
            await db.SaveChangesAsync();

            return (userId, profile.StudentId);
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

                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Name, $"{userId}@iskolarngbayan.pup.edu.ph"),
                    new Claim(ClaimTypes.Role, "Student")
                };
                var identity = new ClaimsIdentity(claims, "TestAuth");
                var principal = new ClaimsPrincipal(identity);
                var ticket = new AuthenticationTicket(principal, "TestAuth");
                return Task.FromResult(AuthenticateResult.Success(ticket));
            }
        }
    }
}