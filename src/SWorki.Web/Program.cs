using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
// An empty value (e.g. an App Service setting saved from an unset shell variable) must fail here with a clear message,
// not later inside SqlClient with "The ConnectionString property has not been initialized".
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'DefaultConnection' is missing or empty.");
}
// NFR-01: the free Azure SQL database pauses when idle and can take about a minute to wake.
// Retry transient errors (including "database is not currently available") instead of failing,
// so startup migrations and the first requests wait for the database rather than crash the app.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
    {
        sql.EnableRetryOnFailure(maxRetryCount: 10, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null);
        sql.CommandTimeout(60);
    }));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// AddIdentity (not AddDefaultIdentity) so the default Identity UI pages are not served;
// sign-up and login go through AccountController, which enforces the domain, role and consent rules (FR-01, FR-02, NFR-05).
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Email verification is FR-10 (a Should feature, after the MVP), so login works right after sign-up (FR-01-AC1).
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true; // FR-01: each email can belong to only one account
        // FR-01-AC4: lock the account for 5 minutes after 5 failed logins
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Lockout.AllowedForNewUsers = true;
        // AddDefaultIdentity set 128-char key columns; keep it so the model matches the InitialCreate migration (no schema change).
        options.Stores.MaxLengthForKeys = 128;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    // FR-02-AC5: a signed-in user without the required role gets 403, not a redirect
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
// NFR-02: every MVC POST must carry a valid antiforgery token.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services.Configure<MatchingOptions>(builder.Configuration.GetSection("Matching"));
builder.Services.AddScoped<MatchingService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// FR-02-AC4: apply migrations and run the seed on startup. Failures stop the app so it never runs without an Admin.
// The "Testing" environment skips this; tests that need a database migrate and seed it themselves.
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ApplicationDbContext>();
    await context.Database.MigrateAsync();
    await DbInitializer.InitializeAsync(
        context,
        services.GetRequiredService<UserManager<ApplicationUser>>(),
        services.GetRequiredService<RoleManager<IdentityRole>>(),
        services.GetRequiredService<IConfiguration>(),
        services.GetRequiredService<ILogger<Program>>());
}

app.Run();

// Lets WebApplicationFactory<Program> in SWorki.Tests start the app.
public partial class Program { }
