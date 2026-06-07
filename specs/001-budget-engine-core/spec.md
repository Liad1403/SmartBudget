# Feature Specification: SmartBudget Engine Core

**Feature Branch**: `001-budget-engine-core`

**Created**: 2026-06-07

**Status**: Draft

---

## Clarifications

### Session 2026-06-07

- Q: Should creating a Budget Period and Category Budgets be a formal user story, or left as implicit scaffolding? → A: Add a P0 Setup user story covering Budget Period and Category Budget creation as a prerequisite to all other stories.
- Q: When a single transaction crosses multiple severity thresholds simultaneously (e.g., jumps from 85% to 105%, skipping Critical and landing at Exhausted), how many alerts should be published? → A: Publish one alert per severity level crossed, even if a single transaction crosses multiple levels simultaneously.
- Q: When a financial planner confirms a flagged duplicate as legitimate, should threshold evaluation run on the newly applied amount? → A: Treat a confirmed duplicate identically to a new accepted transaction — apply it to the ledger and run full threshold evaluation, publishing any newly crossed alerts.
- Q: Should Unresolved Ledger Log entries support annotation or a "Resolved" status, or remain permanently unresolved? → A: A financial planner may annotate any entry with a free-text note and/or mark it "Resolved"; the annotation is appended to the entry's audit trail without modifying the original rejection record.
- Q: Are monthly statement actionable insights free-form text or templated data-driven strings? → A: Insights are templated, data-driven strings with defined trigger conditions and required data fields — not free-form text.

---

## User Scenarios & Testing _(mandatory)_

---

### User Story 0 — Configure a Budget Period and Category Budgets (Priority: P0)

A financial planner defines a Budget Period (e.g., "June 2026") and registers one or more
named Category Budgets with their monthly allowances. This configuration step is a
prerequisite for recording any expense transactions and must be independently observable
and testable.

**Why this priority**: All downstream behaviors — ledger writes, threshold alerts, queries,
and monthly statements — depend on a correctly configured Budget Period. P0 marks this as
a blocking prerequisite.

**Independent Test**: Create a Budget Period with two Category Budgets and verify the
period is queryable, the categories exist with their configured allowances, and $0.00
accumulated spending is recorded for each.

**Acceptance Scenarios**:

1. **Given** no Budget Period exists for "June 2026",
   **When** a financial planner creates a Budget Period "June 2026" with the following
   Category Budgets:

   | Category   | Monthly Allowance |
   | ---------- | ----------------- |
   | Groceries  | $800.00           |
   | Dining Out | $500.00           |
   | Transport  | $200.00           |

   **Then** the Budget Period "June 2026" must be queryable and active,
   **And** each Category Budget must show $0.00 accumulated spending,
   **And** each Category Budget must show its full allowance as the remaining balance,
   **And** each Category Budget status must be "On Track".

2. **Given** a Budget Period "June 2026" already exists,
   **When** a financial planner attempts to create a second Budget Period named "June 2026",
   **Then** the request must be rejected with reason "Budget Period already exists for this name."

3. **Given** a Budget Period "June 2026" is active,
   **When** a financial planner adds a new Category Budget "Entertainment" with allowance $300.00,
   **Then** the category must appear in the Budget Period with $0.00 accumulated spending,
   **And** a budget summary query must include "Entertainment" in its response.

4. **Given** a Category Budget is being created,
   **When** the allowance is set to a negative amount (e.g., -$100.00),
   **Then** the request must be rejected with reason "Allowance must be a non-negative value."

---

### User Story 1 — Record an Expense and Update the Category Ledger (Priority: P1)

A financial planner submits a new spending transaction. The budget engine accepts it,
deducts the amount from the relevant category allowance, and returns an updated balance.
This is the fundamental write operation on which all other behaviors depend.

**Why this priority**: Without reliable ledger writes, no downstream behavior (alerts,
summaries, fraud detection) can function correctly. This is the MVP of the engine.

**Independent Test**: Submit a single transaction for a known category and verify the
remaining allowance decreases by the correct amount. No other feature is required.

**Acceptance Scenarios**:

