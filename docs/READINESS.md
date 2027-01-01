# DAF-PMS review checklist

Use this alongside [project draft 0.7](PROJECT.md) and the engineering phase files. Record agreed answers in [PROGRESS.md](PROGRESS.md). The examples below use fictional units and illustrative ETB amounts. They do not set prices, fees or approval thresholds.

## Before repository setup

Local development uses the SQL Server default instance with Windows Authentication and a database named `dafpms`. Integration tests roll back fixture schemas and data. Never point tests at a shared developer or production database.

The [setup guide](../README.md) covers the .NET 10 SDK alongside .NET 11, pinned dependencies and the protected health endpoint. Decisions about subscriptions, proration and maintenance can wait until the affected tasks.

## Decisions by task

| When | Who should review | Decision and example to supply |
| --- | --- | --- |
| Phase 0 agreements | Management and workstream leads | Confirm release scope, condominium rollout, later features, hosting and data location. Name approvers for Finance, HR and Utility. |
| P1-T3 | Core and client | Combine roles per active membership. DAFTech staff have no company access. Before enabling support, agree on who authorizes it, the permitted scope and the audit record. |
| P1-T7 | Core and DAFTech | Require a verified email for the original submitter. Bind the application to that account and grant the first organization administrator role only at approval. |
| P1-T5 | Client and Core | Confirm calendar display and input, fiscal-year needs and who reviews Amharic labels. Show the same date in both languages. |
| P1-T7 | Management, Core and Finance | DAFTech sets the ETB price, term and active user limit. Seven full days of grace precede suspension. The representative retains access to registration status. Authorized staff record manual changes and reasons until the Finance handoff is agreed. |
| P1-T6 | Client and document owners | List accepted formats, size limits, retention periods and who can view each document after a role or occupancy ends. |
| P2-T4 | Client, Core and Utility | Identify the committee representative and permitted buildings. Show who pays each charge before and after a change of owner. |
| P2-T3 and P7-T4 | Client and project lead | Confirm whether imports are required. Identify source records, duplicates, missing organization assignments and reconciliation totals. |
| P3-T1 and P3-T3 | Client, Core and accountant | Approve worked examples for partial months, date boundaries, rounding, escalation and deposits. Approve the lease transition table and any payment requirements for handover. |
| P3-T4 | Core, Finance and Utility | Decide who originates each service charge, how to handle missing responsibility and how to split a period. Agree who can correct a submitted charge. |
| P4-T1 | Client and Core | For owner-occupied and rented units, name who may request, confirm and reopen work, including after a move-out. |
| P5-T1 | Core, Utility and Finance | Identify the evidence needed to release a unit when a final reading, deduction, refund or correction is pending. |
| P6-T2 | Finance and accountant | Confirm manual payment methods, evidence and reconciliation rules. Show how an independent approver handles a partial payment or returned cheque. |
| P7-T2 and P7-T3 | Operations and management | Supply expected concurrent users and file volumes, the acceptable data loss and recovery time, and the person who accepts the restore rehearsal. |

## Workstream handoffs

Only the [Finance draft](contracts/finance.md) exists today. These are review questions for the workstream leads. They do not change any interface. Agree on the interfaces during Phase 0 and exercise each one when its first consumer is ready.

| Interaction | First use | What remains to agree |
| --- | --- | --- |
| Finance to Core, subscription | P1-T7 | How does Core learn that Finance recorded or corrected a payment to DAF? How does it distinguish a subscription from a property charge? |
| Core to Utility, unit and payer | P2-T1 and P2-T4 | Which dated unit, occupancy and payer information can Utility request for a charge without a lease? |
| Core and Utility to Finance, charges | P3-T4 and P6-T1 | Confirm the draft charge fields, producer for each charge type, tax and rounding examples, and treatment of stale status events. Two producers can issue different references for the same cost. |
| Utility to Core, readings | P3-T5 and P5-T1 | How are opening, final, missing and corrected readings identified and confirmed for a handover? |
| HR to Core, technicians | P4-T1 and P6-T3 | How does Core learn that a technician is eligible or no longer eligible for assignment? What happens to open jobs? |
| Core to Finance, costs | P4-T3 | Confirm duplicate vendor bill handling and how labor and parts are reported without double counting the bill. |
| Core and Finance, settlement | P5-T1 | How are confirmed receipts, deductions, prior refunds and reversals reconciled? Which confirmation permits release? What happens if Finance succeeds but Core times out? |

