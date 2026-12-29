# Finance interface (DRAFT: agree with the Finance developer before Phase 3)

Lives in src/Modules/Finance.Contracts. Core depends only on this.

## Operations
- SubmitCharge(organizationId, sourceModule, sourceReference, payerPartyId, unitId?, leaseId?, chargeType, periodStart?, periodEnd?, amount, taxAmount, currency, dueDate) -> chargeId, status
- CancelCharge(chargeId, reason)
- GetChargeStatus(chargeId) -> Pending | Invoiced | PartlyPaid | Paid | Cancelled, paidAmount
- SubmitVendorBill(organizationId, sourceReference, vendorId, billNumber, amount, taxAmount, currency, billDate)

## Events back to Core
- ChargeStatusChanged(organizationId, chargeId, status, paidAmount, occurredAt)

## Rules
- (organizationId, sourceModule, sourceReference) is unique. A repeat returns the first result; different data with the same key is an error.
- Charge types: Rent, Deposit, ServiceCharge, Utility, LateFee, Damage, Other.
- Cancelling a charge that has money on it is refused.
- Events may arrive twice: handlers must be idempotent. Use an outbox so none are lost.

## Stand-in
Until Finance exists, FinanceStub implements this contract, stores charges and lets a Development-only endpoint set status. It must fail to start outside Development and Test.