1. **Given** the monthly allowance for "Groceries" is $800.00 and the accumulated
   spending in "Groceries" stands at $320.00,
   **When** the following transaction event is recorded:

   | Timestamp            | Merchant    | Category  | Amount |
   | -------------------- | ----------- | --------- | ------ |
   | 2026-06-07T10:15:00Z | Whole Foods | Groceries | $85.75 |

   **Then** the accumulated spending for "Groceries" must be updated to $405.75,
   **And** the remaining allowance for "Groceries" must be $394.25,
   **And** the transaction must appear in the "Groceries" ledger with its timestamp preserved.

2. **Given** the monthly allowance for "Transport" is $200.00 and the accumulated
   spending in "Transport" stands at $0.00,
   **When** an expense of $32.00 at "Uber" is recorded in category "Transport",
   **Then** the remaining allowance for "Transport" must be $168.00.

3. **Given** the accumulated spending in any category,
   **When** an expense of $0.00 is submitted,
   **Then** the budget engine must reject the transaction without updating any balances,
   **And** the rejection reason must be "Zero-value transaction not permitted".

---

### User Story 2 — Category Threshold Breach Detection and Alert Publishing (Priority: P2)

When accumulated spending in a category crosses a defined threshold percentage of the
monthly allowance, the system publishes a financial alert. Three severity levels exist:
Warning (≥ 80%), Critical (≥ 90%), and Exhausted (≥ 100%).

**Why this priority**: Threshold alerts are the primary value signal of the budget engine.
Without them, the system is a passive ledger with no actionable output.

**Independent Test**: Set a category allowance, record expenses that push spending past
each threshold, and verify the correct alert payload is published at each crossing.

**Acceptance Scenarios**:

1. **Given** the monthly allowance for "Dining Out" is $500.00,
   **And** accumulated spending stands at $420.00 (84%),
   **When** the following transaction event is processed:

   | Timestamp            | Merchant     | Category   | Amount |
   | -------------------- | ------------ | ---------- | ------ |
   | 2026-06-07T13:00:00Z | Burger House | Dining Out | $60.00 |

   **Then** total accumulated spending for "Dining Out" must be updated to $480.00,
   **And** the category budget status must be "Critical: Exceeded 90%",
   **And** a threshold alert must be published containing:

   | Category   | Total Spent | Limit   | Percentage Used | Severity | Remaining |
   | ---------- | ----------- | ------- | --------------- | -------- | --------- |
   | Dining Out | $480.00     | $500.00 | 96%             | Critical | $20.00    |

2. **Given** the monthly allowance for "Entertainment" is $300.00 and accumulated
   spending stands at $225.00 (75%),
   **When** a transaction of $15.00 at "Netflix" in "Entertainment" is processed,
   **Then** accumulated spending must be $240.00 (80%),
   **And** a threshold alert with severity "Warning" must be published for "Entertainment",
   **And** the alert must state the remaining allowance is $60.00.

3. **Given** the monthly allowance for "Clothing" is $200.00 and accumulated
   spending stands at $190.00,
   **When** a transaction of $25.00 at "Zara" in "Clothing" is processed,
   **Then** accumulated spending must be $215.00,
   **And** the category budget status must be "Exhausted: Allowance Exceeded",
   **And** an Exhausted alert must be published containing the overspend amount of $15.00.

4. **Given** a threshold alert was already published at the "Warning" level for a category,
   **When** additional spending pushes the same category past 90%,
   **Then** a new "Critical" alert must be published independently of the prior Warning alert,
   **And** the Warning alert must remain in the alert history unmodified.

5. **Given** a category budget status is "Critical",
   **When** the next expense does not push spending past 100%,
   **Then** no duplicate "Critical" alert must be published — only new severity-level
   crossings trigger fresh alerts.

6. **Given** the monthly allowance for "Fuel" is $100.00 and accumulated spending
   stands at $82.00 (82%, status: Warning),
   **When** a single transaction of $22.00 at "Shell" in "Fuel" is processed,
   **Then** accumulated spending must be updated to $104.00,
   **And** a "Critical" alert must be published for "Fuel" (the 90% threshold was crossed),
   **And** an "Exhausted" alert must also be published for "Fuel" (the 100% threshold was crossed),
   **And** both alerts must appear independently in the alert history,
   **And** no duplicate "Warning" alert must be published (Warning was already recorded at 82%).

