using FluentAssertions;
using SmartBudget.Application.Transactions.Commands;

namespace SmartBudget.Tests.Transactions;

/// <summary>
/// US1 — Record Expense &amp; Update Category Ledger
/// Covers FR-001, FR-007, FR-008, FR-009, FR-016, spec US1 scenarios 1–3.
/// </summary>
public sealed class RecordExpenseTests
{
    // Scenario 1: ledger updated with exact decimal precision (FR-001, FR-006)
    [Fact]
    public async Task Handle_ValidExpense_UpdatesLedgerWithExactPrecision()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        // Pre-load: $320.00 already spent
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 320m);

        // Record the test expense
        var result = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85.75m);

        result.Success.Should().BeTrue();
        result.Transaction!.Amount.Should().Be(85.75m);
        result.UpdatedCategory!.AccumulatedSpending.Should().Be(405.75m);
        result.UpdatedCategory.RemainingBalance.Should().Be(394.25m);
        result.UpdatedCategory.PercentageUsed.Should().Be(50.7m);
    }

    // Scenario 2: zero amount rejected (FR-008)
    [Fact]
    public async Task Handle_ZeroAmount_IsRejectedAndLoggedToUnresolvedLedger()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var result = await harness.RecordAsync(periodId, "Amazon", "Groceries", 0m);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Zero-value transaction not permitted.");
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(1);

        // Ledger must be untouched
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(0m);
    }

    // Scenario 3: null amount rejected (FR-007 — missing required field)
    [Fact]
    public async Task Handle_NullAmount_IsRejectedAsMissingField()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var command = new RecordExpenseCommand(
            periodId,
            DateTimeOffset.UtcNow.AddDays(-1),
            "Amazon",
            "Groceries",
            null);

        var result = await harness.Mediator.Send(command);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Missing transactional value.");
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(1);
    }

    // Null merchant rejected (FR-007)
    [Fact]
    public async Task Handle_NullMerchant_IsRejectedAsMissingField()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var command = new RecordExpenseCommand(
            periodId, DateTimeOffset.UtcNow.AddDays(-1), null, "Groceries", 50m);

        var result = await harness.Mediator.Send(command);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Missing transactional value.");
    }

    // Negative amount rejected (FR-009)
    [Fact]
    public async Task Handle_NegativeAmount_IsRejected()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var result = await harness.RecordAsync(periodId, "Amazon", "Groceries", -50m);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Negative amount without reversal reference — manual review required.");
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(1);
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(0m);
    }

    // Future-dated beyond 7 days rejected (FR-016)
    [Fact]
    public async Task Handle_FutureDatedBeyond7Days_IsRejected()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var result = await harness.RecordAsync(periodId, "Amazon", "Groceries", 50m,
            at: DateTimeOffset.UtcNow.AddDays(8));

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Future-dated anomaly — timestamp exceeds 7-day forward tolerance.");
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(1);
    }

    // Missing category rejected
    [Fact]
    public async Task Handle_UnknownCategory_IsRejectedAndLoggedToUnresolvedLedger()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var result = await harness.RecordAsync(periodId, "Amazon", "NonExistentCategory", 50m);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Missing category — manual assignment required.");
        result.StatusCode.Should().Be(422);
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(1);
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(0m);
    }

    // Transaction preserved in ledger with timestamp
    [Fact]
    public async Task Handle_ValidExpense_TransactionStoredWithTimestamp()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Transport", 200m)]);
        var ts = new DateTimeOffset(2026, 6, 7, 10, 15, 0, TimeSpan.Zero);

        var result = await harness.RecordAsync(periodId, "Uber", "Transport", 25m, at: ts);

        result.Success.Should().BeTrue();
        result.Transaction!.Timestamp.Should().Be(ts);
        harness.Transactions.GetByPeriodId(periodId).Should().HaveCount(1);
    }
}
