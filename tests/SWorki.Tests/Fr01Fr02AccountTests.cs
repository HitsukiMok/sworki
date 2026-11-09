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

// FR-01, FR-02, NFR-02, NFR-05 (BE-S1-02): sign-up, login, lockout, onboarding and role checks over HTTP.
// Same throwaway-database pattern as Fr02SeedTests. All data is synthetic.
public sealed class Fr01Fr02AccountTests : IAsyncLifetime
{
    private const string SyntheticAdminPassword = "Synthetic-Test-Pw-1!"; // test-only
    private const string Password = "Synthetic-Pw-123!";
    private const string StudentEmail = "synthetic.student1@iskolarngbayan.pup.edu.ph";
    private const string EmployerEmail = "synthetic.employer@example.com";

    private static readonly Regex TokenInput = new("<input[^>]*name=\"__RequestVerificationToken\"[^>]*>", RegexOptions.IgnoreCase);
    private static readonly Regex ValueAttr = new("value=\"([^\"]+)\"", RegexOptions.IgnoreCase);

    private readonly WebApplicationFactory<Program> _factory;

    public Fr01Fr02AccountTests()
    {
        var csb = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION")
            ?? @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;MultipleActiveResultSets=true")
        {
            InitialCatalog = $"SWorkiTests_{Guid.NewGuid():N}",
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
            sp.GetRequiredService<ILogger<Fr01Fr02AccountTests>>());
    }

