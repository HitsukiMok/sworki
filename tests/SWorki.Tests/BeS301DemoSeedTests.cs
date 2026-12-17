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
public sealed class BeS301DemoSeedTests : IAsyncLifetime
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

    public async Task InitializeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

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

    [Fact]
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
        Assert.Equal(4, demoUsers.Count);

        var allJobs = await db.JobListings.ToListAsync();
        var demoJobs = allJobs
            .Where(j => j.Title.StartsWith("Demo ", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(4, demoJobs.Count);

        var student1User = await userManager.FindByEmailAsync("demo.student1@demo.sworki.test");
        Assert.NotNull(student1User);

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
        var viewResult = Assert.IsType<ViewResult>(result);
        var items = Assert.IsType<IEnumerable>(viewResult.Model, exactMatch: false);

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

        Assert.Contains("Demo Remote Support Shift", titles);
        Assert.Contains("Demo Remote Data Assistant", titles);
        Assert.DoesNotContain("Demo Onsite Desk Conflict", titles);
    }

    [Fact]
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

        Assert.Empty(demoUsers);
        Assert.Empty(demoJobs);
    }

    [Fact]
    public async Task S3_DemoSeedEnabledWithoutPassword_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SeedWithConfigAsync(demoEnabled: true, demoPassword: null));
    }
}