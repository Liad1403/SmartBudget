# Quickstart Validation Guide: SmartBudget Engine Core

**Branch**: `001-budget-engine-core` | **Date**: 2026-06-07
**References**: [contracts/api.md](contracts/api.md) | [data-model.md](data-model.md)

This guide documents the runnable end-to-end validation scenarios that prove the budget
engine works correctly. Use these to validate a running instance or drive integration tests.

---

## Prerequisites

- .NET 8 SDK installed
- Solution builds without errors: `dotnet build`
- All unit tests pass: `dotnet test`
- API running locally: `dotnet run --project src/SmartBudget.API`
  - Default base URL: `http://localhost:5000/api/v1`

No external database, message queue, or network service is required. The default profile
uses in-memory repositories.

---

## Scenario 1: Full Budget Lifecycle (Happy Path)

Validates the entire chain: setup → expense → alert → summary → statement.

### Step 1 — Create a Budget Period

```
POST /api/v1/budget-periods
```

Body: June 2026 period with Groceries ($800), Dining Out ($500), Transport ($200).
See [contracts/api.md § POST /budget-periods](contracts/api.md).

**Expected**: `201 Created` — period is Active, all categories at $0.00 / OnTrack.

---

### Step 2 — Record an Expense (No Threshold Breach)

```
POST /api/v1/budget-periods/{periodId}/transactions
{ "timestamp": "2026-06-07T10:15:00Z", "merchant": "Whole Foods", "category": "Groceries", "amount": "405.75" }
```

**Expected**: `200 OK` — `status: Accepted`, Groceries `accumulatedSpending: 405.75`, `remainingBalance: 394.25`, `categoryStatus: OnTrack`, `alertsPublished: []`.

---

### Step 3 — Record an Expense That Triggers a Critical Alert

```
POST /api/v1/budget-periods/{periodId}/transactions
{ "timestamp": "2026-06-07T13:00:00Z", "merchant": "Burger House", "category": "Dining Out", "amount": "480.00" }
```

**Expected**: `200 OK` — `status: Accepted`, `alertsPublished` contains one Critical alert for "Dining Out" (96.0%, $20.00 remaining).

---

### Step 4 — Query the Budget Summary

```
GET /api/v1/budget-periods/{periodId}/summary
```

**Expected**: `200 OK` — Groceries at 50.7% OnTrack, Dining Out at 96.0% Critical, Transport at 0% OnTrack. Query must not change any balance.

---

### Step 5 — Generate the Monthly Statement

```
GET /api/v1/budget-periods/{periodId}/statement
```

**Expected**: `200 OK` — `periodStatus: InProgress`, `totalSpending: 885.75`, Dining Out in `breachEvents` list, INS-003 insight rendered for Dining Out.

---

## Scenario 2: Malformed Transaction Rejection

Validates that bad inputs are rejected and routed to the Unresolved Ledger Log without
affecting any balance.

### Step 1 — Submit a transaction with null Amount

```
POST /api/v1/budget-periods/{periodId}/transactions
{ "timestamp": "2026-06-07T10:20:00Z", "merchant": "Amazon", "category": "Groceries" }
```

**Expected**: `400 Bad Request` — reason "Missing transactional value". Groceries balance unchanged.

### Step 2 — Submit a future-dated transaction (> 7 days ahead)

```
POST /api/v1/budget-periods/{periodId}/transactions
{ "timestamp": "2026-08-01T00:00:00Z", "merchant": "FutureCo", "category": "Transport", "amount": "50.00" }
```

**Expected**: `400 Bad Request` — reason "Future-dated anomaly — timestamp exceeds 7-day forward tolerance". Transport balance unchanged.

### Step 3 — Query the Unresolved Log

```
GET /api/v1/budget-periods/{periodId}/unresolved-log?filter=unresolved
```

**Expected**: `200 OK` — 2 entries, each with a non-empty `rejectionReason`.

### Step 4 — Annotate and Resolve an Entry

```
POST /api/v1/unresolved-log/{entryId}/annotate
{ "note": "Confirmed with vendor — no charge applied", "markResolved": true }
```

**Expected**: `200 OK` — entry `status: Resolved`, annotation appended, original rejection data unchanged.

### Step 5 — Verify Filtered Query

```
GET /api/v1/budget-periods/{periodId}/unresolved-log?filter=unresolved
```

**Expected**: 1 entry (the resolved one is excluded). Unfiltered query returns 2.

---

## Scenario 3: High-Velocity Duplicate Detection

### Step 1 — Submit three identical transactions within 45 seconds

```
POST /api/v1/budget-periods/{periodId}/transactions   (×3, same merchant + amount within 45s)
{ "timestamp": "2026-06-07T14:00:00Z", "merchant": "Shell Gas Station", "category": "Transport", "amount": "45.00" }
```

**Expected**:

- Transaction 1: `200 OK`, `status: Accepted`, balance updated by $45.00.
- Transaction 2: `200 OK`, `status: SuspiciousDuplicate`, balance unchanged.
- Transaction 3: `200 OK`, `status: SuspiciousDuplicate`, balance unchanged.

### Step 2 — Confirm a Flagged Duplicate

```
POST /api/v1/transactions/{transactionId}/confirm
```

**Expected**: `200 OK`, `status: ManuallyConfirmed`, balance updated by $45.00, threshold alerts published if any threshold was crossed.

---

## Scenario 4: Multi-Threshold Skip (Single Transaction)

### Step 1 — Set up a category near Warning

Category "Fuel" with $100.00 allowance; record $82.00 expense → Warning alert published.

### Step 2 — Record a single transaction that skips Critical and hits Exhausted

```
POST /api/v1/budget-periods/{periodId}/transactions
{ "merchant": "Shell", "category": "Fuel", "amount": "22.00" }
```

**Expected**: `200 OK`, `alertsPublished` contains two entries: `Critical` and `Exhausted` (in that order). No duplicate `Warning` alert.

---

## Verification Checklist

- [ ] SC-001: Expense reflected in ledger with exact decimal precision
- [ ] SC-002: Threshold alert published in same processing cycle as triggering transaction
- [ ] SC-003: All malformed transactions rejected; Unresolved Log entries have non-empty reasons
- [ ] SC-004: Duplicate detection flags 2nd and 3rd identical transactions; no false positives outside window
- [ ] SC-005: Budget summary query returns correct values; re-querying produces identical result
- [ ] SC-006: Monthly statement includes all accepted transactions, exact totals, and correct insights
- [ ] SC-007: All scenarios above run against in-memory store with `dotnet test` — no DB required
