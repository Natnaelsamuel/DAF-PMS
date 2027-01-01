# DAF Property Management System

The ASP.NET Core API includes Platform sign-in, role management, shared organization interfaces and EF Core isolation rules. The Angular web app provides account access and a permission-based workspace in English and Amharic.

## Local setup on Windows

- Install .NET SDK **10.0.405** alongside any other SDKs. Run `dotnet --version` from the repository root to check the version selected by `global.json`.
- Use Node.js **24.18.0** and npm **11.16.0**. The Angular CLI is local to `web`.
- Use a local default SQL Server instance on `localhost` with Windows Authentication. Docker is unnecessary. The integration suite expects a local database named **`dafpms`**. Use an isolated development instance with no production data.

If the local database is absent, create it once in SQL Server Management Studio or use the following PowerShell command with Microsoft sqlcmd and a local account authorized to create databases.

```powershell
sqlcmd.exe -S localhost -E -C -b -d master -Q "IF DB_ID(N'dafpms') IS NULL EXEC(N'CREATE DATABASE [dafpms]');"
```

Integration tests use the current Windows identity, encrypt the connection and trust the local instance certificate. The account needs permission to create tables and schemas in this isolated database. Tests run migrations under random schema names and roll back fixture tables and synthetic data. Concurrency tests share randomly named SQL Server temporary tables across independent connections. SQL Server releases them when the connections close. Tests also work on an empty `dafpms`.

## Restore a fresh clone

Run these commands from the repository root in PowerShell.

```powershell
dotnet restore --locked-mode
dotnet tool restore
Push-Location web
npm.cmd ci
Pop-Location
```

NuGet versions live in `Directory.Packages.props`. Commit the project lock files and `web/package-lock.json` with any approved dependency updates.

## Run locally

Apply both sets of migrations in order on local `dafpms`. The company role assignments reference the account directory. Startup never runs migrations. The staff migration requires existing bootstrap administrators to sign in again.

```powershell
$localDb = 'Server=localhost;Database=dafpms;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
dotnet ef database update --project src/Modules/Platform --startup-project src/Host --context IdentityDatabase --connection $localDb -- --environment Development
if ($LASTEXITCODE -ne 0) { throw 'Identity migration failed' }
dotnet ef database update --project src/Modules/Platform --startup-project src/Host --context CompanyRolesDatabase --connection $localDb -- --environment Development
```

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

