# SideQuest: Working Student Job Matcher

SideQuest is a web application that matches working students with part-time jobs whose shifts do not conflict with their class schedules. Students enter their weekly class schedule, employers post jobs broken into individual shifts, and the system lists only the jobs a student can attend without missing class, ranked by how well they fit. The group proposes it so that students can earn an income without having to choose between work and class.

## Setup

You need:
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- SQL Server LocalDB (it comes with Visual Studio's "ASP.NET and web development" workload, or as a standalone install)
- The EF Core CLI: `dotnet tool install --global dotnet-ef`

Steps (run from the repository root):

1. Clone the repository and restore packages:
   ```sh
   git clone https://github.com/HitsukiMok/sidequest.git
   cd sidequest
   dotnet restore SideQuest.slnx
   ```
2. Store the development connection string in user-secrets. Connection strings are never committed (see AGENTS.md):
   ```sh
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\mssqllocaldb;Database=SideQuest;Trusted_Connection=True;MultipleActiveResultSets=true" --project src/SideQuest.Web
   ```
3. Create the database:
   ```sh
   dotnet ef database update --project src/SideQuest.Web
   ```
4. Run the app, then open the https URL that appears in the console:
   ```sh
   dotnet run --project src/SideQuest.Web --launch-profile https
   ```
5. Run the tests:
   ```sh
   dotnet test SideQuest.slnx
   ```

## Layout

- `src/SideQuest.Web`: the ASP.NET Core MVC app (Razor views, Bootstrap 5, Identity, EF Core)
- `tests/SideQuest.Tests`: the xUnit tests
- `docs/`: the FSD and the workplan
