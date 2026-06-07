# Data Model: SmartBudget Engine Core

**Branch**: `001-budget-engine-core` | **Date**: 2026-06-07
**Source**: [spec.md](spec.md) § Key Entities, [research.md](research.md) § 1, 4

---

## Entities

### BudgetPeriod

Represents a single calendar-month fiscal span within which all categories and transactions
are scoped.

| Field                             | Type                            | Constraints                                 |
| --------------------------------- | ------------------------------- | ------------------------------------------- |
| `Id`                              | `Guid`                          | Unique identifier, system-generated         |
| `Name`                            | `string`                        | e.g. "June 2026"; unique across all periods |
| `StartDate`                       | `DateOnly`                      | First day of the calendar month             |
| `EndDate`                         | `DateOnly`                      | Last day of the calendar month              |
| `Status`                          | `BudgetPeriodStatus`            | `Active` or `Closed`                        |
| `DuplicateDetectionWindowMinutes` | `int`                           | Default: 2; configurable per period         |
| `Categories`                      | `IReadOnlyList<CategoryBudget>` | At least 0; owned collection                |

**Validation rules**:

- `Name` must be unique across all BudgetPeriods.
- `StartDate` must be the first calendar day of a month; `EndDate` must be the last.
- `DuplicateDetectionWindowMinutes` must be > 0.

**State transitions**:

```
[Created] → Active → Closed
```

- A newly created period is immediately `Active`.
- Closing a period is manual (or future: auto-close at end of month). `Closed` periods are
  read-only; no new transactions can be recorded against them.

---

### CategoryBudget

A named spending allowance within a BudgetPeriod. Tracks accumulated spending and publishes
threshold alerts.

| Field                 | Type                           | Constraints                                     |
| --------------------- | ------------------------------ | ----------------------------------------------- |
| `Id`                  | `Guid`                         | Unique identifier, system-generated             |
| `BudgetPeriodId`      | `Guid`                         | Foreign reference to owning BudgetPeriod        |
| `Name`                | `string`                       | e.g. "Groceries"; unique within a BudgetPeriod  |
| `MonthlyAllowance`    | `decimal`                      | ≥ 0.00; precision 2 decimal places              |
| `AccumulatedSpending` | `decimal`                      | ≥ 0.00; read-only computed from ledger entries  |
| `Status`              | `CategoryStatus`               | `OnTrack`, `Warning`, `Critical`, `Exhausted`   |
| `AlertsPublished`     | `IReadOnlyList<AlertSeverity>` | Tracks which severity levels have already fired |

**Validation rules**:

- `Name` must be unique within its `BudgetPeriodId`.
- `MonthlyAllowance` must be ≥ 0.00; negative values are rejected (FR-021).
- `AccumulatedSpending` is derived from the sum of all accepted `ExpenseTransaction.Amount`
  values linked to this category; it is never set directly.

**Computed fields**:

- `RemainingBalance = MonthlyAllowance - AccumulatedSpending` (can be negative if over-budget)
- `PercentageUsed = Math.Round(AccumulatedSpending / MonthlyAllowance * 100M, 1, MidpointRounding.AwayFromZero)` (0.0 when allowance is 0)

**Status transition rules** (driven by `PercentageUsed`):

```
OnTrack (< 80%) → Warning (≥ 80%) → Critical (≥ 90%) → Exhausted (≥ 100%)
```

- Status only advances; it never decreases within a period.
- When `MonthlyAllowance` is 0.00 and any expense is recorded, status immediately becomes
  `Exhausted`.

**Alert deduplication**:

- `AlertsPublished` records each severity level that has already triggered.
- A severity level is published at most once per category per period (FR-005).
- When a single expense crosses multiple thresholds atomically (e.g., 85% → 105%),
  all newly crossed levels are published in ascending order: Critical then Exhausted.

---

### ExpenseTransaction

An immutable financial event. Once accepted and applied to a category ledger, it cannot
be edited.

