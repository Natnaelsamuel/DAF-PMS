# DAF-BMS Architectural, Security & Readiness Audit

**Date:** 2026-12-28  
**Repository:** `c:\DAFTech\DAF-BMS` (branch `main`, commit `8012b81`, 28 commits dated `2026-12-16`)  
**Scope:** Strict read-only audit of code, docs, local test builds/tests, package advisories, and local `DafPmsDb` schema metadata. No existing files were modified; no production systems, emails, payments, or migrations were executed. No passwords, keys, tokens, or personal data are reproduced in this report.

**Evidence Labels**
- **`VERIFIED`**: Directly executed or cross-checked at runtime / against live local SQL Server metadata in this audit.
- **`READ`**: Directly inspected in repository source files (path and line cited).
- **`UNKNOWN`**: Could not be confirmed without production config, stakeholder input, or runtime integration tests.

---

## Executive Summary

DAF-BMS has evolved far beyond its outdated `README.md` into a large multi-portal Building & Property Management System (**35 API controllers + 1 helper**, **~90 EF Core entities / 93 SQL tables**, **45 Angular component directories**, **3 background hosted services**, and **40 EF Core migrations**). The **strongest engineering** lives in the newer **Rental Onboarding / Pricing / ArifPay / Refund / Historical Deposit Reconciliation** pipeline and **Vendor Management**, where the developer applied `sp_getapplock`, `Serializable` transactions, `RowVersion`, filtered idempotency indexes, double server-to-server payment verification, and maker-checker patterns.

However, **as a foundation for a multi-organization rebuild, the codebase cannot be carried forward as-is**:

1. **Systemic multi-organization isolation failure (`Critical`)**: `BmsDbContext` has **zero** global query filters on `OrganizationId`, `PropertyId`, or `TenantId` (`VERIFIED` in schema / `READ` in code); **46 of 93 tables** lack an `OrganizationId` column (`VERIFIED`); `CurrentUserService.IsAdmin` lets org-level `Admin` bypass scoping across the platform (`READ`); and 12+ services perform no org scoping at all (`READ`).
2. **Severe financial & leasing correctness bugs (`Critical`/`High`)**:
   - Staff-created leases signed by tenants generate **duplicate security deposit invoices** due to mismatched `BillingKey` strings (`READ`).
   - Signed leases **cannot be handed over** (`CompleteHandoverAsync` rejects `LeaseStatus.Signed`) (`READ`).
   - General ledger (`AccountingService`) allows negative/empty/`0.01`-imbalanced entries, and `TechnicalOperationsService` double-counts material expenses and credits Bank (`1010`) directly on work order close (`READ`).
   - **Manual payment entry + proof upload + two-person maker-checker approval was disabled/removed** in favor of ArifPay hosted checkout (`READ`).
3. **Critical security gaps (`Critical`/`High`)**: Privilege escalation to `SuperAdmin` in User/RBAC APIs, hardcoded default passwords seeded unconditionally on startup (and committed in docs), path traversal in `DocumentService`/`FileService`, unrestricted arbitrary file uploads in Tenant Portal, stored SVG XSS risk on public unit images, DOM XSS in `invoice-pdf.service.ts`, plaintext refresh tokens with missing session revocation, brute-forceable 6-digit password reset OTP with no rate limiting, and fail-open RBAC fallback for `/api/rbac` (`READ`).
4. **Build/test reality (`VERIFIED`)**: Backend builds (`0` errors, `10` NuGet vulnerability warnings) and passes **288/288** tests on **EF Core InMemory** (though `BMS.Application.Tests` is **omitted from `BMS.slnx`** and requires `DOTNET_ROLL_FORWARD=Major` without .NET 10 installed). Frontend builds (`0` errors, exceeds initial and CSS budgets, 21 CommonJS warnings) but **17/178 tests fail** across 3 suites. **45 npm vulnerabilities** (5 critical, 17 high, 23 moderate) and **3 vulnerable transitive NuGet packages** (2 high, 1 moderate) exist.
5. **Major structural debt & module overlap (`High`)**: Multiple 1,700–4,500+ line monoliths (e.g., `inventory-workspace.ts/.html/.css` = **10,805 raw lines**, `MoveOutsController.cs` = **1,979 lines**), 3 vendor UI surfaces, 5 maintenance/work-order surfaces, 0% i18n on ~35 operational modules, hardcoded `$` alongside `ETB`, and **zero HR & Payroll code**.

**Bottom line:** **Do not fork the whole monolith.** Start clean with a multi-tenant-first core, strict modular boundaries for Finance / Utilities / HR & Payroll, and **port the proven rules and isolated services** listed in Section 6 (especially `RentalPricingService`, `LeaseAllocationGuard`, `RentalAccounting`, `ArifPayGateway`, `RentalRefundService`, `HistoricalDepositReconciliationService`, and `VendorManagementService`).

---

## 1. Architecture, Tech Stack, Versions & Build/Run

### 1.1 Solution & Repository Structure
- **Backend** (`backend/BMS.slnx`, `READ`): Clean Architecture layout (`BMS.Domain`, `BMS.Shared`, `BMS.Application`, `BMS.Infrastructure`, `BMS.API`). **`BMS.Application.Tests` exists on disk but is NOT listed in `backend/BMS.slnx`** (`READ`).
- **Frontend** (`frontend/`, `READ`): Angular 21 standalone-component SPA with lazy-loaded routes. No NgModules.
- **Docs** (`docs/`, 18 files + root `README.md`, `READ`): Heavily drifted from actual code (see Section 4).
- **Artifacts** (`migration-recovery/BMS.Infrastructure.Migrations.AddEnterprisePMSPlatform.decompiled.cs`, `READ`): Decompiled migration recovery file left in repository root.

### 1.2 Exact Stack & Versions (`READ`)
| Layer | Technology / Package | Version | Source |
|---|---|---|---|
| Backend Runtime | .NET / ASP.NET Core | `net10.0` (machine has SDK `11.0.101`, runtimes `8.0.34` & `11.0.1` only) | `backend/*/*.csproj`, `VERIFIED` via `dotnet --list-sdks` |
| ORM / DB | EF Core SQL Server / SQL Server (`DafPmsDb`) | `10.0.10` | `BMS.Infrastructure.csproj`, `appsettings.json` |
| Auth | ASP.NET Identity + JwtBearer | `10.0.10` | `BMS.API.csproj`, `BMS.Infrastructure.csproj` |
| Mapping / Validation / CQRS | AutoMapper / FluentValidation / MediatR | `16.3.0` / `12.1.1` (`AspNetCore 11.3.0`) / `12.5.0` | `BMS.Application.csproj`, `BMS.API.csproj` |
| Email / API Docs | MailKit / Swashbuckle.AspNetCore | `4.17.0` / `8.1.1` | `BMS.Infrastructure.csproj`, `BMS.API.csproj` |
| Crypto override | `System.Security.Cryptography.Pkcs` | `10.0.15` | `BMS.Infrastructure.csproj` |
| Backend Tests | xUnit / Moq / EF Core InMemory / Test.Sdk | `2.9.3` / `4.20.72` / `10.0.12` / `17.14.1` | `BMS.Application.Tests.csproj` |
| Frontend Framework | `@angular/core` (Angular) | `^21.2.0` (`@angular/cli ^21.2.20`) | `frontend/package.json` |
| Language / Async | TypeScript / RxJS | `~5.9.2` / `~7.8.0` | `frontend/package.json` |
| UI Utilities | `chart.js` / `jspdf` / `jsbarcode` / `qrcode` | `^4.5.1` / `^4.2.1` / `^3.12.3` / `^1.5.4` | `frontend/package.json` |
| Frontend Tests | Vitest / jsdom | `^4.0.8` / `^28.0.0` (resolved `v4.1.10`) | `frontend/package.json`, `VERIFIED` |