---

### User Story 3 — Malformed Transaction Safety and Unresolved Ledger Routing (Priority: P3)

The budget engine must tolerate malformed or incomplete transaction events without
corrupting any category balance. Rejected events must be routed to the Unresolved Ledger
Log with an auditable, human-readable reason.

**Why this priority**: Financial engines operating on corrupted inputs produce incorrect
balances silently. Explicit rejection with a logged reason protects auditability.

**Independent Test**: Submit a series of malformed events (missing amount, missing category,
negative amount, future-dated anomaly) and verify no balance changes, with each event
appearing in the Unresolved Ledger Log with the correct reason.

**Acceptance Scenarios**:

1. **Given** a stream of incoming transaction events,
   **When** an event arrives with Date "2026-06-07", Merchant "Amazon", Category "Groceries",
   but the Amount field is absent (null),
   **Then** the budget engine must reject the transaction,
   **And** no category balance must be altered,
   **And** the event must be routed to the Unresolved Ledger Log with:

   | Field  | Value                                  |
   | ------ | -------------------------------------- |
   | Reason | Missing transactional value            |
   | Event  | 2026-06-07 / Amazon / Groceries / NULL |

2. **Given** a stream of incoming transaction events,
   **When** an event arrives with a valid Amount of $45.00 and valid Merchant "BP Fuel",
   but the Category field is absent,
   **Then** the transaction must be routed to the Unresolved Ledger Log with reason
   "Missing category — manual assignment required".

3. **Given** a stream of incoming transaction events,
   **When** an event arrives with a negative Amount of -$30.00 and no accompanying
   reversal reference,
   **Then** the transaction must be routed to the Unresolved Ledger Log with reason
   "Negative amount without reversal reference — manual review required".

4. **Given** a stream of incoming transaction events,
   **When** an event carries a Timestamp of "2026-08-01T00:00:00Z" (more than 7 calendar
   days in the future relative to the processing date),
   **Then** the transaction must be routed to the Unresolved Ledger Log with reason
   "Future-dated anomaly — timestamp exceeds 7-day forward tolerance".

5. **Given** a batch of 10 transaction events where 3 are malformed and 7 are valid,
   **When** the batch is processed,
   **Then** the 7 valid transactions must update their respective category ledgers normally,
   **And** the 3 malformed events must be independently routed to the Unresolved Ledger Log,
   **And** the Unresolved Ledger Log must contain exactly 3 entries after the batch completes.

6. **Given** an Unresolved Ledger Log entry exists for a rejected transaction
   (e.g., Date "2026-06-07", Merchant "Amazon", Reason "Missing transactional value"),
   **When** a financial planner annotates the entry with the note "Confirmed with vendor —
   no charge was applied" and marks it as "Resolved",
   **Then** the entry's status must change to "Resolved",
   **And** the annotation text and resolution timestamp must be appended to the entry's
   audit trail,
   **And** the original rejection reason and event data must remain unmodified.

7. **Given** an Unresolved Ledger Log entry has been marked "Resolved",
   **When** the Unresolved Ledger Log is queried with a filter of "Unresolved only",
   **Then** the resolved entry must not appear in the filtered results,
   **And** it must remain visible when the log is queried without a filter.

---

### User Story 4 — High-Velocity Duplicate Detection (Fraud and Error Protection) (Priority: P4)

The budget engine detects when the same transaction appears to be submitted multiple times
in rapid succession — a pattern consistent with billing errors or fraudulent charges.
Suspected duplicates are flagged without altering the ledger and surfaced in a safety report.

**Why this priority**: Silent duplicate charges are a common source of financial harm.
Detection does not require user interaction and provides immediate, auditable protection.

**Independent Test**: Submit three identical transactions (same merchant, same amount) within
a 2-minute window and verify only the first is applied, the others are flagged, and a safety
statement report is generated.

**Acceptance Scenarios**:

