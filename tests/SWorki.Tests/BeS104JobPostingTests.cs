using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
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

                    services.AddDbContext<ApplicationDbContext>(options =>
                    {
                        options.UseSqlServer(_connectionString);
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

        // FE-S1-03 web tests: the real pages over HTTP (synthetic data only).
        private HttpClient NewWebClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

        private static async Task<HttpResponseMessage> PostJobFormAsync(HttpClient client, IEnumerable<KeyValuePair<string, string>> fields)
        {
            var html = await client.GetStringAsync("/Employer/Create");
            var input = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*>", RegexOptions.IgnoreCase);
            Assert.True(input.Success, "No antiforgery token on /Employer/Create");
            var token = Regex.Match(input.Value, "value=\"([^\"]+)\"").Groups[1].Value;
            return await client.PostAsync("/Employer/Create", new FormUrlEncodedContent(
                fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token))));
        }

        private static List<KeyValuePair<string, string>> JobForm(string title, string workMode, string address) =>
        [
            new("Title", title), new("Description", "Synthetic test job"), new("HourlyRate", "100"),
            new("WorkMode", workMode), new("Address", address), new("Openings", "1"),
            new("ScheduleType", "Fixed"), new("MinShifts", "1"),
            new("Shifts[0].DayOfWeek", "Tuesday"), new("Shifts[0].StartTime", "08:00"), new("Shifts[0].EndTime", "11:00"),
        ];

        [Fact]
        public async Task FR04_AC2_RemoteJob_SavesWithoutAddress_OnSiteJob_ShowsAddressError()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-web-mode", "Web Mode Co");
            _currentTestUserId = "emp-web-mode";
            var client = NewWebClient();

            var onsite = await PostJobFormAsync(client, JobForm("Web Cashier", "On-site", ""));
            Assert.Equal(HttpStatusCode.OK, onsite.StatusCode);
            Assert.Contains("Address is required for On-site jobs.", await onsite.Content.ReadAsStringAsync());

            var remote = await PostJobFormAsync(client, JobForm("Web Tutor", "Remote", ""));
            Assert.Equal(HttpStatusCode.Redirect, remote.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.JobListings.AnyAsync(j => j.Employer_ID == employerId && j.Title == "Web Cashier"));
            Assert.True(await db.JobListings.AnyAsync(j => j.Employer_ID == employerId && j.Title == "Web Tutor"));
        }

        [Fact]
        public async Task FR04_AC2_PostForm_AddressShownAndRequiredForOnsite_HiddenForRemote()
        {
            // FE-S3-01: the form posts On-site by default with the address field, and the Remote toggle
            // hides the address and drops its required flag (vanilla JavaScript on the page).
            await SeedEmployerAsync("emp-web-form", "Web Form Co");
            _currentTestUserId = "emp-web-form";
            var html = await NewWebClient().GetStringAsync("/Employer/Create");

            Assert.Contains("name=\"WorkMode\" value=\"On-site\"", html);
            Assert.Matches(new Regex("<input[^>]*id=\"location\"[^>]*name=\"Address\""), html);
            Assert.Matches(new Regex("<input type=\"checkbox\" id=\"remote\""), html);
            Assert.Contains("loc.required = !remote.checked;", html);
            Assert.Contains("loc.style.display = remote.checked ? 'none' : '';", html);
        }

        [Fact]
        public async Task FR04_AC5_MyListings_ApplicantsLink_PointsToTheJobsApplicantsPage()
        {
            // FE-S3-01: each row on My Listings links to /Employer/Applicants/{id} (the action takes "id").
            var (_, employerId) = await SeedEmployerAsync("emp-web-list", "Web List Co");
            int jobId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var job = new JobListing
                {
                    Employer_ID = employerId,
                    Title = "Listed Job",
                    Description = "Desc",
                    Hourly_Rate = 120m,
                    Work_Mode = "Remote",
                    Address = "N/A",
                    Openings = 1,
                    Schedule_Type = "Fixed",
                    Min_Shifts = 1,
                    Status = "Active"
                };
                db.JobListings.Add(job);
                await db.SaveChangesAsync();
                jobId = job.Job_ID;
            }

            _currentTestUserId = "emp-web-list";
            var html = await NewWebClient().GetStringAsync("/Employer");

            Assert.Contains($"href=\"/Employer/Applicants/{jobId}\"", html);
            Assert.DoesNotContain("/Employer/Applicants?jobId=", html);

            // The employer dashboard renders the same partial but keeps its original markup.
            var dashboard = await NewWebClient().GetStringAsync("/Employer/Dashboard");
            Assert.Contains("class=\"head__title\"", dashboard);
            Assert.DoesNotContain("listings-page", dashboard);
        }

        [Fact]
        public async Task FR04_AC1_ClearedOpenings_ShowsErrorMessage_And_SavesNothing()
        {
            // A binding error (empty Openings) must be shown, not just reload the form silently.
            var (_, employerId) = await SeedEmployerAsync("emp-web-openings", "Web Openings Co");
            _currentTestUserId = "emp-web-openings";
            var form = JobForm("Web Stocker", "Remote", "");
            form[form.FindIndex(f => f.Key == "Openings")] = new("Openings", "");

            var response = await PostJobFormAsync(NewWebClient(), form);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Matches(new Regex("<p class=\"sq-alert\" role=\"alert\">[^<]*\\S[^<]*</p>"), await response.Content.ReadAsStringAsync());

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.JobListings.AnyAsync(j => j.Employer_ID == employerId && j.Title == "Web Stocker"));
        }

        [Fact]
        public async Task FR04_AC5_EmployerJobList_ShowsApplicantCount()
        {
            var (_, employerId) = await SeedEmployerAsync("emp-web-count", "Web Count Co");
            var s1 = await SeedStudentAsync("stu-web-1", "2023-00011-MN-0");
            var s2 = await SeedStudentAsync("stu-web-2", "2023-00012-MN-0");
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var job = new JobListing
                {
                    Employer_ID = employerId, Title = "Web Library Aide", Description = "Synthetic", Hourly_Rate = 105m,
                    Work_Mode = "On-site", Address = "Sample Campus", Openings = 2, Schedule_Type = "Fixed", Min_Shifts = 1, Status = "Active"
                };
                db.JobListings.Add(job);
                await db.SaveChangesAsync();
                db.JobApplications.AddRange(
                    new JobApplication { Job_ID = job.Job_ID, Student_ID = s1, Status = "Pending" },
                    new JobApplication { Job_ID = job.Job_ID, Student_ID = s2, Status = "Pending" });
                await db.SaveChangesAsync();
            }

            _currentTestUserId = "emp-web-count";
            var html = await NewWebClient().GetStringAsync("/Employer");
            Assert.Matches(new Regex("aria-label=\"Applicants for Web Library Aide\">\\s*<span class=\"count\"><b>2</b><span>applicants</span>"), html);
        }

        private async Task<(int JobId, int ShiftMon, int ShiftWed)> SeedJobWithPickedShiftAsync(
            string empUser,
            string stuUser,
            string stuNo)
        {
            var (_, employerId) = await SeedEmployerAsync(empUser, "Verify Co");
            var studentId = await SeedStudentAsync(stuUser, stuNo);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var job = new JobListing
            {
                Employer_ID = employerId,
                Title = "Verify Job",
                Description = "d",
                Hourly_Rate = 100m,
                Work_Mode = "Remote",
                Address = "",
                Openings = 1,
                Schedule_Type = "Flexible",
                Min_Shifts = 1,
                Status = "Active"
            };

            var mon = new JobShift
            {
                JobListing = job,
                Day_Of_Week = "Monday",
                Start_Time = new TimeSpan(9, 0, 0),
                End_Time = new TimeSpan(12, 0, 0)
            };

            var wed = new JobShift
            {
                JobListing = job,
                Day_Of_Week = "Wednesday",
                Start_Time = new TimeSpan(9, 0, 0),
                End_Time = new TimeSpan(12, 0, 0)
            };

            db.AddRange(job, mon, wed);

            var app = new JobApplication
            {
                JobListing = job,
                Student_ID = studentId,
                Status = "Pending"
            };

            db.JobApplications.Add(app);
            db.ApplicationShifts.Add(new ApplicationShift
            {
                JobApplication = app,
                JobShift = mon
            });

            await db.SaveChangesAsync();
            return (job.Job_ID, mon.Shift_ID, wed.Shift_ID);
        }

        private static JobPostingInputModel EditModel(
            params (int? Id, string Day, int StartH, int EndH)[] shifts) => new()
            {
                Title = "Verify Job Edited",
                Description = "d",
                HourlyRate = 120m,
                WorkMode = "Remote",
                Address = "",
                Openings = 1,
                ScheduleType = "Flexible",
                MinShifts = 1,
                Shifts = shifts.Select(s => new JobShiftInputModel
                {
                    ShiftId = s.Id,
                    DayOfWeek = s.Day,
                    StartTime = new TimeSpan(s.StartH, 0, 0),
                    EndTime = new TimeSpan(s.EndH, 0, 0)
                }).ToList()
            };

        [Fact]
        public async Task FR04_Edit_RemovingPickedShift_IsRefused_AndNothingChanges()
        {
            var (jobId, mon, wed) = await SeedJobWithPickedShiftAsync("v-emp1", "v-stu1", "2023-90001-MN-0");

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var result = await CreateEmployerController(db, "v-emp1")
                .Edit(jobId, EditModel((wed, "Wednesday", 9, 12)));

            Assert.IsType<ViewResult>(result);

            using var v = _factory.Services.CreateScope();
            var vdb = v.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.True(await vdb.JobShifts.AnyAsync(s => s.Shift_ID == mon));
            Assert.Equal("Verify Job", (await vdb.JobListings.FirstAsync(j => j.Job_ID == jobId)).Title);
        }

        [Fact]
        public async Task FR04_Edit_ChangingPickedShiftTime_Succeeds_AndKeepsShiftId()
        {
            var (jobId, mon, wed) = await SeedJobWithPickedShiftAsync("v-emp2", "v-stu2", "2023-90002-MN-0");

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var result = await CreateEmployerController(db, "v-emp2")
                .Edit(jobId, EditModel((mon, "Monday", 10, 13), (wed, "Wednesday", 9, 12)));

            Assert.IsType<RedirectToActionResult>(result);

            using var v = _factory.Services.CreateScope();
            var vdb = v.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var shift = await vdb.JobShifts.FirstAsync(s => s.Shift_ID == mon);
            Assert.Equal(new TimeSpan(10, 0, 0), shift.Start_Time);
            Assert.True(await vdb.ApplicationShifts.AnyAsync(a => a.Shift_ID == mon));
            Assert.Equal("Verify Job Edited", (await vdb.JobListings.FirstAsync(j => j.Job_ID == jobId)).Title);
        }

        [Fact]
        public async Task FR04_Edit_AddingShift_KeepsExistingIds()
        {
            var (jobId, mon, wed) = await SeedJobWithPickedShiftAsync("v-emp3", "v-stu3", "2023-90003-MN-0");

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var result = await CreateEmployerController(db, "v-emp3")
                .Edit(jobId, EditModel(
                    (mon, "Monday", 9, 12),
                    (wed, "Wednesday", 9, 12),
                    (null, "Friday", 13, 15)));

            Assert.IsType<RedirectToActionResult>(result);

            using var v = _factory.Services.CreateScope();
            var vdb = v.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ids = await vdb.JobShifts.Where(s => s.Job_ID == jobId).Select(s => s.Shift_ID).ToListAsync();
            Assert.Equal(3, ids.Count);
            Assert.Contains(mon, ids);
            Assert.Contains(wed, ids);
        }

        private static EmployerController CreateEmployerController(ApplicationDbContext dbContext, string userId)
        {
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Name, $"synthetic.{userId}@example.com"),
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

            var email = $"synthetic.{userId}@example.com";
            var user = new ApplicationUser
            {
                Id = userId,
                UserName = email,
                Email = email,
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

            var email = $"synthetic.{userId}@iskolarngbayan.pup.edu.ph";
            var user = new ApplicationUser
            {
                Id = userId,
                UserName = email,
                Email = email,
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
                    new Claim(ClaimTypes.Name, $"synthetic.{userId}@example.com"),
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