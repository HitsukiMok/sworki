using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SWorki.Tests;

// NFR-02: HTTPS only, and every POST form is protected by an antiforgery token.
public class Nfr02SecurityTests
{
    // One base factory per class (was an xUnit class fixture); each test gets its own configured copy.
    private WebApplicationFactory<Program> _baseFactory = null!;
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void CreateBaseFactory() => _baseFactory = new WebApplicationFactory<Program>();

    [OneTimeTearDown]
    public async Task DisposeBaseFactory() => await _baseFactory.DisposeAsync();

    [TearDown]
    public async Task DisposeFactory() => await _factory.DisposeAsync();

    [SetUp]
    public void ConfigureFactory()
    {
        _factory = _baseFactory.WithWebHostBuilder(b =>
        {
            // Placeholder only; these tests never open a database connection.
            b.UseEnvironment("Testing"); // skips the startup migrate + seed
            b.UseSetting("ConnectionStrings:DefaultConnection", "Server=(localdb)\\mssqllocaldb;Database=SWorkiTests;Trusted_Connection=True");
            b.UseSetting("https_port", "443");
        });
    }

    [Test]
    public async Task NFR02_HttpRequest_RedirectsToHttps()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false,
        });

        var response = await client.GetAsync("/");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TemporaryRedirect));
        Assert.That(response.Headers.Location?.Scheme, Is.EqualTo("https"));
    }

    [Test]
    public async Task NFR02_PostWithoutAntiforgeryToken_Returns400()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "synthetic.student@example.com",
            ["Password"] = "NotARealPassword1!",
        });
        var response = await client.PostAsync("/Account/Login", form);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
