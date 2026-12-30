# DAF Property Management System: Project Document

Draft 0.7 · 29 December 2026 · For management review

| Document control |  |
| --- | --- |
| Version | 0.7 (proposed revision of draft 0.6) |
| Audience | Supervisor, Chief Executive Officer, client |
| Classification | Confidential |
| Approval | Pending for this revision. See section 24. |

This revision defines company self-registration, DAFTech approval and the first organization administrator. The [review checklist](READINESS.md) identifies decisions still needed and examples for acceptance testing.

## 1. Executive summary

DAF Property Management System is a proposed web platform that brings property, leasing, payments, accounting, HR, payroll, utilities and maintenance into one place. It replaces disconnected records with one traceable source of information.

| Question | Summary |
| --- | --- |
| What is proposed | A new build of a single modular system, informed by earlier requirements and work |
| Who it serves | Property companies and their staff, unit owners, renters and residents |
| Main benefits | Fewer billing errors, controlled payments, clearer finances, faster maintenance, protected data |
| Delivery approach | Phased releases by three coordinated development workstreams |
| Key recommendation | Deliver as a multi-tenant SaaS product serving several building types |
| Approval sought | Scope, architecture and the decisions in section 21 |

Timeline and budget are not included in this draft. They will be prepared after the scope is approved and each workstream has estimated its work.

## 2. Background and problem

Property operations are often spread across paper files, spreadsheets, phone calls and bank slips. This causes:

- conflicting unit availability and double-booking;
- slow, error-prone payment checking;
- weak tracking of leases, deposits and overdue balances;
- disputes over meter readings and move-out deductions;
- untracked maintenance work and costs;
- separate HR, payroll and accounting records;
- poor control over who can see sensitive information.

### 2.1 Statement of the problem

| Problem | Effect on the business | Response in this system |
| --- | --- | --- |
| Unit status is kept in separate files | Double-booking and lost rent | One unit register with reservation locks |
| Payments are tracked by slips and messages | Disputes, fraud and unrecorded money | Recorded, verified and approved payments with receipts |
| Leases and documents are on paper | Missed renewals and lost evidence | Central document store with expiry reminders |
| Meter readings are informal | Billing and move-out disputes | Dated readings, tariffs and approval |
| Maintenance requests arrive by phone | Slow response and unknown cost | Tracked jobs with verification |
| HR, payroll and accounts are separate | Rework and inconsistent figures | Payroll posted directly to the ledger |
| Access to information is not controlled | Exposure of personal and financial data | Roles, organization separation and audit history |

### 2.2 Justification

Rent comes from lease terms. A service or utility charge may be due from an owner or resident without a lease. Recording who pays each charge for each unit lets Finance issue the correct invoice and trace the payment back to its source.

## 3. Objectives

### 3.1 General objective

To design, build and deploy a secure web-based system that integrates property, leasing, payment, financial, human resource, utility and maintenance operations for multiple organizations.

### 3.2 Specific objectives

1. Register and manage properties, buildings, floors, units and their availability.
2. Manage renters, leases, renewals, move-in and move-out with full history.
3. Bill rent, service charges and utilities accurately from approved data.
4. Record, verify and approve manual payments and issue receipts.
5. Maintain balanced, auditable accounts and financial reports.
6. Manage employees, attendance, leave and payroll.
7. Manage maintenance requests, technicians, vendors and costs through to verification.
8. Store lease and business documents securely with versions and expiry reminders.
9. Separate each organization’s data and restrict access by role.
10. Test, deploy and hand over the system with training and documentation.

### 3.3 Measures of success

Baselines and targets will be agreed with the client before the pilot.

| Measure | What it shows |
| --- | --- |
| Invoices issued correctly on time | Billing accuracy |
| Payments matched to an invoice without rework | Collection control |
| Overdue rent as a share of billed rent | Cash-flow health |
| Average time from maintenance request to verified completion | Service quality |
| Occupancy rate | Portfolio performance |
| Days needed to close a financial month | Finance efficiency |

## 4. Scope

### In scope for the first release

Platform, subscriptions, access control, property portfolio, ownership and occupancy, leasing, billing and manual payments, finance, HR and payroll, utility management, maintenance, vendor management, document management, notifications and reports. The web interface works on phones and is available in English and Amharic. Section 11 divides delivery among three workstreams.

**Company onboarding is part of Release 1.** A company representative submits a registration for DAFTech to review. On approval, the verified representative who submitted it becomes the first administrator of that organization. The administrator can then configure the organization and invite staff. Property managers add properties, buildings, floors and units in Phase 2.

### Proposed for a later release

- Inventory, warehousing and full procurement
- Owner statements and hardware integration
- Advanced technical operations (incidents, warranties, inspections)
- Public rental marketplace, public organization listing pages and rental applications through those pages. Release 1 retains internal unit photos, applications and reservations.
- Direct bank disbursement integration
- Native mobile apps
- Fiscal machine or e-invoicing integration (confirm first whether the law requires it from day one)
- Online payment gateway integration (ArifPay or another provider), if it proves feasible
- Smart meters, automatic photo reading and prepaid shut-off

### Limitations

- Payments are confirmed by people, so balances are only as current as finance verification.
- The system needs a working internet connection; offline operation is not included.
- Utility readings are entered manually; smart meters are not connected.
- Accuracy of tax, payroll and tariff results depends on rules supplied and confirmed by the client.
- Data migrated from paper or spreadsheets may be incomplete.