### 1.3 Architectural Patterns & Coupling (`READ`)
- **Hybrid Application Pattern**: Most domains use traditional `IXxxService` implementations in `BMS.Infrastructure/Services/` (`DependencyInjection.cs:140-179`). Only `SystemSettings` uses MediatR CQRS (`BMS.Application/Features/SystemSettings/`).
- **Tight Frontend–Backend Build Coupling**: `frontend/angular.json:19` sets `"outputPath": "../backend/BMS.API/wwwroot"`. Running `npm run build` or `npm run build:backend` overwrites `backend/BMS.API/wwwroot/`, which `Program.cs:148-168` serves alongside `/api` with SPA fallback `browser/index.html`.
- **Dual-Layer RBAC**: `Program.cs:18-21,158-159` registers `RbacPermissionAuthorizationFilter` globally **and** `ModulePermissionMiddleware` before `UseAuthorization()`, plus `DynamicRoleAuthorizationHandler` and `SuperAdminRoleAuthorizationHandler`. `[HasPermission]` attributes are evaluated twice per request. Permissions come from both DB entities (`RbacDuty*`, `RoleClaims`) and `backend/BMS.API/role_permissions.json`.
- **Startup Side Effects**: `Program.cs:97-105` calls `BmsDbInitializer.SeedAsync(app.Services)` unconditionally in **all** environments (auto-migrating SQL Server + seeding roles, 9 privileged accounts, and sample data).

### 1.4 How to Build & Run (`VERIFIED` except startup/secrets noted as `READ`)
- **Prerequisites**: .NET 10 SDK/Runtime (or `DOTNET_ROLL_FORWARD=Major` on .NET 11), SQL Server (`localhost`, Windows Auth, DB `DafPmsDb`), Node.js 20+ / npm.
- **Required secret**: `JwtSettings:SecretKey` is blank in `backend/BMS.API/appsettings.json:27`; set via `dotnet user-secrets set "JwtSettings:SecretKey" "<32+-char-random-key>" --project BMS.API` (from `backend/`). `SmtpSettings` and `ArifPay:ApiKey` are optional (`ArifPay:Enabled` defaults to `false`).
- **Backend**: `cd backend && dotnet run --project BMS.API` → API `http://localhost:5000`, Swagger `http://localhost:5000/swagger` (Development only). Launch profile binds `0.0.0.0:5000` (`launchSettings.json`).
- **Frontend (dev)**: `cd frontend && npm install && npm start` → `http://localhost:4200` (auto-targets `http://localhost:5000` via `api.service.ts:279-281`).
- **Tests**: `dotnet test backend/BMS.Application.Tests/BMS.Application.Tests.csproj` (must target csproj directly because it is excluded from `BMS.slnx`); `cd frontend && npm test`.

---

## 2. Build, Test & Vulnerability Verification Results (`VERIFIED`)