| Field              | Type                | Constraints                                            |
| ------------------ | ------------------- | ------------------------------------------------------ |
| `Id`               | `Guid`              | Unique identifier, system-generated                    |
| `CategoryBudgetId` | `Guid`              | Reference to the owning CategoryBudget                 |
| `Timestamp`        | `DateTimeOffset`    | UTC; must not be > 7 days in the future                |
| `Merchant`         | `string`            | Non-empty                                              |
| `Amount`           | `decimal`           | > 0.00; precision 2 decimal places                     |
| `Status`           | `TransactionStatus` | `Accepted`, `SuspiciousDuplicate`, `ManuallyConfirmed` |
| `ConfirmedAt`      | `DateTimeOffset?`   | Populated when status → `ManuallyConfirmed`            |

**Validation rules** (applied before acceptance):

- `Amount` must be present and > 0.00 (FR-007, FR-008).
- `Timestamp` must not be more than 7 calendar days in the future relative to processing
  time (FR-016).
- `Merchant` and `CategoryBudgetId` must be non-empty/non-null (FR-007).

**Immutability**: The `Amount`, `Timestamp`, `Merchant`, and original `CategoryBudgetId`
fields are set at creation and never mutated. Only `Status` and `ConfirmedAt` may change.

---

### ThresholdAlert

A published notification record produced when a CategoryBudget crosses a severity threshold.

| Field              | Type             | Constraints                                                         |
| ------------------ | ---------------- | ------------------------------------------------------------------- |
| `Id`               | `Guid`           | Unique identifier, system-generated                                 |
| `CategoryBudgetId` | `Guid`           | Reference to the category that triggered the alert                  |
| `Severity`         | `AlertSeverity`  | `Warning`, `Critical`, `Exhausted`                                  |
| `TotalSpent`       | `decimal`        | Snapshot of accumulated spending at trigger time                    |
| `Allowance`        | `decimal`        | Snapshot of category allowance at trigger time                      |
| `PercentageUsed`   | `decimal`        | Computed at trigger time; 1 decimal place                           |
| `Remaining`        | `decimal`        | `Allowance - TotalSpent`; may be negative                           |
| `OverspendAmount`  | `decimal?`       | Populated when `Severity == Exhausted` and `TotalSpent > Allowance` |
| `TriggeredAt`      | `DateTimeOffset` | UTC timestamp when alert was published                              |

---

### UnresolvedLedgerEntry

A record of a rejected transaction. Append-only; original rejection data is immutable.
Only annotations may be added.

| Field               | Type                              | Constraints                                        |
| ------------------- | --------------------------------- | -------------------------------------------------- |
| `Id`                | `Guid`                            | Unique identifier, system-generated                |
| `RejectedAt`        | `DateTimeOffset`                  | UTC timestamp of rejection                         |
| `OriginalEventData` | `string`                          | JSON serialisation of the original submitted event |
| `RejectionReason`   | `string`                          | Non-empty human-readable reason                    |
| `Status`            | `UnresolvedEntryStatus`           | `Unresolved` (default) or `Resolved`               |
| `Annotations`       | `IReadOnlyList<LedgerAnnotation>` | Ordered list of appended annotations               |

**Annotation sub-entity**:

| Field            | Type             | Constraints                              |
| ---------------- | ---------------- | ---------------------------------------- |
| `AnnotatedAt`    | `DateTimeOffset` | UTC timestamp when annotation was added  |
| `Note`           | `string`         | Free-text; non-empty                     |
| `MarkedResolved` | `bool`           | If true, entry status becomes `Resolved` |

**Rules**:

- `RejectionReason` and `OriginalEventData` are immutable after creation.
- Adding an annotation appends to `Annotations`; prior annotations are never modified.
- Setting `MarkedResolved = true` on any annotation transitions `Status` to `Resolved`.

---

### SafetyStatementReport

A published notification summarising suspected duplicate transactions detected within a
detection window.

| Field                      | Type                  | Constraints                                    |
| -------------------------- | --------------------- | ---------------------------------------------- |
| `Id`                       | `Guid`                | Unique identifier, system-generated            |
| `Merchant`                 | `string`              | Merchant name of the duplicated transaction    |
| `OriginalAmount`           | `decimal`             | Amount of the first (accepted) transaction     |
| `PotentialDuplicateCharge` | `decimal`             | `OriginalAmount × FlaggedEventCount`           |
| `FlaggedEventCount`        | `int`                 | Number of suspected duplicate transactions     |
| `DetectionWindowMinutes`   | `int`                 | Window setting at time of detection            |
| `Recommendation`           | `string`              | Fixed: "Verify with merchant before accepting" |
| `GeneratedAt`              | `DateTimeOffset`      | UTC timestamp                                  |
| `FlaggedTransactionIds`    | `IReadOnlyList<Guid>` | IDs of the `SuspiciousDuplicate` transactions  |