The draft charge status reports a paid amount. It does not describe refund submission or settlement completion. Keep those questions open until both teams agree on the evidence and transaction boundary. No workstream should query another module’s tables to fill a gap.

## Acceptance examples

| Scenario | Given and action | Expected evidence |
| --- | --- | --- |
| Company self-registration | A representative submits a registration and completes verification. DAFTech approves it. | The representative gains no company access before approval. After approval, the same account administers only the new organization through this grant. The audit records the reviewer and decision. |
| Approval race | Two authorized reviewers act on the same pending registration concurrently. | Only one decision takes effect. Approval creates one organization and one initial administrator grant. Rejection grants no access. |
| Organization isolation | Two organizations both have a unit A-01. A manager follows a link to the other organization’s file. | The request returns 404. No file or metadata is returned. A job without organization context stops. |
| Roles within one organization | A committee member for building A asks for building B’s records. A technician opens an unassigned job. | Both accesses are denied. Reports and downloads respect the same limits. |
| Lease-free billing | An owner occupies unit A-01 and owes an approved 600 ETB service charge. There is no lease. | The charge identifies the owner as payer. Finance accepts it without a lease identifier. |
| Different payers | The renter owes 12,000 ETB rent and the owner owes 600 ETB service charge on the same shop. | Each charge names the correct party. The renter cannot view the owner’s bill. |
| Mid-period transfer | Responsibility changes on 16 April. A 600 ETB charge covers 1–30 April. | The old and new responsibilities can be retrieved by date. Obtain an approved allocation and rounding example before testing amounts. Preserve prior invoices. |
| Competing reservations | Two authorized staff reserve the same unit at the same time. | One active reservation remains. The other request reports a conflict. Repeat against real SQL Server. |
| Deposit retry | Staff and renter workflows reach the same lease deposit. Retry after a timeout, then change the amount using the same reference. | One deposit exists. The identical retry returns the original result and the changed amount is rejected. |
| Signed handover | Staff complete the approved steps for a signed lease. | Handover is reachable. The lease becomes active only after approval and recorded move-in. |
| Partial deposit at move-out | The lease states 10,000 ETB but Finance confirms only 6,000 ETB received. A required final reading is pending. | Settlement starts from 6,000 ETB before deductions or prior refunds. The unit remains unreleased until the required steps and independent approval are complete. |
| Maintenance verification | An assigned technician finishes work and tries to verify it. | The technician cannot verify their own work. A separate authorized verifier can record the outcome. |

## Milestones and evidence

Engineering phases govern task order. Management milestones describe outcomes across teams. Phase 6 integration can start per module once its prerequisites are met.

| Milestone | Engineering work | Evidence for review |
| --- | --- | --- |
| M0 Agreement | [Phase 0](phases/phase-0.md) and human review | Scope and interfaces signed off. Fresh-clone checks and CI demonstrate the separate engineering gate. |
| M1 Foundation | [Phase 1](phases/phase-1.md) and [Phase 2](phases/phase-2.md) | Two companies self-register. DAFTech approves them. Each verified submitter administers their own organization. A manager registers a building, units and parties. |
| M2 Core flow | [Phase 3](phases/phase-3.md) and [P6-T2](phases/phase-6.md) | The stub proves charge submission. Real Finance must also demonstrate invoicing, independent payment approval and a receipt using test data. |
| M3 Operations | [Phase 4](phases/phase-4.md) and [P6-T1 and P6-T2](phases/phase-6.md) | Trace a verified maintenance cost and an approved utility charge through Finance without duplicates. |
| M4 Completion | [Phase 5](phases/phase-5.md) and [Phase 6](phases/phase-6.md) | Complete move-out and reconcile settlement. Demonstrate integrated reports and all agreed release modules, including HR and payroll. |
| M5 Pilot | [Phase 7](phases/phase-7.md) | Restore rehearsal, reconciled trial import if needed, user acceptance and closure of all critical and high findings. A pilot with real money requires real Finance. |
