# Phase 5: Move-out, notifications, dashboards
Needs: Phases 3 and 4. Gate: a full lease life cycle works.

## P5-T1 Move-out
Notice, inspection, final readings, damages, deposit settlement based on money actually received (from Finance), approval by a second person, unit release. One transaction; no release before required steps.
Agree with Finance and Utility on settlement evidence, retry behavior and the transaction boundary before implementation. Test a partial deposit, unavailable final readings and a repeated settlement request.

## P5-T2 Notifications
In-app and email with templates, always scoped to one organization; jobs use a distributed lock and are safe to run twice.

## P5-T3 Dashboards and reports
Occupancy, expiring leases and documents, maintenance; money figures come from Finance. Every query organization-scoped.
