---
description: "Task list for SmartBudget Engine Core implementation"
---

# Tasks: SmartBudget Engine Core

**Input**: Design documents from `specs/001-budget-engine-core/`

**Prerequisites**: plan.md ✅ | spec.md ✅ | research.md ✅ | data-model.md ✅ | contracts/api.md ✅ | quickstart.md ✅

**Organization**: Tasks grouped by user story to enable independent implementation and testing.

## Format: `[ID] [P?] [Story?] Description`

- **[P]**: Can run in parallel (different files, no blocking dependencies on incomplete tasks)
- **[Story]**: Which user story this task belongs to (US0–US6)
- All file paths are relative to repository root

---

## Phase 1: Setup (Solution Scaffold)

**Purpose**: Create the .NET 8 solution, 4 projects with correct references, and shared configuration. Must be complete before any feature work begins.

- [x] T001 Create .NET 8 solution file: `dotnet new sln -n SmartBudget`
- [x] T002 Create `SmartBudget.Domain` class library project in `src/SmartBudget.Domain/`
- [x] T003 Create `SmartBudget.Application` class library project in `src/SmartBudget.Application/` and add project reference to Domain
- [x] T004 Create `SmartBudget.Infrastructure` class library project in `src/SmartBudget.Infrastructure/` and add project references to Domain + Application
- [x] T005 Create `SmartBudget.API` ASP.NET Core Web API project in `src/SmartBudget.API/` and add project references to Application + Infrastructure
- [x] T006 Create `SmartBudget.Tests` xUnit test project in `tests/SmartBudget.Tests/` and add references to Application + Infrastructure + API; install xUnit v2.7+ and FluentAssertions v6.12+
- [x] T007 Add all projects to the solution file; verify `dotnet build` succeeds with 0 errors and 0 warnings
- [x] T008 Install MediatR v12 NuGet package in `SmartBudget.Application` and `SmartBudget.API`
- [x] T009 Configure `Program.cs` in `src/SmartBudget.API/` with MediatR service registration, repository DI wiring, and minimal routing setup

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core domain types and infrastructure that ALL user story phases depend on. No user story work can begin until this phase is complete.

**⚠️ CRITICAL**: Complete in order — entities before interfaces, interfaces before repositories.