### SaaS model and building types

The system is a multi-tenant SaaS product. Each customer organization has its own users, data and settings, and subscribes to the service.

| Building type | Who is billed | Typical charges |
| --- | --- | --- |
| Commercial | Business renting under a lease | Rent, service charge, utilities |
| Residential rental | Person or household under a lease | Rent, utilities, shared costs |
| Condominium (to be confirmed) | Unit owner or resident, often with no lease | Shared costs, utilities, waste |
| Mixed use | Depends on each unit | Any of the above |

For example, a company renting a shop may pay rent while the owner pays the service charge. For an owner-occupied apartment, the owner may pay both the service charge and water without a lease. Each example depends on the recorded billing responsibilities. Neither example defines a default payer.

## 5. Significance and beneficiaries

The system gives management one reliable view of occupancy, income, arrears, costs and staff, while reducing manual reconciliation.

| Beneficiary | Expected benefit |
| --- | --- |
| Chief executive and owners | Timely view of income, occupancy and risk |
| Property managers | Controlled leasing, documents and maintenance |
| Finance team | Traceable payments and faster month closing |
| HR team | One employee record feeding payroll |
| Utility and maintenance staff | Clear tasks and recorded evidence |
| Renters, owners and residents | Clear charges and access to their own authorized records |

## 6. Feasibility study

This is a preliminary assessment. It should be reviewed after requirements and estimates are confirmed.

### 6.1 Technical feasibility

The proposed technologies are established and suit a web system of this kind. Earlier work on the same business domain is a useful reference. The main technical risks are organization data separation, correct financial posting and integration between three workstreams. **Assessment: feasible**, provided the developers have or acquire the needed skills.

### 6.2 Economic feasibility

| Cost item | Type | Estimate |
| --- | --- | --- |
| Development staff (three developers) | One-time | To be estimated |
| Testing, training and data migration | One-time | To be estimated |
| Server hosting and backup storage | Recurring | To be quoted |
| Database and other licences | Recurring if required | To be confirmed |
| Domain, certificate, email and SMS | Recurring | To be quoted |
| Support and maintenance | Recurring | To be agreed |

Benefits to be measured include fewer billing errors, faster collection, less manual work and avoided subscription fees for separate tools. **Assessment: not yet determined** until costs and baseline figures are collected.

### 6.3 Operational feasibility

The system follows existing business steps, offers role-based screens and supports Amharic. Success depends on named process owners, staff training and finance staff who verify payments daily. **Assessment: feasible with management support.**

### 6.4 Legal and regulatory feasibility

