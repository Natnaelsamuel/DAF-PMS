# Rules for every coding agent

## Project
A new multi-tenant SaaS property management system (Ethiopia; ETB; English and Amharic).
Buildings can be commercial, residential rental, condominium or mixed use. Never assume a payer has a lease.
Read docs/PROJECT.md for requirements. docs/AUDIT.md describes the OLD system: use it to avoid its mistakes. Never copy old code unless a task says so; adapt and test anything reused.
If documents conflict, this file wins, then the phase file, then PROJECT.md. Report the conflict.

Terms: Organization = a SaaS customer (the "tenant" in multi-tenant). Party = a person or company. Renter, owner and resident are roles a Party has on a unit. In code, never use "Tenant".

## Scope
- Ours: platform, subscriptions, ownership and occupancy, access, property, tenants, leasing, maintenance, vendors, documents, notifications.
- Not ours: Finance (invoices, payments, ledger), HR and payroll, Utility. Use docs/contracts/finance.md. Do not build them.
- Not in release 1: online payments, inventory, procurement, owner statements, public listing site, hardware integration, smart meters, prepaid shut-off.

## Stack and layout
ASP.NET Core Web API on .NET 10, EF Core, SQL Server, Angular (standalone components), TypeScript strict.
Use current patched versions, pinned. Ask before adding any dependency.

    src/Host/                      startup, middleware, composition only
    src/Shared/                    small cross-cutting types
    src/Modules/<Name>/            Domain, Features, Data, Endpoints
    src/Modules/<Name>.Contracts/  the only thing other modules may reference
    web/src/app/{core,shared,features/<name>}
    tests/{Unit,Integration,Architecture}

Light Clean Architecture inside each module (one project, separated by folder and namespace):
- Domain: business rules and states. References only Shared. No EF Core, ASP.NET or other layers.
- Features: use cases. Depends on Domain and on interfaces it declares. No EF Core or HTTP types.
- Data: implements those interfaces with EF Core. May depend on Features and Domain.
- Endpoints: receive the request, check permission, call one feature. Never use Data or DbContext.
Data and Endpoints do not depend on each other; only module registration wires them.
No generic repositories. Add an interface only where Features needs something from outside.
Simple lookup lists may be a thin feature with a query interface; do not add extra layers.

One database, one schema per module. No module reads or writes another module's tables.

## Non-negotiable rules
1. Every organization-owned entity has OrganizationId, a global query filter and organization-scoped unique indexes. The value comes from the signed-in user, never from the request.
2. References between records must be in the same organization. Check files, background jobs, reports and raw SQL too.
3. Another organization's record returns 404.
4. No "Admin" bypass. Platform support access is a separate, explicit, audited path.
5. Every endpoint needs an explicit permission. The default is deny. Tenants and technicians see only their own records.
6. Money: decimal(18,2) with currency. Timestamps: DateTimeOffset in UTC. Lease dates: DateOnly.
7. State changes go through named transitions. Use transactions, row versions and database constraints for anything that can race.
8. Never generate numbers with Count()+1. Use database sequences or a locked counter.
9. Financial or signed records are never deleted or edited in place.
10. Uploads: allowed list of types, content signature check, size limit, server-generated name. No SVG or HTML. All access through authorized endpoints.
11. No secrets, default passwords or personal data in code, logs, seeds or docs. Demo seeding runs only in Development.
12. No empty catch blocks. Errors use ProblemDetails with a stable code.
13. Lists are paged on the server with a fixed sort order.
14. All UI text uses translation keys (en and am). No hard-coded currency symbols. Screens work on a phone.
15. Keep files small: aim under 300 lines; split before 500. Controllers or endpoints hold no business logic.

## Testing
- Integration tests run on real SQL Server (container or local). Never EF Core InMemory.
- Each feature tests: success, validation failure, missing permission, other organization, and concurrency where records compete.
- Do not delete, skip or weaken a test to make it pass.

## Way of working
- One task, one branch (task/<ID>-name), small commits, one pull request.
- Only one open branch at a time may add a database migration. Never edit a merged migration.
- Do not change contracts, this file or shared types without approval.
- Stay inside the task. Note other problems in PROGRESS.md.
- Ask when a business rule is unclear. Do not invent one.
- Never touch production, send real email or run destructive database commands.

## Checks before reporting
    dotnet build -warnaserror
    dotnet test
    dotnet list package --vulnerable --include-transitive
    cd web && npm run lint && npm test -- --watch=false && npm run build && npm audit

## Report format
What changed; files; how to try it; check results (paste real output summary); what was NOT verified; open questions.
Never say something works unless you ran it.
