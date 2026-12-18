using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SWorki.Web.Controllers;
using SWorki.Web.Data;
using SWorki.Web.Models;
using System.Collections;
using System.Security.Claims;

namespace SWorki.Tests;

// BE-S3-01 / FSD §5 & §8.2: synthetic demo seed data with opt-in DemoSeed:Enabled switch.
// xUnit made a new instance per test; keep that so each test gets its own factory and database.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class BeS301DemoSeedTests
{
    private const string SyntheticAdminPassword = "Synthetic-Test-Pw-1!";
    private const string SyntheticDemoPassword = "Synthetic-Demo-Pw-1!";

    private readonly WebApplicationFactory<Program> _factory;

    public BeS301DemoSeedTests()
    {
        var csb = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION")
            ?? @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;MultipleActiveResultSets=true")
        {
            InitialCatalog = $"SWorkiDemoTests_{Guid.NewGuid():N}",
        };

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:DefaultConnection", csb.ConnectionString);
            b.UseSetting("AdminSettings:Password", SyntheticAdminPassword);
        });
    }

    [SetUp]
    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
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

    private async Task SeedWithConfigAsync(bool demoEnabled, string? demoPassword)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var baseConfig = sp.GetRequiredService<IConfiguration>();

        var overrides = new Dictionary<string, string?>
        {
            ["AdminSettings:Password"] = SyntheticAdminPassword,
            ["DemoSeed:Enabled"] = demoEnabled ? "true" : "false",
        };
        if (demoPassword is not null)
        {
            overrides["DemoSeed:Password"] = demoPassword;
        }

        var config = new ConfigurationBuilder()
            .AddConfiguration(baseConfig)
            .AddInMemoryCollection(overrides)
            .Build();

        await DbInitializer.InitializeAsync(
            sp.GetRequiredService<ApplicationDbContext>(),
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            config,
            sp.GetRequiredService<ILogger<BeS301DemoSeedTests>>());
    }

    [Test]
    public async Task S3_DemoSeedEnabled_SeedsIdempotentlyAndMatchesShowsShownAndHidesConflict()
    {
        await SeedWithConfigAsync(demoEnabled: true, demoPassword: SyntheticDemoPassword);
        await SeedWithConfigAsync(demoEnabled: true, demoPassword: SyntheticDemoPassword);

        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

        var allUsers = await db.Users.ToListAsync();
        var demoUsers = allUsers
            .Where(u => u.Email != null && u.Email.Contains("@demo.", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.That(demoUsers.Count, Is.EqualTo(4));

        var allJobs = await db.JobListings.ToListAsync();
        var demoJobs = allJobs
            .Where(j => j.Title.StartsWith("Demo ", StringComparison.Ordinal))
            .ToList();
        Assert.That(demoJobs.Count, Is.EqualTo(4));

        var student1User = await userManager.FindByEmailAsync("demo.student1@demo.sworki.test");
        Assert.That(student1User, Is.Not.Null);

        var controller = ActivatorUtilities.CreateInstance<StudentController>(sp);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, student1User!.Id),
                    new Claim(ClaimTypes.Role, "Student")
                ], "TestAuth"))
            }
        };

        var result = await controller.Matches();
        Assert.That(result, Is.TypeOf<ViewResult>());
        var viewResult = (ViewResult)result;
        Assert.That(viewResult.Model, Is.InstanceOf<IEnumerable>());
        var items = (IEnumerable)viewResult.Model!;

        var titles = new List<string>();
        foreach (var item in items)
        {
            if (item is null) continue;
            var titleProp = item.GetType().GetProperty("Title");
            if (titleProp?.GetValue(item) is string title)
            {
                titles.Add(title);
            }
        }

        Assert.That(titles, Does.Contain("Demo Remote Support Shift"));
        Assert.That(titles, Does.Contain("Demo Remote Data Assistant"));
        Assert.That(titles, Does.Not.Contain("Demo Onsite Desk Conflict"));
    }

    [Test]
    public async Task S3_DemoSeedDisabled_CreatesNoDemoRows()
    {
        await SeedWithConfigAsync(demoEnabled: false, demoPassword: null);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var allUsers = await db.Users.ToListAsync();
        var demoUsers = allUsers
            .Where(u => u.Email != null && u.Email.Contains("@demo.", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var allJobs = await db.JobListings.ToListAsync();
        var demoJobs = allJobs
            .Where(j => j.Title.StartsWith("Demo ", StringComparison.Ordinal))
            .ToList();

        Assert.That(demoUsers, Is.Empty);
        Assert.That(demoJobs, Is.Empty);
    }

    [Test]
    public async Task S3_DemoSeedEnabledWithoutPassword_Throws()
    {
        await Assert.ThatAsync(() =>
            SeedWithConfigAsync(demoEnabled: true, demoPassword: null), Throws.TypeOf<InvalidOperationException>());
    }
}