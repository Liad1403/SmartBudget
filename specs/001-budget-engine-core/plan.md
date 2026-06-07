# Implementation Plan: SmartBudget Engine Core

**Branch**: `001-budget-engine-core` | **Date**: 2026-06-07 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-budget-engine-core/spec.md`

## Summary

Build the SmartBudget Engine Core — an ASP.NET Core Web API implementing a budget tracking
and expense alert system using Clean Architecture, CQRS via MediatR, and in-memory
persistence. The engine accepts expense transactions, evaluates threshold breaches,
publishes asynchronous domain notifications, detects suspicious duplicates, and generates
actionable monthly statements with templated insights (INS-001–INS-005). All monetary
values use `decimal`. No external database, message queue, or authentication system is
required for v1.

## Technical Context

**Language/Version**: C# 12 / .NET 8

**Primary Dependencies**: ASP.NET Core 8 Web API, MediatR v12, xUnit v2.7+, FluentAssertions v6.12+

**Storage**: In-memory (`Dictionary<Guid, T>` + `List<T>`) via `IRepository<T>` interface; swappable to EF Core / SQLite in Infrastructure layer only

**Testing**: xUnit v2.7+ with FluentAssertions v6.12+; all tests run without database connection

**Target Platform**: Linux / Windows server (.NET 8 runtime)

**Project Type**: Web service (ASP.NET Core REST API)

**Performance Goals**: Sub-100ms p95 for all commands and queries (in-memory store; single user for v1)

**Constraints**: `decimal` only for monetary values; `float`/`double` forbidden in all financial paths; no EF Core in Domain or Application; no message queues, caching, or auth in v1

**Scale/Scope**: Single-user financial planner workflow; ~7 user stories; 23 functional requirements

## Constitution Check

_GATE: Must pass before Phase 0 research. Re-check after Phase 1 design._

| #    | Principle                    | Gate Question                                                                                                                         | Status                                                                                  |
| ---- | ---------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| I    | Behavior Over Implementation | Are domain behaviors (budget tracking, threshold evaluation, alerts) expressible from the spec alone, without reading framework code? | ✅ All 7 stories and 23 FRs are framework-agnostic                                      |
| II   | Decoupled Architecture       | Do all requests flow through `MediatR` Commands/Queries? Are controllers free of business logic?                                      | ✅ Thin controllers; all work via Commands/Queries                                      |
| III  | Event-Driven Messaging       | Are transaction side-effects handled exclusively via `INotificationHandler` subscriptions?                                            | ✅ ThresholdEvaluation, AlertPublishing, SafetyReport all via handlers                  |
| IV   | Deterministic Financial Math | Are ALL monetary values typed as `decimal`? Zero occurrences of `float`/`double` in financial paths?                                  | ✅ Enforced in data-model; rounding strategy in research §4                             |
| V    | Idempotency & Safety         | Are Queries side-effect-free? Is command retry safety considered?                                                                     | ✅ GET /summary is read-only (FR-014); duplicate detection covers retry safety (FR-010) |
| VI   | Separation of Concerns       | Does Core/Domain have zero references to EF Core, logging providers, or HTTP packages?                                                | ✅ 4-project structure; Domain has zero external dependencies                           |
| VII  | Storage Agnosticism          | Can all Application logic be tested with in-memory collections, no DB connection required?                                            | ✅ InMemoryRepository<T>; SC-007 explicitly requires this                               |
| VIII | Extensibility                | Can new side-effects be added via a new `INotificationHandler` without touching existing handlers?                                    | ✅ Notification dispatch model supports addition-only extension                         |
| IX   | Minimalism & YAGNI           | Are message queues, caching, and auth systems absent unless explicitly specced?                                                       | ✅ None present; deferred per constitution IX                                           |
| X    | Human-Actionable Insights    | Does the feature produce breach warnings, balance summaries, or actionable output — not raw data only?                                | ✅ ThresholdAlerts, BudgetSummary, MonthlyStatement with INS-001–INS-005                |

**Result**: All 10 gates pass. No violations to justify.

## Project Structure

### Documentation (this feature)

```text
specs/001-budget-engine-core/
├── plan.md              ← this file
├── spec.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── api.md
├── checklists/
│   └── requirements.md
└── tasks.md             ← Phase 2 output (/speckit.tasks — NOT created by /speckit.plan)
```

### Source Code (repository root)

```text
src/
├── SmartBudget.Domain/
│   ├── Entities/
│   │   ├── BudgetPeriod.cs
│   │   ├── CategoryBudget.cs
│   │   ├── ExpenseTransaction.cs
│   │   ├── ThresholdAlert.cs
│   │   ├── UnresolvedLedgerEntry.cs
│   │   ├── SafetyStatementReport.cs
│   │   └── MonthlyStatement.cs
│   ├── Enums/
│   │   ├── BudgetPeriodStatus.cs
│   │   ├── CategoryStatus.cs
│   │   ├── AlertSeverity.cs
│   │   ├── TransactionStatus.cs
│   │   └── UnresolvedEntryStatus.cs
│   └── Interfaces/
│       ├── IBudgetPeriodRepository.cs
│       ├── ICategoryBudgetRepository.cs
│       ├── IExpenseTransactionRepository.cs
│       ├── IUnresolvedLedgerRepository.cs
│       └── IThresholdAlertRepository.cs
│
├── SmartBudget.Application/
│   ├── BudgetPeriods/
│   │   ├── Commands/
│   │   │   ├── CreateBudgetPeriodCommand.cs + Handler
│   │   │   └── AddCategoryBudgetCommand.cs + Handler
│   │   └── Queries/
│   │       └── GetBudgetSummaryQuery.cs + Handler
│   ├── Transactions/
│   │   ├── Commands/
│   │   │   ├── RecordExpenseCommand.cs + Handler
│   │   │   └── ConfirmDuplicateCommand.cs + Handler
│   │   └── Notifications/
│   │       ├── ExpenseRecordedNotification.cs
│   │       ├── BudgetThresholdBreachedNotification.cs
│   │       └── SuspiciousDuplicateDetectedNotification.cs
│   ├── Handlers/
│   │   ├── ThresholdEvaluationHandler.cs
│   │   ├── AlertPublishingHandler.cs
│   │   └── SafetyReportHandler.cs
│   ├── UnresolvedLog/
│   │   ├── Commands/
│   │   │   └── AnnotateLedgerEntryCommand.cs + Handler
│   │   └── Queries/
│   │       └── GetUnresolvedLogQuery.cs + Handler
│   └── Statements/
│       └── Queries/
│           └── GetMonthlyStatementQuery.cs + Handler
│
├── SmartBudget.Infrastructure/
│   └── Repositories/
│       ├── InMemoryBudgetPeriodRepository.cs
│       ├── InMemoryCategoryBudgetRepository.cs
│       ├── InMemoryExpenseTransactionRepository.cs
│       ├── InMemoryUnresolvedLedgerRepository.cs
│       └── InMemoryThresholdAlertRepository.cs
│
└── SmartBudget.API/
    ├── Controllers/
    │   ├── BudgetPeriodsController.cs
    │   ├── TransactionsController.cs
    │   ├── UnresolvedLogController.cs
    │   └── StatementsController.cs
    └── Program.cs

