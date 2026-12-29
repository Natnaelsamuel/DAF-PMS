# Phase 3: Leasing and charges
Needs: Phase 2 and an agreed finance.md. Leases apply to rentals; owner-occupied units are billed through billing responsibility. Gate: application to active lease, with charges, on the stub.

## P3-T1 Rent calculation
Pure functions: calendar-day pro-ration, deposit, service charges, escalation, rounding. Table-driven tests with examples approved by a human. (Old RentalPricingService may be adapted.)

## P3-T2 Applications and reservations
Application states; one active reservation per unit; expiry job safe to run twice.

## P3-T3 Lease state machine
1. First write the states and allowed transitions as a table and get approval (include sent, signed, pending start, active, ending, ended, cancelled).
2. Block overlapping date ranges per unit inside a locked transaction.
3. Signed leases must be able to reach handover.
Tests: every legal and illegal transition; two simultaneous requests for one unit.

## P3-T4 Charges
Recurring and one-off charges sent through Finance.Contracts with deterministic source references. Exactly one deposit per lease, whichever path created it. Outbox and stub.

## P3-T5 Move-in, renewal and screens
Handover checklist, keys, condition, opening meter readings (contract with Utility), signed lease upload, renewal, expiry reminders, renter view.