1. **Given** a rule that flags "more than 1 duplicate transaction (same merchant, same
   amount) arriving within 2 minutes",
   **When** three consecutive transaction events arrive for "Shell Gas Station" each for
   $45.00, all within a 45-second window,
   **Then** the first transaction must be processed and the category ledger updated by $45.00,
   **And** the second and third transactions must be flagged as "Suspicious Duplicate",
   **And** no additional ledger deductions must occur for the flagged transactions,
   **And** a safety statement report must be published containing:

   | Field                      | Value                                 |
   | -------------------------- | ------------------------------------- |
   | Merchant                   | Shell Gas Station                     |
   | Original Amount            | $45.00                                |
   | Potential Duplicate Charge | $90.00                                |
   | Flagged Event Count        | 2                                     |
   | Detection Window           | 2 minutes                             |
   | Recommendation             | Verify with merchant before accepting |

2. **Given** the same rule,
   **When** two transactions arrive from "Shell Gas Station" for $45.00, but they are
   separated by 3 minutes,
   **Then** both transactions must be processed normally,
   **And** no duplicate flag must be raised.

3. **Given** two transactions from the same merchant ("Starbucks") within 1 minute,
   **When** the amounts are different ($6.50 and $7.00),
   **Then** both transactions must be processed normally without any duplicate flag.

4. **Given** a transaction of $45.00 at "Shell Gas Station" in "Fuel" has been flagged
   as "Suspicious Duplicate",
   **And** the "Fuel" category has $40.00 remaining of its $200.00 allowance (80%, status: Warning),
   **When** a financial planner explicitly marks the flagged transaction as "Confirmed Legitimate",
   **Then** the $45.00 must be applied to the "Fuel" ledger,
   **And** the "Fuel" accumulated spending must reflect the addition,
   **And** full threshold evaluation must run as if the transaction were freshly submitted —
   in this case a "Critical" alert and an "Exhausted" alert must each be published,
   **And** the safety flag on the confirmed transaction must be updated to "Manually Confirmed",
   **And** the audit history must record the confirmation action with the confirming planner's
   timestamp.

---

### User Story 5 — Budget Summary Query (Category Snapshot) (Priority: P5)

A financial planner can request a point-in-time snapshot of all active category budgets,
showing the allowance, accumulated spending, remaining balance, and current status for each.
The query is read-only and must never alter any ledger state.

**Why this priority**: Without queryable summaries, the engine produces no visible state.
Summaries are the primary decision-making instrument for a financial planner.

**Independent Test**: Record several expenses across multiple categories, then issue a
budget summary query and verify the payload matches the expected totals and statuses.

**Acceptance Scenarios**:

1. **Given** the following active budget categories:

   | Category      | Monthly Allowance | Accumulated Spending |
   | ------------- | ----------------- | -------------------- |
   | Groceries     | $800.00           | $405.75              |
   | Dining Out    | $500.00           | $480.00              |
   | Transport     | $200.00           | $32.00               |
   | Entertainment | $300.00           | $240.00              |

   **When** a budget summary query is issued,
   **Then** the response payload must contain one entry per category in the following form:

   | Category      | Allowance | Spent   | Remaining | % Used | Status   |
   | ------------- | --------- | ------- | --------- | ------ | -------- |
   | Groceries     | $800.00   | $405.75 | $394.25   | 50.7%  | On Track |
   | Dining Out    | $500.00   | $480.00 | $20.00    | 96%    | Critical |
   | Transport     | $200.00   | $32.00  | $168.00   | 16%    | On Track |
   | Entertainment | $300.00   | $240.00 | $60.00    | 80%    | Warning  |

2. **Given** a budget summary query is issued,
   **When** no expense transactions have been recorded for any category,
   **Then** each category entry must show $0.00 accumulated spending, full remaining
   allowance, and status "On Track".

3. **Given** a budget summary query is issued,
   **When** a category's accumulated spending exactly equals its allowance,
   **Then** that category's status must be "Exhausted: Allowance Reached" with $0.00 remaining.

---

### User Story 6 — Monthly Statement Generation (Actionable Financial Summary) (Priority: P6)

At end-of-period, the budget engine produces a monthly statement — a structured summary
of all accepted transactions, total spending per category, variances against allowances,
and actionable insights (e.g., categories consistently near exhaustion).

**Why this priority**: Periodic summaries give financial planners the data needed to adjust
future allowances. This is the highest-level observable output of the system.

**Independent Test**: Process a month's worth of categorised transactions, then request a
monthly statement and verify all totals, variances, and insights are correctly populated.

