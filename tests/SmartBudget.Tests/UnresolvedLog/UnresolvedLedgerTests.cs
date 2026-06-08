using FluentAssertions;
using SmartBudget.Application.Transactions.Commands;
using SmartBudget.Application.UnresolvedLog.Commands;
using SmartBudget.Application.UnresolvedLog.Queries;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Tests.UnresolvedLog;

/// <summary>
/// US3 — Malformed Transaction Safety &amp; Unresolved Ledger
/// Covers FR-007–FR-009, FR-016, FR-017, FR-023, spec US3 scenarios 1–7.
/// </summary>
public sealed class UnresolvedLedgerTests
{
    private static readonly DateTimeOffset ValidTs = DateTimeOffset.UtcNow.AddDays(-1);

    // Scenario 1: all 5 rejection types route to unresolved log with correct reasons
    [Theory]
    [InlineData("missing_merchant", null, "Groceries", 50.0, "Missing transactional value.")]
    [InlineData("missing_category", "Merchant", null, 50.0, "Missing transactional value.")]
    [InlineData("missing_amount", "Merchant", "Groceries", null, "Missing transactional value.")]
    [InlineData("zero_amount", "Merchant", "Groceries", 0.0, "Zero-value transaction not permitted.")]
    [InlineData("negative_amount", "Merchant", "Groceries", -10.0, "Negative amount without reversal reference — manual review required.")]
    public async Task RecordExpense_RejectionTypes_LoggedWithCorrectReason(
        string _, string? merchant, string? category, double? amount, string expectedReason)
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var command = new RecordExpenseCommand(
            periodId, ValidTs, merchant, category, amount.HasValue ? (decimal)amount.Value : null);

        var result = await harness.Mediator.Send(command);

        result.Success.Should().BeFalse();
        result.Error.Should().Be(expectedReason);

        var entry = harness.UnresolvedLog.GetByPeriodId(periodId).Single();
        entry.RejectionReason.Should().Be(expectedReason);
        entry.OriginalEventData.Should().NotBeNullOrWhiteSpace();
    }

    // Future-dated rejection (FR-016) routes to unresolved log
    [Fact]
    public async Task RecordExpense_FutureDated_LoggedToUnresolvedLedger()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var command = new RecordExpenseCommand(
            periodId, DateTimeOffset.UtcNow.AddDays(8), "Walmart", "Groceries", 50m);

        var result = await harness.Mediator.Send(command);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Future-dated anomaly — timestamp exceeds 7-day forward tolerance.");
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(1);
    }

    // Scenario 2: batch of 7 valid + 3 malformed produces exact counts
    [Fact]
    public async Task RecordExpense_MixedBatch_ProducesExactCounts()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 8000m)]);

        // 7 valid transactions
        for (int i = 0; i < 7; i++)
            await harness.RecordAsync(periodId, $"Merchant{i}", "Groceries", 10m);

        // 3 malformed (zero, negative, null merchant)
        await harness.RecordAsync(periodId, "X", "Groceries", 0m);
        await harness.RecordAsync(periodId, "X", "Groceries", -5m);
        var nullMerchant = new RecordExpenseCommand(periodId, ValidTs, null, "Groceries", 10m);
        await harness.Mediator.Send(nullMerchant);

        harness.Transactions.GetByPeriodId(periodId)
            .Count(t => t.Status == SmartBudget.Domain.Enums.TransactionStatus.Accepted)
            .Should().Be(7);
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(3);

        // Ledger reflects only accepted transactions
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(70m);
    }

    // Scenario 3: annotation appended to entry (FR-023)
    [Fact]
    public async Task AnnotateLedgerEntry_AppendsAnnotation()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        await harness.RecordAsync(periodId, "Walmart", "Groceries", 0m); // creates unresolved entry
        var entry = harness.UnresolvedLog.GetByPeriodId(periodId).Single();

        var command = new AnnotateLedgerEntryCommand(entry.Id, "Confirmed with vendor", false);
        var result = await harness.Mediator.Send(command);

        result.Success.Should().BeTrue();
        result.Entry!.Annotations.Should().HaveCount(1);
        result.Entry.Annotations[0].Note.Should().Be("Confirmed with vendor");
        result.Entry.Annotations[0].MarkedResolved.Should().BeFalse();
        result.Entry.Status.Should().Be(UnresolvedEntryStatus.Unresolved);
    }

    // Scenario 4: resolved entry excluded from 'unresolved' filter (FR-017)
    [Fact]
    public async Task GetUnresolvedLog_UnresolvedFilter_ExcludesResolvedEntries()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        // Create two rejected entries
        await harness.RecordAsync(periodId, "X", "Groceries", 0m);
        await harness.RecordAsync(periodId, "Y", "Groceries", 0m);

        var entries = harness.UnresolvedLog.GetByPeriodId(periodId).ToList();

        // Resolve the first one
        await harness.Mediator.Send(new AnnotateLedgerEntryCommand(entries[0].Id, "Fixed", true));

        // 'all' filter returns both
        var allResult = await harness.Mediator.Send(new GetUnresolvedLogQuery(periodId, "all"));
        allResult.Entries!.Should().HaveCount(2);

        // 'unresolved' filter returns only the unresolved one
        var unresolvedResult = await harness.Mediator.Send(new GetUnresolvedLogQuery(periodId, "unresolved"));
        unresolvedResult.Entries!.Should().HaveCount(1);
        unresolvedResult.Entries![0].Status.Should().Be(UnresolvedEntryStatus.Unresolved);
    }

    // Scenario 5: original data immutable after annotation (FR-023)
    [Fact]
    public async Task AnnotateLedgerEntry_OriginalDataUnchanged()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        await harness.RecordAsync(periodId, "Amazon", "Groceries", 0m);
        var entry = harness.UnresolvedLog.GetByPeriodId(periodId).Single();
        var originalData = entry.OriginalEventData;
        var originalReason = entry.RejectionReason;

        // Annotate and resolve
        await harness.Mediator.Send(new AnnotateLedgerEntryCommand(entry.Id, "Checked", true));

        var updated = harness.UnresolvedLog.GetById(entry.Id);
        updated.Should().NotBeNull();
        updated!.OriginalEventData.Should().Be(originalData, "original event data must be immutable");
        updated.RejectionReason.Should().Be(originalReason, "rejection reason must be immutable");
        updated.Status.Should().Be(UnresolvedEntryStatus.Resolved);
    }

    // Empty note rejected
    [Fact]
    public async Task AnnotateLedgerEntry_EmptyNote_Rejected()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        await harness.RecordAsync(periodId, "Amazon", "Groceries", 0m);
        var entry = harness.UnresolvedLog.GetByPeriodId(periodId).Single();

        var result = await harness.Mediator.Send(
            new AnnotateLedgerEntryCommand(entry.Id, "  ", false));

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Annotation note must not be empty.");
    }

    // Period not found returns error
    [Fact]
    public async Task GetUnresolvedLog_PeriodNotFound_ReturnsError()
    {
        var harness = new TestHarness();

        var result = await harness.Mediator.Send(new GetUnresolvedLogQuery(Guid.NewGuid(), "all"));

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Budget period not found.");
    }
}
