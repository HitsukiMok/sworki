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
public sealed class FeS101AccountViewTests : IAsyncLifetime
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
        Assert.True(input.Success, $"No antiforgery token on {url}");
        return ValueAttr.Match(input.Value).Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await GetTokenAsync(client, url);
        return await client.PostAsync(url, new FormUrlEncodedContent(
            fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token))));
    }

    [Fact]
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

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("Students must sign up with an approved school email.", html);
    }

    [Fact]
    public async Task FR01_Login_EmptySubmit_ShowsFieldErrors()
    {
        // BE-S1-02's field errors (Required) must show on the login view, not reload it silently.
        var res = await PostFormAsync(NewClient(), "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = "",
            ["Password"] = "",
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("The Email field is required.", html);
        Assert.Contains("The Password field is required.", html);
    }

    [Fact]
    public async Task FR02_AC1_RegisterForm_OffersOnlyStudentAndEmployerRoles()
    {
        var html = await NewClient().GetStringAsync("/Account/Register");

        Assert.Contains("value=\"Student\"", html);
        Assert.Contains("value=\"Employer\"", html);
        Assert.DoesNotContain("value=\"Admin\"", html);
    }

    [Fact]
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
        Assert.Equal(HttpStatusCode.Redirect, reg.StatusCode);
        Assert.Equal("/Student/Profile", reg.Headers.Location?.OriginalString);

        var prof = await PostFormAsync(client, "/Student/Profile", new Dictionary<string, string>
        {
            ["StudentIdNumber"] = "2099-00002-SY-0",
            ["College"] = "College of Synthetic Studies",
            ["YearLevel"] = "2",
        });
        Assert.Equal(HttpStatusCode.Redirect, prof.StatusCode);
        Assert.Equal("/Schedule", prof.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/Account/Register")]
    [InlineData("/Account/Login")]
    [InlineData("/Account/AccessDenied")]
    public async Task S1_360pxMobileViewport_AccountViewsRenderResponsiveMetaAndThemeClasses(string route)
    {
        var res = await NewClient().GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("width=device-width, initial-scale=1.0", html);
        if (html.Contains("<form"))
        {
            Assert.Contains("__RequestVerificationToken", html);
            Assert.Contains("sworki-btn-primary", html);
        }
    }

    [Fact]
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
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }
}
