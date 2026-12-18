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

// FR-02-AC4 and the BE-S1-01 schema check (FSD §7.2), run against a real SQL Server database.
// Locally this uses LocalDB. CI sets SWORKI_TEST_CONNECTION to a SQL Server container.
// Each test creates its own database and drops it afterwards.
// xUnit made a new instance per test; keep that so each test gets its own factory and database.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Fr02SeedTests
{
    private const string SyntheticAdminPassword = "Synthetic-Test-Pw-1!"; // test-only, never used outside the throwaway test DB

    private readonly WebApplicationFactory<Program> _factory;

    public Fr02SeedTests()
    {
        var csb = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("SWORKI_TEST_CONNECTION")
            ?? @"Server=(localdb)\mssqllocaldb;Trusted_Connection=True;MultipleActiveResultSets=true")
        {
            InitialCatalog = $"SWorkiTests_{Guid.NewGuid():N}",
        };

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing"); // Program.cs skips its own migrate + seed in Testing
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

    private async Task SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        await DbInitializer.InitializeAsync(
            sp.GetRequiredService<ApplicationDbContext>(),
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<ILogger<Fr02SeedTests>>());
    }

    [Test]
    public async Task FR02_AC4_SeedOnEmptyDb_CreatesExactlyOneAdminAndActivePupDomain()
    {
        await SeedAsync();
        await SeedAsync(); // running the seed again must not add a second Admin or domain

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var admins = await userManager.GetUsersInRoleAsync("Admin");
        Assert.That(admins, Has.Exactly(1).Items);

        var domains = await db.ApprovedSchoolDomains.ToListAsync();
        Assert.That(domains, Has.Exactly(1).Items);
        var domain = domains.Single();
        Assert.That(domain.Domain, Is.EqualTo("iskolarngbayan.pup.edu.ph"));
        Assert.That(domain.IsActive, Is.True);
    }

    [Test]
    public async Task FR02_AC4_SeedWithoutAdminPassword_Throws()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var noPassword = new ConfigurationBuilder().Build();

        await Assert.ThatAsync(() => DbInitializer.InitializeAsync(
            sp.GetRequiredService<ApplicationDbContext>(),
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            noPassword,
            sp.GetRequiredService<ILogger<Fr02SeedTests>>()), Throws.TypeOf<InvalidOperationException>());
    }

    // FR-02-AC2: the student profile offers skill tags, so the seed creates a starter list once.
    [Test]
    public async Task FR02_AC2_Seed_CreatesSkillTagsOnce()
    {
        await SeedAsync();
        await SeedAsync(); // running the seed again must not duplicate tags

        using var scope = _factory.Services.CreateScope();
        var names = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .SkillTags.Select(s => s.Name).ToListAsync();

        Assert.That(names, Is.Not.Empty);
        Assert.That(names.Distinct().Count(), Is.EqualTo(names.Count));
    }

    // FR-02: each account has one matching profile record, so a second profile for the same user is refused.
    [Test]
    public async Task FR02_SecondProfileForSameUser_IsRefused()
    {
        await SeedAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = new ApplicationUser { UserName = "dup@example.test", Email = "dup@example.test" };
        await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user, SyntheticAdminPassword);

        db.EmployerProfiles.Add(new EmployerProfile { UserId = user.Id, Company_Name = "Synthetic Co" });
        await db.SaveChangesAsync();
        db.EmployerProfiles.Add(new EmployerProfile { UserId = user.Id, Company_Name = "Synthetic Co 2" });

        await Assert.ThatAsync(() => db.SaveChangesAsync(), Throws.TypeOf<DbUpdateException>());
    }

    // S1: `dotnet ef database update` on an empty database creates every §7.2 table with its listed fields.
    [Test]
    public async Task S1_MigrateOnEmptyDb_CreatesEverySection72TableAndField()
    {
        var expected = new Dictionary<string, string[]>
        {
            ["AspNetUsers"] = ["Id", "Full_Name", "Email", "Login_Email_Verified_At", "Personal_Email", "Personal_Email_Verified", "PasswordHash", "Is_Active", "Created_At"],
            ["StudentProfiles"] = ["Student_ID_Number", "College", "Year_Level", "Earliest_Work_Time", "Latest_Work_Time", "Travel_Buffer_Minutes", "Max_Hours_Per_Week", "Location_Preference", "Verification_Status", "CoR_File_URL"],
            ["ClassBlocks"] = ["Block_ID", "Student_ID", "Course_Code", "Day_Of_Week", "Start_Time", "End_Time"],
            ["EmployerProfiles"] = ["Employer_ID", "Company_Name", "Business_Type", "Contact_Number", "Business_Address"],
            ["SkillTags"] = ["Skill_ID", "Name"],
            ["StudentSkills"] = ["Student_ID", "Skill_ID"],
            ["JobSkills"] = ["Job_ID", "Skill_ID"],
            ["JobListings"] = ["Job_ID", "Employer_ID", "Title", "Description", "Hourly_Rate", "Work_Mode", "Address", "Openings", "Schedule_Type", "Min_Shifts", "Status", "Created_At"],
            ["JobShifts"] = ["Shift_ID", "Job_ID", "Day_Of_Week", "Start_Time", "End_Time"],
            ["JobApplications"] = ["Application_ID", "Job_ID", "Student_ID", "Status", "Applied_At", "Updated_At"],
            ["ApplicationShifts"] = ["Application_ID", "Shift_ID"],
            ["ApprovedSchoolDomains"] = ["Domain_ID", "School_Name", "Domain", "IsActive"],
        };

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var columns = await db.Database
            .SqlQueryRaw<string>("SELECT TABLE_NAME + '.' + COLUMN_NAME AS Value FROM INFORMATION_SCHEMA.COLUMNS")
            .ToListAsync();

        var missing = expected
            .SelectMany(t => t.Value.Select(c => $"{t.Key}.{c}"))
            .Where(tc => !columns.Contains(tc))
            .ToList();

        Assert.That(missing, Is.Empty);
    }
}