---

### MonthlyStatement

The end-of-period or in-progress summary document for a BudgetPeriod.

| Field                        | Type                                | Constraints                                      |
| ---------------------------- | ----------------------------------- | ------------------------------------------------ |
| `Id`                         | `Guid`                              | Unique identifier, system-generated              |
| `BudgetPeriodId`             | `Guid`                              | The period this statement covers                 |
| `PeriodLabel`                | `string`                            | e.g. "June 2026 (2026-06-01 – 2026-06-30)"       |
| `PeriodStatus`               | `StatementPeriodStatus`             | `Closed` or `InProgress`                         |
| `TotalSpending`              | `decimal`                           | Sum of all accepted transactions in the period   |
| `CategorySummaries`          | `IReadOnlyList<CategorySummaryRow>` | One row per category                             |
| `BreachEvents`               | `IReadOnlyList<BreachEvent>`        | Categories that crossed any threshold            |
| `OverBudgetCategories`       | `IReadOnlyList<string>`             | Category names where Spent > Allowance           |
| `Insights`                   | `IReadOnlyList<string>`             | Populated from insight templates INS-001–INS-005 |
| `UnresolvedLedgerEntryCount` | `int`                               | Count of rejected events in the period           |
| `GeneratedAt`                | `DateTimeOffset`                    | UTC timestamp                                    |

**CategorySummaryRow sub-entity**:

| Field            | Type             |
| ---------------- | ---------------- |
| `CategoryName`   | `string`         |
| `Allowance`      | `decimal`        |
| `Spent`          | `decimal`        |
| `Remaining`      | `decimal`        |
| `PercentageUsed` | `decimal`        |
| `Status`         | `CategoryStatus` |

**BreachEvent sub-entity**:

| Field          | Type             |
| -------------- | ---------------- |
| `CategoryName` | `string`         |
| `Severity`     | `AlertSeverity`  |
| `TriggeredAt`  | `DateTimeOffset` |

---

## Enumerations

| Enum                    | Values                                                 |
| ----------------------- | ------------------------------------------------------ |
| `BudgetPeriodStatus`    | `Active`, `Closed`                                     |
| `CategoryStatus`        | `OnTrack`, `Warning`, `Critical`, `Exhausted`          |
| `AlertSeverity`         | `Warning`, `Critical`, `Exhausted`                     |
| `TransactionStatus`     | `Accepted`, `SuspiciousDuplicate`, `ManuallyConfirmed` |
| `UnresolvedEntryStatus` | `Unresolved`, `Resolved`                               |
| `StatementPeriodStatus` | `Closed`, `InProgress`                                 |

---

## Insight Templates (INS-001 – INS-005)

| ID      | Trigger Condition                                       | Template                                                                                                                                     |
| ------- | ------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------- |
| INS-001 | `Spent > Allowance`                                     | `"{Category} exceeded the monthly allowance of {Allowance} by {Overspend}. Consider raising the allowance or reducing discretionary spend."` |
| INS-002 | `Spent == Allowance` (exactly 100%)                     | `"{Category} has reached its full monthly allowance of {Allowance}. No further spending is available in this category."`                     |
| INS-003 | `90% ≤ PercentageUsed < 100%` (Critical, not Exhausted) | `"{Category} has used {PercentageUsed}% of its {Allowance} monthly allowance, with only {Remaining} remaining."`                             |
| INS-004 | `80% ≤ PercentageUsed < 90%` (Warning)                  | `"{Category} is approaching its monthly allowance. {PercentageUsed}% of {Allowance} used, {Remaining} remaining."`                           |
| INS-005 | No accepted transactions in the period                  | `"No spending recorded for this period."`                                                                                                    |

Each template fires at most once per category per statement (FR-015).

---

## Relationships

```
BudgetPeriod 1──* CategoryBudget 1──* ExpenseTransaction
                                  1──* ThresholdAlert
BudgetPeriod 1──1 MonthlyStatement
BudgetPeriod 1──* UnresolvedLedgerEntry
BudgetPeriod 1──* SafetyStatementReport
```
