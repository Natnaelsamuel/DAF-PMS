# Phase 0: Preparation
Gate: a clean repository builds and tests in CI.

## P0-T1 Repository and solution
1. Create the layout in AGENTS.md with an empty Host, Shared, test projects and Angular app.
2. Add .gitignore, .editorconfig, central package versions, lock files.
3. Add a health endpoint and one test in each test project. Resolve the health endpoint permission before implementation. Use a dedicated local SQL Server test database without Docker.
4. README: how to run, set secrets and test.
Done: all checks in AGENTS.md pass from a fresh clone.

## P0-T2 Automation
1. GitHub Actions: build, test with SQL Server, lint, web build, dependency and secret scanning.
2. Architecture tests: a module may reference only Shared and other modules' Contracts. Within a module, enforce the layer rules in AGENTS.md by namespace.
Done: a forbidden module reference and a forbidden layer reference (Domain using EF Core) each fail CI (then remove them).

## Human tasks
Protect main; agree docs/contracts/finance.md and docs/PROJECT.md scope; confirm hosting and data location.
