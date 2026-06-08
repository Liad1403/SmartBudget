using FluentAssertions;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Tests.ThresholdAlerts;

/// <summary>
/// US2 — Threshold Breach Detection &amp; Alert Publishing
/// Covers FR-004, FR-005, spec US2 scenarios 1–6 and zero-allowance edge case.
/// </summary>
public sealed class ThresholdEvaluationTests
{
    // Scenario 1: Warning alert at 80% (FR-004)
    [Fact]
    public async Task RecordExpense_At80Percent_PublishesWarningAlert()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 500m)]);

        // 400/500 = 80%
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 400m);

        var alerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        alerts.Should().HaveCount(1);
        alerts[0].Severity.Should().Be(AlertSeverity.Warning);
        alerts[0].PercentageUsed.Should().Be(80m);
        alerts[0].TotalSpent.Should().Be(400m);
        alerts[0].Allowance.Should().Be(500m);
        alerts[0].Remaining.Should().Be(100m);
    }

    // Scenario 2: Critical alert at 90% (FR-004)
    [Fact]
    public async Task RecordExpense_At90Percent_PublishesCriticalAlert()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 500m)]);

        // 450/500 = 90%
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 450m);

        var alerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        // Both Warning (80%) and Critical (90%) are crossed
        alerts.Should().HaveCount(2);
        alerts.Select(a => a.Severity).Should().Contain(AlertSeverity.Warning);
        alerts.Select(a => a.Severity).Should().Contain(AlertSeverity.Critical);
    }

    // Scenario 3: Exhausted alert at 100%+ (FR-004)
    [Fact]
    public async Task RecordExpense_At100Percent_PublishesExhaustedAlert()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Transport", 200m)]);

        // 200/200 = 100%
        await harness.RecordAsync(periodId, "Uber", "Transport", 200m);

        var alerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        alerts.Select(a => a.Severity).Should().Contain(AlertSeverity.Exhausted);
        var exhausted = alerts.Single(a => a.Severity == AlertSeverity.Exhausted);
        exhausted.Remaining.Should().Be(0m);
        exhausted.OverspendAmount.Should().BeNull();
    }

    // Scenario 4: no duplicate alert at same level (FR-005)
    [Fact]
    public async Task RecordExpense_SecondExpenseAboveSameThreshold_DoesNotFireDuplicateAlert()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 500m)]);

        // First expense: 400/500 = 80% → Warning fires
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 400m);

        var alertsBefore = harness.ThresholdAlerts.GetByPeriodId(periodId).Count();
        alertsBefore.Should().BeGreaterThan(0);

        // Second expense: stays above 80% but Warning already published
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 10m);

        // Warning should not fire again
        var warnings = harness.ThresholdAlerts.GetByPeriodId(periodId)
            .Count(a => a.Severity == AlertSeverity.Warning);
        warnings.Should().Be(1, "Warning must fire at most once per category per period");
    }

    // Scenario 5: multi-threshold skip — 85% to 105% fires Critical then Exhausted (FR-004, FR-005)
    [Fact]
    public async Task RecordExpense_SkipsFrom85To105_FiresCriticalAndExhausted()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Dining Out", 200m)]);

        // Get to 85% (170/200): Warning fires
        await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 170m);
        var warningAlerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        warningAlerts.Should().ContainSingle(a => a.Severity == AlertSeverity.Warning);

        // Single expense: 170 + 40 = 210/200 = 105% → Critical AND Exhausted fire
        await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 40m);

        var allAlerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        allAlerts.Select(a => a.Severity).Should().Contain(AlertSeverity.Critical);
        allAlerts.Select(a => a.Severity).Should().Contain(AlertSeverity.Exhausted);

        // Verify overspend on Exhausted alert
        var exhausted = allAlerts.Single(a => a.Severity == AlertSeverity.Exhausted);
        exhausted.OverspendAmount.Should().Be(10m);

        // Warning must not have fired twice
        allAlerts.Count(a => a.Severity == AlertSeverity.Warning).Should().Be(1);
    }

    // Scenario 6 / Edge case: zero-allowance category triggers Exhausted on first expense
    [Fact]
    public async Task RecordExpense_ZeroAllowanceCategory_TriggersExhaustedOnFirstExpense()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Misc", 0m)]);

        await harness.RecordAsync(periodId, "Shop", "Misc", 1m);

        var alerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        alerts.Should().ContainSingle(a => a.Severity == AlertSeverity.Exhausted);
    }

    // Alerts include correct category metadata
    [Fact]
    public async Task RecordExpense_OverBudget_AlertContainsCorrectFinancialData()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Dining Out", 500m)]);

        // 480/500 = 96% → Warning + Critical
        await harness.RecordAsync(periodId, "Fancy Restaurant", "Dining Out", 480m);

        var critical = harness.ThresholdAlerts.GetByPeriodId(periodId)
            .Single(a => a.Severity == AlertSeverity.Critical);

        critical.TotalSpent.Should().Be(480m);
        critical.Allowance.Should().Be(500m);
        critical.PercentageUsed.Should().Be(96m);
        critical.Remaining.Should().Be(20m);
        critical.OverspendAmount.Should().BeNull();
    }
}