**Insight Templates** — all insights are templated strings populated from observable data.
Each template fires when its trigger condition is met; multiple templates may fire for the
same statement if multiple categories satisfy their conditions:

| Template ID | Trigger Condition                                                     | Templated String                                                                                                                           |
| ----------- | --------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| INS-001     | Category Spent > Allowance                                            | "{Category} exceeded the monthly allowance of {Allowance} by {Overspend}. Consider raising the allowance or reducing discretionary spend." |
| INS-002     | Category Spent = Allowance (exactly 100%)                             | "{Category} has reached its full monthly allowance of {Allowance}. No further spending is available in this category."                     |
| INS-003     | Category Spent between 90%–99% of Allowance (Critical, not Exhausted) | "{Category} has used {PercentageUsed}% of its {Allowance} monthly allowance, with only {Remaining} remaining."                             |
| INS-004     | Category Spent between 80%–89% of Allowance (Warning)                 | "{Category} is approaching its monthly allowance. {PercentageUsed}% of {Allowance} used, {Remaining} remaining."                           |
| INS-005     | No accepted transactions in the period                                | "No spending recorded for this period."                                                                                                    |

**Acceptance Scenarios**:

1. **Given** transactions recorded throughout June 2026 across all active categories,
   **When** a monthly statement is requested for period "June 2026",
   **Then** the statement must include:

   | Field                                | Required Content                              |
   | ------------------------------------ | --------------------------------------------- |
   | Period                               | June 2026 (2026-06-01 – 2026-06-30)           |
   | Total spending across all categories | Sum of all accepted transactions              |
   | Per-category summary rows            | Category, Allowance, Spent, Remaining, % Used |
   | Breach events                        | List of categories that crossed any threshold |
   | Over-budget categories               | Any category where Spent > Allowance          |
   | Actionable insights                  | One entry per triggered insight template      |
   | Unresolved Ledger Log count          | Count of rejected events during the period    |

2. **Given** "Dining Out" has a $500.00 allowance and accumulated spending of $540.00
   for June 2026 (overspend of $40.00),
   **When** the monthly statement is generated,
   **Then** the statement must include exactly the INS-001 insight for "Dining Out":
   "Dining Out exceeded the monthly allowance of $500.00 by $40.00. Consider raising
   the allowance or reducing discretionary spend."

3. **Given** "Transport" has a $200.00 allowance and accumulated spending of $195.00
   (97.5%, status: Critical),
   **When** the monthly statement is generated,
   **Then** the statement must include exactly the INS-003 insight for "Transport":
   "Transport has used 97.5% of its $200.00 monthly allowance, with only $5.00 remaining."

4. **Given** a period with zero accepted transactions,
   **When** a monthly statement is requested,
   **Then** the statement must return a valid payload with all spending values at $0.00,
   an empty breach events list, and exactly the INS-005 insight:
   "No spending recorded for this period."

5. **Given** two categories are each in different insight trigger states
   (one at INS-001 overspent, one at INS-004 Warning),
   **When** the monthly statement is generated,
   **Then** the insights list must contain one entry for each triggered template,
   **And** no insight template must fire more than once per category per statement.

---

### Edge Cases

- What happens when a transaction timestamp is identical to a prior flagged duplicate's
  timestamp but the merchant is different? → Process normally; duplicate rule requires
  same merchant AND same amount within the time window.
- What happens when a category's monthly allowance is set to $0.00? → The engine must
  treat the first recorded expense as an immediate "Exhausted" breach and publish an
  Exhausted alert.
- What happens when two categories share the same name? → Category names must be unique
  within a budget period; a duplicate name submission must be rejected with reason
  "Category name already exists for this period."
- What happens when a monthly statement is requested for a period that does not yet exist?
  → The engine must return a statement with the current partial-month data and flag the
  statement as "In Progress – Period Not Closed."
- What happens when a single transaction amount exceeds the full remaining allowance?
  → The transaction is accepted, the overspend is tracked, the status becomes "Exhausted",
  and the Exhausted alert is published with the overspend amount.

---

## Requirements _(mandatory)_

### Functional Requirements

