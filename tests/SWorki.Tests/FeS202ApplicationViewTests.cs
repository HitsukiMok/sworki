using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SWorki.Web.Data;
using SWorki.Web.Models;

namespace SWorki.Tests;

// FE-S2-02: the student application tracker and the employer applicant list (FR-06-AC3, FR-06-AC5, FR-06-AC6).
// xUnit made a new instance per test; keep that so each test gets its own factory and database.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class FeS202ApplicationViewTests
{
    private const string SyntheticAdminPassword = "Synthetic-Test-Pw-1!";
    private const string Password = "Synthetic-Pw-123!";
    private const string StudentEmail = "synthetic.fe202.student@iskolarngbayan.pup.edu.ph";
    private const string EmployerEmail = "synthetic.fe202.employer@example.com";

    private static readonly Regex TokenInput = new("<input[^>]*name=\"__RequestVerificationToken\"[^>]*>", RegexOptions.IgnoreCase);
    private static readonly Regex ValueAttr = new("value=\"([^\"]+)\"", RegexOptions.IgnoreCase);

    private readonly WebApplicationFactory<Program> _factory;
    private int _studentId;
    private int _employerId;

    public FeS202ApplicationViewTests()
    {
        var csb = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION")
            ?? @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true")
        {
            InitialCatalog = $"SWorkiFe202Tests_{Guid.NewGuid():N}",
        };

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:DefaultConnection", csb.ConnectionString);
            b.UseSetting("AdminSettings:Password", SyntheticAdminPassword);
            b.UseSetting("https_port", "443");
        });
    }

    [SetUp]
    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        await db.Database.MigrateAsync();
        await DbInitializer.InitializeAsync(db, users,
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<ILogger<FeS202ApplicationViewTests>>());

        var student = await CreateUserAsync(users, StudentEmail, "Synthetic Student", "Student");
        var employer = await CreateUserAsync(users, EmployerEmail, "Synthetic Owner", "Employer");

        var studentProfile = new StudentProfile
        {
            UserId = student.Id,
            Student_ID_Number = "2023-99202-MN-0",
            College = "CCIS",
            Year_Level = "3rd Year",
            Earliest_Work_Time = new TimeSpan(7, 0, 0),
            Latest_Work_Time = new TimeSpan(22, 0, 0),
            Travel_Buffer_Minutes = 0,
            Max_Hours_Per_Week = 20,
            Location_Preference = "Either"
        };
        var employerProfile = new EmployerProfile { UserId = employer.Id, Company_Name = "Synthetic Cafe", Business_Address = "Manila" };
        db.StudentProfiles.Add(studentProfile);
        db.EmployerProfiles.Add(employerProfile);
        await db.SaveChangesAsync();
        _studentId = studentProfile.StudentId;
        _employerId = employerProfile.Employer_ID;

        var skill = await db.SkillTags.OrderBy(s => s.Skill_ID).FirstOrDefaultAsync();
        if (skill is null)
        {
            skill = new SkillTags { Name = "Synthetic skill" };
            db.SkillTags.Add(skill);
            await db.SaveChangesAsync();
        }
        db.StudentSkills.Add(new StudentSkill { Student_ID = _studentId, Skill_ID = skill.Skill_ID });
        await db.SaveChangesAsync();
    }

    [TearDown]
    public async Task DisposeAsync()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
        }
        await _factory.DisposeAsync();
    }

    private static async Task<ApplicationUser> CreateUserAsync(UserManager<ApplicationUser> users, string email, string name, string role)
    {
        var user = new ApplicationUser { UserName = email, Email = email, Full_Name = name, EmailConfirmed = true, Is_Active = true };
        var result = await users.CreateAsync(user, Password);
        Assert.That(result.Succeeded, Is.True, string.Join("; ", result.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
        return user;
    }

    // One job and one application per status, so every row of the tracker and the applicant list can be checked.
    private async Task<int> AddApplicationAsync(string title, string status)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var job = new JobListing
        {
            Employer_ID = _employerId,
            Title = title,
            Hourly_Rate = 100m,
            Work_Mode = "Remote",
            Openings = 1,
            Schedule_Type = "Fixed",
            Min_Shifts = 1,
            Status = "Active"
        };
        db.JobListings.Add(job);
        await db.SaveChangesAsync();
        db.JobApplications.Add(new JobApplication { Job_ID = job.Job_ID, Student_ID = _studentId, Status = status });
        await db.SaveChangesAsync();
        return job.Job_ID;
    }

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true,
    });

    private static async Task<string> GetTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var input = TokenInput.Match(html);
        Assert.That(input.Success, Is.True, $"No antiforgery token on {url}");
        return WebUtility.HtmlDecode(ValueAttr.Match(input.Value).Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string formUrl, string postUrl, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await GetTokenAsync(client, formUrl);
        return await client.PostAsync(postUrl, new FormUrlEncodedContent(
            fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token))));
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = NewClient();
        var res = await PostFormAsync(client, "/Account/Login", "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = Password,
        });
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        return client;
    }

    // The <li> of the applicant list (employer) or tracker (student) row that holds the given text.
    private static string RowFor(string html, string rowClass, string marker)
    {
        var cls = rowClass == "trk__row" ? "(?:trk__row|ap-row)" : rowClass; // the student applications page uses ap-row, the dashboard tracker trk__row
        foreach (Match m in Regex.Matches(html, $"<li class=\"{cls}\"[\\s\\S]*?</li>(?=\\s*(?:<li class=\"{cls}\"|</ul>))"))
        {
            if (m.Value.Contains(marker)) return m.Value;
        }
        Assert.Fail($"No {rowClass} row containing '{marker}'");
        return string.Empty;
    }

    [Test]
    public async Task FR06_AC3_PendingRowShowsShortlistAndDecline_ShortlistedRowShowsHireAndDecline()
    {
        var jobId = await AddApplicationAsync("Synthetic barista", "Pending");
        var employer = await LoginAsync(EmployerEmail);

        var html = await employer.GetStringAsync($"/Employer/Applicants/{jobId}");
        var row = RowFor(html, "ap", "Synthetic Student");
        Assert.That(row, Does.Contain("value=\"Shortlisted\""));
        Assert.That(row, Does.Contain(">Shortlist</button>"));
        Assert.That(row, Does.Contain(">Decline</button>"));
        Assert.That(row, Does.Not.Contain(">Hire</button>"));
        // FSD §7.2: the employer sees the student's name, college, year level and skills
        Assert.That(row, Does.Contain("CCIS"));
        Assert.That(row, Does.Contain("3rd Year"));
        Assert.That(row, Does.Contain("Skills:"));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var app = await db.JobApplications.SingleAsync(a => a.Job_ID == jobId);
            app.Status = "Shortlisted";
            await db.SaveChangesAsync();
        }

        html = await employer.GetStringAsync($"/Employer/Applicants/{jobId}");
        row = RowFor(html, "ap", "Synthetic Student");
        Assert.That(row, Does.Contain(">Hire</button>"));
        Assert.That(row, Does.Contain(">Decline</button>"));
        Assert.That(row, Does.Not.Contain(">Shortlist</button>"));
    }

    [TestCase("Hired")]
    [TestCase("Declined")]
    [TestCase("Withdrawn")]
    public async Task FR06_AC5_FinalStatusRow_ShowsNoActionButtons(string status)
    {
        var jobId = await AddApplicationAsync($"Synthetic {status} job", status);

        var employerHtml = await (await LoginAsync(EmployerEmail)).GetStringAsync($"/Employer/Applicants/{jobId}");
        var employerRow = RowFor(employerHtml, "ap", "Synthetic Student");
        Assert.That(employerRow, Does.Contain($">{status}</span>"));
        Assert.That(employerRow, Does.Not.Contain("<button"));

        var studentHtml = await (await LoginAsync(StudentEmail)).GetStringAsync("/Student/Applications");
        var studentRow = RowFor(studentHtml, "trk__row", $"Synthetic {status} job");
        Assert.That(studentRow, Does.Not.Contain("<button"));
    }

    [Test]
    public async Task FR06_AC4_PendingRowInTracker_ShowsWithdraw()
    {
        await AddApplicationAsync("Synthetic pending job", "Pending");
        var student = await LoginAsync(StudentEmail);

        foreach (var url in new[] { "/Student/Applications", "/Student/Dashboard" })
        {
            var row = RowFor(await student.GetStringAsync(url), "trk__row", "Synthetic pending job");
            Assert.That(row, Does.Contain(">Withdraw</button>"));
            Assert.That(row, Does.Contain("Synthetic Cafe"));
        }
    }

    [Test]
    public async Task FR06_AC6_EmployerChangesStatus_StudentTrackerShowsItAfterRefresh()
    {
        var jobId = await AddApplicationAsync("Synthetic cashier", "Pending");
        var student = await LoginAsync(StudentEmail);
        var before = RowFor(await student.GetStringAsync("/Student/Applications"), "trk__row", "Synthetic cashier");
        Assert.That(before, Does.Contain("Pending</span>"));

        int applicationId;
        using (var scope = _factory.Services.CreateScope())
        {
            applicationId = (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
                .JobApplications.SingleAsync(a => a.Job_ID == jobId)).Application_ID;
        }

        var employer = await LoginAsync(EmployerEmail);
        var res = await PostFormAsync(employer, $"/Employer/Applicants/{jobId}",
            $"/Employer/UpdateApplicationStatus/{applicationId}",
            new Dictionary<string, string> { ["status"] = "Shortlisted" });
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));

        foreach (var url in new[] { "/Student/Applications", "/Student/Dashboard" })
        {
            var after = RowFor(await student.GetStringAsync(url), "trk__row", "Synthetic cashier");
            Assert.That(after, Does.Contain("Shortlisted</span>"));
            Assert.That(after, Does.Not.Contain("<button"));
        }
    }
}