- [x] T010 [P] Create all domain enumerations in `src/SmartBudget.Domain/Enums/`: `BudgetPeriodStatus.cs`, `CategoryStatus.cs`, `AlertSeverity.cs`, `TransactionStatus.cs`, `UnresolvedEntryStatus.cs`, `StatementPeriodStatus.cs`
- [x] T011 Create `BudgetPeriod` entity in `src/SmartBudget.Domain/Entities/BudgetPeriod.cs` with fields: `Id (Guid)`, `Name (string)`, `StartDate (DateOnly)`, `EndDate (DateOnly)`, `Status (BudgetPeriodStatus)`, `DuplicateDetectionWindowMinutes (int, default 2)`, `Categories (IReadOnlyList<CategoryBudget>)`
- [x] T012 Create `CategoryBudget` entity in `src/SmartBudget.Domain/Entities/CategoryBudget.cs` with fields: `Id`, `BudgetPeriodId`, `Name`, `MonthlyAllowance (decimal)`, `AccumulatedSpending (decimal)`, `Status (CategoryStatus)`, `AlertsPublished (IReadOnlyList<AlertSeverity>)`; computed properties `RemainingBalance` and `PercentageUsed` using `Math.Round(..., MidpointRounding.AwayFromZero)`
- [x] T013 Create `ExpenseTransaction` entity in `src/SmartBudget.Domain/Entities/ExpenseTransaction.cs` with fields: `Id`, `CategoryBudgetId`, `Timestamp (DateTimeOffset)`, `Merchant (string)`, `Amount (decimal)`, `Status (TransactionStatus)`, `ConfirmedAt (DateTimeOffset?)`
- [x] T014 [P] Create `ThresholdAlert` entity in `src/SmartBudget.Domain/Entities/ThresholdAlert.cs` with fields: `Id`, `CategoryBudgetId`, `Severity (AlertSeverity)`, `TotalSpent`, `Allowance`, `PercentageUsed`, `Remaining`, `OverspendAmount (decimal?)`, `TriggeredAt (DateTimeOffset)` — all monetary fields `decimal`
- [x] T015 [P] Create `UnresolvedLedgerEntry` entity in `src/SmartBudget.Domain/Entities/UnresolvedLedgerEntry.cs` with fields: `Id`, `RejectedAt`, `OriginalEventData (string)`, `RejectionReason (string)`, `Status (UnresolvedEntryStatus)`, `Annotations (IReadOnlyList<LedgerAnnotation>)`; create `LedgerAnnotation` value object with `AnnotatedAt`, `Note (string)`, `MarkedResolved (bool)`
- [x] T016 [P] Create `SafetyStatementReport` entity in `src/SmartBudget.Domain/Entities/SafetyStatementReport.cs` and `MonthlyStatement` entity with sub-types `CategorySummaryRow` and `BreachEvent` in `src/SmartBudget.Domain/Entities/MonthlyStatement.cs`
- [x] T017 Create domain repository interfaces in `src/SmartBudget.Domain/Interfaces/`: `IBudgetPeriodRepository.cs`, `ICategoryBudgetRepository.cs`, `IExpenseTransactionRepository.cs`, `IUnresolvedLedgerRepository.cs`, `IThresholdAlertRepository.cs` — each with `Add`, `Update`, `GetById`, `GetAll` methods; no EF Core or infrastructure references
- [x] T018 [P] Create all in-memory repository implementations in `src/SmartBudget.Infrastructure/Repositories/`: `InMemoryBudgetPeriodRepository.cs`, `InMemoryCategoryBudgetRepository.cs`, `InMemoryExpenseTransactionRepository.cs`, `InMemoryUnresolvedLedgerRepository.cs`, `InMemoryThresholdAlertRepository.cs` — each backed by `Dictionary<Guid, T>` with lock; implement domain interfaces
- [x] T019 Register all in-memory repositories as singletons against their domain interfaces in `src/SmartBudget.API/Program.cs`

**Checkpoint**: Domain types, interfaces, and repositories all compile. `dotnet build` passes. Foundation ready — user story phases may now proceed.

---

## Phase 3: User Story 0 — Budget Period & Category Budget Setup (Priority: P0) 🎯 MVP Entry Point

**Goal**: A financial planner can create a Budget Period with named Category Budgets and their allowances. All other user stories depend on this setup.

**Independent test criteria**: Create a period with 3 categories → query it back → verify each shows $0.00 spending, full allowance, OnTrack status.

- [x] T020 [US0] Create `CreateBudgetPeriodCommand` record and `CreateBudgetPeriodCommandHandler` in `src/SmartBudget.Application/BudgetPeriods/Commands/CreateBudgetPeriodCommand.cs`; handler validates unique name (FR-019), non-negative allowances (FR-021), unique category names within period (FR-018); persists `BudgetPeriod` with all `CategoryBudget` entries initialised at $0.00 / OnTrack (FR-022)
- [x] T021 [US0] Create `AddCategoryBudgetCommand` record and `AddCategoryBudgetCommandHandler` in `src/SmartBudget.Application/BudgetPeriods/Commands/AddCategoryBudgetCommand.cs`; validates period is Active, name is unique within period, allowance ≥ 0 (FR-020, FR-021)
- [x] T022 [P] [US0] Create `POST /api/v1/budget-periods` endpoint in `src/SmartBudget.API/Controllers/BudgetPeriodsController.cs`; thin controller dispatches `CreateBudgetPeriodCommand` via `IMediator`; maps 201/409/400 responses per `contracts/api.md`
- [x] T023 [P] [US0] Create `POST /api/v1/budget-periods/{periodId}/categories` endpoint in `src/SmartBudget.API/Controllers/BudgetPeriodsController.cs`; dispatches `AddCategoryBudgetCommand`; maps 201/404/409/400/422 responses
- [x] T024 [US0] Write unit tests in `tests/SmartBudget.Tests/BudgetPeriods/CreateBudgetPeriodTests.cs`: verify period created with $0.00 spending; duplicate name rejected; negative allowance rejected; duplicate category name rejected (covers FR-019–FR-022, spec US0 scenarios 1–4)

