# DAF Property Management System

The solution contains an ASP.NET Core host, shared organization interfaces, EF Core isolation rules, three .NET test projects and a standalone Angular application. The web page switches between English and Amharic. Sign-in and business modules are scheduled separately.

## Local setup on Windows

- Install .NET SDK **10.0.405** alongside any other SDKs. Run `dotnet --version` from the repository root to check the version selected by `global.json`.
- Use Node.js **24.18.0** and npm **11.16.0**. The Angular CLI is local to `web`.
- Use a local default SQL Server instance on `localhost` with Windows Authentication. Docker is unnecessary. The integration suite expects a local database named **`dafpms`**. Use an isolated development instance with no production data.

If the local database is absent, create it once in SQL Server Management Studio or use the following PowerShell command with Microsoft sqlcmd and a local account authorized to create databases.

```powershell
sqlcmd.exe -S localhost -E -C -b -d master -Q "IF DB_ID(N'dafpms') IS NULL EXEC(N'CREATE DATABASE [dafpms]');"
```

Integration tests use the current Windows identity, encrypt the connection and trust the local instance certificate. In addition to checking `DB_NAME()`, they create randomly named fixture tables with real foreign keys, indexes and row versions. The local account needs permission to create tables in this isolated database. Each test rolls back its schema changes and synthetic data together. No production tables, migrations or seed data are required.

## Restore a fresh clone

Run these commands from the repository root in PowerShell.

```powershell
dotnet restore --locked-mode
Push-Location web
npm.cmd ci
Pop-Location
```

NuGet versions live in `Directory.Packages.props`. Commit the project lock files and `web/package-lock.json` with any approved dependency updates.

## Run locally

Start the API from the repository root.

```powershell
dotnet run --project src/Host -- --urls http://localhost:5080
```

In a second terminal, check the endpoint and start the web app.

```powershell
curl.exe -i http://localhost:5080/health
Set-Location web
npm.cmd start
```

Open [localhost:4200](http://localhost:4200) and use the language button. The page runs independently of the API. Stop each process with Ctrl+C.

`GET /health` checks host liveness. Anonymous calls return HTTP 401 with code `authentication_required`. Signed-in callers without `platform.health.read` receive 403. Only an authorized caller receives 200 with `{"status":"healthy"}`. Until sign-in exists, the integration suite supplies identities in the test server to verify the protected responses.

## Local secrets

No application secret is required for setup. For future development-only settings, use the Host user-secrets store outside the repository. In PowerShell, set the following variables in your session using the approved configuration key and a value from your local secret manager.

```powershell
dotnet user-secrets set $env:DAF_SETTING_KEY $env:DAF_SETTING_VALUE --project src/Host
```

To remove a setting, run `dotnet user-secrets remove $env:DAF_SETTING_KEY --project src/Host`. User secrets are local development storage and are unencrypted. Keep credentials out of source files, browser bundles, logs and Git.

## Verify

Run from the repository root. The .NET SDK selects Microsoft Testing Platform via `global.json`.

```powershell
dotnet build -warnaserror
dotnet test
dotnet list package --vulnerable --include-transitive
Push-Location web
npm.cmd run lint
npm.cmd test -- --watch=false
npm.cmd run build
npm.cmd audit
Pop-Location
```

The production web build goes to `web/dist/daf-pms/browser`. Review the [project document](docs/PROJECT.md), [current progress](docs/PROGRESS.md) and [task instructions](AGENTS.md) before making changes.

## Continuous integration

The [CI workflow](.github/workflows/ci.yml) runs on pull requests targeting `main`, pushes to `main` and manual dispatch. It has three checks.

| Check | What it verifies |
| --- | --- |
| Backend and SQL Server | Locked NuGet restore with warnings as errors, dependency audit, build and all .NET tests. The hosted Windows runner creates its own `dafpms` in SQL Server LocalDB using Windows Authentication. |
| Angular | Clean npm install, dependency audit, lint, tests and production build. |
| Secret scan | Checksum-verified Gitleaks scans the checked-out Git history with redacted output. |

No Docker, repository secrets or connection to a developer database are required. Local runs continue to use `localhost`. GitHub Actions sets `GITHUB_ACTIONS=true` to select the runner's LocalDB instance.

### Architecture checks

Run `dotnet test --project tests/Architecture/Architecture.csproj` after building the solution. The tests evaluate module project references with MSBuild and check namespaces and bound C# symbols with Roslyn. Each diagnostic names the offending reference or type.

Use `src/Modules/<Name>` with namespaces such as `DafPms.Modules.Property.Domain`, `.Features`, `.Data` and `.Endpoints`. Reserve the module root namespace for registration. Publish interfaces for other modules in the sibling `<Name>.Contracts` project. Module projects can reference Shared and Contracts projects. See [AGENTS.md](AGENTS.md) for the permitted layer dependencies.

### Organization isolation

- Inject `ICurrentContext` from Shared. After authentication the host reads the user ID from `sub` or `ClaimTypes.NameIdentifier`, the organization from `organization_id` and permissions from repeated `permission` claims. IDs are nonempty GUIDs. Missing or conflicting identities cannot select an organization. Request headers, route parameters and form fields never establish the scope.
- Start background work through `OrganizationJobRunner.RunAsync` with an explicit organization ID. Resolve services inside its callback. Each job has its own scope without a user or inherited permissions.
- Keep EF dependencies in Data. Derive each module context from `OrganizationDbContext` in `src/Shared/Data`. Supply a public constructor accepting `DbContextOptions<YourContext>` and `ICurrentContext`, and implement `ConfigureModule`. Use a scoped context per request or job.
- Map each organization-owned entity with `IOrganizationOwned` and a mapped `Guid OrganizationId` property. Leave it empty on insert. Put it first in unique indexes, alternate keys and both sides of foreign keys to scoped records. Missing ownership classification fails model creation. The reviewed global list is currently empty.
- Use tracked writes. The context blocks filter suppression and EF bulk updates because they bypass isolation checks. Scoped lookups return no result for foreign IDs. Endpoints must handle that identically to a missing row with HTTP 404. Raw SQL outside EF does not inherit its filters.

The architecture suite builds each module's EF model without connecting to a database. The SQL tests and their HTTP lookup route exist only in the integration test project.

## Running a task
Give one agent one task, using this prompt:

> Read AGENTS.md, docs/PROGRESS.md and docs/phases/<phase file>. Do task <ID> only. First reply with a short plan and any questions, and wait for my approval. When finished, run the checks, update docs/PROGRESS.md and report as AGENTS.md describes.

## Reviewing a task
Use a different agent or a fresh session:

> Read AGENTS.md and the task <ID>. Review the diff of this branch against main. Do not change code. Look for organization leaks, missing permission checks, race conditions, rule violations, weak or missing tests and work outside the task. Run the checks yourself. List findings by severity.

## Your part
Approve each plan, run the app yourself at the end of each phase, and merge only when checks pass.