- **FR-001**: The budget engine MUST accept expense transactions containing at minimum a
  Timestamp, Merchant name, Category, and Amount, and apply them to the relevant category ledger.
- **FR-002**: Each category MUST maintain an independent ledger tracking accumulated spending
  against its monthly allowance.
- **FR-003**: All monetary values MUST be represented and computed using a decimal precision
  type to prevent rounding errors in accumulation and percentage calculations.
- **FR-004**: The engine MUST publish threshold alerts when accumulated spending for a category
  reaches 80% (Warning), 90% (Critical), or 100% (Exhausted) of the monthly allowance.
- **FR-005**: Each threshold severity level (Warning, Critical, Exhausted) MUST trigger at most
  one alert per category per budget period; a second crossing of the same level within the
  same period MUST NOT publish a duplicate alert. If a single transaction causes accumulated
  spending to cross multiple severity thresholds simultaneously (e.g., from 85% to 105%,
  crossing both Critical at 90% and Exhausted at 100%), a separate alert MUST be published
  for each newly crossed level in ascending severity order.
- **FR-006**: All accepted transactions MUST be stored as immutable, timestamped ledger entries
  that can be independently audited.
- **FR-007**: The engine MUST reject any transaction that is missing a required field (Amount,
  Category, or Timestamp) and route it to the Unresolved Ledger Log with a human-readable reason.
- **FR-008**: The engine MUST reject transactions with a zero or null Amount, routing them to
  the Unresolved Ledger Log.
- **FR-009**: The engine MUST route negative-amount transactions without a corresponding
  reversal reference to the Unresolved Ledger Log.
- **FR-010**: The engine MUST flag as "Suspicious Duplicate" any transaction that shares the
  same Merchant and Amount as a prior accepted transaction within a configurable detection
  window (default: 2 minutes).
- **FR-011**: Flagged duplicate transactions MUST NOT alter any category ledger. A safety
  statement report summarising the flagged events MUST be published.
- **FR-012**: A financial planner MUST be able to confirm a flagged duplicate as legitimate;
  upon confirmation, the transaction MUST be applied to the ledger, full threshold evaluation
  MUST run identically to a freshly submitted transaction (publishing any newly crossed
  severity-level alerts), the safety flag MUST be updated to "Manually Confirmed", and the
  audit trail MUST record the confirmation timestamp.
- **FR-013**: The engine MUST provide a budget summary query returning the current snapshot
  of all categories (allowance, accumulated spending, remaining, percentage used, status).
- **FR-014**: Budget summary queries MUST be strictly read-only and MUST NOT alter any ledger
  state under any circumstances.
- **FR-015**: The engine MUST generate a monthly statement for any closed or in-progress
  period, containing totals, per-category summaries, breach events, over-budget categories,
  and actionable insights. Insights MUST be produced by evaluating each active category
  against the defined insight templates (INS-001 through INS-005); each template that meets
  its trigger condition MUST produce exactly one insight entry. No insight template may fire
  more than once per category per statement.
- **FR-016**: Future-dated transactions with a timestamp more than 7 calendar days ahead of
  the processing date MUST be routed to the Unresolved Ledger Log with an explicit reason.
- **FR-017**: The Unresolved Ledger Log MUST be queryable, returning all rejected events
  with their rejection reasons and original event data. Results MUST be filterable by
  status ("Unresolved only" vs. "All entries").
- **FR-018**: Duplicate category names within the same budget period MUST be rejected with
  reason "Category name already exists for this period."
- **FR-019**: The engine MUST allow a financial planner to create a named Budget Period
  spanning a calendar month. Creating a Budget Period with a name that already exists MUST
  be rejected with reason "Budget Period already exists for this name."
- **FR-020**: A financial planner MUST be able to add named Category Budgets with
  non-negative decimal allowances to an active Budget Period.
- **FR-021**: A Category Budget creation request with a negative allowance MUST be rejected
  with reason "Allowance must be a non-negative value."
- **FR-022**: A newly created Category Budget MUST begin with $0.00 accumulated spending,
  full allowance as remaining balance, and status "On Track".