| Check | Command | Result | Details |
|---|---|---|---|
| **Backend Build** | `DOTNET_ROLL_FORWARD=Major dotnet build backend/BMS.slnx --no-restore` | **PASS** (`0` errors, `10` warnings) | 1m53s. All 10 warnings are `NU1902`/`NU1903` vulnerable package advisories. |
| **Backend Tests** | `DOTNET_ROLL_FORWARD=Major dotnet test backend/BMS.Application.Tests/BMS.Application.Tests.csproj --no-restore` | **PASS** (**288/288**) | 33.56s. `BMS.Application.Tests` is **excluded from `BMS.slnx`**. |
| **Frontend Build** | `npx.cmd ng build --output-path <scratch>` | **PASS** (`0` errors, warnings) | 199.7s. **Initial bundle `607.96 kB`** exceeds `600 kB` warning budget (`143.89 kB` transfer). **`maintenance-workspace.css` `45.75 kB`** exceeds `32 kB` warning budget. **21 CommonJS/AMD bailout warnings** (`canvg`, `qrcode`, `jsbarcode`, `html2canvas`, `dijkstrajs`, `core-js`, `raf`, `rgbcolor`). Largest lazy chunks: `inventory-workspace` (`477.12 kB`), vendor (`410.89 kB`), `maintenance-workspace` (`274.49 kB`), `technical-workspace` (`233.00 kB`), `html2canvas` (`202.84 kB`), `leases` (`172.38 kB`). |
| **Frontend Tests** | `npx.cmd ng test --watch=false` | **FAIL** (**161 passed, 17 failed / 178**) | **3/24 suites failed**: `inventory-navigation.spec.ts` (12 fails: `TypeError: api.myAccess is not a function` in `auth.guard.ts:143`); `maintenance-workspace.spec.ts` (1 fail: sidebar index assertion `-1 != 3`); `rent-requests.spec.ts` (4 fails: `NG0201: No provider found for ActivatedRoute`). *(Running raw `npx vitest run` failed 21/24 suites because it skips Angular's jsdom config.)* |
| **NuGet Audit** | `dotnet list ... package --vulnerable --include-transitive` | **3 vulnerable transitive packages** | `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.10` (**Moderate**, GHSA-47j5-f64q-w7xc), `Microsoft.Extensions.Identity.Core 10.0.10` (**Moderate** + **High**, GHSA-fq9x-gv3c-8fxr), `Microsoft.Bcl.Cryptography 10.0.2` (**High**, GHSA-jhxf-6qff-p2jg). |
| **npm Audit** | `npm.cmd audit --json` & `--omit=dev` | **45 total** (**5 critical, 17 high, 23 moderate**); **7 prod** (**2 high, 5 moderate**) | **Prod**: `dompurify <=3.4.18` (High, 7 XSS/bypass advisories), `@angular/core`, `@angular/compiler`, `@angular/common`, `@angular/forms`, `@angular/platform-browser`, `@angular/router` (Moderate — GHSA-p297-fm68-3q8c, GHSA-hh8m-fm6v-7cvg; router flagged High in full graph). **Critical (dev/build chain)**: `@angular/build` (direct), `cross-spawn`, `piscina`, `proxy-addr`, `vite`. **High (transitive)**: `@angular/cli` (direct), `@modelcontextprotocol/sdk`, `beasties`, `body-parser`, `brace-expansion`, `css-select`, `domutils`, `fast-uri`, `htmlparser2`, `http-cache-semantics`, `parse5`, `source-map-js`, `tar`, `undici`, `zod`. |
| **Local DB Parity** | `sqlcmd` vs `Migrations/` | **MATCH** (`40` / `40`) | `DafPmsDb` is `ONLINE`, **93** base tables, **40** migrations in repo = **40** in `__EFMigrationsHistory` (latest: `20261210063650_AddEnterpriseRbacSchema`). |

### 2.1 Test Distribution & What Tests Do NOT Prove (`VERIFIED` + `READ`)
- **Backend test skew** (288 total): **151 (52%)** test RBAC only (`ModulePermissionAuthorizationTests`: 76, `RolePermissionStoreTests`: 75). `InventoryTechnicalWorkflowTests` (partial across 4 files): 35, `RentalOnboardingTests`: 21, `InventoryAccountingInvariantTests`: 21, `TechnicianPortalWorkflowTests`: 21, `EnterpriseRbacTests`: 9, `BuildingPropertyTests`: 7, `ArifPayGatewayTests`: 4, `SystemSettings`: 4, `UtilityBillingCalculationTests`: 3, `OwnerStatementCalculationTests`: 3, `CorrectTenantOnboardingMigrationTests`: 2, `MaintenanceManagementWorkflowTests`: 2, `AccountingJournalBalanceTests`: 2, `DatabaseModelCoverageTests`: 2, `PublicUnitsTests`: 1.
- **Zero backend tests** for: `LeaseService`, `InvoiceService`, `PaymentService`, `MoveOutsController`, `TenantService`, `DocumentService`, `VendorManagementService`, `AuthService`, `UserService`, `NotificationHostedService`, and **cross-organization isolation**.
- **What EF Core InMemory tests DO NOT prove**: SQL Server check constraints, filtered unique indexes, FK `DeleteBehavior` / cascades, `RowVersion` concurrency conflicts, `sp_getapplock`, `IsolationLevel.Serializable` locking/deadlocks, migration scripts, HTTP auth/middleware pipeline, file upload validation, or multi-instance race conditions.
- **Frontend test skew** (24 specs): 6/24 (50/121 source `it()` blocks) test Inventory only. **0 spec files** for `auth.guard.ts`, `leases`, `lease-prepare`, `move-outs`, `tenant-move-out`, `tenants`, `units`, `properties`, `owners`, `payments`, `invoices`, `accounting`, `reports`, `documents`, `utilities`, `assets`, `dashboard`, `sidebar`, `settings`, `login`, `audit-logs`, `notifications`, `translation.service.ts`, `invoice-pdf.service.ts`, `tenant-portal/*`.

---

## 3. Complete System Inventory

### 3.1 Backend API Controllers (`backend/BMS.API/Controllers/`, 36 files = 35 controllers + 1 helper, `READ`)

| # | Controller / Base Route | Class Auth | Key Endpoints / Coverage | Status | Key Auth / Org Gaps |
|---|---|---|---|---|---|
| 1 | `AccountingController` (`api/accounting`) | `[Authorize]` | `GET/POST chart-of-accounts`, `GET/POST journal-entries`, `GET financial-summary` | Complete | No org scoping; `POST` uses `Organizations.FirstOrDefaultAsync()` |
| 2 | `AccountVerificationController` (`api/Auth`) | `[Authorize(Roles="Tenant")]` | `GET verification-status`, `POST send-email-verification`, `POST verify-email` | Complete | In-memory unbounded throttle dictionary |
| 3 | `ArifPayPaymentsController` (`api/payments/arifpay`) | `[Authorize]` | `GET events/unknown`, `historical-deposits` (`GET`, `evidence`, `review`, `confirm`), `attempts` (`GET`, `/{id}`, `verify`, `investigate`, `evidence` GET/POST, `refunds` GET/POST), `invoices/{id}/checkout`, `POST notify` (`[AllowAnonymous]`), `refunds/{id}/{approve\|confirm}` | Complete | `Admin` bypasses org; `notify` has no rate limit |
| 4 | `AssetsController` (`api/assets`) | `[Authorize]` | `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | Complete | **IDOR**: `Tenant` & other-org users can read any asset |
| 5 | `AuditLogsController` (`api/auditlogs`) | `[Authorize]`, `HasPermission(AuditLog:View)` | `GET` | Complete | No org scoping (leaks all orgs' logs & query strings) |
| 6 | `AuthController` (`api/auth`) | `[Authorize]` | `login`, `register`, `refresh`, `forgot-password`, `reset-password` (`[AllowAnonymous]`), `change-password`, `logout` | Complete | Enumeration, no rate limit, OTP lockout missing, plaintext refresh token, no JWT revocation |
| 7 | `BuildingsController` (`api/buildings`) | `[Authorize]` | Buildings CRUD, `property-options`, Floors CRUD | Complete | Reads & floors unscoped; `OrganizationId==null` bypasses checks |
| 8 | `DocumentsController` (`api/documents`) | `[Authorize]` | `GET`, `GET {id}`, `POST upload`, `DELETE {id}`, `GET {id}/download` | Partial | Path traversal via `DocumentType`; no magic bytes; staff unscoped; `document.OrganizationId == tenant.Id` bug |
| 9 | `InventoryController` (`api/inventory`) | `[Authorize(Roles=13 roles)]` | ~47 endpoints: catalog, warehouses, locations, stock, receipts, reservations, issues, returns, transactions/reverse, adjustments, cycle-counts, transfers, alerts, batches, serials, reports, settings/reconcile | Complete | Broad class-level read role list (`Technician`, `Viewer`, `Support`) |
| 10 | `InvoicesController` (`api/invoices`) | `[Authorize]` | `GET`, `GET {id}`, `GET lease/{id}`, `POST`, `mark-overdue`, `apply-late-fees` | Complete | `Admin` bypasses org scoping |
| 11 | `LeasesController` (`api/leases`) | `[Authorize]` | CRUD, `terminate`, `agreement-draft`, `send-to-tenant`, `handover`, `sign`, `my`, `pdf` | Partial | `send-to-tenant` lacks size/magic-byte check; `Signed` handover bug |
| 12 | `MaintenanceManagementController` (`api/maintenance-management`) | `[Authorize]` | ~30 endpoints: dashboard, lookups, requests, work-orders, attachments, technicians, preventive, parts, quotations, expenses/post-finance, budgets, reports, audit | Complete | Zero action-level `[Authorize]`/`[HasPermission]`; lookups unscoped; serves attacker MIME |
| 13 | `MaintenanceRequestsController` (`api/maintenance-requests`) | `[Authorize]` | `GET`, `POST` (Tenant), `POST {id}/decision` | Complete | Staff reads/decisions unscoped across orgs |
| 14 | `MoveOutsController` (`api/move-outs`, `api/moveouts`) | `[Authorize(Roles=5 roles)]` | ~18 endpoints: CRUD, summary, reports, lookup-unit, review, inspection, meters, assets, keys, settlement, deposit, close-lease, turnover, timeline, reopen | Partial | 1,979-line fat controller; 17 bare `catch {}`; no tx/lock; unscoped turnover endpoints |
| 15 | `NotificationsController` (`api/notifications`) | `[Authorize]` | `GET`, `unread-count`, `read`, `read-all`, `announce` CRUD | Complete | `announce` broadcasts to **all orgs'** tenants |
| 16 | `OrganizationsController` (`api/organizations`) | `[Authorize]` | `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | Complete | **IDOR**: no org scoping; Org A manager can create/delete Org B |
| 17 | `OwnersController` (`api/owners`) | `[Authorize]` | Owners CRUD, properties assign, statements `GET`/`generate`/`status` | Partial | No org scoping; FK bug (`OrganizationId` unset on `OwnerStatement`) |
| 18 | `PaymentsController` (`api/payments`) | `[Authorize]` | `GET`, `GET {id}`, `GET invoice/{id}`, `POST` (**throws disabled error**) | Partial | Manual `POST` disabled; `Admin` bypasses org on reads |
| 19 | `ProcurementController` (`api/procurement`) | `[Authorize]` | 21 endpoints: requests, orders, receipts, quotations (explicit `[HasPermission]`) | Complete | Good explicit permission attributes |
| 20 | `PropertiesController` (`api/properties`) | `[Authorize]` | `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | Complete | No org scoping |
| 21 | `PropertyContextResolver.cs` | *(static helper)* | Resolves `(PropertyId, OrganizationId)` for legacy buildings | N/A | Unscoped fallback when orgId null & 1 property exists |
| 22 | `RbacController` (`api/rbac`) | `[Authorize]` | `my-access`, `catalog`, roles CRUD/seed/reset, users CRUD/access/reset-pw, duties, legacy-groups, history | Complete | **Unmapped in middleware**; no org scoping; **SuperAdmin escalation** |
| 23 | `RentRequestsController` (`api/rentrequests`) | `[Authorize]` | List, pending, approved, approve/reject/conditional/request-info, my, upload-proof, accept-offer, checkout, additional-info, payment-proof | Complete | `Admin` bypasses org; `upload-proof` lacks magic bytes/ext allowlist |
| 24 | `ReportsController` (`api/reports`) | `[Authorize]` | `dashboard`, `monthly-revenue`, `occupancy-trend`, `expiring-leases`, `outstanding-invoices`, `occupancy`, `expiring-documents` | Complete | Zero org scoping (global aggregates); no action-level attributes |
| 25 | `RolePermissionsController` (`api/rolepermissions`) | `[Authorize]` | `GET`, `POST` | Complete | Any auth user reads map; non-SuperAdmin can edit own role |
| 26 | `SystemSettingsController` (`api/system-settings`) | Mixed | `GET status` (`[AllowAnonymous]`), `GET`, `PUT`, `PUT maintenance` | Complete | Global (not per-org); any auth user reads settings |
| 27 | `TechnicalOperationsController` (`api/technical`) | `[Authorize]` | ~44 endpoints: dashboard, requests, WOs, labor, preventive, assets, inspections, incidents, utilities, vendors, contracts, warranties, reports, approvals, alerts, settings | Complete | Overlaps `MaintenanceManagement`/`WorkOrders`; partial org bypass; double JE |
| 28 | `TechnicianPortalController` (`api/technician-portal`) | `[Authorize(Roles="Technician")]` | Overview, assigned WOs, report, status, labor, timesheets, schedule, materials, photos | Complete | Good ownership scoping & photo magic-byte validation |
| 29 | `TenantPortalController` (`api/tenant-portal`) | `[Authorize(Roles="Tenant")]` | Overview, renew-lease, profile, documents, invoices, payments (**disabled**), maintenance-requests, support, move-out, move-out/upload | Partial | 1,483-line fat controller; **unrestricted file upload**; 9 bare `catch {}` |
| 30 | `TenantsController` (`api/tenants`) | `[Authorize]` | CRUD, documents list/preview/download/upload/delete | Complete | CRUD unscoped; `idFile` & `documents` lack magic bytes/size limit |
| 31 | `UnitsController` (`api/units`) | `[Authorize]` | `public*` (`[AllowAnonymous]`), CRUD, images GET/POST | Complete | **SVG XSS** on public image endpoint; `Admin` bypasses org |
| 32 | `UsersController` (`api/users`) | `[Authorize]` | `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `GET roles` | Complete | No org scoping; **can assign/delete `SuperAdmin`** |
| 33 | `UtilitiesController` (`api/utilities`) | `[Authorize]` | meters, readings, bills status | Partial | No org scoping; rollover bypass; ignores tariffs; no Invoice/GL link |
| 34 | `VendorManagementController` (`api/vendor-management`) | `[Authorize]` | directory, dashboard, lookups, services, charges/payments/cancel, activities, quotations, approved-requests, orders | Complete | No action-level `[HasPermission]`; backend service IS org-scoped |
| 35 | `VendorsController` (`api/vendors`) | `[Authorize]` | directory CRUD, contracts | Partial | Legacy overlap with `VendorManagementController`; org-scoped |
| 36 | `WorkOrdersController` (`api/work-orders`) | `[Authorize]` | CRUD, status, materials, preventive-schedules | Partial | **Technician IDOR** (`?technicianId=` override); no org scoping |

### 3.2 Frontend Screens & Routes (`frontend/src/app/components/`, 45 directories, `READ`)
All active screens call real backend APIs (0 mock-data stubs).

- **Complete (core/admin/portals)**: `accounting` (hardcodes `$`), `approved-applications` (child of `leases`), `assets` (legacy overlap), `audit-logs`, `buildings`, `dashboard` (`OnPush`, i18n), `inventory` (monolithic 14,470 lines; contains **dead `inventory.ts`**), `invoices`, `lease-prepare`, `leases` (2,377 lines), `login` (i18n), `maintenance` (public page), `maintenance-management` (7,079 lines, CSS near 64 kB limit), `move-outs` (4,467 lines, native `alert`/`confirm`), `notifications`, `owners` (hardcodes `$`), `properties`, `property-configuration` (1,329 lines), `public` (6 pages, i18n), `register` (i18n), `rent-requests` (child of `leases`), `rental-offer-charges` (helper), `reports`, `settings` (1,113 lines), `shared` (4 widgets), `sidebar` (1,556 lines, i18n), `technical` (6,225 lines, hardcodes `$`), `technician-portal` (3,324 lines), `tenant-move-out` (2,802 lines), `tenant-portal` (9 files, 8 routes), `tenants` (1,160 lines), `units` (1,510 lines), `users` (Team/Roles/Duties/History tabs, 2,438 lines), `utilities` (overlaps `/technical/meters|tariffs|consumption`), `vendor-management`, `vendors` (legacy, hardcodes `$`), `work-orders` (legacy, hardcodes `$`).
- **Partial**: `documents` (no versioning/approval/inline preview/tags/retention), `payments` (`recordPayment()`/`paymentForm` dead with no template form; ArifPay reconciliation + historical deposits + refunds only), `tenant-payments` (ArifPay-only, no manual proof upload).
- **Stub-like**: `procurement` (9-line read-only summary; overlaps `/inventory/procurement`).
- **Dead / Shadowed / Unrouted**:
  - `maintenance-requests` component — **shadowed** by redirect at `app.routes.ts:186-188` (component route at `app.routes.ts:273-277` unreachable).
  - `technical-incidents` component — **shadowed** by `technical/:section` (`app.routes.ts:175-179` vs `189-194`).
  - `tenant-unit-detail` (1,196 lines), `tenant-units` (142 lines), `inventory/inventory.ts` (26.1 KB), `app.html` (Angular boilerplate) — **0 references anywhere**.
- **Missing**: Organizations management UI / org switcher, Manual payment submission + proof upload + maker-checker queue, HR & Payroll (entire module — 0 hits across backend and frontend).

### 3.3 Database Tables (93 tables in `DafPmsDb`, `VERIFIED`)
- **Identity & RBAC (10)**: `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims` (renamed from `AspNet*`), `RbacDutyDefinitions`, `RbacDutyRoles`, `RbacUserDutyLinks`.
- **Core Property & Leasing (18)**: `Organizations`, `Properties`, `Owners`, `OwnerProperties`, `OwnerStatements`, `Buildings`, `Floors`, `Units`, `UnitImages`, `Tenants`, `LegalDocuments`, `Documents`, `RentRequests`, `UnitReservations`, `Leases`, `LeaseEscalations`, `MoveOutRequests`, `Assets`, `AssetCategories`, `AssetTransfers`. *(20 counting Asset sub-tables.)*
- **Finance, Payments & Utilities (12)**: `ChartOfAccounts`, `JournalEntries`, `JournalEntryLines`, `Invoices`, `Payments`, `PaymentAttempts`, `GatewayEvents`, `PaymentRefunds`, `UtilityMeters`, `MeterReadings`, `UtilityTariffs`, `UtilityBills`.
- **Inventory & Procurement (25)**: `InventoryCategories`, `InventoryItems`, `InventoryUnits`, `InventoryUnitConversions`, `InventoryBrands`, `InventoryAlerts`, `InventorySettings`, `Warehouses`, `StorageLocations`, `InventoryStocks`, `InventoryTransactions`, `StockReservations`, `InventoryBatches`, `InventorySerialNumbers`, `PurchaseRequests`, `PurchaseRequestLines`, `SupplierQuotations`, `SupplierQuotationLines`, `PurchaseOrders`, `PurchaseOrderLines`, `GoodsReceipts`, `GoodsReceiptLines`, `CycleCounts`, `CycleCountLines`, `WarehouseTransfers`, `WarehouseTransferLines`. *(26 tables including `InventorySettings`.)*
- **Vendors (5)**: `Vendors`, `VendorContracts`, `VendorCharges`, `VendorPayments`, `VendorActivities`.
- **Maintenance & Technical (15)**: `MaintenanceRequests`, `WorkOrders`, `WorkOrderMaterials`, `WorkOrderLaborSessions`, `PreventiveSchedules`, `TechnicalInspections`, `InspectionFindings`, `TechnicalIncidents`, `AssetWarrantyClaims`, `TechnicalSettings`, `TechnicianProfiles`, `MaintenanceActivityLogs`, `MaintenanceExpenses`, `MaintenanceBudgets`, `MaintenanceQuotations`, `MaintenanceAttachments`. *(16 tables.)*
- **Platform (4)**: `Notifications`, `AuditLogs`, `SystemSettings`, `__EFMigrationsHistory`.
- **Row data note (`VERIFIED`)**: Local `DafPmsDb` holds sample/seed data (44 non-empty tables, e.g., `1` Org, `1` Property, `1` Building, `7` Floors, `36` Units, `1` Tenant, `1` Lease, `1` Invoice, `10` Users, `17` Roles, `124` AuditLogs).

### 3.4 Background Jobs (`backend/BMS.Infrastructure/Services/`, 3 hosted services, `READ`)
| Job | Schedule | Status | Key Issues |
|---|---|---|---|
| `NotificationHostedService` | Every 24h (3s initial delay) | Partial | **Multi-tenant leak** (sends all orgs' alerts to all staff); exact `DateTime ==` misses non-midnight timestamps; hardcoded 5% late fee; no distributed lock; drifts daily |
| `InventoryMonitoringHostedService` | Hourly | Partial | Manually `new`s `InventoryManagementService`; no per-org try/catch; no distributed lock |
| `RentalPaymentMonitoringService` | Every 2 min | Complete | Uses `LeaseAllocationGuard`, but no distributed lock (duplicate ArifPay polls across instances) & no per-attempt try/catch |

---

## 4. Requirements & Target-State Gap Table

### 4.1 Target Needs vs Current Codebase
| Requirement / Need | Documented? | Implemented Status | Evidence | Gap / Risk |
|---|---|---|---|---|
| **Multi-organization data separation** | Partial (`DAF_PROPERTY_MANAGEMENT_FEATURES.md:191-200` notes no Org UI) | **Missing / Broken** | `BmsDbContext.cs` (0 org filters); `46/93` tables lack `OrganizationId` (`VERIFIED`); `CurrentUserService.cs:50`; 12+ unscoped services; no Org UI/switcher | **Blocker.** Complete redesign with mandatory `OrganizationId` on tenant-scoped tables, global query filters, composite unique indexes, and strict `IsSuperAdmin` vs `IsOrgAdmin`. |
| **Manual payments + proof upload + 2-person approval** | Contradictory (`TENANT_REGISTRATION_PAYMENT_WORKFLOW.md` describes it; `TENANT_ONBOARDING_IMPLEMENTATION.md:9,29` says disabled) | **Missing (disabled)** | `PaymentService.cs:77`, `RentRequestService.cs:162`, `TenantPortalController.cs:258` throw errors; `payments.ts` has dead form; `tenant-payment.ts` is ArifPay-only. Maker-checker exists **only** for refunds (`RentalRefundService.cs:59`) & historical deposits (`HistoricalDepositReconciliationService.cs:52`). | **Blocker.** Must build manual submission, hardened proof upload (magic bytes + private storage), pending approval queue, and strict `SubmittedBy != ApprovedBy` enforcement (keep ArifPay behind a feature flag). |
| **Document management** | Yes (`README.md`, `FULL_SYSTEM_SPECIFICATION.md`) | **Partial** | `DocumentsController.cs`, `DocumentService.cs`, `documents.ts` (upload/filter/download/delete/expiry) | Path traversal bug, no magic bytes, no versioning, no approval workflow, no inline preview, no tags/retention/visibility ACLs, no staff org scoping. |
| **Core: Property, Tenants, Leasing, Maintenance, Vendors** | Yes | **Built (uneven quality)** | 35 controllers, 45 UI dirs | Heavy overlap (3 vendor UIs, 5 maintenance/WO surfaces), duplicate deposit bug, broken `Signed` handover, massive monoliths, no org isolation, hardcoded `$` vs `ETB`, 0% i18n on operational modules. |
| **Finance module boundary (external devs)** | Embedded | **Tightly coupled** | `AccountingService`, `Invoices`, `Payments`, `Reports`, `Owners` share DB, `api.service.ts` (2,237 lines), and SPA | No API/event contract, ledger bugs (double-counting, imbalance, negative entries), no GL posting from vendors/utilities/owners. |
| **Utility module boundary (external devs)** | Embedded | **Tightly coupled / Partial** | `UtilitiesController`, `UtilityService`, `utilities.ts` + duplicate `/technical/meters|tariffs|consumption` | Ignores `UtilityTariff`, rollover bypass, 4-char `BillNumber` collision, no org scoping, no Invoice/GL integration. |
| **HR & Payroll module boundary (external devs)** | Not in code | **Missing (clean slate)** | `VERIFIED`: 0 matches for `Payroll`/`Salary`/`Employee`/`HRModule`/`LeaveRequest`/`Attendance`/`Payslip` in backend/frontend | Clean opportunity to define API/auth/org-id contracts upfront before external developers begin. |

### 4.2 Major Documentation vs Code Drift (`READ`)
- **Refresh tokens**: `README.md:62` & `FULL_SYSTEM_SPECIFICATION.md:175,187` claim rotation/support, but frontend `api.service.ts:2206-2209` has **zero** refresh-token logic (forces logout on any `401`).
- **Uploads path**: `README.md` says uploads are public at `/uploads/{filename}`; `Program.cs:129-137` intentionally returns **404** for `/uploads/*` (good security change not reflected in README).
- **Roles & scope**: `README.md` / `ERD.md` / `PLATFORM_OVERVIEW.md` describe 3–4 roles and 11 tables; code has **17 roles**, **93 tables**, Enterprise RBAC Duties, Inventory, Technical, Maintenance Management, Vendor Management, Technician Portal, Move-Outs, Owners, Utilities, and ArifPay.
- **MFA & banking scope**: `FULL_SYSTEM_SPECIFICATION.md:39` claims MFA (no UI exists) and line 255 marks banking API out-of-scope (ArifPay checkout IS implemented).
- **Charting library**: `README.md:72` claims `ng2-charts`; `frontend/package.json:21` uses `chart.js` directly.
- **Plaintext credentials in docs**: `FULL_SYSTEM_SPECIFICATION.md:397-402` commits default seeded passwords in markdown (values omitted).
- **Pre-implementation gap doc**: `INVENTORY_TECHNICAL_GAP_ANALYSIS.md` lists modules as missing that have since been built.
- **Undocumented live features**: Amharic i18n, Theme Studio, `confirmationInterceptor`, and `MaintenanceManagement` workspace are absent from older docs.

---

## 5. Ranked Findings (Critical / High / Medium / Low)

### Critical

- **C1 — Cross-Organization Data Breach (Missing Isolation & `IsAdmin` Bypass)** `(VERIFIED schema / READ code)`
  - *Evidence:* `BmsDbContext.cs` (all 59 `HasQueryFilter` calls check `!IsDeleted` only); **46/93 SQL tables** lack `OrganizationId` (including `Buildings`, `Floors`, `Units`, `Tenants`, `Leases`, `Invoices`, `Payments`, `PaymentRefunds`, `Assets`, `Notifications`, `AuditLogs`, `SystemSettings`, `InventoryStocks`, `InventoryTransactions`, `StockReservations`); `CurrentUserService.cs:50` (`IsAdmin` includes `"Admin"` + `"SuperAdmin"`); unscoped services: `BuildingService`, `AssetService`, `WorkOrderService`, `AuditLogService`, `AccountingService`, `ReportService`, `PropertyService`, `OwnerService`, `UtilityService`, `OrganizationService` (Org A can delete Org B), `TenantService`, `UserService`, `RbacService`, `NotificationService.cs:93-96`, `NotificationHostedService.cs:111-118`, `MaintenanceManagementService.cs:270-272`.
  - *Fix:* Add `OrganizationId` to all tenant-owned tables (with composite unique keys `(OrganizationId, Code)`). Enforce EF Core global query filters keyed on `ICurrentUserService.OrganizationId` (bypassable only via explicit `IsSuperAdmin`, never `Admin`). Add cross-org integration tests expecting `404`.

- **C2 — Privilege Escalation to `SuperAdmin` in User & RBAC APIs** `(READ)`
  - *Evidence:* `UserService.cs:74-77,105-115`, `RbacService.cs:450-515`, `RolePermissionsController.cs:25-31`. Non-`SuperAdmin` holders of `Administration:Team:*` or `Administration:Roles:Edit` can assign `SuperAdmin`/`IsFullAccess` roles, delete/reset passwords of `SuperAdmin` users, or edit permissions of their own role.
  - *Fix:* Restrict `SuperAdmin`/`IsFullAccess` mutations strictly to `SuperAdmin`; block self-role permission escalation; scope users and custom roles by `OrganizationId`.

- **C3 — Hardcoded Default Passwords Seeded Unconditionally & Committed in Docs** `(READ)`
  - *Evidence:* `BmsDbInitializer.cs:73-81,281` (9 accounts + backfill literal); `Program.cs:97` calls `SeedAsync` without `IsDevelopment()` guard; `docs/FULL_SYSTEM_SPECIFICATION.md:397-402` exposes defaults in markdown.
  - *Fix:* Gate sample/demo seeding strictly behind `env.IsDevelopment()`. Read initial prod `SuperAdmin` password from secure env/KeyVault and force password change on first login. Remove passwords from docs and rotate deployed credentials.

- **C4 — Path Traversal in Document Upload & File Resolution** `(READ)`
  - *Evidence:* `DocumentService.cs:146-147` derives folder name from unvalidated `dto.DocumentType.Replace(" ", "_")`; `FileService.cs:59-60,80-83` (`GetAbsolutePath`, `GetSecureAbsolutePath`) perform no `Path.GetFullPath` + root-prefix validation.
  - *Fix:* Map `DocumentType` through a strict enum/allowlist slug; canonicalize paths with `Path.GetFullPath` and assert `resolved.StartsWith(root + Path.DirectorySeparatorChar, OrdinalIgnoreCase)`.

- **C5 — Unrestricted Arbitrary File Upload in Tenant Portal** `(READ)`
  - *Evidence:* `TenantPortalController.cs:992-1019` (`UploadMoveOutDocument`: no size, extension, or magic-byte checks), `224-234` (`UploadDocument`: no ext/magic bytes); `TenantService.cs:320-350` (no ext, magic bytes, or size limit). Files written under `wwwroot/uploads/`.
  - *Fix:* Centralize upload validation (allowlist extensions, magic-byte sniffing, strict size caps, random server filenames) matching `TechnicianPortalService.UploadPhotoAsync` and `RegistrationFileValidation`; store all files outside `wwwroot/` (or object storage).

- **C6 — Duplicate Security Deposit Billing** `(READ)`
  - *Evidence:* `RentalStaffAssignment.cs:23` sets `BillingKey = "{lease.Id}:Deposit:Staff"`, while `LeaseService.cs:346` sets `BillingKey = "{lease.Id}:Initial:Deposit"`. Staff-created leases subsequently signed by tenants get **two security deposit invoices**.
  - *Fix:* Use one canonical deposit `BillingKey` constant shared across both paths (plus a DB constraint/domain invariant prohibiting >1 non-void deposit obligation per lease).

### High

- **H1 — Stored XSS Risk via Public Unit Images & Attacker-Supplied MIME** `(READ)`
  - *Evidence:* `UnitService.cs:173-204` checks only `ContentType.StartsWith("image/")` (allows `image/svg+xml`); `UnitsController.cs:105-110,127-128` serves raw `ImageData` with client `ContentType` to `[AllowAnonymous]`. Same pattern in `MaintenanceManagementService.cs:1059,1094`, `RentRequestsController.cs:225`.
  - *Fix:* Allow raster images only (`.jpg,.jpeg,.png,.webp`) verified by magic bytes; derive `Content-Type` server-side; set `X-Content-Type-Options: nosniff` and `Content-Disposition: attachment` for non-images.

- **H2 — DOM XSS in Client-Side Invoice PDF Popup** `(READ)`
  - *Evidence:* `frontend/src/app/services/invoice-pdf.service.ts:168-196` calls `win.document.write(...)` interpolating `${invoice.invoiceNumber}` unescaped into `<title>`, `<span>`, and inline `onclick` JS (`a.download='${invoice.invoiceNumber}.jpg'`).
  - *Fix:* Avoid `document.write`; generate/download the Blob directly or escape/sanitize via DOM APIs (`textContent`, `addEventListener`).

- **H3 — Cross-Tenant & Cross-Technician IDOR** `(READ)`
  - *Evidence:* `AssetsController.cs:25-44` lets `Tenant` read all assets across orgs; `WorkOrdersController.cs:30-55,64-93` allows Technicians to override `?technicianId=` and read/mutate any work order; `MaintenanceRequestsController.cs:54-71` lets staff decide any org's request.
  - *Fix:* Enforce server-side `technicianId = currentUser.UserId` for self-service technicians; check ownership on every `{id}` endpoint; restrict tenant asset reads to leased unit/building assets.

- **H4 — Broken Lease Handover State Machine** `(READ)`
  - *Evidence:* `LeaseService.TenantSignLeaseAsync` (`line 329`) sets `LeaseStatus.Signed`, but `CompleteHandoverAsync` (`line 195`) rejects anything outside `(Active, ExpiringSoon, PendingCommencement)`. Also `LeaseAllocationGuard.cs:21-23` omits `SentToTenant`/`Signed` and lacks date-range overlap checks.
  - *Fix:* Include `Signed` (and `SentToTenant` for conflict checks) in an explicit lease state-transition matrix, and replace status-only unit checks with date-range overlap logic.

- **H5 — Double-Entry Ledger Integrity & Double-Counting Bugs** `(READ)`
  - *Evidence:* `AccountingService.cs:160-200` allows `0.01m` imbalance, negative amounts, empty `Lines`, dual debit+credit on one line, unvalidated accounts, wrong org (`FirstOrDefaultAsync`). `TechnicalOperationsService.cs:876-899` credits Bank (`1010`) on WO close with estimated-cost fallback and no idempotency, double-counting `InventoryOperations.PostInventoryJournalAsync` and overlapping `MaintenanceManagementService.cs:1554-1575` (which falls back to arbitrary Asset/Liability accounts). `VendorManagementService` posts no GL entries; `OwnerService.cs:254-266` omits `OwnerStatement.OrganizationId` (FK crash) and defaults ownership to `100%`.
  - *Fix:* Enforce `SUM(Debit) == SUM(Credit)` exact equality, positive single-sided lines, account/org validation, immutable posted entries with reversal JEs, and a single idempotent GL posting service.

- **H6 — Plaintext Refresh Tokens, Missing Session Revocation & Unusable Frontend Refresh** `(READ)`
  - *Evidence:* `AuthService.cs:147-169,224-262`; `AppUser.cs:36`; `DependencyInjection.cs:76-112` (no `SecurityStamp` check); frontend `api.service.ts:2206-2209` (no refresh flow — logs out immediately on any `401`).
  - *Fix:* Hash refresh tokens (SHA-256) in a dedicated table with rotation + reuse detection; check `IsActive`/lockout on refresh; revoke tokens + rotate `SecurityStamp` on password/role/status change; implement frontend silent refresh with single-flight queue.

- **H7 — Brute-Forceable 6-Digit Password Reset OTP & Zero Rate Limiting** `(READ)`
  - *Evidence:* `AuthService.cs:224-243` (`ResetPasswordAsync` lacks lockout/attempt counting); zero `AddRateLimiter`/`UseRateLimiter` in `Program.cs` (exposes `login`, `register`, `forgot-password`, `reset-password`, and anonymous `POST /api/payments/arifpay/notify`).
  - *Fix:* Add ASP.NET Core rate limiting on auth & webhook endpoints; enforce attempt cap/lockout on OTP reset; prefer high-entropy URL-safe reset tokens.

- **H8 — Fail-Open RBAC Route Mapping & Overly Broad Defaults** `(READ)`
  - *Evidence:* `DynamicRoleAuthorizationHandler.cs:68` (`if (access == null) return true;`, leaving `/api/rbac` unmapped); lines `62-64` allow `Tenant` broadly on `/api/rentrequests` and `/api/payments/arifpay`; `role_permissions.json` grants `Technician`/`Viewer` full module strings without `:View` scoping; `MaintenanceManagementController`, `VendorManagementController`, `ReportsController` rely solely on middleware with no action-level `[HasPermission]`.
  - *Fix:* Default `DetermineAccess` to fail-closed (`return false`); map all routes explicitly; apply least-privilege `:View` defaults; require explicit `[HasPermission]` on every controller action.

- **H9 — Broken `InventoryStock.RowVersion`, Missing DB Constraints & No Retry Strategy** `(VERIFIED schema / READ code)`
  - *Evidence:* `DafPmsDb` has only **2 CHECK constraints** (`CK_VendorCharges_Amounts`, `CK_VendorPayments_Amount`) and **5 `rowversion` columns** (`VERIFIED`). `InventoryStock.RowVersion` maps to `varbinary(max)` with **no concurrency token** (`BmsDbContextModelSnapshot.cs:1709-1711`). **0 occurrences** of `EnableRetryOnFailure`, `CreateExecutionStrategy`, or `DbUpdateConcurrencyException`. `InventoryStock` unique index only filters `StorageLocationId IS NULL AND BatchId IS NULL` (`BmsDbContext.cs:928-929`, `VERIFIED`).
  - *Fix:* Add `[Timestamp]`/`.IsRowVersion()` on critical aggregate roots (`InventoryStock`, `Invoice`, `Lease`, `Unit`, `JournalEntry`), DB CHECK constraints (non-negative balances/amounts, `Debit >= 0`, `Credit >= 0`, `EndDate > StartDate`), proper filtered unique indexes (`COALESCE`/separate indexes for nullable columns), and retry/concurrency handling.

- **H10 — Vulnerable Packages (Backend & Frontend)** `(VERIFIED)`
  - *Evidence:* 3 transitive NuGet packages (2 High: `Microsoft.Extensions.Identity.Core 10.0.10`, `Microsoft.Bcl.Cryptography 10.0.2`; 1 Moderate: `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.10`); **45 npm vulnerabilities** (5 Critical, 17 High, 23 Moderate; prod includes `dompurify <=3.4.18` High + 6 `@angular/*` Moderate/High).
  - *Fix:* In the new repo, start on latest patched `.NET 10` LTS / `Angular 21.2.x+` (or current LTS) with automated Dependabot/NuGet/npm audit gates in CI.

- **H11 — Manual Payment Proof & Two-Person Approval Missing** `(READ)`
  - *Evidence:* `PaymentService.cs:77`, `RentRequestService.cs:162`, `TenantPortalController.cs:258`, `payments.ts:80-162` (dead form), `tenant-payment.ts`.
  - *Fix:* Implement explicit `PendingSubmission → SubmittedWithProof → Verified/Rejected` state machine with separate `Payments:Submit` and `Payments:Approve` permissions and server-enforced `ApprovedByUserId != SubmittedByUserId`.

### Medium

- **M1 — Missing Soft-Delete Filters on 18+ Operational Entities** `(READ)`
  - *Evidence:* `BmsDbContext.cs:893-1042` (`InventoryItem`, `StorageLocation`, `InventoryStock`, `InventoryTransaction`, `StockReservation`, `InventoryBatch`, `InventorySerialNumber`, `PurchaseRequest`/`Order`/`GoodsReceipt`/`CycleCount`/`WarehouseTransfer` & lines, `WorkOrderMaterial`, `TechnicalIncident`, `TechnicalInspection`, etc.) lack `HasQueryFilter(!IsDeleted)` even though `SaveChangesAsync` soft-deletes them.
- **M2 — Permissive CORS (`AllowAll`), Missing Security Headers / HSTS, `TrustServerCertificate=True`** `(READ)`
  - *Evidence:* `Program.cs:84-90,122` (`AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()`); no `UseHsts()`, CSP, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`; `appsettings.json:24,41` (`TrustServerCertificate=True`, `AllowedHosts: "*"`).
- **M3 — Suppressed EF Warnings, Hand-Edited Migrations & Audit Save Flaws** `(READ)`
  - *Evidence:* `DependencyInjection.cs:37-38` ignores `PendingModelChangesWarning` and `MultipleCollectionIncludeWarning`; 5 migrations lack `.Designer.cs`; 1 empty migration (`20261209135528_AddEnterpriseRbac.cs`); `migration-recovery/` left in root; `BmsDbContext.cs:1255-1330` runs audit insert outside a transaction and serializes binary `FileData`/`PaymentProofData`/`ImageData`/`TenantSignatureData` into `AuditLogs` (plus `AuditLoggingMiddleware.cs:46` logs raw `QueryString`).
- **M4 — Race Conditions on Sequential Numbers & Missing Transactions** `(READ)`
  - *Evidence:* `CountAsync() + 1` in `LeaseService.cs:355,375`, `InvoiceService.cs:107`, `AccountingService.cs:174`, `OwnerService.cs:253`, `MaintenanceManagementService.cs:1554`, `TechnicalOperationsService.cs:884`; 4-char GUID collision in `UtilityService.cs:214`; missing tx in `AccountingService`, `LeaseService.TenantSignLeaseAsync`, `MoveOutsController.CloseLease`, `UtilityService.RecordReadingAsync`, `OwnerService.GenerateOwnerStatementAsync`.
- **M5 — Account Enumeration & Console OTP Logging Outside Dev** `(READ)`
  - *Evidence:* `AuthService.cs:50-51,194,227`; `EmailService.cs:36-43,89-105` (no `IsDevelopment()` check).
- **M6 — JWT in `localStorage` & No Startup Secret-Length Validation** `(READ)`
  - *Evidence:* `api.service.ts:668,2191`, `auth-state.service.ts:15`; `DependencyInjection.cs:55`.
- **M7 — Refund & Utility Domain Bugs** `(READ)`
  - *Evidence:* `RentalRefundService.cs:28` sums rejected/cancelled refunds and `line 74` resets `Invoice.Status` on partial refunds; `UtilityService.cs` lets `"reset"`/`"rollover"` in `Notes` bypass monotonic checks (negative consumption) and ignores `UtilityTariff`.
- **M8 — Monolithic God Classes, Duplicated Modules & Dead Code** `(READ)`
  - *Evidence:* Backend: `InventoryManagementService.cs` (2,517 lines), `TechnicalOperationsService.cs` (2,476), `MoveOutsController.cs` (1,979, 17 bare `catch {}`), `MaintenanceManagementService.cs` (1,778), `TenantPortalController.cs` (1,483, 9 bare `catch {}`), `RbacService.cs` (1,088); dead `InventoryService.cs` (458). Frontend: `inventory-workspace.*` (10,805 lines), `maintenance-workspace.*` (7,448 lines), `technical-workspace.*` (4,863 lines), `leases.ts` (2,562), `api.service.ts` (2,237), dead `tenant-unit-detail.ts` (1,196), `tenant-units.ts`, `inventory.ts`, `app.html`, shadowed routes in `app.routes.ts:186-194,273-277`.
- **M9 — `BMS.Application.Tests` Excluded from Solution & 17 Failing Frontend Tests** `(VERIFIED)`
  - *Evidence:* `backend/BMS.slnx` omits test project; `ng test --watch=false` fails 17/178 tests.
- **M10 — Non-Deterministic Paging & N+1 / Unbounded Queries** `(READ)`
  - *Evidence:* `GenericRepository.cs:24-57` (no `OrderBy` in `GetPagedAsync`, unbounded `GetAllAsync`/`FindAsync`); `RentRequestService.MapAsync:166-188`, `RentalOnboardingService.DtoAsync:605-614`, `AccountingService.GetFinancialSummaryAsync:227`.

### Low

- **L1 — Translations / i18n Coverage Gap** `(READ)`: `en.json` and `am.json` have 262 matched keys each (0 missing between them), but **all ~35 operational modules** have 0% i18n coverage (only 9 dirs use `translate`/`i18n.t`); `TranslatePipe` is `pure: false` while only **2** components use `OnPush` (`dashboard.ts`, `mm-icon.ts`).
- **L2 — Hardcoded Currency `$` Despite Default `ETB`** `(READ)`: 53 lines hardcode `$` across `accounting.ts`, `owners.ts`, `technical-workspace.html`, `vendors.ts`, `work-orders.ts`.
- **L3 — Mobile Responsiveness & Bundle Budgets** `(VERIFIED / READ)`: Viewport meta and global breakpoints exist, plus mobile sidebar drawer (`≤900px`), but `assets`, `documents`, `invoices`, `maintenance`, `notifications`, `technical-incidents`, `tenant-units` have 0 `@media` rules; initial bundle exceeds 600 kB budget and `maintenance-workspace.css` exceeds 32 kB budget (`VERIFIED`).
- **L4 — Global Native Dialogs & `confirmationInterceptor` 499 Hack** `(READ)`: 46 lines call `alert()`/`confirm()`/`prompt()`; `confirmationInterceptor` wraps all mutating HTTP calls and emits synthetic HTTP `499` on cancel.
- **L5 — `auth.guard.ts` Permission Drift vs `app.routes.ts`** `(READ)`: Duplicate route-permission maps (`auth.guard.ts:28-52` vs `app.routes.ts:121,147,255,275`) have already drifted out of sync.
- **L6 — `UnitOfWork` Lifecycle Flaw** `(READ)`: Exposes only 17 legacy repositories, doesn't guard nested transactions or null `_transaction`, and disposes DI-scoped `_context` directly (`UnitOfWork.cs:92-113`).

---

## 6. Module Reuse Decisions (For the Rebuild)

| Module / Component | Decision | Rationale |
|---|---|---|
| `RentalPricingService` | **REUSE** | Pure, exact calendar-day proration logic with clean rounding; zero coupling. |
| `LeaseAllocationGuard` | **REUSE** | Strong SQL Server `sp_getapplock` pattern; extend with `SentToTenant`/`Signed` statuses and date-range overlap. |
| `RentalAccounting` | **REUSE** | Clean liability-first double-entry pattern (`1010`/`2020`/`2030`/`2040`/`4010`) with locking; extend to manual payments & reversals. |
| `ArifPayGateway` | **REUSE** *(optional flag)* | Double server-to-server verification, HTTPS + host allowlist; add webhook rate limiting. Keep behind feature flag until online payments are needed. |
| `RentalRefundService` | **REUSE** | Good maker-checker + evidence pattern; fix partial refund invoice status and committed sum filter. |
| `HistoricalDepositReconciliationService` | **REUSE** | Solid two-person independent confirmation blueprint — directly informs the new manual payment maker-checker workflow. |
| `VendorManagementService` + UI | **REUSE** | Cleanest newer domain module (`OrganizationId`, `RowVersion`, `Serializable`, check constraints); add GL AP/payment posting & action-level `[HasPermission]`. |
| `TechnicianPortalService` + photo validator | **REUSE** | Properly scoped to assigned technician with magic-byte upload validation (`RegistrationFileValidation` also reusable). |
| `RentalOnboardingService` & `RentalBillingService` | **REUSE** | Strong idempotency & state machine; fix `CreateGatewaySessionAsync` catch lock, N+1 queries, and add maker-checker on final approve. |
| `InventoryManagementService` + `Operations`/`Reconciliation`/`SerialCustody` | **REUSE RULES ONLY** | Solid WAC, serial custody, quality bucket, and transit-GL rules — but split the 2,517-line backend / 10,805-line frontend monolith, fix `InventoryStock.RowVersion`, unique index, and soft-delete filters. |
| `UnitService` | **REUSE RULES ONLY** | Good derived-status logic; rebuild with org scoping, locks, raster-only image validation. |
| `PaymentService` | **REUSE RULES ONLY** | Manual submission disabled; redesign around proof upload + maker-checker approval. |
| `RbacService` / RBAC Policy Model | **REUSE RULES ONLY** | Good `Module:Feature:Action` + Duties concept; rebuild fail-closed, org-scoped, with strict `SuperAdmin` escalation guards and single source of truth for routes/APIs. |
| `Documents` (`DocumentsController` / `DocumentService`) | **REWRITE** | Path traversal, missing magic bytes, unscoped staff access, lacks versioning/approval/retention/ACLs. |
| `LeaseService` | **REWRITE** | Duplicate deposit `BillingKey` bug, broken `Signed` handover, `CountAsync()+1` race, missing tx. |
| `InvoiceService` | **REWRITE** | Hardcoded 5% late fee, numbering race, no void/credit notes, global overdue processing. |
| `MoveOutsController` & `TenantPortalController` | **REWRITE** | 1,979- & 1,483-line fat controllers with 26 bare `catch {}`, unrestricted uploads, no tx/locking. |
| `AccountingService` | **REWRITE** | Boundary module for Finance team — current code lacks org scoping, allows imbalance/negative JEs, has no reversal or maker-checker. |
| `UtilityService` | **REWRITE** | Boundary module for Utility team — lacks org scoping, rollover check broken, ignores tariffs, no Invoice/GL link. |
| `OwnerService` | **REWRITE** | Missing `OrganizationId` FK on `OwnerStatement`, 100% share fallback, includes deposits, no GL posting. |
| `TechnicalOperationsService`, `MaintenanceManagementService`, `WorkOrderService` | **REWRITE** | Consolidate 3 overlapping backends & 5 UI surfaces into one clean Maintenance module; eliminate double-counted Bank-credit JEs. |
| `ReportService` / `NotificationHostedService` / `BmsDbInitializer` / `UnitOfWork` | **REWRITE** | Unscoped cross-org queries/alerts, hardcoded prod-unsafe seeding, legacy UoW bugs, no distributed locking. |
| `InventoryService.cs`, `tenant-unit-detail.ts`, `tenant-units.ts`, `inventory/inventory.ts`, `app.html` | **DELETE** *(do not port)* | Dead/unreferenced code. |
| `HR & Payroll` | **MISSING (New)** | Zero existing code; define org-scoped API/auth/GL contracts for the external team. |

---

## 7. Open Questions for Management

1. **Multi-organization model**: Is each organization strictly isolated (separate customers/SaaS), or can one user (`SuperAdmin` or holding-company staff) legitimately switch between multiple organizations? Can the same tenant (same TIN/email) rent in multiple organizations?
2. **Manual payment approval rules**: What exact approval thresholds apply (always two-person for every payment, or amount-tiered)? Can an Organization `Admin` approve payments, or must `Submit` and `Approve` require distinct role assignments/users? What proof file types/retention period are legally required?
3. **ArifPay timing & scope**: Should ArifPay be excluded from MVP and added behind a feature flag later, or carried over now? Confirm whether any live/sandbox ArifPay keys or historical transactions exist in production.
4. **External team module boundaries**: For **Finance**, **HR & Payroll**, and **Utilities**, will those developers build separate microservices/bounded-context APIs (communicating via REST/events + shared SSO/JWT + `OrganizationId`) or separate modules inside one modular monolith? Who owns the Chart of Accounts and GL posting API?
5. **Module scope for rebuild**: Do you actually need the full **Inventory/Procurement/Warehouse/Serial-Custody** suite (~26 tables, ~15k lines of UI) and **Owner Statements** in v1, or only Core (Property, Tenants, Leasing, Maintenance, Vendors) + Documents + Manual Payments?
6. **Currency, tax & localization**: Is `ETB` the sole currency or is multi-currency required? Which UI languages are mandatory at launch (English + Amharic only, or also Afaan Oromo / Tigrinya)?
7. **Deployment & compliance**: Are any live deployments currently running with the hardcoded default accounts from `BmsDbInitializer` (requiring immediate credential rotation)? What backup, audit-retention, and document-storage target (S3/Azure Blob vs on-prem encrypted filesystem) will the new system use?
8. **Legacy data migration**: Is there real production data in an existing `DafPmsDb` instance that must be migrated into the new schema (and reconciled for duplicate deposit invoices / missing `OrganizationId` values), or is the new system starting with a clean database?
