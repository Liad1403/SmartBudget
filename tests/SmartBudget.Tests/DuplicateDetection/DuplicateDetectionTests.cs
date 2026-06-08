using FluentAssertions;
using SmartBudget.Application.Transactions.Commands;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Tests.DuplicateDetection;

/// <summary>
/// US4 — High-Velocity Duplicate Detection
/// Covers FR-010–FR-012, spec US4 scenarios 1–4.
/// </summary>
public sealed class DuplicateDetectionTests
{
    // Scenario 1: 3 identical transactions in 45s → 1 accepted, 2 flagged, safety report published (FR-010, FR-011)
    [Fact]
    public async Task ThreeIdenticalWithin45Seconds_OneAcceptedTwoFlaggedSafetyReportPublished()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Groceries", 800m)]);

        var t0 = DateTimeOffset.UtcNow.AddDays(-1);

        var r0 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85m, at: t0);
        var r1 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85m, at: t0.AddSeconds(15));
        var r2 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85m, at: t0.AddSeconds(45));

        r0.Success.Should().BeTrue();
        r0.Transaction!.Status.Should().Be(TransactionStatus.Accepted);

        r1.Transaction!.Status.Should().Be(TransactionStatus.SuspiciousDuplicate);
        r2.Transaction!.Status.Should().Be(TransactionStatus.SuspiciousDuplicate);

        // Ledger must reflect only the 1 accepted transaction
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(85m);

        // Safety report must be published for each flagged duplicate
        var reports = harness.SafetyReports.GetByPeriodId(periodId).ToList();
        reports.Should().HaveCount(2, "one safety report per flagged duplicate");
        reports.All(r => r.Merchant == "Whole Foods").Should().BeTrue();
        reports.All(r => r.OriginalAmount == 85m).Should().BeTrue();
    }

    // Scenario 2: 2 identical transactions separated by 3 minutes → both accepted (FR-010)
    [Fact]
    public async Task TwoIdenticalSeparatedBy3Minutes_BothAccepted()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Groceries", 800m)]);

        var t0 = DateTimeOffset.UtcNow.AddDays(-1);

        var r0 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85m, at: t0);
        var r1 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85m, at: t0.AddMinutes(3));

        r0.Transaction!.Status.Should().Be(TransactionStatus.Accepted);
        r1.Transaction!.Status.Should().Be(TransactionStatus.Accepted);

        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(170m);
        harness.SafetyReports.GetByPeriodId(periodId).Should().BeEmpty();
    }

    // Scenario 3: same merchant different amounts → both accepted (FR-010)
    [Fact]
    public async Task SameMerchantDifferentAmounts_BothAccepted()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Groceries", 800m)]);

        var t0 = DateTimeOffset.UtcNow.AddDays(-1);

        var r0 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 85m, at: t0);
        var r1 = await harness.RecordAsync(periodId, "Whole Foods", "Groceries", 42m, at: t0.AddSeconds(30));

        r0.Transaction!.Status.Should().Be(TransactionStatus.Accepted);
        r1.Transaction!.Status.Should().Be(TransactionStatus.Accepted);
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(127m);
    }

    // Scenario 4: confirm flagged → ledger updated + threshold alerts fire (FR-012)
    [Fact]
    public async Task ConfirmFlaggedDuplicate_LedgerUpdatedAndThresholdAlertsFire()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Dining Out", 200m)]);

        var t0 = DateTimeOffset.UtcNow.AddDays(-1);

        // First: accepted (120/200 = 60%, no alert)
        await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 120m, at: t0);

        // Second: flagged as duplicate (30s later)
        var flaggedResult = await harness.RecordAsync(periodId, "Restaurant", "Dining Out", 120m, at: t0.AddSeconds(30));
        flaggedResult.Transaction!.Status.Should().Be(TransactionStatus.SuspiciousDuplicate);

        // Ledger still at 120 (duplicate not applied)
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(120m);

        // Confirm the duplicate: 120+120 = 240/200 = 120% → Critical + Exhausted fire
        var confirmResult = await harness.Mediator.Send(
            new ConfirmDuplicateCommand(flaggedResult.Transaction.Id));

        confirmResult.Success.Should().BeTrue();
        confirmResult.Transaction!.Status.Should().Be(TransactionStatus.ManuallyConfirmed);
        confirmResult.Transaction.ConfirmedAt.Should().NotBeNull();

        // Ledger updated to 240
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(240m);

        // Threshold alerts published after confirmation
        var alerts = harness.ThresholdAlerts.GetByPeriodId(periodId).ToList();
        alerts.Select(a => a.Severity).Should().Contain(AlertSeverity.Exhausted);
    }

    // Audit: ConfirmedAt is recorded
    [Fact]
    public async Task ConfirmFlaggedDuplicate_ConfirmedAtIsRecorded()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Groceries", 800m)]);

        var t0 = DateTimeOffset.UtcNow.AddDays(-1);
        await harness.RecordAsync(periodId, "Walmart", "Groceries", 100m, at: t0);
        var dup = await harness.RecordAsync(periodId, "Walmart", "Groceries", 100m, at: t0.AddSeconds(30));

        var before = DateTimeOffset.UtcNow;
        await harness.Mediator.Send(new ConfirmDuplicateCommand(dup.Transaction!.Id));
        var after = DateTimeOffset.UtcNow;

        var confirmed = harness.Transactions.GetById(dup.Transaction.Id)!;
        confirmed.Status.Should().Be(TransactionStatus.ManuallyConfirmed);
        confirmed.ConfirmedAt.Should().BeAfter(before).And.BeBefore(after);
    }

    // Cannot confirm a non-duplicate transaction
    [Fact]
    public async Task ConfirmDuplicate_AcceptedTransaction_Returns422()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var accepted = await harness.RecordAsync(periodId, "Walmart", "Groceries", 100m);

        var result = await harness.Mediator.Send(new ConfirmDuplicateCommand(accepted.Transaction!.Id));

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(422);
        result.Error.Should().Be("Only SuspiciousDuplicate transactions can be confirmed.");
    }

    // Cannot confirm a non-existent transaction
    [Fact]
    public async Task ConfirmDuplicate_NotFound_Returns404()
    {
        var harness = new TestHarness();
        var result = await harness.Mediator.Send(new ConfirmDuplicateCommand(Guid.NewGuid()));

        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }
}