tests/
└── SmartBudget.Tests/
    ├── BudgetPeriods/
    ├── Transactions/
    ├── ThresholdAlerts/
    ├── DuplicateDetection/
    ├── UnresolvedLog/
    └── Statements/
```

**Structure Decision**: 4-project Clean Architecture. `Domain` → zero dependencies.
`Application` → references `Domain` only. `Infrastructure` → references `Domain` + `Application`.
`API` → references `Application` + `Infrastructure`. All repository interfaces in `Domain`;
all implementations in `Infrastructure`.

## Phase 0 Research Decisions

All resolved. See [research.md](research.md).

| Topic                  | Decision                                                                                |
| ---------------------- | --------------------------------------------------------------------------------------- |
| Project structure      | 4-project Clean Architecture (Domain / Application / Infrastructure / API)              |
| MediatR dispatch       | Sequential `IMediator.Publish()` within request scope                                   |
| In-memory repositories | `Dictionary<Guid, T>` + `IRepository<T>` interface                                      |
| Financial math         | `decimal` exclusively; `Math.Round(..., MidpointRounding.AwayFromZero)` for percentages |
| Test stack             | xUnit v2.7+ + FluentAssertions v6.12+                                                   |
| Notification handlers  | `ThresholdEvaluationHandler`, `AlertPublishingHandler`, `SafetyReportHandler`           |

## Post-Design Constitution Re-Check

All 10 gates pass after Phase 1 design. The 4-project structure, in-memory repositories,
and MediatR notification flow satisfy the constitution without exception. No complexity
tracking entries required.
