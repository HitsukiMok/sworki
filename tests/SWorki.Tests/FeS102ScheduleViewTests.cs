using System.Diagnostics;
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

// FE-S1-02: Student schedule & work preferences view, FullCalendar setup, overlap message, free time, and responsive viewport meta.
public sealed class FeS102ScheduleViewTests : IAsyncLifetime
{
    private const string SyntheticAdminPassword = "Synthetic-Test-Pw-1!";
    private const string Password = "Synthetic-Pw-123!";
    private const string StudentEmail = "synthetic.fe102.student@iskolarngbayan.pup.edu.ph";

    private static readonly Regex TokenInput = new("<input[^>]*name=\"__RequestVerificationToken\"[^>]*>", RegexOptions.IgnoreCase);
    private static readonly Regex ValueAttr = new("value=\"([^\"]+)\"", RegexOptions.IgnoreCase);

    private readonly WebApplicationFactory<Program> _factory;

    public FeS102ScheduleViewTests()
    {
        var csb = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION")
            ?? @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;MultipleActiveResultSets=true")
        {
            InitialCatalog = $"SWorkiFe102Tests_{Guid.NewGuid():N}",
        };

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:DefaultConnection", csb.ConnectionString);
            b.UseSetting("AdminSettings:Password", SyntheticAdminPassword);
            b.UseSetting("https_port", "443");
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        await sp.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        await DbInitializer.InitializeAsync(
            sp.GetRequiredService<ApplicationDbContext>(),
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<ILogger<FeS102ScheduleViewTests>>());
    }

    public async Task DisposeAsync()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
        }
        await _factory.DisposeAsync();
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
        Assert.True(input.Success, $"No antiforgery token on {url}");
        return ValueAttr.Match(input.Value).Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string tokenPageUrl,
        string postUrl,
        IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await GetTokenAsync(client, tokenPageUrl);
        return await client.PostAsync(postUrl, new FormUrlEncodedContent(
            fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token))));
    }

    private async Task<HttpClient> RegisterAndCompleteStudentProfileAsync(string email)
    {
        var client = NewClient();

        var reg = await PostFormAsync(client, "/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Juan Synthetic",
            ["Email"] = email,
            ["Password"] = Password,
            ["ConfirmPassword"] = Password,
            ["Role"] = "Student",
            ["Consent"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, reg.StatusCode);

        var prof = await PostFormAsync(client, "/Student/Profile", "/Student/Profile", new Dictionary<string, string>
        {
            ["StudentIdNumber"] = "2099-00102-SY-0",
            ["College"] = "College of Computer and Information Sciences",
            ["YearLevel"] = "2",
        });
        Assert.Equal(HttpStatusCode.Redirect, prof.StatusCode);
        Assert.Equal("/Schedule", prof.Headers.Location?.OriginalString);

        return client;
    }

    [Fact]
    public async Task FR03_AC2_Web_AddOverlappingClass_ShowsMessageAndLeavesGridUnchanged()
    {
        var client = await RegisterAndCompleteStudentProfileAsync(StudentEmail);

        var firstAdd = await PostFormAsync(client, "/Schedule", "/Schedule/AddClassBlock", new Dictionary<string, string>
        {
            ["CourseCode"] = "COMP 201",
            ["DayOfWeek"] = "Monday",
            ["StartTime"] = "09:00",
            ["EndTime"] = "11:00",
        });
        Assert.Equal(HttpStatusCode.Redirect, firstAdd.StatusCode);

        var overlapAdd = await PostFormAsync(client, "/Schedule", "/Schedule/AddClassBlock", new Dictionary<string, string>
        {
            ["CourseCode"] = "MATH 202",
            ["DayOfWeek"] = "Monday",
            ["StartTime"] = "10:00",
            ["EndTime"] = "12:00",
        });
        Assert.Equal(HttpStatusCode.Redirect, overlapAdd.StatusCode);

        var scheduleHtml = await client.GetStringAsync("/Schedule");
        Assert.Contains("Class overlaps with COMP 201 on Monday.", scheduleHtml);
        Assert.Contains("COMP 201", scheduleHtml);
        Assert.DoesNotContain("MATH 202", scheduleHtml);
    }

    [Fact]
    public async Task FR03_AC4_WithClassesAndPreferencesSaved_CalendarShowsClassesFreeTimeAndMatchedJobsLink()
    {
        var client = await RegisterAndCompleteStudentProfileAsync("synthetic.fe102.ac4@iskolarngbayan.pup.edu.ph");

        var addRes = await PostFormAsync(client, "/Schedule", "/Schedule/AddClassBlock", new Dictionary<string, string>
        {
            ["CourseCode"] = "INTE 301",
            ["DayOfWeek"] = "Wednesday",
            ["StartTime"] = "10:00",
            ["EndTime"] = "12:00",
        });
        Assert.Equal(HttpStatusCode.Redirect, addRes.StatusCode);

        var prefRes = await PostFormAsync(client, "/Schedule", "/Schedule/SavePreferences", new Dictionary<string, string>
        {
            ["earliestWorkTime"] = "08:00",
            ["latestWorkTime"] = "17:00",
            ["travelBufferMinutes"] = "30",
            ["maxHoursPerWeek"] = "20",
            ["locationPreference"] = "Remote",
        });
        Assert.Equal(HttpStatusCode.Redirect, prefRes.StatusCode);

        var html = await client.GetStringAsync("/Schedule");
        Assert.Contains("fullcalendar", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("hiddenDays: [0]", html);
        Assert.Contains("INTE 301", html);
        Assert.Contains("Free time", html);
        Assert.Contains("08:00–09:30", html);
        Assert.Contains("12:30–17:00", html);
        Assert.Contains("/Student/MatchedJobs", html);
        Assert.Contains("Matched Jobs", html);
    }

    [Fact]
    public async Task NFR03_SixClassWeekPostsClassesAndRendersViewportMetaTag()
    {
        var stopwatch = Stopwatch.StartNew();
        var client = await RegisterAndCompleteStudentProfileAsync("synthetic.fe102.six@iskolarngbayan.pup.edu.ph");

        var weeklyClasses = new[]
        {
            ("COMP 101", "Monday", "08:00", "10:00"),
            ("MATH 101", "Tuesday", "09:00", "11:00"),
            ("PHYS 101", "Wednesday", "10:00", "12:00"),
            ("ENGL 101", "Thursday", "13:00", "15:00"),
            ("HIST 101", "Friday", "14:00", "16:00"),
            ("PE 101", "Saturday", "08:00", "10:00"),
        };

        foreach (var (code, day, start, end) in weeklyClasses)
        {
            var res = await PostFormAsync(client, "/Schedule", "/Schedule/AddClassBlock", new Dictionary<string, string>
            {
                ["CourseCode"] = code,
                ["DayOfWeek"] = day,
                ["StartTime"] = start,
                ["EndTime"] = end,
            });
            Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        }

        var html = await client.GetStringAsync("/Schedule");
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < TimeSpan.FromMinutes(5));
        Assert.Contains("width=device-width, initial-scale=1.0", html);
        foreach (var (code, _, _, _) in weeklyClasses)
        {
            Assert.Contains(code, html);
        }
    }
}