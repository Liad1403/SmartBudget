<!--
Sync Impact Report
==================
Version change: [UNVERSIONED TEMPLATE] → 1.0.0
Version bump type: MINOR (initial ratification; all principles newly established)

Modified principles: N/A (initial ratification)
Added sections: Core Principles (I–X), Technology Constraints, Development & Testing Standards, Governance
Removed sections: N/A

Templates requiring updates:
  - .specify/templates/plan-template.md  ✅ — Constitution Check gates updated to reference SmartBudget principles
  - .specify/templates/spec-template.md  ✅ — No structural changes required; generic template is compatible
  - .specify/templates/tasks-template.md ✅ — No structural changes required; generic template is compatible

Follow-up TODOs: None — all placeholders resolved
-->

# SmartBudget API Constitution

## Core Principles

### I. Behavior Over Implementation

The core value of the system is expressed through its domain behaviors — budget tracking,
threshold evaluations, and alerts — not through the WebAPI, ORM, or database choices.
Business behavior and financial rules MUST be fully understandable from domain specifications
alone, without inspecting framework-specific code.

**Rationale**: Coupling value to infrastructure makes the system harder to test, reason about,
and evolve. Domain clarity is a first-class deliverable.

### II. Decoupled Architecture (Mediator Pattern)

HTTP Controllers MUST remain completely lean ("Thin Controllers"). They are strictly messengers
and MUST NOT contain business logic. All incoming requests MUST be dispatched via the Mediator
Pattern (`MediatR`). The Presentation layer communicates with the Application layer exclusively
through discrete **Commands** and **Queries** (CQRS).

**Rationale**: A single mediation channel between presentation and application logic enables
independent testing of each layer and prevents logic sprawl into controllers.

### III. Event-Driven Internal Messaging

Side effects of financial transactions (breach detection, reporting, notifications) MUST be
decoupled from the primary transaction execution. Upon processing a transaction, the system
MUST publish internal **Notifications (Domain Events)**. Independent `INotificationHandler`
implementations subscribe and execute asynchronously, maintaining single responsibility per handler.

**Rationale**: Co-locating side effects with primary transaction logic creates fragile, hard-to-
extend handlers. `INotificationHandler` registrations are the sanctioned extension seam.

### IV. Deterministic Financial Math

All monetary values, calculations, and aggregates MUST use the `decimal` type. The types
`float` and `double` are strictly forbidden in all financial computations to prevent rounding
errors. Given identical transaction history and budget configuration, computed balances and
breach states MUST always be identical and reproducible.

**Rationale**: Financial accuracy is non-negotiable. Rounding errors compound silently over time
and destroy user trust. `decimal` is the only safe primitive for money in .NET.

### V. Idempotency & Safety

Financial write commands (e.g., adding an expense) MUST be safely retryable. The system SHOULD
support mechanisms to prevent accidental double-submission of identical expenses within tight
timeframes. Read operations (Queries) MUST be strictly side-effect-free and MUST NOT alter the
state of budgets or transactions under any circumstances.

**Rationale**: Duplicate financial writes are a class of silent data corruption. Read safety is
a correctness guarantee, not a convenience.

### VI. Strict Separation of Concerns

Presentation (Controllers), Application Logic (Command/Query Handlers), Domain Models
(`Budget`, `Expense`), and Infrastructure (persistence, external channels) MUST be
conceptually and physically separated into distinct projects or layers. Core business logic
MUST NOT reference external databases, logging providers, or notification channels. Infrastructure
MUST depend on Core via interfaces (Dependency Inversion Principle).

**Rationale**: Unidirectional dependencies keep the domain model pure and independently
testable. Mixing layers introduces hidden coupling and impedes future migration.

### VII. Storage Agnosticism

The system MUST operate independently of the persistence layer. It MUST be fully testable using
in-memory collections (`Dictionary<TKey, TValue>`, `List<T>`) without an active database
connection. Migrating from in-memory to a relational database (SQLite, PostgreSQL, etc.) MUST
require changes only in the Infrastructure layer; the Application Core MUST remain untouched.