---

## Phase 4: User Story 1 — Record Expense & Update Category Ledger (Priority: P1) 🎯 MVP

**Goal**: Accept an expense transaction, deduct from the category ledger, return the updated balance.

**Independent test criteria**: Submit one expense → verify accumulated spending and remaining balance are updated with exact decimal precision. No alerts required.

- [x] T025 [US1] Create `RecordExpenseCommand` record and `RecordExpenseCommandHandler` in `src/SmartBudget.Application/Transactions/Commands/RecordExpenseCommand.cs`; validates all required fields present (FR-007), amount > 0 (FR-008), amount not negative without reversal ref (FR-009), timestamp within 7-day forward tolerance (FR-016), category exists in period; on success increments `CategoryBudget.AccumulatedSpending` and persists `ExpenseTransaction` with status `Accepted` (FR-001, FR-006); on rejection creates `UnresolvedLedgerEntry` with appropriate reason (FR-007–FR-009, FR-016)
- [x] T026 [US1] Create `ExpenseRecordedNotification` in `src/SmartBudget.Application/Transactions/Notifications/ExpenseRecordedNotification.cs`; publish from `RecordExpenseCommandHandler` after successful ledger update
- [x] T027 [P] [US1] Create `POST /api/v1/budget-periods/{periodId}/transactions` endpoint in `src/SmartBudget.API/Controllers/TransactionsController.cs`; dispatches `RecordExpenseCommand`; returns `RecordExpenseResponse` per `contracts/api.md`
- [x] T028 [US1] Write unit tests in `tests/SmartBudget.Tests/Transactions/RecordExpenseTests.cs`: verify ledger updated with exact decimal values; zero-amount rejected; null amount rejected; missing category rejected (covers FR-001, FR-007, FR-008, spec US1 scenarios 1–3)

---

## Phase 5: User Story 2 — Threshold Breach Detection & Alert Publishing (Priority: P2)

**Goal**: When accumulated spending crosses 80%, 90%, or 100% of allowance, publish a `ThresholdAlert` with correct severity. Each level fires at most once per category per period. A single transaction crossing multiple thresholds fires one alert per crossed level.

**Independent test criteria**: Set allowance, add expenses past Warning/Critical/Exhausted → verify one alert per level, no duplicates, multi-threshold skip emits two alerts in one cycle.

- [x] T029 [US2] Create `ThresholdEvaluationHandler` implementing `INotificationHandler<ExpenseRecordedNotification>` in `src/SmartBudget.Application/Handlers/ThresholdEvaluationHandler.cs`; computes `PercentageUsed` using `decimal`; determines which new severity levels have been crossed (comparing against `CategoryBudget.AlertsPublished`); for each newly crossed level in ascending order (Warning → Critical → Exhausted) publishes `BudgetThresholdBreachedNotification` (FR-004, FR-005)
- [x] T030 [US2] Create `BudgetThresholdBreachedNotification` record in `src/SmartBudget.Application/Transactions/Notifications/BudgetThresholdBreachedNotification.cs` carrying `CategoryBudgetId`, `Severity`, `TotalSpent`, `Allowance`, `PercentageUsed`, `Remaining`, `OverspendAmount?`
- [x] T031 [US2] Create `AlertPublishingHandler` implementing `INotificationHandler<BudgetThresholdBreachedNotification>` in `src/SmartBudget.Application/Handlers/AlertPublishingHandler.cs`; persists `ThresholdAlert` record; updates `CategoryBudget.AlertsPublished` and `CategoryBudget.Status` (FR-004, FR-005)
- [x] T032 [US2] Write unit tests in `tests/SmartBudget.Tests/ThresholdAlerts/ThresholdEvaluationTests.cs`: Warning at 80%, Critical at 90%, Exhausted at 100%+; no duplicate alert at same level; multi-threshold skip from 85% to 105% emits Critical then Exhausted; zero-allowance category triggers Exhausted on first expense (covers FR-004, FR-005, spec US2 scenarios 1–6, edge case)

