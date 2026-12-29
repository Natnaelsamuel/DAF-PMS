# Progress and decisions

| Task | Status | Branch | Agent | Reviewed | Notes |
|---|---|---|---|---|---|
| DOC-01 | Merged | task/DOC-01-project-readiness | Codex | PR #1 merged | Project revision 0.6 and [review checklist](READINESS.md). |
| P0-T1 | Merged | task/P0-T1-setup | Codex | PR #2 merged | [Setup and checks](../README.md). Clean clone passed all local checks. |
| P0-T2 | Merged | task/P0-T2-automation | Codex | PR #3 merged | [Hosted checks passed on main](https://github.com/Natnaelsamuel/DAF-PMS/actions/runs/52494579678). |
| DOC-02 | Ready for review | task/DOC-02-company-onboarding | Codex | Pending | [Project draft 0.7](PROJECT.md) and [Phase 1 onboarding](phases/phase-1.md). Planning only. |

## Decisions
| Date | Decision | Reason |
|---|---|---|
| 2026-12-29 | Use local SQL Server without Docker for now. Plan a shared developer database later. | The project owner selected local development first. Shared hosting and access remain open. |
| 2026-12-29 | Name the local database `dafpms`. Use the local default instance and Windows Authentication. | The owner specified the name. The integration check reads the current database name without creating tables. |
| 2026-12-29 | Require `platform.health.read` for host liveness. | All endpoints require explicit permission. Only the integration server supplies authenticated identities until sign-in is implemented. |
| 2026-12-29 | Companies register themselves. DAFTech approves the company, and the verified representative who submitted the registration becomes its first organization administrator. | Matches the owner's existing SaaS onboarding process and replaces the invitation-first plan. |
| 2026-12-29 | Defer public rental listings and marketplace applications beyond Release 1. | The owner chose to retain the existing release boundary. Internal property and leasing workflows stay in scope. |

## P0-T1 verification

- A fresh local clone restored with `dotnet restore --locked-mode` and `npm ci`. The .NET 10.0.405 build had 0 warnings and 0 errors. All 8 .NET tests passed with 0 skipped. NuGet reported no vulnerable packages across 5 projects.
- Angular lint passed, 1 test passed, the production build completed and npm audit reported 0 vulnerabilities. npm emitted a deprecation warning for transitive `dts-resolver` and install-script policy warnings for four packages.
- Local HTTP checks returned 200 for the Angular page and 401 with `authentication_required` for an anonymous health request. Integration tests verified 200 with permission and 403 without it.

## P0-T2 verification

- Local .NET build passed with 0 warnings and 0 errors. All 35 tests passed with 0 skipped, including the local SQL Server check. Angular lint, 1 test and the production build passed. NuGet and npm reported 0 vulnerabilities.
- Tested two independent violations in a temporary copy using the workflow's build and test commands. Both builds passed. A Leasing reference to the Property implementation and a Domain reference to EF Core each failed the architecture suite with 1 failure, 34 passes and exit code 2. Moving the EF reference to Data restored 35 passes.
- actionlint accepted the workflow. The redacted Gitleaks history scan reported no leaks. GitHub Actions passed on PR #3 and the merged commit, including the Windows LocalDB integration check.

## Open questions

- See [decisions by task](READINESS.md#decisions-by-task) for business questions and [workstream handoffs](READINESS.md#workstream-handoffs) for outstanding agreements.

## Found but out of scope
