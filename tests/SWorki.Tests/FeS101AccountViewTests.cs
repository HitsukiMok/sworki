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

// FE-S1-01: Razor views, role choices, profile redirect, 360px viewport setup, and role access checks.
// xUnit made a new instance per test; keep that so each test gets its own factory and database.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class FeS101AccountViewTests
{
    private const string SyntheticAdminPassword = "Synthetic-Test-Pw-1!";
    private const string Password = "Synthetic-Pw-123!";
    private const string StudentEmail = "synthetic.fe.student@iskolarngbayan.pup.edu.ph";
    private const string EmployerEmail = "synthetic.fe.employer@example.com";

    private static readonly Regex TokenInput = new("<input[^>]*name=\"__RequestVerificationToken\"[^>]*>", RegexOptions.IgnoreCase);
    private static readonly Regex ValueAttr = new("value=\"([^\"]+)\"", RegexOptions.IgnoreCase);

    private readonly WebApplicationFactory<Program> _factory;

    public FeS101AccountViewTests()
    {
        var csb = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION")
            ?? @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true")
        {
            InitialCatalog = $"SWorkiFeTests_{Guid.NewGuid():N}",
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
        await sp.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        await DbInitializer.InitializeAsync(
            sp.GetRequiredService<ApplicationDbContext>(),
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<ILogger<FeS101AccountViewTests>>());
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

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    private static async Task<string> GetTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var input = TokenInput.Match(html);
        Assert.That(input.Success, Is.True, $"No antiforgery token on {url}");
        return ValueAttr.Match(input.Value).Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await GetTokenAsync(client, url);
        return await client.PostAsync(url, new FormUrlEncodedContent(
            fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token))));
    }

    [Test]
    public async Task FR01_AC3_NonApprovedStudentEmail_ShowsErrorMessageOnRegisterForm()
    {
        var client = NewClient();
        var res = await PostFormAsync(client, "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Juan Synthetic",
            ["Email"] = "synthetic.student@gmail.com",
            ["Password"] = Password,
            ["ConfirmPassword"] = Password,
            ["Role"] = "Student",
            ["Consent"] = "true",
        });

        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await res.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("Students must sign up with an approved school email."));
    }

    [Test]
    public async Task FR01_Login_EmptySubmit_ShowsFieldErrors()
    {
        // BE-S1-02's field errors (Required) must show on the login view, not reload it silently.
        var res = await PostFormAsync(NewClient(), "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = "",
            ["Password"] = "",
        });

        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await res.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("The Email field is required."));
        Assert.That(html, Does.Contain("The Password field is required."));
    }

    [Test]
    public async Task FR02_AC1_RegisterForm_OffersOnlyStudentAndEmployerRoles()
    {
        var html = await NewClient().GetStringAsync("/Account/Register");

        Assert.That(html, Does.Contain("value=\"Student\""));
        Assert.That(html, Does.Contain("value=\"Employer\""));
        Assert.That(html, Does.Not.Contain("value=\"Admin\""));
    }

    [Test]
    public async Task FR02_AC2_SubmitStudentProfile_RedirectsToScheduleScreen()
    {
        var client = NewClient();
        var reg = await PostFormAsync(client, "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Juan Synthetic",
            ["Email"] = StudentEmail,
            ["Password"] = Password,
            ["ConfirmPassword"] = Password,
            ["Role"] = "Student",
            ["Consent"] = "true",
        });
        Assert.That(reg.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(reg.Headers.Location?.OriginalString, Is.EqualTo("/Student/Profile"));

        var prof = await PostFormAsync(client, "/Student/Profile", new Dictionary<string, string>
        {
            ["StudentIdNumber"] = "2099-00002-SY-0",
            ["College"] = "College of Synthetic Studies",
            ["YearLevel"] = "2",
        });
        Assert.That(prof.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(prof.Headers.Location?.OriginalString, Is.EqualTo("/Schedule"));
    }

    [TestCase("/Account/Register")]
    [TestCase("/Account/Login")]
    [TestCase("/Account/AccessDenied")]
    public async Task S1_360pxMobileViewport_AccountViewsRenderResponsiveMetaAndThemeClasses(string route)
    {
        var res = await NewClient().GetAsync(route);
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var html = await res.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("width=device-width, initial-scale=1.0"));
        if (html.Contains("<form"))
        {
            Assert.That(html, Does.Contain("__RequestVerificationToken"));
            Assert.That(html, Does.Contain("sworki-btn-primary"));
        }
    }

    [Test]
    public async Task FR02_AC5_EmployerAccessingStudentProfile_IsDenied()
    {
        var client = NewClient();
        await PostFormAsync(client, "/Account/Register", new Dictionary<string, string>
        {
            ["FullName"] = "Maria Synthetic",
            ["Email"] = EmployerEmail,
            ["Password"] = Password,
            ["ConfirmPassword"] = Password,
            ["Role"] = "Employer",
            ["Consent"] = "true",
        });

        var res = await client.GetAsync("/Student/Profile");
        Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }
}
