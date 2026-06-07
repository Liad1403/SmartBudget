# SmartBudget API - Development & Testing Instructions

## Project Overview

This guide outlines the mandatory development standards, architectural constraints, and testing practices for the **SmartBudget API** project. It ensures high code quality, strict adherence to the Mediator pattern, and isolated, reliable test suites.

---

## Core Development Principles

### 1. Quality Above All

- Prioritize financial correctness, architectural maintainability, and reliability over speed.
- Write clear, well-documented code following the Clean Architecture and CQRS patterns.
- Use comprehensive testing to validate all budget rules and alert behaviors.

### 2. Organization and Accuracy

- Maintain a clean project structure divided by logical features (Commands, Queries, Notifications).
- Use consistent naming conventions (e.g., `CreateExpenseCommand`, `BudgetAlertNotification`).
- Remove unused code, eliminate technical debt, and fix all compilation warnings.

<!-- SPECKIT START -->

## Current Feature Plan

**Branch**: `001-budget-engine-core`
**Plan**: [specs/001-budget-engine-core/plan.md](../specs/001-budget-engine-core/plan.md)
**Spec**: [specs/001-budget-engine-core/spec.md](../specs/001-budget-engine-core/spec.md)
**Data Model**: [specs/001-budget-engine-core/data-model.md](../specs/001-budget-engine-core/data-model.md)
**Contracts**: [specs/001-budget-engine-core/contracts/api.md](../specs/001-budget-engine-core/contracts/api.md)
**Quickstart**: [specs/001-budget-engine-core/quickstart.md](../specs/001-budget-engine-core/quickstart.md)

<!-- SPECKIT END -->

### 3. Critical Self-Assessment & Skeptical Validation

- Actively search for financial edge cases (e.g., rounding errors, negative amounts, overflow conditions).
- Review your own code critically and test all logical paths, including validation failures and error conditions, before submission.

### 4. Success Criteria

The solution MUST build without errors and ALL tests must pass. Verify this criteria before considering any task complete:

```powershell
pwsh dotnet build # Must succeed with 0 errors and 0 warnings
dotnet test       # ALL tests must pass (0 failed)
```
