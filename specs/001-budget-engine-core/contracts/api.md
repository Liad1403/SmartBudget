# API Contracts: SmartBudget Engine Core

**Branch**: `001-budget-engine-core` | **Date**: 2026-06-07
**Source**: [spec.md](../spec.md), [data-model.md](../data-model.md)

This document defines the HTTP API contracts exposed by `SmartBudget.API`. All routes are
prefixed with `/api/v1`. All monetary values are `decimal` strings in JSON (e.g., `"850.75"`).
All timestamps are ISO-8601 UTC strings.

---

## Budget Periods

### POST /api/v1/budget-periods

Create a new Budget Period with one or more Category Budgets.

**Request body**:

```json
{
  "name": "June 2026",
  "startDate": "2026-06-01",
  "endDate": "2026-06-30",
  "duplicateDetectionWindowMinutes": 2,
  "categories": [
    { "name": "Groceries", "monthlyAllowance": "800.00" },
    { "name": "Dining Out", "monthlyAllowance": "500.00" },
    { "name": "Transport", "monthlyAllowance": "200.00" }
  ]
}
```

**Responses**:

| Status          | Condition                   | Body                                                           |
| --------------- | --------------------------- | -------------------------------------------------------------- |
| 201 Created     | Period created successfully | `BudgetPeriodResponse`                                         |
| 409 Conflict    | Period name already exists  | `{ "error": "Budget Period already exists for this name." }`   |
| 400 Bad Request | Negative allowance          | `{ "error": "Allowance must be a non-negative value." }`       |
| 400 Bad Request | Duplicate category name     | `{ "error": "Category name already exists for this period." }` |

