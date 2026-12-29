# Progress and decisions

| Task | Status | Branch | Agent | Reviewed | Notes |
|---|---|---|---|---|---|
| DOC-01 | Merged | task/DOC-01-project-readiness | Codex | PR #1 merged | [Project revision 0.6](PROJECT.md) and [review checklist](READINESS.md). |
| P0-T1 | Ready for review | task/P0-T1-setup | Codex | Pending | [Setup and checks](../README.md). Clean clone passed all local checks. |

## Decisions
| Date | Decision | Reason |
|---|---|---|
| 2026-12-29 | Use local SQL Server without Docker for now. Plan a shared developer database later. | The project owner selected local development first. Shared hosting and access remain open. |
| 2026-12-29 | Name the local database `dafpms`. Use the local default instance and Windows Authentication. | The owner specified the name. The integration check reads the current database name without creating tables. |
| 2026-12-29 | Require `platform.health.read` for host liveness. | All endpoints require explicit permission. Only the integration server supplies authenticated identities until sign-in is implemented. |

## P0-T1 verification

- A fresh local clone restored with `dotnet restore --locked-mode` and `npm ci`. The .NET 10.0.405 build had 0 warnings and 0 errors. All 8 .NET tests passed with 0 skipped. NuGet reported no vulnerable packages across 5 projects.
- Angular lint passed, 1 test passed, the production build completed and npm audit reported 0 vulnerabilities. npm emitted a deprecation warning for transitive `dts-resolver` and install-script policy warnings for four packages.
- Local HTTP checks returned 200 for the Angular page and 401 with `authentication_required` for an anonymous health request. Integration tests verified 200 with permission and 403 without it.

## Open questions

- See [decisions by task](READINESS.md#decisions-by-task) for business questions and [workstream handoffs](READINESS.md#workstream-handoffs) for outstanding agreements.

## Found but out of scope