- **FR-023**: A financial planner MUST be able to annotate any Unresolved Ledger Log entry
  with a free-text note and optionally mark it as "Resolved". The annotation and resolution
  timestamp MUST be appended to the entry's audit trail. The original rejection reason and
  event data MUST remain unmodified. A resolved entry MUST be excludable from filtered
  queries while remaining visible in unfiltered queries.

### Key Entities

- **Budget Period**: A defined fiscal span (e.g., "June 2026") within which allowances and
  transactions are scoped. Contains one or more Category Budgets. Has two observable states:
  **Active** (current month, accepting transactions) and **Closed** (period ended, read-only).
- **Category Budget**: A named spending allowance (e.g., "Groceries / $800.00") belonging to
  one Budget Period. Accumulates expense ledger entries.
- **Expense Transaction**: An immutable financial event carrying Timestamp, Merchant, Category,
  and Amount. Once accepted and applied to a ledger, it cannot be edited.
- **Threshold Alert**: A published notification triggered when accumulated spending crosses a
  severity threshold within a Category Budget. Contains category name, total spent, allowance,
  percentage used, remaining balance, and severity level.
- **Unresolved Ledger Log Entry**: A record of a rejected transaction capturing the original
  event data, the rejection timestamp, a human-readable reason, and an audit trail of
  subsequent annotations. Status is either "Unresolved" (default) or "Resolved" (set by a
  financial planner). The original rejection data is immutable; only annotations may be appended.
- **Safety Statement Report**: A published notification summarising one or more suspected
  duplicate transactions, including the merchant, original amount, total potential duplicate
  charge, flagged event count, and a recommendation.
- **Monthly Statement**: A periodic summary document covering a full Budget Period with
  aggregate totals, per-category rows, breach events, over-budget categories, an Unresolved
  Ledger Log event count, and a list of actionable insights. Each insight is produced by a
  defined insight template (INS-001 through INS-005) triggered by observable category states.
- **Insight Template**: A named, parameterised string rule (INS-001 through INS-005) with a
  defined trigger condition and a templated output string whose placeholders (e.g., {Category},
  {Overspend}) are populated from observable ledger data at statement generation time.

---

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: A submitted expense is reflected in the correct category ledger and the
  remaining allowance updated within the same processing cycle, with no tolerance for
  arithmetic discrepancy (exact decimal precision required).
- **SC-002**: A threshold alert is published within the same processing cycle as the
  transaction that causes the threshold to be crossed — no deferred or batch-delayed alerts.
- **SC-003**: 100% of malformed transactions (missing fields, zero amounts, negative
  amounts without reversal, future-dated anomalies) are rejected without altering any
  category balance, and every rejected event appears in the Unresolved Ledger Log with
  a non-empty reason string.
- **SC-004**: High-velocity duplicate detection correctly identifies and flags any set of
  more than 1 transaction sharing the same merchant and amount within a 2-minute window,
  with zero false positives for transactions outside the window or with differing amounts.
- **SC-005**: A budget summary query returns the exact accumulated spending, remaining
  allowance, and correct status label for every active category in the current period,
  with the query having zero side effects on ledger state.
- **SC-006**: A monthly statement generated for a closed period accounts for every
  accepted transaction in that period, reflects exact per-category totals, and includes
  at least one actionable insight for any category that breached a threshold.
- **SC-007**: The full budget engine lifecycle (record expense → trigger alert → query
  summary → generate statement) is fully exercisable using an in-memory event stream
  with no external database, file system, or network dependency.

---

## Assumptions

- A single Budget Period corresponds to one calendar month; multi-month or custom-date-range
  periods are out of scope for this specification.
- Currency is single-denomination (USD) for this iteration; multi-currency conversion is
  a separate specification and is explicitly out of scope here.
- Category assignment for each expense is provided by the caller; auto-categorization from
  merchant name is a separate specification and is out of scope here.
- A Budget Period and its Category Budgets must be configured (allowances set) before any
  transactions can be recorded against them.
- A transaction's Category field refers to a Category Budget that already exists in the
  current Budget Period; unknown category names are treated as missing-category events.
- The duplicate detection window is configurable at the Budget Period level with a default
  of 2 minutes.
- Reversal transactions (negative amounts with a reversal reference) are a valid transaction
  type but are out of scope for this initial specification.
- The Unresolved Ledger Log is append-only; entries cannot be deleted, only annotated.