- The [Personal Data Protection Proclamation No. 1321/2024](https://dti.eui.eu/database/page/366/) applies to personal data. It is reported to require storage of locally collected data on servers in Ethiopia, so foreign cloud hosting needs legal advice before it is chosen.
- Electronic records, transactions and signatures should be reviewed against current Ethiopian law.
- VAT, income tax, pension and invoice requirements must be confirmed by an accountant or tax adviser.

**Assessment: feasible subject to legal review.**

### 6.5 Schedule feasibility

Phased delivery reduces risk, but dates cannot be committed until scope is approved and work is estimated. **Assessment: to be confirmed.**

### 6.6 Conclusion

The project is recommended to proceed to detailed requirements and estimation. Full development approval should follow confirmation of budget, schedule, hosting and legal position.

## 7. Development methodology

Agile iterative and incremental development is proposed. Work is planned in short iterations of two weeks, each ending with a demonstration and agreed priorities for the next.

| Activity | When | Output |
| --- | --- | --- |
| Requirements workshops | Before development and per phase | Approved requirements and acceptance criteria |
| Design review | Before each module | Screens, data changes and interfaces |
| Iteration planning | Every two weeks | Committed task list |
| Integration and demonstration | End of each iteration | Working software and feedback |
| Retrospective | End of each iteration | Process improvements |

A feature is done when it is reviewed, tested, translated where needed, documented and accepted.

## 8. Users

| User | Main activities |
| --- | --- |
| Company representative | Submit the company registration and complete verification |
| Authorized DAFTech reviewer | Review company registrations and record approval or rejection |
| Organization administrator | Configure the approved organization, manage staff and assign permitted roles |
| Platform administrator and support | Manage organizations and assist users with explicit permissions |
| Property owner | View portfolio, income and reports |
| Property administrator and manager | Run properties, leases and approvals |
| Finance staff | Billing, payments, accounting, reports |
| HR staff | Employees, attendance, leave, payroll |
| Utility officer and meter reader | Meters, readings, utility charges |
| Maintenance supervisor and technician | Assign, perform and verify work |
| Employee | Own records, leave and payslips |
| Renter | Own leases, bills, payments and requests |
| Unit owner or resident | Access according to the approved role and unit relationship |

### 8.1 Access summary

This is the proposed starting point. Detailed permissions will be configurable.

| Role | Property and leasing | Finance | HR and payroll | Utilities | Maintenance |
| --- | --- | --- | --- | --- | --- |
| Platform administrator | Configure | No routine access | No routine access | Configure | No routine access |
| Property owner | View | View own portfolio | No access | View | View |
| Property manager | Manage | View property figures | Own staff requests | Approve | Manage |
| Finance staff | View | Manage | Payroll payment | View charges | View costs |
| HR staff | No access | Payroll posting status | Manage | No access | View technician status |
| Utility officer | View units | View charge status | Own records | Manage | No access |
| Technician | Assigned location | No access | Own records | No access | Assigned jobs |
| Renter | Own lease | Own bills and payments | No access | Own usage | Own requests |

Permission to view the portfolio differs from ownership of an individual unit. A committee role is limited to its building. Being named as a payer does not grant access to another party’s lease, payments or files. Platform support requires an explicit, audited access path.

### 8.2 Key business processes

| Process | Main steps | Result |
| --- | --- | --- |
| Company registration | Company submits, representative is verified, DAFTech reviews | Approval gives the submitting representative administrator access within that organization only |
| Leasing | Application, review, offer, acceptance, payment confirmation, approval, move-in | Active lease and occupied unit |
| Billing and payment | Charge, invoice, offline payment, proof upload or cash entry, finance approval, receipt, ledger posting | Settled and traceable balance |
| Utility billing | Reading, validation, calculation, payer identification, approval, invoicing | Charge on the responsible party’s account |
| Move-out | Notice, inspection, final readings, settlement, refund, release | Closed lease and available unit |
| Maintenance | Request, triage, assignment, work, independent verification, renter confirmation | Closed job with recorded cost |
| Payroll | Attendance and leave, calculation, review, approval, payment, posting | Payslips and ledger entries |

### 8.3 Key use cases

| ID | Use case | Actor | Precondition | Successful outcome | Exception |
| --- | --- | --- | --- | --- | --- |
| UC-01 | Create a lease | Property manager | Unit available, renter verified | Lease recorded and unit reserved | Overlapping lease is refused |
| UC-02 | Record a payment | Finance officer | Invoice exists | Payment awaits approval | Duplicate reference is flagged |
| UC-03 | Approve a payment | Second finance user | Proof checked | Balance updated and receipt issued | Rejected with a reason |
| UC-04 | Upload a lease document | Property staff | Lease exists | File stored and linked | Invalid type or size is refused |
| UC-05 | Bill utility usage | Utility officer | Reading and tariff exist | Approved charge sent to Finance | Unusual reading is held |
| UC-06 | Request maintenance | Renter | Active lease | Request tracked to closure | Disputed work is reopened |
| UC-07 | Run payroll | HR and Finance | Attendance and leave complete | Approved payslips and ledger posting | Errors block approval |
| UC-08 | Bill a unit without a lease | Authorized staff | Approved charge and identified payer for the unit, type and period | Finance accepts the charge for the responsible party | A conflicting retry is rejected |
| UC-09 | Change a payer | Property manager | New responsibility has an effective date | Payer history remains available | Overlapping responsibility for the same unit and charge type is refused |
| UC-10 | Approve a company registration | Authorized DAFTech reviewer | Pending submission tied to a verified representative | One organization is activated with the submitter as its first administrator | An unverified submission cannot be approved. Rejection grants no access. |

UC-06 describes the rental case. Eligibility and confirmation for owners and residents without leases remain open. UC-09 leaves the rule for splitting a billing period to the client and Finance.

## 9. Architecture

### 9.1 Multi-tenant foundation

An **organization** is a SaaS customer. A **party** is a person or company recorded within an organization. Owner, renter and resident are dated roles a party can hold on a unit. A login account is optional for a party.

| Option | Benefit | Cost |
| --- | --- | --- |
| Multi-organization from the start (recommended) | New client companies can be added without redesign | More design and isolation testing early on |
| Single company only | Simpler and quicker to start | Adding companies later means changing most tables, queries and permissions |

It is confirmed that the system is a multi-tenant SaaS product, so it will have:

- one shared database with an `OrganizationId` on every organization-owned record;
- automatic query filtering, plus checks on writes, files, reports and background jobs;
- settings, chart of accounts, numbering and uniqueness rules held per organization;
- the organization taken from the signed-in user, never trusted from the request;
- automated tests proving one organization cannot read or change another’s data.

### 9.2 Technology

| Layer | Proposed choice |
| --- | --- |
| Frontend | Angular standalone components and strict TypeScript |
| Backend | ASP.NET Core Web API on .NET 10 (C#) |
| Database | Microsoft SQL Server with Entity Framework Core |
| Authentication | ASP.NET Core Identity with token-based sessions |
| Payments | Manual recording and verification; gateway interface reserved for later |
| Source and delivery | Git and GitHub with automated build and tests |

### 9.3 Structure

The system is a **modular monolith** with one deployable application and one database. Each module owns one schema. Only the owning module reads or writes its tables. Other modules use published contracts and events. This suits a small team and avoids the overhead of separate services.

Inside each module a light form of Clean Architecture is used. Automated tests fail the build when these dependency rules are broken.

| Layer | Responsibility | May depend on |
| --- | --- | --- |
| Domain | Business rules and states | Shared types only |
| Features | Use cases, and interfaces for what they need | Domain |
| Data | Database access implementing those interfaces | Features, Domain |
| Endpoints | Requests, permissions and responses | Features |

### 9.4 Core information

| Domain | Main records | Owning workstream |
| --- | --- | --- |
| Platform and documents | Organization, subscription, user, role, audit entry, document | A |
| Property | Property, building, floor, unit, asset | A |
| Parties and occupancy | Party, unit role, billing responsibility | A |
| Leasing | Application, reservation, lease, handover | A |
| Maintenance | Request, work order, vendor | A |
| Finance | Invoice, payment, account, journal entry, vendor bill | B |
| HR | Employee, attendance, leave, payroll run | B |
| Utility | Meter, reading, tariff, utility charge | C |

### 9.5 Related facility management software

| Category | Purpose | Position in this project |
| --- | --- | --- |
| CMMS (maintenance management) | Work orders and preventive maintenance | Basic functions built in |
| CAFM (facilities management) | Space planning and occupancy | Unit and occupancy records only at first |
| EAM (enterprise asset management) | Full life cycle of major assets | Not planned |
| IWMS (integrated workplace management) | Broad suite for real estate and facilities | Alternative to a custom build, not planned |
| BMS (building management system) | Controls air conditioning, lighting, pumps and power | Possible later integration |
| BSS (building security system) | Cameras, access control and alarms | Possible later integration |

Hardware integration depends on the equipment installed, so a site survey is needed first. The system name does not imply control of building equipment.

## 10. Proposed database design

This is a logical design for review. Column types and final names are settled during detailed design.

### 10.1 Design conventions

- One Microsoft SQL Server database, with a separate schema for each module (platform, property, leasing, finance, hr, utility, maintenance).
- Every table has a unique Id. Organization-owned tables also carry OrganizationId, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy and a concurrency version.
- Money is stored as decimal(18,2) with a currency code. Use DateTimeOffset in UTC for timestamps and DateOnly for lease dates.
- Business records are deactivated rather than deleted. Financial and signed records remain unchanged. Corrections use reversals or a new version as appropriate.

### 10.2 Entity relationship overview

```mermaid
flowchart LR
  Organization --> Property --> Building --> Floor --> Unit
  Unit --> Lease
  Organization --> Party
  Party --> UnitParty
  Unit --> UnitParty
  Party --> BillingResponsibility
  Unit --> BillingResponsibility
  Party --> Lease
  Party -->|payer| Charge
  Lease -.->|optional| Charge
  Charge -->|when invoiced| Invoice
  Invoice --> PaymentAllocation
  Payment --> PaymentAllocation
  Payment --> JournalEntry
  Unit --> Meter --> MeterReading --> Charge
```

Arrows show logical relationships across the product. Each allocation links one payment to one invoice. The same payment can settle several invoices, and an invoice can be paid in parts.

### 10.3 Data dictionary

Standard columns listed in 10.1 are not repeated. FK denotes a related record. Within a module, enforce same-organization references with composite keys or equivalent checks. Across modules, exchange identifiers and validate them through the owning module’s contract. The dictionary does not authorize direct cross-schema queries.

**Platform and documents**

| Table | Main columns | Rules |
| --- | --- | --- |
| CompanyRegistrations | Company details, SubmitterId, VerificationStatus, ReviewStatus, ReviewedBy, ReviewedAt, ResultingOrganizationId | Preserve the original submitter. Only an approved registration can grant organization membership. |
| Organizations | Name, TIN, Status, Settings | TIN unique |
| Accounts and sign-in grants | Email, PasswordHash, Status, AccountId, OrganizationId | One globally unique login email per account. Email verification precedes sign-in. A company account can access multiple approved organizations, one per session. Platform administrators have no organization. |
| Roles, Permissions | Name, Code | Role names unique per organization |
| UserRoles, RolePermissions | UserId, RoleId, PermissionId | No duplicate pairs |
| Documents | Type, Title, ReferenceNo, ExpiryDate, Status | Verification status required |
| DocumentVersions | DocumentId FK, VersionNo, FileData, Hash, Size | Versions never overwritten |
| DocumentLinks | DocumentId FK, EntityType, EntityId | Target checked by the application |
| AuditLogs | UserId, Action, Entity, EntityId, Changes, At | Append only |

**Property and leasing**

| Table | Main columns | Rules |
| --- | --- | --- |
| Properties | Code, Name, Type, Address | Code unique per organization |
| Buildings | PropertyId FK, Name, BuildingType | Unique within property |
| Floors | BuildingId FK, Number | Unique within building |
| Units | FloorId FK, Code, Use, Area, BaseRent, Status | Code unique within building |
| Applications | PartyId, UnitId, Status, RequestedDates | One open application per party and unit |
| Reservations | UnitId FK, ApplicationId FK, ExpiresAt | One active reservation per unit |
| Leases | UnitId, PartyId, StartDate, EndDate, Rent, Deposit, Status | No overlapping dates for a unit |
| LeaseTerms | LeaseId FK, ChargeType, Amount, Frequency, EffectiveFrom | Changes keep history |
| Handovers | LeaseId FK, Type, Date, Condition, Keys | Type is move-in or move-out |

**Finance**

| Table | Main columns | Rules |
| --- | --- | --- |
| Charges | PayerPartyId, optional UnitId and LeaseId, optional InvoiceId, SourceModule, SourceReference, ChargeType, PeriodStart, PeriodEnd, Amount, TaxAmount, Currency, DueDate | SourceReference unique per organization and source module. Period dates are optional in the draft interface. |
| Invoices | Number, PartyId, IssueDate, DueDate, Total, Status | Number unique per organization |
| Payments | PartyId, Method, Reference, Amount, Status, EnteredBy, ApprovedBy | Approver differs from creator |
| PaymentAllocations | PaymentId FK, InvoiceId FK, Amount | Total cannot exceed the payment |
| Refunds | PaymentId FK, Amount, Reason, ApprovedBy | Cannot exceed refundable amount |
| Accounts | Code, Name, Type, ParentId | Code unique per organization |
| JournalEntries, JournalLines | Date, Source, AccountId FK, Debit, Credit | Debits equal credits |
| FiscalPeriods | StartDate, EndDate, Status | No posting to closed periods |
| VendorBills | VendorId FK, BillNo, Amount, Status | Bill number unique per vendor |

**HR and payroll**

| Table | Main columns | Rules |
| --- | --- | --- |
| Departments, Positions | Name | Unique per organization |
| Employees | UserId FK optional, EmployeeNo, DepartmentId FK, PositionId FK, HireDate, Status | Employee number unique per organization |
| Attendance | EmployeeId FK, Date, In, Out, Status | One record per employee per day |
| LeaveRequests, LeaveBalances | EmployeeId FK, Type, Dates, Days, Status | No overlapping approved leave |
| SalaryStructures | EmployeeId FK, Component, Amount, EffectiveFrom | History kept |
| PayrollRuns, PayrollItems | Period, EmployeeId FK, Gross, Deductions, Net, Status | One final run per employee per period |

**Utility and maintenance**

| Table | Main columns | Rules |
| --- | --- | --- |
| Meters | UnitId or BuildingId FK, Type, SerialNo, Status | Serial unique per type |
| MeterReadings | MeterId FK, ReadingDate, Value, ReadBy, Status | Lower values need a recorded reason |
| Tariffs, TariffTiers | UtilityType, Rate, MinimumCharge, EffectiveFrom | Periods do not overlap |
| UtilityCharges | ReadingId, PayerPartyId, optional LeaseId, Consumption, Amount, Status | Locked after approval |
| Vendors, Assets | Name, TIN, BuildingId, Category | Deactivate, do not delete |
| MaintenanceRequests | UnitId FK, RaisedBy, Priority, Status | Status history kept |
| WorkOrders | RequestId FK, AssigneeId, Cost, Status, VerifiedBy | Verifier differs from assignee |

**SaaS and occupancy**

| Table | Main columns | Rules |
| --- | --- | --- |
| Plans, Subscriptions | OrganizationId, PlanId, Status, RenewalDate | One current subscription per organization |
| Parties | Name, Type, TIN, Phone, UserId optional | Person or company. TIN unique per organization when supplied. |
| UnitParties | UnitId, PartyId, Role, StartDate, EndDate, OccupantCount | Role is owner, renter or resident |
| BillingResponsibilities | UnitId, PartyId, ChargeType, EffectiveFrom | One payer per charge type at a time |

To identify a payer, use the unit, charge type and effective date. Ownership, occupancy and payment responsibility can change independently. Preserve the payer recorded on an issued charge when responsibility changes later.

### 10.4 Integrity, performance and protection

- Every query on organization data filters by OrganizationId, and references between records must belong to the same organization.
- Organization-scoped indexes start with OrganizationId and cover status, due date, unit, party and reference searches.
- Lease creation, payment approval and payroll posting each run in one database transaction.
- Sensitive data is encrypted in transit, backups are encrypted, and access to identity and salary data is restricted.

## 11. Workstreams and ownership

| Workstream | Owner | Modules |
| --- | --- | --- |
| A: Core | \[Natnael Samuel\] | Platform, subscriptions, access, property, parties, ownership, occupancy, leasing, maintenance, vendors, documents, notifications |
| B: Finance and HR | \[Developer B\] | Invoices, manual payments, accounting, employees, attendance, leave, payroll |
| C: Utility | \[Developer C\] | Meters, readings, tariffs, utility charge calculation |

The project lead coordinates approval of shared structures. Every affected workstream must agree to a shared interface change. Developer B’s workstream is large, so its delivery order should be Finance first, then HR, then payroll.

Core manages plans, limits, renewal dates and access restrictions. Finance records subscription payments under FIN-10, separately from property charges. The teams still need to agree how Finance communicates payment confirmation and corrections to Core.

### 11.1 Responsibility matrix

R = does the work, A = accountable for approval, C = consulted, I = informed. The project lead is proposed to be the Core developer.

| Activity | Supervisor | Project lead | Developer B | Developer C | Client |
| --- | --- | --- | --- | --- | --- |
| Scope approval | A | R | C | C | C |
| Architecture and interfaces | I | A/R | C | C | I |
| Core modules | I | A/R | C | C | C |
| Finance and HR modules | I | A | R | C | C |
| Utility module | I | A | C | R | C |
| User acceptance testing | I | R | R | R | A |
| Production release | A | R | R | R | I |

### 11.2 Communication plan

| Meeting or report | Frequency | Participants |
| --- | --- | --- |
| Developer check-in | Daily, short | Developers |
| Integration review | Weekly | Developers |
| Demonstration | Every two weeks | Supervisor, client, developers |
| Status report: progress, risks, decisions | Every two weeks | Supervisor and CEO |
| Phase sign-off | End of each phase | Supervisor, CEO, client |

## 12. Functional requirements: Core (Workstream A)

| ID | Area | The system shall |
| --- | --- | --- |
| CR-01 | Access | Support login, logout, password reset, forced change of temporary passwords and account lockout |
| CR-02 | Roles | Restrict every screen and API by role and permission |
| CR-03 | Organizations | Register, configure and deactivate organizations and their users |
| CR-04 | Property | Manage properties, buildings, floors and units with status, size, price and images |
| CR-05 | Parties | Keep person and company profiles, identity details, TIN, documents and occupancy history |
| CR-06 | Leasing | Handle applications, offers, temporary reservations, approval, renewal and termination |
| CR-07 | Move-in and move-out | Record inspection, keys, condition and meter readings, and prepare deposit settlement |
| CR-08 | Charges | Produce rent and service charge schedules from approved leases and send them to Finance |
| CR-09 | Maintenance | Manage request, triage, assignment, execution, independent verification, renter confirmation and reopening |
| CR-10 | Vendors and assets | Register vendors, contracts and building equipment, and submit vendor bills to Finance |
| CR-11 | Common services | Provide document management (section 12.1), notifications, audit history and dashboards |

### 12.1 Document management

Document management is a shared service built by Workstream A and used by all modules, including HR, finance and utilities.

| ID | Area | The system shall |
| --- | --- | --- |
| DM-01 | Upload | Accept PDF, image and Office files, with agreed type and size limits and content checks |
| DM-02 | Linking | Attach each document to a lease, party, unit, property, payment, employee, vendor or maintenance job |
| DM-03 | Classification | Record type, title, reference number, issue date and expiry date |
| DM-04 | Lease documents | Store drafts and signed lease agreements, amendments, renewals and handover forms |
| DM-05 | Versions | Keep earlier versions when a document is replaced |
| DM-06 | Verification | Mark documents as pending, verified or rejected, with reviewer and reason |
| DM-07 | Access | Show documents only to authorized users of the same organization; no public links |
| DM-08 | Search | Find documents by type, linked record, date and status |
| DM-09 | Expiry | Send reminders before leases, licences, IDs or contracts expire |
| DM-10 | History and retention | Record uploads, views, downloads and removals, and keep files for an agreed period |

As the earlier requirements specify, files are stored in SQL Server. Database growth and backup time must be monitored. Electronic signatures are not included; signed paper agreements are scanned and uploaded.

### 12.2 SaaS, ownership and occupancy

| ID | Area | The system shall |
| --- | --- | --- |
| SA-01 | Onboarding | Accept company self-registration. On DAFTech approval, grant the first organization administrator role to the verified representative who submitted the registration. |
| SA-02 | Subscription | Manage plans, limits, status and renewal dates |
| SA-03 | Suspension | Restrict a lapsed organization without deleting its data |
| SA-04 | Building type | Record a type for each building and a use for each unit |
| SA-05 | Parties | Record people and companies as owners, renters or residents, with dates |
| SA-06 | Billing responsibility | Set who pays each charge type for a unit, with or without a lease |
| SA-07 | Committee | Give a condominium committee management access limited to its building |

**Registration and approval.** A pending registration grants no organization permissions. The reviewer approves or rejects the company. The system derives the first administrator from the original verified submission. Neither the reviewer nor the applicant can substitute a different account in the approval request. Approval must create the organization membership and initial role together, exactly once, even if two reviewers act concurrently. Record the decision in the audit history. Verification and approval are distinct from payment confirmation and subscription rules.

## 13. Functional requirements: Finance (Workstream B)

| ID | Area | The system shall |
| --- | --- | --- |
| FIN-01 | Invoicing | Create one invoice stream from rent, utility and other charges, without duplicates |
| FIN-02 | Payment proof | Let authorized payers upload a bank slip or receipt with amount, date and reference for finance to verify |
| FIN-03 | Manual payment | Record cash, cheque and bank transfer with evidence, entered by one person and approved by another |
| FIN-04 | Allocation | Support partial payments, advances, credits and receipts |
| FIN-05 | Deposits and refunds | Hold deposits as a liability and require approval for refunds |
| FIN-06 | Ledger | Maintain chart of accounts, balanced journals, reversals and general ledger |
| FIN-07 | Payables and expenses | Manage vendor bills, expenses, approvals and vendor payments |
| FIN-08 | Periods and budgets | Close financial periods and monitor budgets |
| FIN-09 | Reports | Produce receivables ageing, cash, income and expenditure, trial balance and financial statements |
| FIN-10 | Platform billing | Record organizations’ subscription payments to DAF, separately from rent |

### 13.1 Manual payment process

Manual payment is the primary collection method in the first release. Accepted methods are proposed as cash, cheque, bank transfer and bank deposit.

1. The payer pays outside the system, using the invoice number as the reference where possible.
2. The payer uploads proof, or finance staff record the payment and attach the receipt.
3. A finance officer checks the amount and reference against the bank statement or cash record.
4. A second authorized person approves or rejects it, giving a reason for rejection.
5. On approval, the system allocates the money, updates the balance, issues a receipt and posts to the ledger.

The system also rejects or flags duplicate references, handles partial and excess payments, keeps cheques pending until cleared, and reverses bounced or wrong entries without deleting them. A daily report reconciles cash and bank totals with approved payments.

## 14. Functional requirements: HR and payroll (Workstream B)

| ID | Area | The system shall |
| --- | --- | --- |
| HR-01 | Employees | Keep profiles, documents, employment status and history |
| HR-02 | Structure | Manage departments, positions, assignments and transfers |
| HR-03 | Attendance | Record, correct and summarize attendance |
| HR-04 | Leave | Configure leave types and balances and handle requests and approvals |
| HR-05 | Salary | Manage salary structures, allowances and deductions |
| HR-06 | Payroll | Calculate, review, approve and lock payroll for a period, with payslips |
| HR-07 | Statutory rules | Keep income tax and pension rules configurable with effective dates, confirmed by an accountant |
| HR-08 | Posting | Send approved payroll totals to the ledger and record payment |
| HR-09 | Privacy | Limit salary and personal data to authorized staff and the employee concerned |

## 15. Functional requirements: Utility (Workstream C)

The earlier requirements say little about utilities, so these are proposed and need confirmation.

| ID | Area | The system shall |
| --- | --- | --- |
| UT-01 | Meters | Register electricity, water and other meters by building, unit or shared area |
| UT-02 | Readings | Record dated readings with reader, optional photo and unusual-value warnings |
| UT-03 | Meter events | Handle meter replacement, reset and reading corrections with history |
| UT-04 | Tariffs | Support rates, tiers, fixed and minimum charges with effective dates |
| UT-05 | Shared usage | Divide shared consumption by an agreed rule such as floor area |
| UT-06 | Charges | Calculate, review and approve charges, then send them to Finance |
| UT-07 | Move-in and move-out | Supply opening and final readings and the final charge |
| UT-08 | Reports | Show consumption, billed amounts, provider cost and losses |

### 15.1 Shared-cost and waste billing

| ID | Area | The system shall |
| --- | --- | --- |
| UT-09 | Allocation | Divide common water, electricity and service costs equally, by area, by consumption or by occupants |
| UT-10 | Waste | Charge waste per unit, per occupant or by measured quantity |
| UT-11 | Transparency | Show each payer how their share was calculated |

Readings are entered manually, with an optional photo. Automatic photo reading, smart meters and prepaid shut-off are later options that need hardware and legal review.

## 16. Interfaces between workstreams

These must be agreed and written down before feature development starts.

| From | To | Information exchanged |
| --- | --- | --- |
| Core | Finance | Approved charges, deposits, move-out settlement, vendor bills, maintenance costs |
| Core | Utility | Properties, units, applicable billing responsibilities, active leases where relevant, move-in and move-out events |
| Utility | Finance | Approved utility charges |
| Utility | Core | Opening and final meter readings |
| Finance | Core | Invoice and payment status |
| Core | HR | User accounts and property assignments |
| HR | Core | Employee and technician employment status |

The [draft Finance interface](contracts/finance.md) requires an organization, source module, source reference, payer party, charge type, amount, tax amount, currency and due date. Unit, lease and period dates are optional in the interface. The sending module obtains the organization from the authenticated context or an explicitly scoped job. A client cannot select the organization by submitting an identifier.

For the same organization, source module and reference, an identical retry returns the original result. A retry with different data fails. Repeated status events must have the same effect as one delivery. The [review checklist](READINESS.md#workstream-handoffs) lists the outstanding agreements, including settlement and subscription payments.

Shared conventions: common identifiers, ETB stored as decimal values, one rounding rule, UTC timestamps, one API error format and one permission naming pattern.

### 16.1 API design standards

- REST endpoints with JSON, versioned under /api/v1 and documented with OpenAPI.
- Authentication by access token; permission and organization checks on the server for every request.
- Lists are paged, filtered and sorted on the server.
- One error format with a code, a message and field details.
- Operations that move money accept a unique request key so retries do not duplicate records.
- Changes to a shared interface need agreement from every workstream that uses it.

## 17. Key business rules

1. A unit cannot have overlapping active leases or reservations.
2. A lease becomes active only after approval and recorded move-in.
3. An uploaded slip or screenshot is not proof of payment until finance confirms the money was received.
4. Deposits are not revenue.
5. Posted financial records are corrected by reversal, not edited or deleted.
6. The person who enters a manual payment, refund or payroll cannot approve it.
7. A technician cannot verify their own work.
8. An approved payroll or utility charge is locked, and corrections are recorded separately.

## 18. Non-functional requirements

| Area | Requirement (targets to be confirmed) |
| --- | --- |
| Security | HTTPS, hashed passwords, server-side permission checks, file validation, secrets outside source control |
| Isolation | Automated cross-organization tests on every module |
| Reliability | Database transactions for money and leasing; background jobs safe to run twice |
| Testing | Unit tests plus integration tests on real SQL Server |
| Performance | Normal list and detail requests within 2 seconds under agreed load |
| Backup | Daily automated backups with tested restoration |
| Audit | Record who changed financial, lease, payroll and permission data, and when |
| Usability | Responsive screens, English and Amharic |
| Operations | Separate development, test and production environments, logging and alerts |

## 19. Delivery plan

Development is iterative, with a working demonstration at the end of each iteration. Dates will be set after scope approval and estimates from all three developers. The six milestones below describe outcomes for management. The eight [engineering phases](READINESS.md#milestones-and-evidence) define the task order and evidence for those outcomes.

| Milestone | Workstream A | Workstream B | Workstream C | Done when |
| --- | --- | --- | --- | --- |
| M0 Agreement | Scope and architecture | Finance and payroll rules | Tariff rules | Scope and interfaces signed off |
| M1 Foundation | Access, organizations, subscriptions, documents and property | Accounts and ledger design | Meter design | Isolation tests pass and property setup is demonstrated |
| M2 Core flow | Parties, leases, charges | Invoices and payments | Readings and tariffs | Real Finance bills a lease and records approved payment |
| M3 Operations | Maintenance, vendors | Payables, HR | Utility billing | Utility charge appears on invoice and in ledger |
| M4 Completion | Move-out, dashboards, notifications | Payroll, statements | Reports | All release modules integrated |
| M5 Pilot | Fixes and training | Fixes and training | Fixes and training | Pilot users accept the system |

| Work package | Main deliverables |
| --- | --- |
| 1. Initiation | Project charter, team, access and tools |
| 2. Analysis | Requirements, acceptance criteria, payroll and tariff rules |
| 3. Design | Architecture, database, interfaces, screen designs |
| 4. Development | Modules of the three workstreams |
| 5. Integration and testing | End-to-end tests and defect fixes |
| 6. Deployment | Servers, migration, backups, release |
| 7. Handover | Training, manuals, source code and support plan |

### 19.1 Testing and acceptance

| Stage | What is checked | Accepted by |
| --- | --- | --- |
| Unit and integration testing | Business rules, database behavior, module interfaces | Developers |
| Security and isolation testing | Permissions and separation of organizations | Developers and technical reviewer |
| User acceptance testing | Complete business processes using realistic data | Client representatives |
| Financial and payroll verification | Calculations compared with worked examples | Accountant |
| Pilot | Daily use on a limited set of properties | Client and management |

A release is accepted when agreed test cases pass and no critical or high-severity defect remains open.

### 19.2 Deployment, training and support

- Development starts on local SQL Server without Docker. Automated integration tests use a dedicated test database. Keep developer data separate from test data.
- A shared integration database for the team is planned. Agree on hosting, access, migration ownership and backups before provisioning it. Use synthetic data for development and automated tests.
- Releases move from development to test, then to production after approval. Developer access to a shared integration environment does not confer production access.
- Existing data is cleaned, imported into the test environment and reconciled before going live.
- Each user group receives role-based training and a short guide.
- A backup and rollback plan is confirmed before every production release.
- Support hours, response times and warranty period will be agreed before the pilot.

### 19.3 Change control

Each change request is recorded with its reason and effect on scope, schedule and cost. It is implemented only after approval by the agreed authority.

## 20. Risks

Likelihood and impact are initial judgements: L low, M medium, H high.

| Risk | Likelihood | Impact | Response | Owner |
| --- | --- | --- | --- | --- |
| Scope is too large for three developers | H | H | Release in phases and control changes | Project lead |
| Requirements confirmed late | M | H | Workshops and sign-off before each phase | Supervisor |
| Modules do not fit together | M | H | Agree interfaces first and integrate every iteration | Project lead |
| Data leaks between organizations | L | H | Central filtering and isolation tests | Project lead |
| Forged, duplicate or unrecorded manual payments | M | H | Bank reconciliation, unique references, two-person approval | Finance |
| Wrong tax or payroll calculations | M | H | Accountant review and worked test cases | Developer B |
| Loss of a key developer | M | H | Code review, documentation and shared access | Supervisor |
| Poor data from current records | H | M | Early cleaning and trial imports | Client |
| Hosting does not meet data protection law | M | H | Legal review before choosing hosting | Management |
| Database growth from stored files | M | M | Size limits, monitoring and capacity plan | Project lead |

## 21. Decisions required

1. What subscription plans and limits apply, and what happens when an organization does not pay?
2. Are condominiums with owner residents in the first release, and who acts for the committee?
3. Is the proposed later-release list acceptable, especially inventory and procurement?
4. Which manual payment methods are accepted, who approves them, and is online payment wanted later?
5. Where will the system be hosted?
6. Must it support the Ethiopian calendar and fiscal year?
7. Does data from the previous system or spreadsheets need to be moved?
8. Who approves requirements for finance, HR and utilities?
9. Which owners and residents can request, confirm or reopen maintenance work without a lease?
10. How are charges split when responsibility changes during a billing period, and how should staff handle missing payer information?

The [decision checklist](READINESS.md#decisions-by-task) groups these questions by the task they affect and lists the examples that would settle them.

## 22. Assumptions and dependencies

- The client provides a representative who can confirm requirements and test the system.
- An accountant confirms tax, payroll and accounting rules.
- Finance staff have timely access to bank statements, and an email service account is obtained before testing.
- If migration is required, the client makes the approved property, party and financial records available for reconciliation.
- All three workstreams are staffed for the duration of the project.

## 23. Glossary

| Term | Meaning |
| --- | --- |
| Organization | A company using the system |
| Party | A person or company recorded within an organization |
| Renter | A party renting a unit |
| Billing responsibility | The party responsible for a particular charge type on a unit from an effective date |
| Multi-tenant | One system serving several organizations with separated data |
| Modular monolith | One application divided into clearly separated modules |
| Ledger | The accounting record of all posted transactions |
| Payment gateway | A service that processes and confirms electronic payments |
| API | The interface through which software components exchange data |
| TIN | Taxpayer Identification Number |

### 23.1 Sources

- DAF Property Management System requirements document (internal).
- DAF Property Management System implementation documentation (internal).
- [Digital Trade Integration Project database](https://dti.eui.eu/database/page/366/), consulted 24 December 2026, on data protection and local storage.

## 24. Approval

Signature confirms agreement with the scope and direction in this document. It does not approve a budget or delivery date. The preparer’s recorded decision below applies to draft 0.5 only. Draft 0.7 awaits review.

| Role | Name | Decision | Signature | Date |
| --- | --- | --- | --- | --- |
| Prepared by | Natnael Samuel | Approved |  | 12/24/2026 |
| Supervisor |  |  |  |  |
| Chief Executive Officer |  |  |  |  |
| Client representative |  |  |  |  |
