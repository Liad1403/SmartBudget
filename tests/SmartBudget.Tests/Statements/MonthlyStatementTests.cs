using FluentAssertions;
using SmartBudget.Application.Statements.Queries;
using SmartBudget.Application.Transactions.Commands;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Tests.Statements;

/// <summary>
/// US6 — Monthly Statement Generation
/// Covers FR-015, spec US6 scenarios 1–5 and INS-001–INS-005 templates.
/// </summary>
public sealed class MonthlyStatementTests
{
    // Scenario 2: INS-001 fires for over-budget category with exact string
    [Fact]
    public async Task Statement_OverBudgetCategory_FiresIns001WithExactString()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Dining Out", 500m)]);

        // 540 / 500 = 108% → over budget by 40
        await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 540m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Success.Should().BeTrue();
        result.Statement!.Insights.Should().ContainSingle();
        result.Statement.Insights[0].Should().Be(
            "Dining Out exceeded the monthly allowance of $500.00 by $40.00. " +
            "Consider raising the allowance or reducing discretionary spend.");
        result.Statement.OverBudgetCategories.Should().Contain("Dining Out");
    }

    // Scenario 3: INS-003 fires for Critical category (90%–99%)
    [Fact]
    public async Task Statement_CriticalCategory_FiresIns003WithExactString()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Transport", 200m)]);

        // 195 / 200 = 97.5%
        await harness.RecordAsync(periodId, "Uber", "Transport", 195m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Success.Should().BeTrue();
        result.Statement!.Insights.Should().ContainSingle();
        result.Statement.Insights[0].Should().Be(
            "Transport has used 97.5% of its $200.00 monthly allowance, with only $5.00 remaining.");
    }

    // Scenario 4: INS-005 fires for zero-transaction period
    [Fact]
    public async Task Statement_NoPeriodTransactions_FiresIns005()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories:
            [("Groceries", 800m), ("Transport", 200m)]);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Success.Should().BeTrue();
        result.Statement!.Insights.Should().ContainSingle();
        result.Statement.Insights[0].Should().Be("No spending recorded for this period.");
        result.Statement.TotalSpending.Should().Be(0m);
    }

    // Scenario 5a: two categories in different states produce two distinct insights
    [Fact]
    public async Task Statement_TwoCategoriesDifferentStates_TwoDistinctInsights()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories:
        [
            ("Dining Out", 500m),   // will be over-budget → INS-001
            ("Entertainment", 300m) // will be at Warning  → INS-004
        ]);

        // Dining Out: 540/500 = 108% → INS-001
        await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 540m);
        // Entertainment: 250/300 = 83.3% → INS-004
        await harness.RecordAsync(periodId, "Cinema", "Entertainment", 250m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.Insights.Should().HaveCount(2);
        result.Statement.Insights.Should().Contain(i => i.StartsWith("Dining Out exceeded"));
        result.Statement.Insights.Should().Contain(i => i.StartsWith("Entertainment is approaching"));
    }

    // Scenario 5b: no insight template fires twice for the same category
    [Fact]
    public async Task Statement_SameCategoryMultipleExpenses_InsightFiresOnlyOnce()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        // 650/800 = 81.25% → INS-004 (Warning)
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 400m);
        await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 250m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.Insights.Where(i => i.Contains("Groceries")).Should().HaveCount(1);
    }

    // Breach events list populated correctly
    [Fact]
    public async Task Statement_BreachEvents_PopulatedFromThresholdAlerts()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Transport", 200m)]);

        // 200/200 = 100% → Warning, Critical, Exhausted all fire
        await harness.RecordAsync(periodId, "Uber", "Transport", 200m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.BreachEvents.Should().HaveCount(3);
        result.Statement.BreachEvents.Select(b => b.Severity)
            .Should().Contain(AlertSeverity.Warning)
            .And.Contain(AlertSeverity.Critical)
            .And.Contain(AlertSeverity.Exhausted);
        result.Statement.BreachEvents.All(b => b.CategoryName == "Transport").Should().BeTrue();
    }

    // Unresolved count accurate
    [Fact]
    public async Task Statement_UnresolvedCount_AccurateAfterRejections()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        await harness.RecordAsync(periodId, "Amazon", "Groceries", 0m);   // rejected
        await harness.RecordAsync(periodId, "Amazon", "Groceries", -5m);  // rejected
        await harness.RecordAsync(periodId, "Amazon", "Groceries", 50m);  // accepted

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.UnresolvedLedgerEntryCount.Should().Be(2);
    }

    // Total spending computed from accepted + manually confirmed transactions
    [Fact]
    public async Task Statement_TotalSpending_IncludesManuallyConfirmedTransactions()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Groceries", 800m)]);

        var t0 = DateTimeOffset.UtcNow.AddDays(-1);
        // Accepted: 100
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 100m, at: t0);
        // Flagged: 100 (duplicate within window)
        var dup = await harness.RecordAsync(periodId, "Walmart", "Groceries", 100m, at: t0.AddSeconds(30));
        // Confirm the duplicate → 100 applied to ledger
        await harness.Mediator.Send(new ConfirmDuplicateCommand(dup.Transaction!.Id));

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.TotalSpending.Should().Be(200m);
    }

    // Period label format
    [Fact]
    public async Task Statement_PeriodLabel_MatchesExpectedFormat()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync("June 2026");

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.PeriodLabel.Should().Be("June 2026 (2026-06-01 – 2026-06-30)");
    }

    // INS-002: exactly at 100%
    [Fact]
    public async Task Statement_ExactlyAt100Percent_FiresIns002()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Entertainment", 300m)]);

        await harness.RecordAsync(periodId, "Cinema", "Entertainment", 300m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.Insights.Should().ContainSingle();
        result.Statement.Insights[0].Should().Be(
            "Entertainment has reached its full monthly allowance of $300.00. " +
            "No further spending is available in this category.");
    }

    // INS-004: 80%–89% Warning
    [Fact]
    public async Task Statement_WarningCategory_FiresIns004()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        // 660/800 = 82.5%
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 660m);

        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(periodId));

        result.Statement!.Insights.Should().ContainSingle();
        result.Statement.Insights[0].Should().Be(
            "Groceries is approaching its monthly allowance. " +
            "82.5% of $800.00 used, $140.00 remaining.");
    }

    // Period not found
    [Fact]
    public async Task Statement_PeriodNotFound_ReturnsError()
    {
        var harness = new TestHarness();
        var result = await harness.Mediator.Send(new GetMonthlyStatementQuery(Guid.NewGuid()));

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Budget period not found.");
    }
}
