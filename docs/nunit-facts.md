# SWorki NUnit test facts (verified 2026-12-19)

Branch `chore/nunit-migration` (from `dev` at ede433a). Everything below was checked in that branch.

## Framework and packages
`tests/SWorki.Tests/SWorki.Tests.csproj`, target `net10.0`, `<Using Include="NUnit.Framework" />`.
Output of `dotnet list tests/SWorki.Tests/SWorki.Tests.csproj package`:

| Package | Version |
|---|---|
| NUnit | 5.0.0 |
| NUnit3TestAdapter | 6.4.0 |
| NUnit.Analyzers | 4.16.0 |
| Microsoft.NET.Test.Sdk | 17.14.1 |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.11 |
| coverlet.collector | 6.0.4 |

Replaced: xunit 2.9.3 and xunit.runner.visualstudio 3.1.4.

## Size
- Test project: `tests/SWorki.Tests` (references `src/SWorki.Web`).
- 12 test files, 12 test classes, 104 tests: 90 `[Test]` methods plus 5 parameterized methods with 14 `[TestCase]` rows.
- Same 104 tests as before the port (same method names and cases).

## Test classes
| Class (file) | Tests | IDs in test names |
|---|---|---|
| BeS103ScheduleTests | 9 | FR03-AC3; class block overlap and day validation |
| BeS104JobPostingTests | 15 | FR04-AC1 to AC5, FR04 edit rules |
| BeS201MatchingTests | 15 | T01 to T10, T11 (matcher), FR04-AC5, FR05-AC9, NFR01 (500 jobs under 3 s) |
| BeS202ApplicationTests | 13 | FR06-AC1 to AC6, NFR02, NFR05, T11 (Apply recheck) |
| BeS203AccountDeletionTests | 4 | NFR02, NFR05 (account deletion) |
| BeS301DemoSeedTests | 3 | S3 demo seed |
| FeS101AccountViewTests | 8 | FR01-AC3, FR01 login, FR02-AC1/AC2/AC5, S1 360px mobile viewport |
| FeS102ScheduleViewTests | 3 | FR03-AC2, FR03-AC4, NFR03 |
| FeS202ApplicationViewTests | 6 | FR06-AC3 to AC6 |
| Fr01Fr02AccountTests | 21 | FR01-AC1 to AC4, FR02-AC1 to AC5, NFR02, NFR05 |
| Fr02SeedTests | 5 | FR02-AC2, FR02-AC4, FR02 profile, S1 migration |
| Nfr02SecurityTests | 2 | NFR02 (HTTPS redirect, antiforgery token) |

Fixtures: classes that create a database use `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]` with `[SetUp]`/`[TearDown]`, so each test gets its own `WebApplicationFactory` and its own uniquely named database (deleted in tear-down). `Nfr02SecurityTests` uses `[OneTimeSetUp]`/`[OneTimeTearDown]` for one base factory per class. NUnit runs the tests one after another (no parallel attributes).

Database: the integration tests use SQL Server LocalDB `(localdb)\mssqllocaldb`, or the connection in the `SWORKI_TEST_CONNECTION` environment variable when it is set. All data is synthetic.

## Run from the command line
From the repo root:
```
dotnet test
```
Result on 2026-12-19:
```
Passed!  - Failed:     0, Passed:   104, Skipped:     0, Total:   104, Duration: 1 m 38 s - SWorki.Tests.dll (net10.0)
```
Before the port (xUnit), the same command gave:
```
Passed!  - Failed:     0, Passed:   104, Skipped:     0, Total:   104, Duration: 1 m 50 s - SWorki.Tests.dll (net10.0)
```
CI (`.github/workflows/ci.yml`) runs `dotnet test SWorki.slnx --no-build --configuration Release`; no change was needed.
The README filter for the FR-05 cases still works: `dotnet test SWorki.slnx --filter "FullyQualifiedName~.T0|FullyQualifiedName~.T1"` ran 12 tests, all passed.

## Run in Visual Studio Test Explorer
NUnit3TestAdapter is a package reference of the test project, so no extension is needed.
1. Open `SWorki.slnx` in Visual Studio.
2. Build the solution (Build > Build Solution).
3. Open Test > Test Explorer. The tests show under SWorki.Tests, grouped by class.
4. Click Run All Tests. LocalDB must be installed (it comes with the "ASP.NET and web development" workload).
(Not run in Visual Studio during the port; verified with `dotnet test`, which uses the same adapter.)

## Example: one ported test (Arrange-Act-Assert)
From `tests/SWorki.Tests/Nfr02SecurityTests.cs`:
```csharp
[Test]
public async Task NFR02_HttpRequest_RedirectsToHttps()
{
    // Arrange
    var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("http://localhost"),
        AllowAutoRedirect = false,
    });

    // Act
    var response = await client.GetAsync("/");

    // Assert
    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TemporaryRedirect));
    Assert.That(response.Headers.Location?.Scheme, Is.EqualTo("https"));
}
```
(The `// Arrange` / `// Act` / `// Assert` comments are added here for the reader; the code uses blank lines between the three parts.)

Before the port the two asserts were `Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);` and `Assert.Equal("https", response.Headers.Location?.Scheme);`.
