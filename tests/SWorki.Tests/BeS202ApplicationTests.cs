using System.Security.Claims;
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
using System.Runtime.CompilerServices;

namespace SWorki.Tests
{
    // BE-S2-02: FR-06 applications and status changes, FR-05-AC10 recheck on Apply, NFR-02, NFR-05. Synthetic data only.
    // xUnit made a new instance per test; keep that so each test gets its own factory and database.
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class BeS202ApplicationTests
    {
        private const string EmpUserId = "synthetic-emp-apply";
        private const string OtherEmpUserId = "synthetic-emp-other";
        private const string StuUserId = "synthetic-stu-apply";

        private ApplicationDbContext _db = null!;
        private int _studentId;
        private int _employerId;

        [SetUp]
        public async Task InitializeAsync()
        {
            var dbName = $"SWorki_BeS202_{Guid.NewGuid():N}";
            var envConn = Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION");
            var connStr = !string.IsNullOrWhiteSpace(envConn)
                ? new SqlConnectionStringBuilder(envConn) { InitialCatalog = dbName }.ConnectionString
                : $"Server=(localdb)\\mssqllocaldb;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

            _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connStr)
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .Options);
            await _db.Database.EnsureCreatedAsync();

            foreach (var id in new[] { EmpUserId, OtherEmpUserId, StuUserId })
            {
                _db.Users.Add(new ApplicationUser
                {
                    Id = id,
                    Full_Name = $"Synthetic {id}",
                    UserName = $"{id}@example.com",
                    NormalizedUserName = $"{id.ToUpperInvariant()}@EXAMPLE.COM",
                    Email = $"{id}@example.com",
                    NormalizedEmail = $"{id.ToUpperInvariant()}@EXAMPLE.COM"
                });
            }

            var employer = new EmployerProfile { UserId = EmpUserId, Company_Name = "Synthetic Co", Business_Address = "Manila" };
            _db.EmployerProfiles.AddRange(employer,
                new EmployerProfile { UserId = OtherEmpUserId, Company_Name = "Other Co", Business_Address = "Manila" });

            var student = new StudentProfile
            {
                UserId = StuUserId,
                Student_ID_Number = "2023-99100-MN-0",
                College = "CCIS",
                Year_Level = "3",
                Earliest_Work_Time = new TimeSpan(7, 0, 0),
                Latest_Work_Time = new TimeSpan(22, 0, 0),
                Travel_Buffer_Minutes = 0,
                Max_Hours_Per_Week = 20,
                Location_Preference = "Either"
            };
            _db.StudentProfiles.Add(student);
            await _db.SaveChangesAsync();