    public async Task DisposeAsync()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
        }
        await _factory.DisposeAsync();
    }

    // ---------- helpers ----------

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

    private static Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, IEnumerable<KeyValuePair<string, string>> fields, string token)
        => client.PostAsync(url, new FormUrlEncodedContent(
            fields.Append(new KeyValuePair<string, string>("__RequestVerificationToken", token))));

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, IEnumerable<KeyValuePair<string, string>> fields)
        => await PostFormAsync(client, url, fields, await GetTokenAsync(client, url));

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string fullName, string email, string password, string role, bool consent)
    {
        var fields = new Dictionary<string, string>
        {
            ["FullName"] = fullName,
            ["Email"] = email,
            ["Password"] = password,
            ["ConfirmPassword"] = password,
            ["Role"] = role,
        };
        if (consent) fields["Consent"] = "true";
        return PostFormAsync(client, "/Account/Register", fields);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
        => PostFormAsync(client, "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
        });

    private async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider);
    }

    private Task<int> UserCountAsync() =>
        WithScopeAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().Users.CountAsync());

    private Task<ApplicationUser?> FindUserAsync(string email) =>
        WithScopeAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email));

    private static void AssertRedirect(HttpResponseMessage res, string location)
    {
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Equal(location, res.Headers.Location?.OriginalString);
    }

    // ---------- FR-01 ----------

    [Fact]
    public async Task FR01_AC1_StudentWithApprovedDomain_SignsUpAndLogsIn_SeesStudentDashboard()
    {
        var signup = NewClient();
        AssertRedirect(await RegisterAsync(signup, "Juan Synthetic", StudentEmail, Password, "Student", true), "/Student/Profile");
        AssertRedirect(await PostFormAsync(signup, "/Student/Profile", new Dictionary<string, string>
        {
            ["StudentIdNumber"] = "2099-00001-SY-0",
            ["College"] = "College of Synthetic Studies",
            ["YearLevel"] = "3",
        }), "/Schedule");

        var client = NewClient();
        AssertRedirect(await LoginAsync(client, StudentEmail, Password), "/Student/Dashboard");

        var dash = await client.GetAsync("/Student/Dashboard");
        Assert.Equal(HttpStatusCode.OK, dash.StatusCode);
        Assert.Contains("Student dashboard", await dash.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FR01_AC2_Employer_SignsUpAndLogsIn_SeesEmployerDashboard()
    {
        var signup = NewClient();
        AssertRedirect(await RegisterAsync(signup, "Maria Synthetic", EmployerEmail, Password, "Employer", true), "/Employer/Profile");
        AssertRedirect(await PostFormAsync(signup, "/Employer/Profile", new Dictionary<string, string>
        {
            ["CompanyName"] = "Synthetic Cafe Co.",
            ["BusinessType"] = "Food Service",
            ["ContactNumber"] = "09000000000",
            ["BusinessAddress"] = "1 Synthetic St., Example City",
        }), "/Employer/Dashboard");

        var client = NewClient();
        AssertRedirect(await LoginAsync(client, EmployerEmail, Password), "/Employer/Dashboard");

        var dash = await client.GetAsync("/Employer/Dashboard");
        Assert.Equal(HttpStatusCode.OK, dash.StatusCode);
        Assert.Contains("Employer dashboard", await dash.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("synthetic.student1@gmail.com")]
    [InlineData("synthetic.student1@evil.iskolarngbayan.pup.edu.ph")]
    [InlineData("synthetic.student1@iskolarngbayan.pup.edu.ph.evil.com")]
    [InlineData("synthetic.student1@notiskolarngbayan.pup.edu.ph")]
    public async Task FR01_AC3_StudentEmailOutsideApprovedDomains_IsRefused(string email)
    {
        var res = await RegisterAsync(NewClient(), "Juan Synthetic", email, Password, "Student", true);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("Students must sign up with an approved school email.", await res.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync(email));
    }

    [Theory]
    [InlineData("Student", StudentEmail, "/Student/Profile")]
    [InlineData("Employer", EmployerEmail, "/Employer/Profile")]
    public async Task FR02_AC2_AC3_LoginBeforeProfileIsComplete_SendsUserToProfile(string role, string email, string profile)
    {
        AssertRedirect(await RegisterAsync(NewClient(), "Synthetic User", email, Password, role, true), profile);

        AssertRedirect(await LoginAsync(NewClient(), email, Password), profile);
    }

    [Fact]
    public async Task FR01_AC3_EmailAlreadyInUse_IsRefused()
    {
        AssertRedirect(await RegisterAsync(NewClient(), "Juan Synthetic", StudentEmail, Password, "Student", true), "/Student/Profile");

        var res = await RegisterAsync(NewClient(), "Juan Synthetic Two", StudentEmail, Password, "Student", true);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var count = await WithScopeAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>()
            .Users.CountAsync(u => u.Email == StudentEmail));
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task FR01_AC3_WrongPassword_ShowsError()
    {
        AssertRedirect(await RegisterAsync(NewClient(), "Juan Synthetic", StudentEmail, Password, "Student", true), "/Student/Profile");

        var res = await LoginAsync(NewClient(), StudentEmail, "Wrong-Synthetic-Pw-9!");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("Invalid email or password.", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FR01_AC4_FiveFailedLogins_LocksAccountForFiveMinutes()
    {
        AssertRedirect(await RegisterAsync(NewClient(), "Juan Synthetic", StudentEmail, Password, "Student", true), "/Student/Profile");

        var client = NewClient();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(client, StudentEmail, "Wrong-Synthetic-Pw-9!");
        }

        var res = await LoginAsync(client, StudentEmail, Password); // correct password, still locked
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("locked", await res.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        await WithScopeAsync<bool>(async sp =>
        {
            var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await um.FindByEmailAsync(StudentEmail);
            Assert.NotNull(user);
            Assert.True(await um.IsLockedOutAsync(user));
            var end = await um.GetLockoutEndDateAsync(user);
            Assert.NotNull(end);
            var remaining = end.Value - DateTimeOffset.UtcNow;
            Assert.InRange(remaining, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(6));
            return true;
        });
    }

    // ---------- FR-02 / NFR-05 ----------

    [Fact]
    public async Task FR02_AC1_SignUpWithAdminRole_IsRefused()
    {
        const string email = "synthetic.wannabe.admin@example.com";
        var adminsBefore = await WithScopeAsync(async sp =>
            (await sp.GetRequiredService<UserManager<ApplicationUser>>().GetUsersInRoleAsync("Admin")).Count);

        var res = await RegisterAsync(NewClient(), "Admin Synthetic", email, Password, "Admin", true);

        Assert.NotEqual(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Null(await FindUserAsync(email));
        var adminsAfter = await WithScopeAsync(async sp =>
            (await sp.GetRequiredService<UserManager<ApplicationUser>>().GetUsersInRoleAsync("Admin")).Count);
        Assert.Equal(adminsBefore, adminsAfter);
    }

    [Theory]
    [InlineData("Student", StudentEmail, "/Student/Profile")]
    [InlineData("Employer", EmployerEmail, "/Employer/Profile")]
    public async Task FR02_AC1_SignUpWithStudentOrEmployer_IsAccepted(string role, string email, string location)
    {
        AssertRedirect(await RegisterAsync(NewClient(), "Juan Synthetic", email, Password, role, true), location);

        var inRole = await WithScopeAsync(async sp =>
        {
            var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await um.FindByEmailAsync(email);
            return user is not null && await um.IsInRoleAsync(user, role);
        });
        Assert.True(inRole);
    }

    [Fact]
    public async Task NFR05_SignUpWithoutConsent_IsRefused()
    {
        var before = await UserCountAsync();

        var res = await RegisterAsync(NewClient(), "Juan Synthetic", StudentEmail, Password, "Student", consent: false);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Null(await FindUserAsync(StudentEmail));
        Assert.Equal(before, await UserCountAsync());
    }

    [Fact]
    public async Task FR02_AC2_CompleteStudentProfile_SavesFieldsAndRedirectsToSchedule()
    {
        var skillIds = await WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var a = new SkillTags { Name = "Customer Service" };
            var b = new SkillTags { Name = "Data Entry" };
            db.SkillTags.AddRange(a, b);
            await db.SaveChangesAsync();
            return new[] { a.Skill_ID, b.Skill_ID };
        });

        var client = NewClient();
        AssertRedirect(await RegisterAsync(client, "Juan Synthetic", StudentEmail, Password, "Student", true), "/Student/Profile");

        var fields = new List<KeyValuePair<string, string>>
        {
            new("StudentIdNumber", "2099-00001-SY-0"),
            new("College", "College of Synthetic Studies"),
            new("YearLevel", "3"),
        };
        fields.AddRange(skillIds.Select(id => new KeyValuePair<string, string>("SkillIds", id.ToString())));

        AssertRedirect(await PostFormAsync(client, "/Student/Profile", fields), "/Schedule");

        await WithScopeAsync<bool>(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await um.FindByEmailAsync(StudentEmail);
            Assert.NotNull(user);
            Assert.True(await um.IsInRoleAsync(user, "Student"));

            var profile = await db.StudentProfiles.SingleAsync(p => p.UserId == user.Id);
            Assert.Equal("2099-00001-SY-0", profile.Student_ID_Number);
            Assert.Equal("College of Synthetic Studies", profile.College);
            Assert.Equal("3", profile.Year_Level);

            var saved = await db.StudentSkills.Where(s => s.Student_ID == profile.StudentId)
                .Select(s => s.Skill_ID).OrderBy(id => id).ToListAsync();
            Assert.Equal(skillIds.OrderBy(id => id), saved);
            return true;
        });
    }

    [Fact]
    public async Task FR02_AC3_CompleteEmployerProfile_SavesFieldsWithEmployerRole()
    {
        var client = NewClient();
        AssertRedirect(await RegisterAsync(client, "Maria Synthetic", EmployerEmail, Password, "Employer", true), "/Employer/Profile");

        AssertRedirect(await PostFormAsync(client, "/Employer/Profile", new Dictionary<string, string>
        {
            ["CompanyName"] = "Synthetic Cafe Co.",
            ["BusinessType"] = "Food Service",
            ["ContactNumber"] = "09000000000",
            ["BusinessAddress"] = "1 Synthetic St., Example City",
        }), "/Employer/Dashboard");

        await WithScopeAsync<bool>(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await um.FindByEmailAsync(EmployerEmail);
            Assert.NotNull(user);
            Assert.True(await um.IsInRoleAsync(user, "Employer"));

            var profile = await db.EmployerProfiles.SingleAsync(p => p.UserId == user.Id);
            Assert.Equal("Synthetic Cafe Co.", profile.Company_Name);
            Assert.Equal("Food Service", profile.Business_Type);
            Assert.Equal("09000000000", profile.Contact_Number);
            Assert.Equal("1 Synthetic St., Example City", profile.Business_Address);
            return true;
        });
    }

    [Fact]
    public async Task FR02_AC5_StudentPostsEmployerProfile_Returns403AndNothingChanges()
    {
        var client = NewClient();
        AssertRedirect(await RegisterAsync(client, "Juan Synthetic", StudentEmail, Password, "Student", true), "/Student/Profile");
        var token = await GetTokenAsync(client, "/Student/Profile"); // valid token for this user
        var before = await WithScopeAsync(sp => sp.GetRequiredService<ApplicationDbContext>().EmployerProfiles.CountAsync());

        var res = await PostFormAsync(client, "/Employer/Profile", new Dictionary<string, string>
        {
            ["CompanyName"] = "Synthetic Intruder Co.",
            ["BusinessType"] = "Retail",
            ["ContactNumber"] = "09000000001",
            ["BusinessAddress"] = "2 Synthetic St., Example City",
        }, token);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal(before, await WithScopeAsync(sp => sp.GetRequiredService<ApplicationDbContext>().EmployerProfiles.CountAsync()));
    }

    [Fact]
    public async Task FR02_AC5_EmployerRequestsStudentDashboard_Returns403()
    {
        var client = NewClient();
        AssertRedirect(await RegisterAsync(client, "Maria Synthetic", EmployerEmail, Password, "Employer", true), "/Employer/Profile");

        var res = await client.GetAsync("/Student/Dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    // ---------- NFR-02 ----------

    [Fact]
    public async Task NFR02_AnonymousRequestsStudentDashboard_RedirectsToLogin()
    {
        var res = await NewClient().GetAsync("/Student/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        var location = res.Headers.Location;
        Assert.NotNull(location);
        var path = location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
        Assert.StartsWith("/Account/Login", path);
    }

    [Fact]
    public async Task NFR02_DefaultIdentityRegisterPage_IsNotServed()
    {
        var res = await NewClient().GetAsync("/Identity/Account/Register");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
