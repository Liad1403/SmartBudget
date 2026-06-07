# Research: SmartBudget Engine Core

**Phase 0 — All NEEDS CLARIFICATION items resolved**
**Branch**: `001-budget-engine-core` | **Date**: 2026-06-07

---

## 1. Project Structure & Layer Boundaries

**Decision**: 4-project Clean Architecture solution:
`SmartBudget.Domain` → `SmartBudget.Application` → `SmartBudget.Infrastructure` + `SmartBudget.API`

**Dependency rules**:

```
API ──→ Application ──→ Domain
     ↘  Infrastructure ↗
```

- **Domain**: Pure C# — entities, value objects, domain interfaces (`IRepository<T>`). Zero external dependencies.
- **Application**: References Domain only — Commands, Queries, Handlers, Notifications, DTOs, `INotificationHandler` registrations.
- **Infrastructure**: References Domain + Application — in-memory repository implementations, later swappable to EF Core.
- **API**: References Application + Infrastructure — controllers, DI wiring in `Program.cs`.

**Rationale**: Enforces Dependency Inversion (Constitution VI). Domain never references infrastructure; Application never references HTTP or EF Core. Infrastructure depends on Core via interfaces, enabling Storage Agnosticism (Constitution VII).

**Alternatives considered**: Monolithic single project (violates layering); 5-project split with separate Persistence project (unnecessary for v1 scope).

---

## 2. MediatR v12 Dispatch Strategy

**Decision**: Use `IMediator.Publish()` with **sequential synchronous dispatch** within the request pipeline. Threshold alert notifications and safety report notifications fire after the primary command handler completes, dispatched in-process via MediatR within the same request scope.

**Rationale**: Sequential dispatch preserves transactional consistency. Financial correctness demands that a threshold alert is published in the same processing cycle as the expense that triggered it (SC-002). Fire-and-forget risks notification loss on failure.

**Alternatives considered**: Parallel dispatch via custom `PublishStrategy` (loses transactional semantics, risky for financial alerts); Background job queue via Hangfire (over-engineered for v1; Constitution IX YAGNI).

---

## 3. In-Memory Repository Pattern

**Decision**: Implement `InMemoryRepository<TEntity, TId>` backed by `Dictionary<TId, TEntity>` with a lock for thread-safety, satisfying a domain `IRepository<TEntity>` interface. `GetAll()` returns `IEnumerable<TEntity>` enabling LINQ-to-Objects.

**Rationale**: Fully swappable — replacing with EF Core requires only a new Infrastructure implementation of the same `IRepository<T>` interface. Application layer is untouched. Satisfies Constitution VII (Storage Agnosticism).

**Alternatives considered**: Exposing `DbSet<T>` directly in Application (violates Clean Architecture); `MemoryCache` (not a repository abstraction).

---

## 4. Decimal Precision for Financial Math

**Decision**: `decimal` exclusively for all monetary values and percentage calculations. Percentage calculated as `Math.Round(spent / allowance * 100M, 1, MidpointRounding.AwayFromZero)` to avoid binary drift. All intermediate values rounded to 2 decimal places before accumulation.

**Rationale**: `double`/`float` accumulate binary rounding errors that compound silently over many transactions. `decimal` is base-10, audit-safe to 28–29 significant digits. Required by Constitution IV.

**Alternatives considered**: `long` (cents) as internal representation (reduces overflow risk but complicates API surface; deferred unless auditor requirement emerges).

---

## 5. Testing Stack

**Decision**: xUnit v2.7+ with FluentAssertions v6.12+ (compatible with .NET 8/9).

**Rationale**: xUnit is the de facto standard for new .NET Core projects. FluentAssertions produces clear assertion failure messages essential for financial correctness tests.

**Alternatives considered**: NUnit (valid but fewer enterprises choose it for new projects); MSTest (VS-coupled).

---

## 6. Notification Publishing Flow

**Decision**: Command handler returns its result, then the MediatR pipeline publishes `INotification` events (e.g., `ExpenseRecordedNotification`, `BudgetThresholdBreachedNotification`). `INotificationHandler` implementations are registered in the Application layer and injected by the DI container.

**Key handlers**:
| Notification | Handler(s) |
|---|---|
| `ExpenseRecordedNotification` | `ThresholdEvaluationHandler` |
| `BudgetThresholdBreachedNotification` | `AlertPublishingHandler` |
| `SuspiciousDuplicateDetectedNotification` | `SafetyReportHandler` |

**Rationale**: Decouples side-effects from primary transaction logic (Constitution III). New behaviors (SMS alert, PDF export) are addable as new `INotificationHandler` registrations without touching existing handlers (Constitution VIII).