---

## Phase 6: User Story 3 — Malformed Transaction Safety & Unresolved Ledger (Priority: P3)

**Goal**: Every invalid transaction is rejected without touching any balance; each rejection is routed to the `UnresolvedLedgerEntry` log with a non-empty human-readable reason. Entries are queryable and annotatable.

**Independent test criteria**: Submit 5 malformed event types → verify 0 balance changes, 5 log entries each with correct reason string. Annotate one → verify status changes to Resolved, original data unchanged.

- [x] T033 [US3] Ensure `RecordExpenseCommandHandler` (T025) routes all rejection cases to `IUnresolvedLedgerRepository` with correct reason strings matching spec FR-007–FR-009, FR-016. Verify batch isolation: a mix of valid and invalid in one test run produces the exact correct count of accepted and rejected entries.
- [x] T034 [US3] Create `AnnotateLedgerEntryCommand` and handler in `src/SmartBudget.Application/UnresolvedLog/Commands/AnnotateLedgerEntryCommand.cs`; validates entry exists, note is non-empty; appends `LedgerAnnotation` to entry; if `MarkResolved == true` sets `Status = Resolved`; original `RejectionReason` and `OriginalEventData` remain unchanged (FR-023)
- [x] T035 [US3] Create `GetUnresolvedLogQuery` and handler in `src/SmartBudget.Application/UnresolvedLog/Queries/GetUnresolvedLogQuery.cs`; supports `filter` parameter (`all` or `unresolved`); returns entries with all annotations; read-only, no side effects (FR-017)
- [x] T036 [P] [US3] Create `GET /api/v1/budget-periods/{periodId}/unresolved-log` and `POST /api/v1/unresolved-log/{entryId}/annotate` endpoints in `src/SmartBudget.API/Controllers/UnresolvedLogController.cs`; dispatch respective Query/Command; map responses per `contracts/api.md`
- [x] T037 [US3] Write unit tests in `tests/SmartBudget.Tests/UnresolvedLog/UnresolvedLedgerTests.cs`: all 5 rejection types route correctly; batch of 7 valid + 3 malformed produces correct counts; annotation appended; resolved entry excluded from `unresolved` filter; original data immutable (covers FR-007–FR-009, FR-016, FR-017, FR-023, spec US3 scenarios 1–7)

---

## Phase 7: User Story 4 — High-Velocity Duplicate Detection (Priority: P4)

**Goal**: Detect ≥2 transactions from the same merchant with the same amount within the configurable detection window; flag duplicates without updating the ledger; publish a `SafetyStatementReport`. Allow a planner to confirm a flagged duplicate, at which point full threshold evaluation runs.

**Independent test criteria**: 3 identical transactions in 45s → 1 accepted, 2 flagged, safety report published. Same pair with 3-minute gap → both accepted. Confirm a flagged duplicate → ledger updated, threshold alerts published.

