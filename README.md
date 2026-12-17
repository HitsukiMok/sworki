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
   Optional: turn on the synthetic demo accounts and jobs (BE-S3-01). They are off by default. When enabled, the demo password is required or the app will not start:
   ```sh
   dotnet user-secrets set "DemoSeed:Enabled" "true" --project src/SWorki.Web
   dotnet user-secrets set "DemoSeed:Password" "<your-demo-password>" --project src/SWorki.Web
   ```
   On App Service the same settings are `DemoSeed__Enabled` and `DemoSeed__Password`. Set both or neither.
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
   The FSD §4.1 FR-05 cases are named after their IDs: T-01 to T-10 are unit tests in `tests/SWorki.Tests/BeS201MatchingTests.cs`, and T-11 is an integration test through the Apply recheck in `tests/SWorki.Tests/BeS202ApplicationTests.cs`. Run only them with `dotnet test SWorki.slnx --filter "FullyQualifiedName~.T0|FullyQualifiedName~.T1"`.

## Branches

- `dev`: the default branch and the preview environment. Branch from it as `feat/<TASK-ID>-short-name`, then open your PR back into `dev`.
- `main`: production. The project manager promotes `dev` to `main` with a release PR.

See AGENTS.md for the full workflow.

## Deployment (OP-S1-03)

The `deploy` job in `.github/workflows/ci.yml` runs after `build-test` passes: a merge to `dev` deploys the **preview** app, a merge to `main` deploys the **production** app. If a test fails, no deploy runs. Each app has its own Azure SQL database, and the app applies the EF Core migrations to it on startup; the job then checks the app answers over HTTPS.

The first request after the database has been idle is slow (up to about a minute), because the free Azure SQL tier pauses when unused (NFR-01).

The F1 Free plan allows 60 CPU minutes per day, shared by the preview and production apps, and resets at 00:00 UTC. An app that crashes on startup is restarted over and over and uses that up; Azure then answers `403 Site Disabled` for both apps until the reset, and the deploy check fails with that reason. If a deploy leaves an app crashing, stop it so it does not use the shared quota, read its logs, fix the cause, then start it again:

```sh
az webapp stop -g sworki-rg -n <app-name>
az webapp log config -g sworki-rg -n <app-name> --docker-container-logging filesystem
az webapp log download -g sworki-rg -n <app-name> --log-file logs.zip   # works only while the site is not disabled
az webapp start -g sworki-rg -n <app-name>
```

### One-time Azure setup (project manager)