**Rationale**: Persistence is a delivery detail, not a domain concern. Treating it as central
locks the domain to one technology and makes unit testing expensive.

### VIII. Extensibility Through Handlers

New features, rules, or side-effects (SMS breach alerts, PDF report generation, audit logging)
MUST be addable by registering a new `INotificationHandler`, without modifying existing
transaction command handlers. This enforces the Open/Closed Principle across all financial workflows.

**Rationale**: The notification handler registry is the designed extension point. Touching
existing command logic to add side-effects is an architectural violation.

### IX. Minimalism & YAGNI

Infrastructure not required by a ratified business specification MUST NOT be introduced.
Message queues (RabbitMQ, Azure Service Bus), caching layers (Redis), and authentication
systems MUST remain out of scope until explicitly mandated. Internal `MediatR` pipelines
MUST be used for in-process decoupling until scale explicitly dictates otherwise.

**Rationale**: Speculative infrastructure increases operational complexity and maintenance
burden without delivering business value. Introduce complexity only when the need is concrete.

### X. Human-Actionable Insights

The ultimate output MUST be meaningful financial transparency for the end user. The system
MUST intelligently interpret stored data to produce actionable summaries, clear threshold-breach
warnings, and remaining-balance tracking. Pure data storage without interpretation is
insufficient to satisfy this principle.

**Rationale**: A budget system that only stores numbers provides no user value. The core
deliverable is insight and decision support, not persistence.

## Technology Constraints

- **Money types**: `decimal` exclusively. `float` and `double` are forbidden in all financial
  computations (Principle IV).
- **Mediation**: `MediatR` is the sole mechanism for Presentation → Application communication.
  Direct service calls from controllers are forbidden (Principle II).
- **Persistence (default)**: In-memory collections for the initial implementation. No ORM
  dependency in the Application or Domain layers (Principle VII).
- **Framework**: ASP.NET Core Web API (.NET). Framework substitutions require a formal amendment.
- **Testing stack**: xUnit + FluentAssertions (or equivalent). Coverage MUST include all budget
  rules, threshold evaluations, and notification handler paths.
- **Banned in Core/Domain**: Direct references to `Microsoft.EntityFrameworkCore`, logging
  provider packages, HTTP clients, or any infrastructure namespace from the `Application` or
  `Domain` projects (Principle VI).

## Development & Testing Standards

- **Build gate**: `dotnet build` MUST succeed with 0 errors and 0 warnings before any change
  is considered complete.
- **Test gate**: `dotnet test` MUST pass with 0 failures. All budget rules and alert behaviors
  MUST have corresponding test coverage.
- **Financial edge cases**: Every command handler MUST be reviewed for rounding errors, negative
  amounts, zero-value inputs, and overflow conditions before submission (Principle IV).
- **No dead code**: Unused classes, using directives, and commented-out blocks MUST be removed.
- **Naming conventions**: Use feature-scoped, intent-revealing names —
  `CreateExpenseCommand`, `GetBudgetSummaryQuery`, `BudgetThresholdBreachedNotification`.
- **Thin controllers**: Any business logic found in a controller is a blocking defect (Principle II).

## Governance

This constitution supersedes all other architectural guidelines for the SmartBudget API project.
All feature specifications, implementation plans, and code reviews MUST verify compliance with
these principles before acceptance.

**Amendment procedure**:

1. Propose amendment with rationale and impact assessment.
2. Identify all affected templates, specs, and plans.
3. Increment version per the policy below.
4. Update `.specify/memory/constitution.md` and propagate changes to dependent artifacts.
5. Record amendment with commit message: `docs: amend constitution to vX.Y.Z (<summary>)`.

**Version policy**:

- MAJOR: Removal or redefinition of an existing principle.
- MINOR: Addition of a new principle or materially expanded guidance.
- PATCH: Clarification, wording fix, or non-semantic refinement.

**Compliance review**: Constitution Check gates in `plan.md` MUST reference principles by
Roman numeral (e.g., "Principle IV — decimal types verified?") and MUST be re-evaluated after
each design phase.

**Version**: 1.0.0 | **Ratified**: 2026-06-06 | **Last Amended**: 2026-06-06