- [x] T038 [US4] Extend `RecordExpenseCommandHandler` (T025) with duplicate detection logic: after all validation passes, query recent accepted transactions for same `Merchant` + `Amount` within `BudgetPeriod.DuplicateDetectionWindowMinutes`; if duplicate found, save transaction with status `SuspiciousDuplicate` (do NOT update ledger), publish `SuspiciousDuplicateDetectedNotification` (FR-010, FR-011)
- [x] T039 [US4] Create `SuspiciousDuplicateDetectedNotification` record in `src/SmartBudget.Application/Transactions/Notifications/SuspiciousDuplicateDetectedNotification.cs` carrying `Merchant`, `OriginalAmount`, `FlaggedTransactionIds`, `DetectionWindowMinutes`
- [x] T040 [US4] Create `SafetyReportHandler` implementing `INotificationHandler<SuspiciousDuplicateDetectedNotification>` in `src/SmartBudget.Application/Handlers/SafetyReportHandler.cs`; computes `PotentialDuplicateCharge`; persists `SafetyStatementReport` (FR-011)
- [x] T041 [US4] Create `ConfirmDuplicateCommand` and handler in `src/SmartBudget.Application/Transactions/Commands/ConfirmDuplicateCommand.cs`; validates transaction exists and is `SuspiciousDuplicate`; sets `Status = ManuallyConfirmed`, `ConfirmedAt = now`; applies `Amount` to category ledger; publishes `ExpenseRecordedNotification` (triggering full threshold evaluation identically to a fresh expense) (FR-012)
- [x] T042 [P] [US4] Create `POST /api/v1/transactions/{transactionId}/confirm` endpoint in `src/SmartBudget.API/Controllers/TransactionsController.cs`; dispatches `ConfirmDuplicateCommand`; returns `RecordExpenseResponse` with `ManuallyConfirmed` status and any threshold alerts published
- [x] T043 [US4] Write unit tests in `tests/SmartBudget.Tests/DuplicateDetection/DuplicateDetectionTests.cs`: 3 identical in 45s → 1 accepted + 2 flagged + safety report; 2 identical separated by 3 min → both accepted; same merchant different amounts → both accepted; confirm flagged → ledger updated + threshold alerts fire; audit history records `ConfirmedAt` (covers FR-010–FR-012, spec US4 scenarios 1–4)

---

## Phase 8: User Story 5 — Budget Summary Query (Priority: P5)

**Goal**: A read-only point-in-time snapshot of all active categories showing allowance, accumulated spending, remaining balance, percentage used, and status. Must have zero side effects on ledger state.

**Independent test criteria**: Record expenses, query summary twice, verify identical results, verify no balance changed after queries.

- [x] T044 [US5] Create `GetBudgetSummaryQuery` and `GetBudgetSummaryQueryHandler` in `src/SmartBudget.Application/BudgetPeriods/Queries/GetBudgetSummaryQuery.cs`; reads from repositories only; computes per-category fields using `decimal`; returns `BudgetSummaryResponse` DTO; strictly read-only — no writes permitted in handler (FR-013, FR-014)
- [x] T045 [P] [US5] Create `GET /api/v1/budget-periods/{periodId}/summary` endpoint in `src/SmartBudget.API/Controllers/BudgetPeriodsController.cs`; dispatches `GetBudgetSummaryQuery`; returns response per `contracts/api.md`
- [x] T046 [US5] Write unit tests in `tests/SmartBudget.Tests/BudgetPeriods/BudgetSummaryTests.cs`: correct values returned for mixed-status categories; empty period shows all $0.00 / OnTrack; category exactly at 100% shows Exhausted and $0.00 remaining; query twice → identical results; no ledger mutation (covers FR-013, FR-014, spec US5 scenarios 1–3)

---

## Phase 9: User Story 6 — Monthly Statement Generation (Priority: P6)

**Goal**: Generate a structured monthly statement for any period (closed or in-progress) containing totals, per-category summaries, breach events, over-budget categories, and templated insights (INS-001–INS-005). One insight per triggered template per category per statement.

**Independent test criteria**: Process expenses across multiple categories → request statement → verify totals, breach events, and correct insight strings match templates exactly.

- [x] T047 [US6] Create insight template evaluation logic as a private or internal static class `InsightTemplateEvaluator` in `src/SmartBudget.Application/Statements/`; implements INS-001–INS-005 trigger conditions; populates placeholder tokens `{Category}`, `{Allowance}`, `{Overspend}`, `{PercentageUsed}`, `{Remaining}` from `decimal` category data; returns at most one string per template per category (FR-015)
- [x] T048 [US6] Create `GetMonthlyStatementQuery` and `GetMonthlyStatementQueryHandler` in `src/SmartBudget.Application/Statements/Queries/GetMonthlyStatementQuery.cs`; aggregates all accepted transactions for the period; computes `TotalSpending`; builds `CategorySummaryRow` list; collects `BreachEvent` list from `ThresholdAlert` repository; identifies `OverBudgetCategories`; invokes `InsightTemplateEvaluator`; counts unresolved log entries; sets `PeriodStatus` to `InProgress` or `Closed`; read-only (FR-015)
- [x] T049 [P] [US6] Create `GET /api/v1/budget-periods/{periodId}/statement` endpoint in `src/SmartBudget.API/Controllers/StatementsController.cs`; dispatches `GetMonthlyStatementQuery`; maps response per `contracts/api.md`
- [x] T050 [US6] Write unit tests in `tests/SmartBudget.Tests/Statements/MonthlyStatementTests.cs`: INS-001 fires for over-budget category with exact string; INS-003 fires for Critical category; INS-005 fires for zero-transaction period; two categories in different states produce two distinct insights; no template fires twice for same category; breach events list populated correctly; unresolved count accurate (covers FR-015, spec US6 scenarios 1–5)

