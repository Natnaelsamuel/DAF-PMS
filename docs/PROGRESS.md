# Progress and decisions

| Task | Status | Branch | Agent | Reviewed | Notes |
|---|---|---|---|---|---|
| DOC-01 | Merged | task/DOC-01-project-readiness | Codex | PR #1 merged | Project revision 0.6 and [review checklist](READINESS.md). |
| P0-T1 | Merged | task/P0-T1-setup | Codex | PR #2 merged | [Setup and checks](../README.md). Clean clone passed all local checks. |
| P0-T2 | Merged | task/P0-T2-automation | Codex | PR #3 merged | [Hosted checks passed on main](https://github.com/Natnaelsamuel/DAF-PMS/actions/runs/52494579678). |
| DOC-02 | Merged | task/DOC-02-company-onboarding | Codex | PR #4 merged | [Project draft 0.7](PROJECT.md) and [Phase 1 onboarding](phases/phase-1.md). Planning only. |
| P1-T1 | Merged | task/P1-T1-organization-isolation | Codex | PR #5 merged | [Organization isolation](../README.md#organization-isolation) for requests, jobs and EF Core. |
| P1-T2 | Merged | task/P1-T2-sign-in | Codex | PR #6 merged | [Sign-in API](../README.md#sign-in-api), environment settings, first Platform migration and one-time administrator setup. |
| P1-T3 | Merged | task/P1-T3-roles-permissions | Codex | PR #7 merged | [Company and DAFTech roles](../README.md#roles-and-permissions), permission catalog, endpoint checks and session revocation. |
| P1-T4 | Merged | task/P1-T4-platform-services | Antigravity, Codex | PR #8 merged | [Platform services in Swagger](../README.md#platform-services-in-swagger), organization and user management, settings, audit, numbering, outbox and host middleware. |
| P1-T5 | Merged | task/P1-T5-web-shell | Codex | PR #9 merged | [Web shell](../README.md#web-shell), account screens, company selection, permission-based workspace, English and Amharic, calendar selection and reusable controls. |
| P1-T7 | Ready for review | task/P1-T7-onboarding-subscriptions | Codex | Local checks complete, PR pending | [Company onboarding](../README.md#company-onboarding), registration configuration, review, plans, access limits, subscriptions and staff setup in the API and web app. |

## Decisions
| Date | Decision | Reason |
|---|---|---|
| 2026-12-29 | Use local SQL Server without Docker for now. Plan a shared developer database later. | The project owner selected local development first. Shared hosting and access remain open. |
| 2026-12-29 | Name the local database `dafpms`. Use the local default instance and Windows Authentication. | The owner specified the name. The integration check reads the current database name without creating tables. |
| 2026-12-29 | Require `platform.health.read` for host liveness. | All endpoints require explicit permission. Only the integration server supplies authenticated identities until sign-in is implemented. |
| 2026-12-29 | Companies register themselves. DAFTech approves the company, and the verified representative who submitted the registration becomes its first organization administrator. | Matches the owner's existing SaaS onboarding process and replaces the invitation-first plan. |
| 2026-12-29 | Defer public rental listings and marketplace applications beyond Release 1. | The owner chose to retain the existing release boundary. Internal property and leasing workflows stay in scope. |
| 2026-12-30 | Keep the approved organization interfaces in Shared and put EF Core 10.0.16 in Shared.Data. | The Domain layer can use the interfaces without a dependency on EF. The Data layer shares the same ownership checks across modules. |
| 2026-12-30 | Require a single verified login email across the platform. Allow several memberships with one authorized organization per session. | Recovery applies to the whole account. A membership ID only selects a grant belonging to the signed-in account. |
| 2026-12-30 | Verify the original company representative by email. | Verification by itself grants no role. Company registration, submitter binding and approval belong to P1-T7. |
| 2026-12-30 | Require the first DAFTech administrator to verify a code and replace the temporary password. | Development writes codes outside Git in the Windows user profile. Real delivery is disabled. This account has no company membership. |
| 2026-12-30 | Allow multiple roles per company membership. Combine permissions only within the active organization. | One account may have different responsibilities across companies. |
| 2026-12-30 | Separate DAFTech roles from company roles. Keep support access disabled. | Only authorized platform staff can manage staff roles. Company support requires a separate approved and audited workflow. |
| 2027-01-01 | Create `src/Modules/Platform.Contracts` for `IAuditWriter`, `INumberingService` and `IOutboxWriter`. | Upcoming modules can write audit logs, generate organization-scoped numbers and enqueue outbox messages without referencing Platform internals. |
| 2027-01-01 | Require a unique TIN when creating or updating an organization. | Approved by project owner for P1-T4 organization management. |
| 2027-01-01 | Provisioned users start with a temporary password, forced password change and email verification. | Matches the bootstrap administrator flow without inventing a separate invite token flow. |
| 2027-01-01 | Add `/ready` guarded by `platform.health.read` checking SQL Server connectivity. | Requested alongside P1-T4 platform hardening; returns 200 `{"status":"ready"}` or 503 ProblemDetails (`service_unavailable`). |
| 2027-01-01 | Let users choose Gregorian or Ethiopian dates independently of English or Amharic. | The project owner will review Amharic in the running app. Display uses Addis Ababa time. Fiscal-year rules are separate. |
| 2027-01-01 | Pin Angular Forms and Router, Manrope and Noto Sans Ethiopic. Add a protected current-session query. | Approved for P1-T5. The API supplies authorized membership names and effective permissions. No migration or shared contract changes. |
| 2027-01-01 | Restore the web session before routing. Keep the access token in memory and the rotating refresh token in a secure HttpOnly cookie. | The owner approved session restoration before merging P1-T5. Preserve the original API token flow for Swagger. |
| 2027-01-01 | DAFTech configures registration on its own page. Legal name, unique TIN and verified email stay required. | Defaults require representative name, phone and address. License is optional and website hidden. Reviewers must give a reason for rejection. Applicants can resubmit. |
| 2027-01-01 | DAFTech publishes ETB prices, terms and active user limits. Reviewers select a plan at approval. | No trial or seeded prices. Enabled memberships include the first administrator and staff awaiting verification. Plan terms use 1–3650 days. Retire and replace a plan to change terms. |
| 2027-01-01 | Provide seven full days of grace from the renewal date in Addis Ababa. Then suspend that company until renewal. | Representatives retain registration and subscription status. Authorized DAFTech staff record a reason for manual changes. Manual suspension requires explicit restoration. Finance owns payments. |
| 2027-01-01 | Keep pre-migration organizations accessible until plan assignment. New direct directory entries require a plan before adding users. | Existing organizations retain service during rollout. Directory creation gives no membership or company permissions. |

## P0-T1 verification

- A fresh local clone restored with `dotnet restore --locked-mode` and `npm ci`. The .NET 10.0.405 build had 0 warnings and 0 errors. All 8 .NET tests passed with 0 skipped. NuGet reported no vulnerable packages across 5 projects.
- Angular lint passed, 1 test passed, the production build completed and npm audit reported 0 vulnerabilities. npm emitted a deprecation warning for transitive `dts-resolver` and install-script policy warnings for four packages.
- Local HTTP checks returned 200 for the Angular page and 401 with `authentication_required` for an anonymous health request. Integration tests verified 200 with permission and 403 without it.

## P0-T2 verification

- Local .NET build passed with 0 warnings and 0 errors. All 35 tests passed with 0 skipped, including the local SQL Server check. Angular lint, 1 test and the production build passed. NuGet and npm reported 0 vulnerabilities.
- Tested two independent violations in a temporary copy using the workflow's build and test commands. Both builds passed. A Leasing reference to the Property implementation and a Domain reference to EF Core each failed the architecture suite with 1 failure, 34 passes and exit code 2. Moving the EF reference to Data restored 35 passes.
- actionlint accepted the workflow. The redacted Gitleaks history scan reported no leaks. GitHub Actions passed on PR #3 and the merged commit, including the Windows LocalDB integration check.

## P1-T1 verification

- Locked restore passed. Build had 0 warnings and 0 errors. All 62 .NET tests passed with 0 skipped. Angular lint, 1 test and the production build passed. NuGet and npm reported no vulnerabilities.
- Two organizations used the same business code in local SQL Server. Tests checked filtered reads and lists, insert stamping, owner changes, detached updates and deletes, composite links, row-version conflicts and isolated job scopes. Transaction rollback left 0 fixture tables.
- A test-only HTTP lookup returned 200 for an authorized local record, 403 without permission and 404 for both foreign and missing IDs. Authenticated claims were supplied by the tests. Sign-in belongs to P1-T2.
- In a disposable module the architecture suite failed for an unclassified entity and passed after the entity implemented `IOrganizationOwned`. The reviewed global list is empty. Hosted CI is pending.

## P1-T2 verification

- Locked restore passed. Build had 0 warnings and 0 errors. All 76 .NET tests passed with 0 skipped. Angular lint, 1 test and the production build passed. NuGet reported no vulnerable packages in 7 projects and npm reported 0 vulnerabilities.
- Added [Swagger UI](../README.md#manual-testing-with-swagger) for manual testing in Development with Swashbuckle.AspNetCore 11.0.1. Chrome rendered 10 operations, Authorize and 4 protected routes. Integration tests verified the bearer scheme, login example and absence of Swagger in a simulated Staging host.
- Applied `InitialIdentity` to local `localhost/dafpms` with Windows Authentication. EF reported no pending model changes. The platform schema contained 8 application tables, the migration history and 0 accounts. No startup migration or default account.
- Rollback-only SQL Server tests covered the one-time administrator, verified sign-in, forced password change, grant isolation, expiry, replay, logout, recovery, lockout, rate limiting, role-change and disable transitions, duplicate setup and stale writes. Temporary schemas rolled back.
- The command refused invalid configuration. Successful setup used synthetic credentials and a test delivery sink. The development pickup writer was checked in a temporary folder. Hosted CI and real delivery were not run. P1-T3 must call the role-change transition when updating assignments. The Angular sign-in UI remains P1-T5.

## P1-T3 verification

- Locked restore passed. Build had 0 warnings and 0 errors. All 83 .NET tests passed with 0 skipped. Angular lint, 1 test and the production build passed. NuGet reported no vulnerable packages across 7 projects and npm reported 0 vulnerabilities.
- Applied `StaffRoles` then `CompanyRoles` to `localhost/dafpms`. Both EF models matched the migrations. The first migration requires a fresh sign-in for an existing bootstrap administrator. The second enforces organization and membership references with composite foreign keys.
- SQL Server integration tests covered multiple roles, company boundaries, equivalent missing and foreign responses, staff-only access, prohibited self-edits and delegation, stale versions, duplicate names, idempotent writes and session revocation. Temporary schemas remaining after the tests were 0.
- Tests enumerated the API routes against registered permission policies and the six reviewed anonymous sign-in operations. Swagger documented all 12 role operations with bearer authorization. Hosted CI is pending. Account provisioning and first company administrator approval remain P1-T4 and P1-T7 respectively.

## P1-T4 verification

- On 2027-01-01 the initial implementation passed 102 .NET tests. After review, locked restore passed across all 8 projects. The build had 0 warnings and 0 errors. All 114 .NET tests passed with 0 skipped, including architecture, unit and real SQL Server integration tests. NuGet reported no vulnerable packages across all 8 projects.
- Angular lint passed with 0 warnings, 1 test passed, production build succeeded, and `npm audit` reported 0 vulnerabilities.
- Verified the existing `PlatformServices` and `CompanyPlatformServices` migrations on `localhost/dafpms`. Added and applied `MembershipIntegrity` after confirming zero orphaned memberships. SQL Server confirmed a trusted organization foreign key and a membership row version. EF reported no pending model changes for either context.
- SQL Server integration tests covered organization lifecycle (required unique TIN, optimistic concurrency, session revocation on deactivate, reactivation), company and staff user provisioning (forced password change, email verification, disable/reactivate, self-disable/foreign-member denial), per-organization settings isolation and concurrency, sanitized audit logs, atomic SQL Server numbering, outbox enqueue/dispatch, `/ready` (200 and 503), security headers, strict CORS, and route permission enumeration. Hosted CI is pending.

### P1-T4 review fixes

- Bound audit and outbox writes to the active organization. Audit writes check the actor and reject tracked edits and deletes. Removed email addresses and TINs from provisioning and organization audit details. Local checks counted zero prior rows containing those fields. Repeated identical role and user operations no longer create misleading audit entries.
- Required an existing active organization for scoped sign-in, refresh, access and membership selection. Tested staff provisioning through role assignment and verified that disabling one membership leaves the other company accessible. Support access remains disabled.
- Locked each pending outbox message before invoking its handler. Retried failures with a stable error code. Validated formatting before allocating numbers. Six independent SQL connections allocated six distinct numbers and delivered one queued event once. No temporary tables or test schemas remained. Delivery after a crash is still at least once.
- Fixed readiness tests to use the same SQL instance selector as CI. Tested SQL unavailability during authentication. Verified 41 operations and 35 protected operations in local Swagger using Chrome. Anonymous readiness returned 401 with a trace ID matching the structured request log. The log omitted the query string.
- Hosted CI, external message delivery and the future Angular management screens were not run. Company self-registration and initial administrator assignment remain P1-T7. See the [manual test guide](../README.md#platform-services-in-swagger).

## P1-T5 verification

- Reproduced TypeScript 6.0.3 error TS5011 when emitting both application and test files. After setting the shared `rootDir` to `./src`, both `tsc -p tsconfig.app.json --noEmitOnError` and `tsc -p tsconfig.spec.json --noEmitOnError` passed from `web`. Lint, 13 tests, the production build and npm audit passed again.

- Locked restore passed. The .NET build reported 0 warnings and 0 errors. The first test run had 114 passes and one SQL deadlock in P1-T4 numbering. The unchanged full suite passed on rerun with 115 succeeded, 0 failed and 0 skipped. NuGet reported no vulnerable packages in all eight projects.
- SQL Server tests cover anonymous and temporary account denial, page validation, staff separation, active membership choice, foreign membership exclusion and the selected company's permissions. The profile endpoint returns only the current account's information and disables caching.
- Angular lint passed, all 13 tests passed, the production build completed and npm audit reported 0 vulnerabilities. Tests cover forms, verification, reset, forced replacement, sign-in, company selection, permission checks, concurrent refresh, logout, translated activity and independent calendar choice.
- Checked Chrome at desktop and phone widths down to 320 px, including the language switch, calendar, reduced motion, day and night artwork, mobile menu and sign-out dialog. The local proxy returned 401 ProblemDetails for anonymous profile and readiness requests. Browser workspace checks used simulated account responses. A real-account browser session, hosted CI and final Amharic review remain unverified.
- The overview and lists are read-only. P1-T7 covers company registration and approval.

### P1-T5 browser session follow-up

- Browser mode requires a custom header, matching Origin and same-origin fetch metadata. The host-only refresh cookie is Secure, HttpOnly and SameSite Strict. The server rotates it without extending its original expiry. Web Locks serialize refresh requests across supported tabs. An in-flight request cannot retry under a different session ID.
- The initial Chrome run exposed a host rewrite in the Angular proxy. Preserving the original host fixed the origin mismatch. A temporary Chrome runner then used a synthetic account in an isolated, rolled-back SQL Server fixture. Verified company selection, password re-entry on an unfinished selection after reload, restoration of the selected company, protected navigation after logout and loss of access after a password change.
- Locked restore and .NET build passed with 0 warnings and errors. All 118 .NET tests passed with 0 skipped. Both TypeScript configurations compiled, Angular lint and production build passed, and 18 Angular tests passed. NuGet and npm reported no vulnerable packages.
- Hosted CI, production HTTPS configuration, simultaneous real browser tabs and other browser engines remain unverified. See [manual checks](../README.md#web-shell).

## P1-T7 verification

- Applied `20270101101926_OnboardingSubscriptions` to local SQL Server `dafpms`. The Identity model had no pending changes. No new dependencies, shared types or module contracts.
- Locked restore and build passed with 0 warnings and 0 errors. All 126 .NET tests passed, 0 failed, 0 skipped. SQL Server tests included three independent reviewers, two competing admissions for the last seat, isolation, verified approval, rejection, existing access, suspension and renewal. NuGet reported no vulnerable packages in all eight projects.
- Both TypeScript configurations compiled. Lint, all 23 Angular tests and the production build passed. npm reported 0 vulnerabilities.
- A temporary headless Chrome runner used synthetic accounts and a rollback transaction. One rapid navigation run saw an HTTP 500 in the single-connection fixture. A separate check using independent SQL connections passed all 20 overlapping API requests. Chrome passed after waiting for each page to load, including registration settings, plan publishing, email-code signup, submission, approval, suspension, restoration, company settings and adding staff. Checked the registration layout at 375 px in English and Amharic.
- Hosted CI, other browsers, production delivery and the Finance payment handoff remain unverified. The owner will review the Amharic text in the running app. See the [manual test guide](../README.md#company-onboarding).

### P1-T7 manual review follow-up

- Company administrators can change the legal name from settings. The company and settings update in one transaction. A saved display name can be applied explicitly. The original submission stays intact. The directory includes approved registration and subscription details under their respective permissions.
- DAFTech can add, order and remove bilingual fields and try the applicant component in **Full preview**. The implementation allows up to 30 fields and 2–30 choices per dropdown. Saved answers retain the original labels. Document inputs are deferred to P1-T6. Applied `20270101115219_ConfigurableRegistration` to local `dafpms`. The model check found no pending changes.
- The activity log resolves actor and target labels on read under the viewer's permissions. Settings include before and after values on new changes. Existing audit records remain unchanged. DAFTech keeps its skyline. Company workspaces have a courtyard with separate night and rain controls.
- Locked restore and build passed with 0 warnings and 0 errors. All 128 .NET tests passed with 0 skipped. Both TypeScript builds, lint, all 27 Angular tests and the production build passed. NuGet and npm reported no vulnerabilities.
- Chrome verified required custom input, preview, signup through approval, directory answers, staff and company audit details, courtyard controls, the renamed header and the updated company picker on a fresh login. The first rapid sequence reached the sign-in rate limit. The rerun passed after waiting for the next window. Hosted CI, other browsers and final Amharic wording remain unverified. See [manual checks](../README.md#check-company-details-registration-fields-and-activity).

## Open questions

- See [decisions by task](READINESS.md#decisions-by-task) for business questions and [workstream handoffs](READINESS.md#workstream-handoffs) for outstanding agreements.

## Found but out of scope

- P1-T4 numbering hit a SQL Server deadlock once in `PlatformConcurrencyTests.IndependentWorkersAllocateDistinctNumbersAndDispatchEachMessageOnce` at `NumberingService.cs:22`. The rerun passed without changes. Investigate competing number allocation separately.
