# SWorki: Working Student Job Matcher

SWorki is a web application that matches working students with part-time jobs whose shifts do not conflict with their class schedules. Students enter their weekly class schedule, employers post jobs broken into individual shifts, and the system lists only the jobs a student can attend without missing class, ranked by how well they fit. The group proposes it so that students can earn an income without having to choose between work and class.

## Setup

You need:
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server LocalDB (it comes with Visual Studio's "ASP.NET and web development" workload, or as a standalone install)
- The EF Core CLI: `dotnet tool install --global dotnet-ef`

Steps (run from the repository root):

1. Clone the repository and restore packages:
   ```sh
   git clone https://github.com/HitsukiMok/sworki.git
   cd sworki
   dotnet restore SWorki.slnx
   ```
2. Store the development connection string in user-secrets. Connection strings are never committed (see AGENTS.md):
   ```sh
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\mssqllocaldb;Database=SWorki;Trusted_Connection=True;MultipleActiveResultSets=true" --project src/SWorki.Web
   ```
   Also set a password for the seeded Admin account (`admin@sworki.local`). Pick your own; the app will not start without it:
   ```sh
   dotnet user-secrets set "AdminSettings:Password" "<your-dev-admin-password>" --project src/SWorki.Web
   ```
   If you created the database before this change, drop it once first: `dotnet ef database drop --project src/SWorki.Web`.
3. Create the database:
   ```sh
   dotnet ef database update --project src/SWorki.Web
   ```
4. Run the app, then open the https URL that appears in the console:
   ```sh
   dotnet run --project src/SWorki.Web --launch-profile https
   ```
5. Run the tests:
   ```sh
   dotnet test SWorki.slnx
   ```
   The database tests create and drop their own throwaway LocalDB databases (`SWorkiTests_<guid>`). Set `SWORKI_TEST_CONNECTION` to point them at another SQL Server.

## Branches

- `dev`: the default branch and the preview environment. Branch from it as `feat/<TASK-ID>-short-name`, then open your PR back into `dev`.
- `main`: production. The project manager promotes `dev` to `main` with a release PR.

See AGENTS.md for the full workflow.

## Layout

- `src/SWorki.Web`: the ASP.NET Core MVC app (Razor views, Bootstrap 5, Identity, EF Core)
- `tests/SWorki.Tests`: the xUnit tests
- `docs/`: the FSD and the workplan