---

## Phase 10: Polish & Cross-Cutting Concerns

**Purpose**: Validation hardening, build hygiene, and final acceptance verification.

- [x] T051 Add `dotnet build` gate verification: confirm 0 errors, 0 warnings across all 5 projects; eliminate any unused `using` directives or dead code
- [x] T052 [P] Run full `dotnet test` suite and verify all tests pass; cross-check each spec success criterion SC-001–SC-007 against at least one passing test
- [x] T053 [P] Verify no `float` or `double` keywords appear anywhere in `src/` via grep; confirm all monetary fields are `decimal` throughout Domain, Application, and Infrastructure
- [x] T054 [P] Verify no EF Core, logging provider, or HTTP client package references exist in `SmartBudget.Domain.csproj` or `SmartBudget.Application.csproj`
- [ ] T055 Validate quickstart scenarios from `quickstart.md` end-to-end against the running API using `dotnet run` — confirm Scenario 1 (full lifecycle), Scenario 2 (malformed rejection), Scenario 3 (duplicate detection), and Scenario 4 (multi-threshold skip) all produce the expected responses

---

## Dependencies

```
Phase 1 (Setup) → Phase 2 (Foundation) → All user story phases (3–9) → Phase 10 (Polish)

Phase 3 (US0) must complete before Phases 4–9 (all stories need a Budget Period to exist)
Phase 4 (US1) must complete before Phases 5–6 (threshold evaluation and malformed routing
  extend the RecordExpenseCommandHandler from T025)
Phase 5 (US2) must complete before Phase 7 (duplicate confirm in T041 re-uses
  ExpenseRecordedNotification → ThresholdEvaluationHandler chain from T029–T031)
Phases 6, 7, 8, 9 are otherwise independent of each other after Phase 4 completes
```

## Parallel Execution Examples

After Phase 2 (Foundation) is complete, these story phases can proceed in parallel:

```
Phase 3 (US0: Budget Period setup)
  └─ T020, T021 → T022, T023 → T024

Phase 4 (US1: Record expense) [start in parallel with Phase 3 after T019]
  └─ T025, T026 → T027 → T028

[After Phase 3 + Phase 4 complete]

Phase 5 (US2: Threshold alerts)     ─┐
Phase 8 (US5: Budget summary query)  ├─ run in parallel
                                     ┘

[After Phase 5 + Phase 4 complete]

Phase 6 (US3: Unresolved ledger)    ─┐
Phase 7 (US4: Duplicate detection)  ─┤ run in parallel
Phase 9 (US6: Monthly statement)    ─┘

Phase 10 (Polish) — after all story phases complete
```

## Implementation Strategy

**MVP Scope (Phases 1–4 only)**: A working API that creates budget periods, records expenses, rejects malformed inputs, and returns updated balances. Demonstrates SC-001 and SC-003 without any alert or statement logic.

**Increment 2 (+ Phase 5)**: Adds threshold alert publishing. Demonstrates SC-002.

**Increment 3 (+ Phases 6–7)**: Adds malformed-rejection routing and duplicate detection. Demonstrates SC-003 and SC-004.

**Full delivery (+ Phases 8–10)**: Adds budget summary, monthly statement, polish. Demonstrates SC-005 through SC-007.
