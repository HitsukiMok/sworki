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

## Deployment (OP-S1-03)

The `deploy` job in `.github/workflows/ci.yml` runs after `build-test` passes: a merge to `dev` deploys the **preview** app, a merge to `main` deploys the **production** app. If a test fails, no deploy runs. Each app has its own Azure SQL database, and the app applies the EF Core migrations to it on startup; the job then checks the app answers over HTTPS.

The first request after the database has been idle is slow (up to about a minute), because the free Azure SQL tier pauses when unused (NFR-01).

### One-time Azure setup (project manager)

Run in [Azure Cloud Shell](https://shell.azure.com) on the Azure for Students subscription. App and server names must be globally unique; change the suffix if one is taken. Use a region your subscription allows.

```sh
RG=sworki-rg; LOC=southeastasia; SUFFIX=<your-suffix>
SQLPW='<a-strong-sql-admin-password>'   # keep it out of the repo
az group create -n $RG -l $LOC
az appservice plan create -g $RG -n sworki-plan --sku F1 --is-linux
az sql server create -g $RG -n sworki-sql-$SUFFIX -l $LOC -u sworkiadmin -p "$SQLPW"
az sql server firewall-rule create -g $RG -s sworki-sql-$SUFFIX -n AllowAzure --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
for ENV in preview prod; do
  az sql db create -g $RG -s sworki-sql-$SUFFIX -n sworki-$ENV --use-free-limit --free-limit-exhaustion-behavior AutoPause
  az webapp create -g $RG -p sworki-plan -n sworki-$ENV-$SUFFIX --runtime "DOTNETCORE:10.0" --https-only true
  az webapp config connection-string set -g $RG -n sworki-$ENV-$SUFFIX -t SQLAzure --settings \
    DefaultConnection="Server=tcp:sworki-sql-$SUFFIX.database.windows.net,1433;Database=sworki-$ENV;User ID=sworkiadmin;Password=$SQLPW;Encrypt=True;"
  az webapp config appsettings set -g $RG -n sworki-$ENV-$SUFFIX --settings AdminSettings__Password='<admin-password-for-this-env>'
  az resource update -g $RG -n basicPublishingCredentialsPolicies/scm --namespace Microsoft.Web --resource-type sites --parent sites/sworki-$ENV-$SUFFIX --set properties.allow=true
  az webapp deployment list-publishing-profiles -g $RG -n sworki-$ENV-$SUFFIX --xml > sworki-$ENV.publishsettings
done
```

If `DOTNETCORE:10.0` is rejected, list the runtimes with `az webapp list-runtimes --os linux`.

Then in GitHub (Settings → Environments), create two environments:

| Environment | Deployment branch | Variable `AZURE_WEBAPP_NAME` | Secret `AZURE_WEBAPP_PUBLISH_PROFILE` |
|---|---|---|---|
| `preview` | `dev` | `sworki-preview-<suffix>` | contents of `sworki-preview.publishsettings` |
| `production` | `main` | `sworki-prod-<suffix>` | contents of `sworki-prod.publishsettings` |

Delete the `.publishsettings` files afterwards. Preview: `https://sworki-preview-<suffix>.azurewebsites.net`, production: `https://sworki-prod-<suffix>.azurewebsites.net`.

## Layout

- `src/SWorki.Web`: the ASP.NET Core MVC app (Razor views, Bootstrap 5, Identity, EF Core)
- `tests/SWorki.Tests`: the xUnit tests
- `docs/`: the FSD and the workplan
