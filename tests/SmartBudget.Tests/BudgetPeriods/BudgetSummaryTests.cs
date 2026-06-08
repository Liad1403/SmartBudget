using FluentAssertions;
using SmartBudget.Application.BudgetPeriods.Queries;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Tests.BudgetPeriods;

/// <summary>
/// US5 — Budget Summary Query (read-only point-in-time snapshot)
/// Covers FR-013, FR-014, spec US5 scenarios 1–3.
/// </summary>
public sealed class BudgetSummaryTests
{
    // Scenario 1: correct values returned for mixed-status categories
    [Fact]
    public async Task GetBudgetSummary_MixedStatusCategories_ReturnsCorrectValues()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories:
        [
            ("Groceries", 800m),
            ("Dining Out", 500m),
            ("Transport", 200m)
        ]);

        // Groceries: 405.75 / 800 = 50.7% → OnTrack
        await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 405.75m);
        // Dining Out: 480 / 500 = 96% → Critical
        await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 480m);
        // Transport: untouched → 0% OnTrack

        var result = await harness.Mediator.Send(new GetBudgetSummaryQuery(periodId));

        result.Success.Should().BeTrue();
        result.Period!.Name.Should().NotBeNullOrEmpty();
        result.Categories!.Should().HaveCount(3);

        var groceries = result.Categories!.First(c => c.Name == "Groceries");
        groceries.AccumulatedSpending.Should().Be(405.75m);
        groceries.RemainingBalance.Should().Be(394.25m);
        groceries.PercentageUsed.Should().Be(50.7m);
        groceries.Status.Should().Be(CategoryStatus.OnTrack);

        var dining = result.Categories!.First(c => c.Name == "Dining Out");
        dining.AccumulatedSpending.Should().Be(480m);
        dining.RemainingBalance.Should().Be(20m);
        dining.Status.Should().Be(CategoryStatus.Critical);
    }

    // Scenario 2: empty period shows all $0.00 / OnTrack
    [Fact]
    public async Task GetBudgetSummary_EmptyPeriod_ShowsZeroSpendingAndOnTrack()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories:
        [
            ("Groceries", 800m),
            ("Dining Out", 500m)
        ]);

        var result = await harness.Mediator.Send(new GetBudgetSummaryQuery(periodId));

        result.Success.Should().BeTrue();
        foreach (var cat in result.Categories!)
        {
            cat.AccumulatedSpending.Should().Be(0m, $"{cat.Name} should have $0 spending");
            cat.RemainingBalance.Should().Be(cat.MonthlyAllowance, $"{cat.Name} remaining should equal allowance");
            cat.PercentageUsed.Should().Be(0m);
            cat.Status.Should().Be(CategoryStatus.OnTrack);
        }
    }

    // Scenario 3: category exactly at 100% shows Exhausted and $0 remaining
    [Fact]
    public async Task GetBudgetSummary_CategoryAt100Percent_ShowsExhaustedAndZeroRemaining()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Transport", 200m)]);

        await harness.RecordAsync(periodId, "Uber", "Transport", 200m);

        var result = await harness.Mediator.Send(new GetBudgetSummaryQuery(periodId));

        var transport = result.Categories!.Single();
        transport.PercentageUsed.Should().Be(100m);
        transport.RemainingBalance.Should().Be(0m);
        transport.Status.Should().Be(CategoryStatus.Exhausted);
    }

    // Query twice → identical results (idempotency, FR-014)
    [Fact]
    public async Task GetBudgetSummary_QueryTwice_IdenticalResults()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories:
        [
            ("Groceries", 800m),
            ("Dining Out", 500m)
        ]);

        await harness.RecordAsync(periodId, "Walmart", "Groceries", 200m);

        var first = await harness.Mediator.Send(new GetBudgetSummaryQuery(periodId));
        var second = await harness.Mediator.Send(new GetBudgetSummaryQuery(periodId));

        first.Categories!.Select(c => c.AccumulatedSpending)
            .Should().BeEquivalentTo(second.Categories!.Select(c => c.AccumulatedSpending));

        first.Categories!.Select(c => c.RemainingBalance)
            .Should().BeEquivalentTo(second.Categories!.Select(c => c.RemainingBalance));
    }

    // No ledger mutation after query (FR-014)
    [Fact]
    public async Task GetBudgetSummary_NoLedgerMutation()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        await harness.RecordAsync(periodId, "Walmart", "Groceries", 100m);

        var spendingBefore = harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending;

        await harness.Mediator.Send(new GetBudgetSummaryQuery(periodId));

        var spendingAfter = harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending;
        spendingAfter.Should().Be(spendingBefore, "query must have zero side effects on ledger");
    }

    // Period not found returns error
    [Fact]
    public async Task GetBudgetSummary_PeriodNotFound_ReturnsError()
    {
        var harness = new TestHarness();
        var result = await harness.Mediator.Send(new GetBudgetSummaryQuery(Guid.NewGuid()));

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Budget period not found.");
    }
}