Open [localhost:4200](http://localhost:4200). The Angular development server forwards `/api/**` and `/ready` to the local API on port 5080. Stop each process with Ctrl+C.

`GET /health` checks host liveness. `GET /ready` checks SQL connectivity and returns 200 with `{"status":"ready"}` or 503 with `service_unavailable`. Both require `platform.health.read`. Anonymous calls return HTTP 401 with code `authentication_required`. Signed-in callers without permission receive 403. Bearer authentication also uses SQL Server.

## Web shell

1. Open [sign-in](http://localhost:4200/sign-in). Switch languages with the globe, then select the date to change calendar independently. Dates use Addis Ababa time. The moon button changes the illustration. The app respects the device's reduced motion preference.
2. For a new administrator, complete [one-time setup](#first-daftech-administrator). Choose **Verify email** and enter the newest verification code from `%LOCALAPPDATA%\DAF-PMS\pickup`. Sign in with the temporary password, replace it and sign in again. Already verified users can sign in directly.
3. Company users choose an active membership. The form keeps the password in memory during this step, ends the initial session and signs in for the selected membership. To switch companies, sign out and sign back in. DAFTech accounts go straight to the platform workspace.
4. Check **Overview** and the permitted pages. The overview shows up to five recent events when authorized. See [company onboarding](#company-onboarding) for registration, plans, settings and invitations. Use [Swagger](#platform-services-in-swagger) for other administrative changes. On phones the menu holds account actions. Choose **Sign out** and confirm.
5. Use **Forgot password?** to request a reset code. Development writes it to the newest `reset-*.txt` in the same private pickup folder. A successful password change or reset ends all sessions.

Reload an authorized page after signing in. The app restores your account, active company and permissions before opening the page. If you reload while choosing a company, enter the password again to finish selecting it. A temporary password still requires replacement. After signing out, reload a protected URL and confirm that sign-in opens.

Access tokens stay in memory. A host-only `Secure`, `HttpOnly`, `SameSite=Strict` cookie holds the rotating refresh token until the session's absolute expiry (seven days by default). Only language and calendar preferences go into local storage. Signing out revokes the server session and clears the cookie. If sign-out fails, retry before leaving a shared device.

Angular sends `X-DAF-Browser: 1` on login, refresh, sign-out and password change. The API requires a matching Origin and same-origin fetch metadata for cookie mode. Keep the SPA and API on one HTTPS origin and preserve the original scheme and host at the API. For local development use `http://localhost:4200` with the supplied proxy and a browser supporting secure cookies on localhost. Cross-origin CORS settings do not enable cookie mode.

Browser login and refresh return only the access token, access expiry, session ID and password-change flag. Browser refresh sends `{}` and returns 204 if the cookie is absent. The Swagger instructions below use the separate body-token format. API permissions remain authoritative. The routing and menu rules are in `web/src/app/core/pages.ts`.

## Company onboarding

Use synthetic details on local `dafpms`. Manually submitted forms persist. Use separate browser profiles for the reviewer and representative, or sign out between accounts.

1. Sign in as an authorized DAFTech administrator. In **Registration settings**, preview and save the required, optional or hidden fields. The legal name, unique TIN and verified account email are fixed. In **Plans**, publish a plan with an ETB price, term in days and active user limit. There are no seeded plans or trials.
2. On [sign-in](http://localhost:4200/sign-in), select **Register a company** with a new email. Use the newest `verify-*.txt` code in `%LOCALAPPDATA%\DAF-PMS\pickup` and set a password. Existing company users sign in and open **My registrations**. Submit the form and verify the application shows **In review** with no new company access.
3. As DAFTech, open **Company applications**, expand the pending row and choose a plan. **Approve and activate** creates the company and assigns its original verified submitter as administrator. To test rejection, use a separate application, enter a reason visible to the applicant and check that the applicant can resubmit.
4. Sign out and back in as the representative. Choose the company, save **Company settings**, then add a staff member under **Users**. New accounts require a temporary password, verification and a password change. Existing accounts join by email. Give staff only their required [roles in Swagger](#roles-and-permissions). The administrator and enabled invitations count toward the plan limit.
5. In **Subscriptions**, DAFTech can assign a plan, update the renewal date, suspend or restore access. Select an audit reason for each change. For a local check, set renewal to six days ago to see **Grace period**, then seven days ago to see **Suspended**. The representative can still sign in and check **My registrations**. Set a future date to renew. A manual suspension also requires **Restore access**.

Terms start on approval or assignment. Renewal uses the Addis Ababa calendar day and includes seven days of full access beginning on the due date. Enter renewal dates in Gregorian format. The selected calendar controls the preview. Retiring a plan leaves existing terms intact. Publish a replacement to change terms. Finance owns payment records.

The API exposes `/api/v1/registrations` for applicants and separate DAFTech permissions for `/api/v1/registration-settings`, `/api/v1/registration-review`, `/api/v1/plans` and `/api/v1/subscriptions`. Read the current version before changing a record. Stale decisions return 409.

### Check company details, registration fields and activity

- In **Registration settings**, choose **Add field**. Supply both labels, choose a type and set whether an answer is required. Use the arrows to order custom fields. **Full preview** uses the applicant form with a placeholder for the verified email and submission disabled. Switch languages to check labels. Choose **Edit fields** to return and save.
- Up to 30 custom fields are supported. Choose short text, long text, email, number, date or a dropdown with 2–30 bilingual options. Document fields await P1-T6. Swagger submissions use the current `formVersion` from the form's `version` and an `answers` object keyed by field ID. Send string values, Gregorian ISO dates and zero-based dropdown indexes as strings.
- As DAFTech, expand **Organizations** to see the current company name, TIN and dates. Registration reviewers also see the original application, including saved custom labels and answers. Subscription managers see the plan, renewal and used seats.
- As a company administrator, open **Company settings**. If an earlier display name differs, choose **Use saved display name** to copy it into the legal name field. Save to update the company name in the current session, membership picker, directory and subscriptions. The original registration stays unchanged. When using Swagger, send `displayName` with the current settings `version` and `organizationVersion`.
- Expand **Activity log** for the actor, action, time, affected record and recorded changes. Account and record labels are resolved with current permissions. Older events may lack previous values. The overview shows the skyline for DAFTech and a courtyard with independent night and rain controls for company accounts.

## Environment configuration

The Host uses the standard ASP.NET Core providers. Later entries in this list override earlier ones. Never put credentials in Git, command arguments, logs or the Angular bundle.

1. [appsettings.json](src/Host/appsettings.json) sets the sign-in limits. The [Local launch profile](src/Host/Properties/launchSettings.json) selects Development when using `dotnet run`.
2. [appsettings.Development.json](src/Host/appsettings.Development.json) uses Windows Authentication on `localhost` and database `dafpms`. Other environments must supply `ConnectionStrings__Platform`.
3. Development user secrets live outside Git at `%APPDATA%\Microsoft\UserSecrets\dafpms-host-local\secrets.json` once created. They are unencrypted.
4. Process environment variables use double underscores for nested keys, e.g. `SignIn__AccessMinutes`. Restart the Host after changing settings. No `.env` loader is required.

## First DAFTech administrator

From a local PowerShell session after migration, enter the administrator email and a unique temporary password in the prompt. Use 12–256 characters with uppercase, lowercase, a digit and a symbol. The command takes credentials from process configuration. Keep the pickup folder private.

```powershell
$admin = Get-Credential -Message 'DAFTech administrator email and temporary password'
try {
    $env:Bootstrap__Email = $admin.UserName
    $env:Bootstrap__Password = $admin.GetNetworkCredential().Password
    dotnet run --project src/Host -- bootstrap-admin
} finally {
    $env:Bootstrap__Email = $null
    $env:Bootstrap__Password = $null
    $admin = $null
}
```

Enter the email address in the **Username** field. The command refuses a second bootstrap account. Development writes only the code to `%LOCALAPPDATA%\DAF-PMS\pickup\verify-*.txt` or `reset-*.txt`. Use the newest file for your request, then remove it. No real email is sent. Outside Development, delivery and bootstrap are disabled pending an approved delivery service.

### Manual testing with Swagger

Run `dotnet run --project src/Host` and open [Swagger UI](http://localhost:5080/swagger). Development serves both the UI and its [OpenAPI document](http://localhost:5080/swagger/v1/swagger.json). **Try it out** sends real requests to your local API. Keep the browser on your own machine.

1. Expand `GET /health`, click **Try it out**, then **Execute**. Expect 401 before sign-in.
2. For a new administrator, run the [one-time setup](#first-daftech-administrator) first. Execute `POST /api/v1/auth/verify-email` with your email and the local verification code. Expect 204.
3. Execute `POST /api/v1/auth/login` with your email and password. Leave `membershipId` out for the platform administrator.
4. Copy the returned `accessToken`. Click **Authorize**, paste the token alone, click **Authorize**, then **Close**. Swagger supplies the Bearer prefix.
5. If `mustChangePassword` is true, execute `POST /api/v1/auth/change-password`. Sign in again, clear the old token in **Authorize** and enter the new token. Repeat `GET /health` for a 200 response as the platform administrator.
6. Use `POST /api/v1/auth/logout` to end the server session. Swagger's own **Logout** button only clears the browser's authorization.

### Sign-in API

Start the Host and send JSON to `http://localhost:5080/api/v1/auth` on the same machine. Use HTTPS for deployed traffic. All paths below use POST unless marked GET. For protected calls set `Authorization: Bearer <accessToken>`.

| Path | JSON fields | Expected result |
|---|---|---|
| `/verify-email` | `email`, `code` | 204. Verification grants no company access. |
| `/login` | `email`, `password`, optional `membershipId` | 200 with access and refresh tokens, expiry times and `mustChangePassword`. |
| `/change-password` | `currentPassword`, `newPassword` | Protected. 204. Sign in again with the new password. |
| `/start-registration` | `email` | 202. Eligible new accounts receive a local registration code. |
| `/complete-registration` | `email`, `code`, `newPassword` | 204. Sign in to submit a company application. |
| `/refresh` | `refreshToken` | 200 with a replacement pair. Reusing a spent token revokes that session. |
| `/logout` | None | Protected. 204 revokes that session. |
| `/request-verification`, `/forgot-password` | `email` | 202 regardless of account status. Eligible accounts receive a new local code. |
| `/reset-password` | `email`, `code`, `newPassword` | 204 revokes all sessions. Request a new code after a rejected password. |
| GET `/memberships?page=1` | None | Protected. Up to 50 membership IDs for the signed-in company user. Pass one at login for that organization. |
| GET `/me?page=1` | None | Requires `platform.session.read` after any mandatory password change. Returns your email, staff flag, effective permissions, current company, up to 50 active membership choices and `hasMore`. Staff receive no companies. |

For the first administrator, follow the first three rows in order. The temporary session permits password change and logout only. Sign in again, then use the new access token on `GET /health`. Disabling an account or changing its password invalidates its sessions.

Defaults are 10 minutes per access token and 7 days per session. Codes expire after 15 minutes or 5 attempts. Five failed password attempts lock sign-in for 15 minutes. The API limits the sign-in route group to 20 requests per minute per source IP.

### Roles and permissions

Use [Swagger](http://localhost:5080/swagger) with the access token from a fresh login. The first DAFTech administrator has explicit staff permissions. Try `GET /api/v1/staff-roles/permissions` for 200 and `GET /api/v1/roles` for 403. To create a staff role, send the following JSON to `POST /api/v1/staff-roles`.

```json
{ "name": "Health monitor", "permissions": ["platform.health.read"] }
```

Expect 200 and a role ID and version. Repeating the same name returns 409. Roles confer access only after assignment. The first company administrator is assigned at approval in P1-T7.

Both route groups support the same operations. The base path `/api/v1/roles` uses membership IDs in the active organization. The base path `/api/v1/staff-roles` uses DAFTech staff account IDs. Company permissions never transfer across companies and staff roles give no company access.

| Method and path relative to the base | Behavior |
|---|---|
| GET `/permissions` | List the caller's delegable codes for this scope. |
| GET `/?page=1` | List up to 50 roles ordered by normalized name and ID. |
| POST `/` | Create a role with a name and an array of permission codes. |
| PUT `/{id}` | Send name, permissions and the latest version. A stale version returns 409. |
| PUT or DELETE `/{id}/members/{memberId}` | Assign or revoke one role. Both return 204 on success. |

Permissions combine across roles in the active membership. You cannot change your own assignments, edit a role assigned to you, or delegate permissions you lack. Foreign and missing IDs return 404. Role edits and assignment changes invalidate affected accounts' sessions in the same transaction. Repeated identical requests preserve sessions.

Define permission codes in [Permissions.cs](src/Modules/Platform/Features/Permissions.cs). Every API route needs a policy from this catalog or a reviewed method and path in [PermissionTests.cs](tests/Integration/PermissionTests.cs). The fallback policy denies access.

### Platform services in Swagger

Sign in as the DAFTech administrator and use **Authorize**. These operations persist changes in your development database.

1. Check `GET /ready` for 200. Use `POST /api/v1/staff-users` with `email` and a unique `temporaryPassword`. Save the returned `accountId`.
2. Verify the new account using the local code, sign in, and change the temporary password. A fresh login for this staff member should get 403 on `GET /ready` before role assignment.
3. Authorize as the administrator again. Assign the Health monitor role using `PUT /api/v1/staff-roles/{id}/members/{memberId}` with the role ID and staff account ID. Expect 204. Inspect `GET /api/v1/staff-audit-logs` for the assignment.
4. Sign in again as that member. Expect 200 on `GET /ready` and 403 on `GET /api/v1/organizations`. If roles changed before verification, request a fresh verification code.

Authorized DAFTech staff manage the organization directory at `/api/v1/organizations` using a name, unique TIN and the current version for changes. Deactivation ends company sessions. A new direct directory entry requires a plan before adding users and grants no role. Use [company onboarding](#company-onboarding) to appoint the first administrator. Organizations that predate the subscription migration keep their access until a plan is assigned.

Company sessions use `/api/v1/users`, `/api/v1/organization/settings` and `/api/v1/audit-logs`. A new account needs a temporary password. An existing company account can join another organization with the same email and no password change. Disabling a membership leaves other companies accessible. Use the version from the most recent settings response when saving changes.

Development allows browser requests from `http://localhost:4200`. Configure other exact origins with `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1` and so on. The default list is empty. API errors include a stable code and trace ID. Request logs use route templates and trace IDs.

Platform's numbering, audit and outbox writers run in the active organization scope. Use `OrganizationJobRunner` for company jobs. Outbox dispatch is invoked by a consumer, with retries on a later dispatch. Handlers must deduplicate by message ID because delivery can repeat after a crash. The platform has no external delivery worker yet.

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
- Map each organization-owned entity with `IOrganizationOwned` and a mapped `Guid OrganizationId` property. Leave it empty on insert. Put it first in unique indexes, alternate keys and both sides of foreign keys to scoped records. Missing ownership classification fails model creation. Only the separate Platform Identity context has a reviewed global list. Its sign-in grants belong to accounts and cannot hold company records.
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