Run in [Azure Cloud Shell](https://shell.azure.com) in **Bash** mode (not PowerShell) on the Azure for Students subscription. Paste one line at a time and wait for each to finish. Variables are lost if Cloud Shell reconnects; set them again before continuing.

1. Find the regions your subscription may deploy to (Azure for Students allows only a few):
   ```sh
   az policy assignment list --query "[].{policy:displayName, regions:parameters.listOfAllowedLocations.value}" -o json
   ```
2. Set the variables. App and server names must be globally unique, so pick a suffix of lowercase letters and digits. Keep passwords out of the repo, and avoid `'`, `"` and `;` in them.
   ```sh
   RG=sworki-rg
   LOC=<an-allowed-region>
   SUFFIX=<your-suffix>
   SQLPW='<a-strong-sql-admin-password>'
   ```
3. Create the shared resources. The SQL provider registration is needed once per subscription:
   ```sh
   az provider register --namespace Microsoft.Sql --wait
   az group create -n $RG -l $LOC
   az appservice plan create -g $RG -n sworki-plan --sku F1 --is-linux -l $LOC
   az sql server create -g $RG -n sworki-sql-$SUFFIX -l $LOC -u sworkiadmin -p "$SQLPW"
   az sql server firewall-rule create -g $RG -s sworki-sql-$SUFFIX -n AllowAzure --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
   ```
4. Create each environment. Run this block once with `ENV=preview`, then again with `ENV=prod`, using a different admin password each time. The admin password must have an uppercase letter, a lowercase letter, a digit and a symbol, or the app stops on startup:
   ```sh
   ENV=preview
   ADMINPW='<admin-password-for-this-env>'
   az sql db create -g $RG -s sworki-sql-$SUFFIX -n sworki-$ENV -e GeneralPurpose -f Gen5 -c 2 --compute-model Serverless --use-free-limit --free-limit-exhaustion-behavior AutoPause --backup-storage-redundancy Local
   az webapp create -g $RG -p sworki-plan -n sworki-$ENV-$SUFFIX --runtime "DOTNETCORE:10.0" --https-only true
   CONN="Server=tcp:sworki-sql-$SUFFIX.database.windows.net,1433;Database=sworki-$ENV;User ID=sworkiadmin;Password=$SQLPW;Encrypt=True;"
   az webapp config connection-string set -g $RG -n sworki-$ENV-$SUFFIX -t SQLAzure --settings DefaultConnection="$CONN"
   az webapp config appsettings set -g $RG -n sworki-$ENV-$SUFFIX --settings AdminSettings__Password="$ADMINPW"
   az resource update --ids "/subscriptions/$(az account show --query id -o tsv)/resourceGroups/$RG/providers/Microsoft.Web/sites/sworki-$ENV-$SUFFIX/basicPublishingCredentialsPolicies/scm" --set properties.allow=true
   az webapp deployment list-publishing-profiles -g $RG -n sworki-$ENV-$SUFFIX --xml > sworki-$ENV.publishsettings
   ```
5. Check both profiles were written (each should be larger than 0 bytes), then download them with **Manage files → Download**:
   ```sh
   wc -c sworki-*.publishsettings
   ```

Troubleshooting:
- `RequestDisallowedByAzure`: the region is not allowed for your subscription; pick one from step 1.
- `MissingSubscriptionRegistration` for `Microsoft.Sql`: run the `az provider register` line in step 3.
- `ProvisioningDisabled` on `az sql db create`: the free offer needs the serverless options shown; if your region still refuses, `--service-objective Basic` works at a small cost to the student credit.
- `DOTNETCORE:10.0` rejected: list the runtimes with `az webapp list-runtimes --os linux`.
- The app stops on startup with `Failed to seed admin user: Passwords must have ...`: `AdminSettings__Password` does not meet the ASP.NET Core Identity password rules (at least 6 characters, with an uppercase letter, a lowercase letter, a digit and a non-alphanumeric character). Rerun the `appsettings set` line from step 4 with a password that does, then restart the app.
- The app stops on startup with `Connection string 'DefaultConnection' is missing or empty.`: `$CONN` was empty when step 4 ran (for example after a Cloud Shell reconnect). Set the variables from step 2 again, rebuild `CONN` and rerun the `connection-string set` line.

Then in GitHub (Settings → Environments), create two environments:

| Environment | Deployment branch | Variable `AZURE_WEBAPP_NAME` | Secret `AZURE_WEBAPP_PUBLISH_PROFILE` |
|---|---|---|---|
| `preview` | `dev` | `sworki-preview-<suffix>` | contents of `sworki-preview.publishsettings` |
| `production` | `main` | `sworki-prod-<suffix>` | contents of `sworki-prod.publishsettings` |

For each environment, under **Deployment branches and tags** choose **Selected branches and tags** and add the branch from the table. Delete the `.publishsettings` files afterwards, both locally and in Cloud Shell (`rm sworki-*.publishsettings`). Preview: `https://sworki-preview-<suffix>.azurewebsites.net`, production: `https://sworki-prod-<suffix>.azurewebsites.net`.

## Layout

- `src/SWorki.Web`: the ASP.NET Core MVC app (Razor views, custom CSS, Identity, EF Core)
- `tests/SWorki.Tests`: the xUnit tests
- `docs/`: the FSD and the workplan

## Styling

The app uses custom CSS from the SideQuest design. There is no Bootstrap (dropped by the PM on 2026-12-14), so don't add Bootstrap classes or another CSS framework.

- Every view uses `Views/Shared/_SqLayout.cshtml` (set in `_ViewStart.cshtml`).
- A page sets `ViewData["SqPage"] = "<name>"`, which loads `wwwroot/sq/css/<name>.css`. Give a new page its own file there, or reuse an existing one.
- Pages with a nav render `<partial name="_SqStudentNav" />` or `<partial name="_SqEmployerNav" />` and set `ViewData["SqNav"]` to the current item (see the comment at the top of each partial).
- Phone and tablet rules go in `wwwroot/sq/css/responsive.css`, scoped with `[data-sq-page="<name>"]`. Every page must work at 360 px without `overflow-x: hidden` or `overflow: clip` (NFR-03).
- Server errors: `_SqModelErrors` shows model-level errors, `_SqJobErrors` shows every error on the job forms.
- Images and icons from the design live in `wwwroot/sq/assets`.