            _studentId = student.StudentId;
            _employerId = employer.Employer_ID;
        }

        [TearDown]
        public async Task DisposeAsync()
        {
            await _db.Database.EnsureDeletedAsync();
            await _db.DisposeAsync();
        }

        // Job with Monday 09:00–11:00 and Tuesday 09:00–11:00
        private async Task<JobListing> AddJobAsync(string scheduleType)
        {
            var job = new JobListing
            {
                Employer_ID = _employerId,
                Title = $"Synthetic {scheduleType} job",
                Hourly_Rate = 100m,
                Work_Mode = "Remote",
                Openings = 1,
                Schedule_Type = scheduleType,
                Min_Shifts = 1,
                Status = "Active"
            };
            _db.JobListings.Add(job);
            await _db.SaveChangesAsync();
            _db.JobShifts.AddRange(
                new JobShift { Job_ID = job.Job_ID, Day_Of_Week = "Monday", Start_Time = new TimeSpan(9, 0, 0), End_Time = new TimeSpan(11, 0, 0) },
                new JobShift { Job_ID = job.Job_ID, Day_Of_Week = "Tuesday", Start_Time = new TimeSpan(9, 0, 0), End_Time = new TimeSpan(11, 0, 0) });
            await _db.SaveChangesAsync();
            return job;
        }

        private async Task AddMondayClassAsync()
        {
            _db.ClassBlocks.Add(new ClassBlock
            {
                Student_ID = _studentId,
                Course_Code = "SYN101",
                Day_Of_Week = "Monday",
                Start_Time = new TimeSpan(10, 0, 0),
                End_Time = new TimeSpan(12, 0, 0)
            });
            await _db.SaveChangesAsync();
        }

        private Task<List<JobApplication>> ApplicationsAsync() =>
            _db.JobApplications.AsNoTracking().Where(a => a.Student_ID == _studentId).ToListAsync();

        private async Task<int> ApplyAsync(int jobId, List<int>? shiftIds = null)
        {
            await Student().Apply(jobId, shiftIds);
            return (await ApplicationsAsync()).Single(a => a.Job_ID == jobId).Application_ID;
        }

        private async Task<string> StatusAsync(int applicationId) =>
            (await _db.JobApplications.AsNoTracking().SingleAsync(a => a.Application_ID == applicationId)).Status;

        private StudentController Student()
        {
            var userManager = new UserManager<ApplicationUser>(
                new UserStore<ApplicationUser>(_db), Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(),
                [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!,
                NullLogger<UserManager<ApplicationUser>>.Instance);
            var signInManager = (SignInManager<ApplicationUser>)RuntimeHelpers.GetUninitializedObject(typeof(SignInManager<ApplicationUser>));
            return WithUser(new StudentController(userManager, signInManager, _db, new MatchingService()), StuUserId, "Student");
        }

        private EmployerController Employer(string userId = EmpUserId) =>
            WithUser(new EmployerController(_db), userId, "Employer");

        private static T WithUser<T>(T controller, string userId, string role) where T : Controller
        {
            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Role, role)], "TestAuth"))
            };
            controller.ControllerContext = new ControllerContext { HttpContext = http };
            controller.TempData = new TempDataDictionary(http, new NullTempDataProvider());
            return controller;
        }

        private sealed class NullTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
            public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
        }

        [Test]
        public async Task FR06_AC1_ApplyToFittingJob_CreatesOnePendingApplication()
        {
            var job = await AddJobAsync("Fixed");

            var result = await Student().Apply(job.Job_ID, null);

            var apps = await ApplicationsAsync();
            Assert.That(apps, Has.Exactly(1).Items);
            var app = apps.Single();
            Assert.That(app.Status, Is.EqualTo(ApplicationStatus.Pending));
            Assert.That(app.Job_ID, Is.EqualTo(job.Job_ID));
            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Applications"));
        }

        [Test]
        public async Task FR06_AC1_ApplyTwiceToSameJob_SecondIsRefused()
        {
            var job = await AddJobAsync("Fixed");
            await Student().Apply(job.Job_ID, null);

            var student = Student();
            await student.Apply(job.Job_ID, null);

            Assert.That(await ApplicationsAsync(), Has.Exactly(1).Items);
            Assert.That(student.TempData["ApplyError"], Is.Not.Null);
        }

        [Test]
        public async Task FR06_AC2_FlexibleJob_ChosenShiftsAreSaved()
        {
            var job = await AddJobAsync("Flexible");
            var tuesday = await _db.JobShifts.SingleAsync(s => s.Job_ID == job.Job_ID && s.Day_Of_Week == "Tuesday");

            var appId = await ApplyAsync(job.Job_ID, [tuesday.Shift_ID]);

            var chosen = await _db.ApplicationShifts.Where(s => s.Application_ID == appId).Select(s => s.Shift_ID).ToListAsync();
            Assert.That(chosen, Is.EqualTo([tuesday.Shift_ID]));
        }

        [Test]
        public async Task FR06_AC2_FlexibleJob_PickedShiftNowConflicts_IsRefused()
        {
            var job = await AddJobAsync("Flexible");
            var monday = await _db.JobShifts.SingleAsync(s => s.Job_ID == job.Job_ID && s.Day_Of_Week == "Monday");
            await AddMondayClassAsync();

            var student = Student();
            await student.Apply(job.Job_ID, [monday.Shift_ID]);

            Assert.That(await ApplicationsAsync(), Is.Empty);
            Assert.That(await _db.ApplicationShifts.ToListAsync(), Is.Empty);
            Assert.That(student.TempData["ApplyError"], Is.Not.Null);
        }

        [Test]
        public async Task FR06_AC3_PendingToHired_IsRefused()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);

            await Employer().UpdateApplicationStatus(appId, ApplicationStatus.Hired);

            Assert.That(await StatusAsync(appId), Is.EqualTo(ApplicationStatus.Pending));
        }

        [Test]
        public async Task FR06_AC3_PendingToShortlistedToHired_IsAccepted_AndUpdatedAtMoves()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);
            var before = (await _db.JobApplications.AsNoTracking().SingleAsync(a => a.Application_ID == appId)).Updated_At;

            await Employer().UpdateApplicationStatus(appId, ApplicationStatus.Shortlisted);
            Assert.That(await StatusAsync(appId), Is.EqualTo(ApplicationStatus.Shortlisted));

            await Employer().UpdateApplicationStatus(appId, ApplicationStatus.Hired);
            var app = await _db.JobApplications.AsNoTracking().SingleAsync(a => a.Application_ID == appId);
            Assert.That(app.Status, Is.EqualTo(ApplicationStatus.Hired));
            Assert.That(app.Updated_At >= before, Is.True);
        }

        [Test]
        public async Task FR06_AC4_StudentWithdrawsPending_BecomesWithdrawn()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);

            await Student().Withdraw(appId);

            Assert.That(await StatusAsync(appId), Is.EqualTo(ApplicationStatus.Withdrawn));
        }

        [Test]
        public async Task FR06_AC5_DeclinedToShortlisted_IsRefused()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);
            await Employer().UpdateApplicationStatus(appId, ApplicationStatus.Declined);

            var employer = Employer();
            await employer.UpdateApplicationStatus(appId, ApplicationStatus.Shortlisted);

            Assert.That(await StatusAsync(appId), Is.EqualTo(ApplicationStatus.Declined));
            Assert.That(employer.TempData["ApplicationError"], Is.Not.Null);
        }

        [Test]
        public async Task FR06_AC5_WithdrawShortlisted_IsRefused()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);
            await Employer().UpdateApplicationStatus(appId, ApplicationStatus.Shortlisted);

            await Student().Withdraw(appId);

            Assert.That(await StatusAsync(appId), Is.EqualTo(ApplicationStatus.Shortlisted));
        }

        [Test]
        public async Task FR06_AC6_EmployerShortlists_StudentTrackerShowsShortlisted()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);

            await Employer().UpdateApplicationStatus(appId, ApplicationStatus.Shortlisted);

            var viewResult = await Student().Applications();
            Assert.That(viewResult, Is.TypeOf<ViewResult>());
            var view = (ViewResult)viewResult;
            Assert.That(view.Model, Is.InstanceOf<IReadOnlyList<StudentApplicationItem>>());
            var items = (IReadOnlyList<StudentApplicationItem>)view.Model!;
            Assert.That(items, Has.Exactly(1).Items);
            var item = items.Single();
            Assert.That(item.Status, Is.EqualTo(ApplicationStatus.Shortlisted));
            Assert.That(item.CompanyName, Is.EqualTo("Synthetic Co"));
        }

        [Test]
        public async Task FR06_AC6_NFR05_EmployerApplicantList_ShowsOnlyApplicantProfile()
        {
            var applied = await AddJobAsync("Fixed");
            var notApplied = await AddJobAsync("Fixed");
            _db.StudentSkills.Add(new StudentSkill { Student_ID = _studentId, Skill_ID = (await AddSkillAsync("Synthetic Skill")).Skill_ID });
            await _db.SaveChangesAsync();
            await ApplyAsync(applied.Job_ID);

            var viewResult = await Employer().Applicants(applied.Job_ID);
            Assert.That(viewResult, Is.TypeOf<ViewResult>());
            var view = (ViewResult)viewResult;
            Assert.That(view.Model, Is.TypeOf<EmployerApplicantsViewModel>());
            var applicants = ((EmployerApplicantsViewModel)view.Model!).Applicants;
            Assert.That(applicants, Has.Exactly(1).Items);
            var applicant = applicants.Single();
            Assert.That(applicant.StudentName, Is.EqualTo($"Synthetic {StuUserId}"));
            Assert.That(applicant.College, Is.EqualTo("CCIS"));
            Assert.That(applicant.YearLevel, Is.EqualTo("3"));
            Assert.That(applicant.Skills, Is.EqualTo(["Synthetic Skill"]));

            var emptyResult = await Employer().Applicants(notApplied.Job_ID);
            Assert.That(emptyResult, Is.TypeOf<ViewResult>());
            var empty = (ViewResult)emptyResult;
            Assert.That(empty.Model, Is.TypeOf<EmployerApplicantsViewModel>());
            Assert.That(((EmployerApplicantsViewModel)empty.Model!).Applicants, Is.Empty);
        }

        [Test]
        public async Task NFR02_OtherEmployer_CannotSeeApplicants_OrChangeStatus()
        {
            var job = await AddJobAsync("Fixed");
            var appId = await ApplyAsync(job.Job_ID);

            Assert.That(await Employer(OtherEmpUserId).Applicants(job.Job_ID), Is.TypeOf<ForbidResult>());
            Assert.That(await Employer(OtherEmpUserId).UpdateApplicationStatus(appId, ApplicationStatus.Shortlisted), Is.TypeOf<ForbidResult>());
            Assert.That(await StatusAsync(appId), Is.EqualTo(ApplicationStatus.Pending));
        }

        // T-11 (FR-05-AC10, NFR-06): integration test through the matched list and the BE-S2-02 Apply recheck.
        // FSD §4.1 baseline: class Monday 13:00–16:00, 30-minute travel buffer, work window 07:00–22:00.
        [Test]
        public async Task T11_ConflictingClassAdded_JobLeavesMatchedListAndApplyIsRefused()
        {
            var profile = await _db.StudentProfiles.SingleAsync(p => p.StudentId == _studentId);
            profile.Travel_Buffer_Minutes = 30;
            _db.ClassBlocks.Add(new ClassBlock
            {
                Student_ID = _studentId,
                Course_Code = "SYN100",
                Day_Of_Week = "Monday",
                Start_Time = new TimeSpan(13, 0, 0),
                End_Time = new TimeSpan(16, 0, 0)
            });
            var job = new JobListing
            {
                Employer_ID = _employerId,
                Title = "Synthetic T-11 job",
                Hourly_Rate = 100m,
                Work_Mode = "On-site",
                Address = "Manila",
                Openings = 1,
                Schedule_Type = "Fixed",
                Min_Shifts = 1,
                Status = "Active"
            };
            _db.JobListings.Add(job);
            await _db.SaveChangesAsync();
            _db.JobShifts.Add(new JobShift { Job_ID = job.Job_ID, Day_Of_Week = "Wednesday", Start_Time = new TimeSpan(9, 0, 0), End_Time = new TimeSpan(12, 0, 0) });
            await _db.SaveChangesAsync();

            Assert.That(await MatchedJobIdsAsync(), Has.Some.Matches<int>(id => id == job.Job_ID));

            // The new class starts at 12:00, inside the shift's 30-minute buffer (12:30)
            _db.ClassBlocks.Add(new ClassBlock
            {
                Student_ID = _studentId,
                Course_Code = "SYN200",
                Day_Of_Week = "Wednesday",
                Start_Time = new TimeSpan(12, 0, 0),
                End_Time = new TimeSpan(14, 0, 0)
            });
            await _db.SaveChangesAsync();

            Assert.That(await MatchedJobIdsAsync(), Has.None.Matches<int>(id => id == job.Job_ID));
            var student = Student();
            var result = await student.Apply(job.Job_ID, null);
            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Matches"));
            Assert.That(student.TempData["ApplyError"], Is.Not.Null);
            Assert.That(await ApplicationsAsync(), Is.Empty);
        }

        private async Task<List<int>> MatchedJobIdsAsync()
        {
            var viewResult = await Student().Matches();
            Assert.That(viewResult, Is.TypeOf<ViewResult>());
            var view = (ViewResult)viewResult;
            Assert.That(view.Model, Is.InstanceOf<IEnumerable<MatchedJobItem>>());
            return ((IEnumerable<MatchedJobItem>)view.Model!).Select(m => m.JobId).ToList();
        }

        private async Task<SkillTags> AddSkillAsync(string name)
        {
            var tag = new SkillTags { Name = name };
            _db.SkillTags.Add(tag);
            await _db.SaveChangesAsync();
            return tag;
        }
    }
}