**BudgetPeriodResponse**:

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "June 2026",
  "startDate": "2026-06-01",
  "endDate": "2026-06-30",
  "status": "Active",
  "duplicateDetectionWindowMinutes": 2,
  "categories": [
    {
      "id": "...",
      "name": "Groceries",
      "monthlyAllowance": "800.00",
      "accumulatedSpending": "0.00",
      "remainingBalance": "800.00",
      "percentageUsed": "0.0",
      "status": "OnTrack"
    }
  ]
}
```

---

### POST /api/v1/budget-periods/{periodId}/categories

Add a new Category Budget to an existing active period.

**Request body**:

```json
{
  "name": "Entertainment",
  "monthlyAllowance": "300.00"
}
```

**Responses**:

| Status                   | Condition                    | Body                                                              |
| ------------------------ | ---------------------------- | ----------------------------------------------------------------- |
| 201 Created              | Category added               | `CategoryBudgetResponse`                                          |
| 404 Not Found            | Period not found             | `{ "error": "Budget period not found." }`                         |
| 409 Conflict             | Category name already exists | `{ "error": "Category name already exists for this period." }`    |
| 400 Bad Request          | Negative allowance           | `{ "error": "Allowance must be a non-negative value." }`          |
| 422 Unprocessable Entity | Period is Closed             | `{ "error": "Cannot add categories to a closed budget period." }` |

---

## Transactions

### POST /api/v1/budget-periods/{periodId}/transactions

Record a new expense transaction against the budget period.

**Request body**:

```json
{
  "timestamp": "2026-06-07T10:15:00Z",
  "merchant": "Whole Foods",
  "category": "Groceries",
  "amount": "85.75"
}
```

**Responses**:

| Status                   | Condition                        | Body                                                                                  |
| ------------------------ | -------------------------------- | ------------------------------------------------------------------------------------- |
| 200 OK                   | Transaction accepted             | `RecordExpenseResponse`                                                               |
| 200 OK                   | Transaction flagged as duplicate | `RecordExpenseResponse` (status: `SuspiciousDuplicate`)                               |
| 400 Bad Request          | Missing required field           | `{ "error": "Missing transactional value." }` or similar reason                       |
| 400 Bad Request          | Zero amount                      | `{ "error": "Zero-value transaction not permitted." }`                                |
| 400 Bad Request          | Negative amount (no reversal)    | `{ "error": "Negative amount without reversal reference — manual review required." }` |
| 400 Bad Request          | Future-dated beyond 7 days       | `{ "error": "Future-dated anomaly — timestamp exceeds 7-day forward tolerance." }`    |
| 404 Not Found            | Period not found                 | `{ "error": "Budget period not found." }`                                             |
| 422 Unprocessable Entity | Category not found in period     | `{ "error": "Missing category — manual assignment required." }`                       |

**RecordExpenseResponse**:

```json
{
  "transactionId": "...",
  "status": "Accepted",
  "category": "Groceries",
  "amount": "85.75",
  "updatedBalance": {
    "categoryName": "Groceries",
    "accumulatedSpending": "405.75",
    "remainingBalance": "394.25",
    "percentageUsed": "50.7",
    "categoryStatus": "OnTrack"
  },
  "alertsPublished": []
}
```

When alerts are triggered:

```json
{
  "transactionId": "...",
  "status": "Accepted",
  "alertsPublished": [
    {
      "severity": "Critical",
      "category": "Dining Out",
      "totalSpent": "480.00",
      "allowance": "500.00",
      "percentageUsed": "96.0",
      "remaining": "20.00"
    }
  ]
}
```

---

### POST /api/v1/transactions/{transactionId}/confirm

Confirm a flagged `SuspiciousDuplicate` transaction as legitimate.

**Request body**: _(empty)_

**Responses**:

| Status                   | Condition                                        | Body                                                                                     |
| ------------------------ | ------------------------------------------------ | ---------------------------------------------------------------------------------------- |
| 200 OK                   | Confirmed and applied to ledger                  | `RecordExpenseResponse` (status: `ManuallyConfirmed`, includes any new threshold alerts) |
| 404 Not Found            | Transaction not found                            | `{ "error": "Transaction not found." }`                                                  |
| 422 Unprocessable Entity | Transaction is not in SuspiciousDuplicate status | `{ "error": "Only SuspiciousDuplicate transactions can be confirmed." }`                 |

---

## Budget Summary

### GET /api/v1/budget-periods/{periodId}/summary

Retrieve a point-in-time snapshot of all categories in the period. Read-only; no side effects.

**Responses**:

| Status        | Condition        | Body                                      |
| ------------- | ---------------- | ----------------------------------------- |
| 200 OK        | Summary returned | `BudgetSummaryResponse`                   |
| 404 Not Found | Period not found | `{ "error": "Budget period not found." }` |

**BudgetSummaryResponse**:

```json
{
  "periodId": "...",
  "periodName": "June 2026",
  "periodStatus": "Active",
  "categories": [
    {
      "name": "Groceries",
      "allowance": "800.00",
      "spent": "405.75",
      "remaining": "394.25",
      "percentageUsed": "50.7",
      "status": "OnTrack"
    },
    {
      "name": "Dining Out",
      "allowance": "500.00",
      "spent": "480.00",
      "remaining": "20.00",
      "percentageUsed": "96.0",
      "status": "Critical"
    }
  ]
}
```

---

## Unresolved Ledger Log

### GET /api/v1/budget-periods/{periodId}/unresolved-log

Query the Unresolved Ledger Log for a period.

**Query parameters**:

| Parameter | Type     | Default | Description           |
| --------- | -------- | ------- | --------------------- |
| `filter`  | `string` | `all`   | `all` or `unresolved` |

**Responses**:

| Status        | Condition        | Body                                      |
| ------------- | ---------------- | ----------------------------------------- |
| 200 OK        | Log returned     | `UnresolvedLogResponse`                   |
| 404 Not Found | Period not found | `{ "error": "Budget period not found." }` |

**UnresolvedLogResponse**:

```json
{
  "periodId": "...",
  "totalCount": 3,
  "entries": [
    {
      "id": "...",
      "rejectedAt": "2026-06-07T10:20:00Z",
      "originalEventData": "{ \"merchant\": \"Amazon\", \"category\": \"Groceries\", \"amount\": null }",
      "rejectionReason": "Missing transactional value",
      "status": "Unresolved",
      "annotations": []
    }
  ]
}
```

---

### POST /api/v1/unresolved-log/{entryId}/annotate

Annotate an Unresolved Ledger Log entry and optionally mark it as Resolved.

**Request body**:

```json
{
  "note": "Confirmed with vendor — no charge was applied",
  "markResolved": true
}
```

**Responses**:

| Status          | Condition           | Body                                                            |
| --------------- | ------------------- | --------------------------------------------------------------- |
| 200 OK          | Annotation appended | `UnresolvedEntryResponse` (with updated status and annotations) |
| 400 Bad Request | Empty note          | `{ "error": "Annotation note must not be empty." }`             |
| 404 Not Found   | Entry not found     | `{ "error": "Unresolved log entry not found." }`                |

---

## Monthly Statement

### GET /api/v1/budget-periods/{periodId}/statement

Generate or retrieve the monthly statement for the period.

**Responses**:

| Status        | Condition          | Body                                      |
| ------------- | ------------------ | ----------------------------------------- |
| 200 OK        | Statement returned | `MonthlyStatementResponse`                |
| 404 Not Found | Period not found   | `{ "error": "Budget period not found." }` |

**MonthlyStatementResponse**:

```json
{
  "periodId": "...",
  "periodLabel": "June 2026 (2026-06-01 – 2026-06-30)",
  "periodStatus": "InProgress",
  "totalSpending": "1157.75",
  "categorysummaries": [
    {
      "categoryName": "Groceries",
      "allowance": "800.00",
      "spent": "405.75",
      "remaining": "394.25",
      "percentageUsed": "50.7",
      "status": "OnTrack"
    },
    {
      "categoryName": "Dining Out",
      "allowance": "500.00",
      "spent": "540.00",
      "remaining": "-40.00",
      "percentageUsed": "108.0",
      "status": "Exhausted"
    }
  ],
  "breachEvents": [
    { "categoryName": "Dining Out", "severity": "Warning", "triggeredAt": "2026-06-05T11:00:00Z" },
    { "categoryName": "Dining Out", "severity": "Critical", "triggeredAt": "2026-06-07T13:00:00Z" },
    { "categoryName": "Dining Out", "severity": "Exhausted", "triggeredAt": "2026-06-09T18:30:00Z" }
  ],
  "overBudgetCategories": ["Dining Out"],
  "insights": [
    "Dining Out exceeded the monthly allowance of $500.00 by $40.00. Consider raising the allowance or reducing discretionary spend."
  ],
  "unresolvedLedgerEntryCount": 2,
  "generatedAt": "2026-06-07T14:00:00Z"
}
```
