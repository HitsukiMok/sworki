using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SWorki.Tests;

// NFR-02: HTTPS only, and every POST form is protected by an antiforgery token.
public class Nfr02SecurityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public Nfr02SecurityTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b =>
        {
            // Placeholder only; these tests never open a database connection.
            b.UseEnvironment("Testing"); // skips the startup migrate + seed
            b.UseSetting("ConnectionStrings:DefaultConnection", "Server=(localdb)\\mssqllocaldb;Database=SWorkiTests;Trusted_Connection=True");
            b.UseSetting("https_port", "443");
        });
    }

    [Fact]
    public async Task NFR02_HttpRequest_RedirectsToHttps()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false,
        });

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https", response.Headers.Location?.Scheme);
    }

    [Fact]
    public async Task NFR02_PostWithoutAntiforgeryToken_Returns400()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "synthetic.student@example.com",
            ["Input.Password"] = "NotARealPassword1!",
        });
        var response = await client.PostAsync("/Identity/Account/Login", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
