using FluentAssertions;
using SmartBudget.Application.Transactions.Commands;

namespace SmartBudget.Tests.Transactions;

/// <summary>
/// CSV import endpoint — ImportTransactionsCommand tests.
/// </summary>
public sealed class ImportTransactionsTests
{
    private const string ValidHeader = "timestamp,merchant,category,amount\n";

    // All valid rows → all accepted
    [Fact]
    public async Task Import_AllValidRows_AllAccepted()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories:
        [
            ("Groceries", 800m),
            ("Transport", 200m),
            ("Dining Out", 500m)
        ]);

        var csv = ValidHeader +
            $"2026-06-07T10:00:00Z,Walmart,Groceries,85.50\n" +
            $"2026-06-07T12:00:00Z,Uber,Transport,22.00\n" +
            $"2026-06-07T19:00:00Z,Burger King,Dining Out,18.75\n";

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.TotalRows.Should().Be(3);
        result.Accepted.Should().Be(3);
        result.Rejected.Should().Be(0);
        result.Flagged.Should().Be(0);
        result.Rows.Should().AllSatisfy(r => r.Status.Should().Be("Accepted"));
    }

    // Mixed CSV → correct accepted/rejected counts, ledger unchanged for rejected
    [Fact]
    public async Task Import_MixedRows_CorrectCounts()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 8000m)]);

        var csv = ValidHeader +
            "2026-06-07T10:00:00Z,Walmart,Groceries,50.00\n" +   // valid
            "2026-06-07T10:01:00Z,Amazon,Groceries,0\n" +         // zero — rejected
            "2026-06-07T10:02:00Z,Shop,Groceries,-20.00\n" +      // negative — rejected
            "2026-06-07T10:03:00Z,,Groceries,30.00\n" +           // missing merchant — rejected
            "2026-06-07T10:04:00Z,IKEA,Groceries,100.00\n";       // valid

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.TotalRows.Should().Be(5);
        result.Accepted.Should().Be(2);
        result.Rejected.Should().Be(3);

        // Ledger reflects only accepted rows
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(150m);
    }

    // Header row skipped automatically
    [Fact]
    public async Task Import_HeaderRow_IsSkippedAutomatically()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var csv = "timestamp,merchant,category,amount\n" +
                  "2026-06-07T10:00:00Z,Walmart,Groceries,50.00\n";

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.TotalRows.Should().Be(1);
        result.Accepted.Should().Be(1);
    }

    // Comment lines skipped
    [Fact]
    public async Task Import_CommentLines_AreSkipped()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var csv = "# June expenses\n" +
                  ValidHeader +
                  "2026-06-07T10:00:00Z,Walmart,Groceries,50.00\n" +
                  "# another comment\n" +
                  "2026-06-08T10:00:00Z,Whole Foods,Groceries,75.00\n";

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.TotalRows.Should().Be(2);
        result.Accepted.Should().Be(2);
    }

    // Duplicate detection works across import rows
    [Fact]
    public async Task Import_DuplicateRowsWithinWindow_AreFlaged()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(
            detectionWindowMinutes: 2,
            categories: [("Groceries", 800m)]);

        // Two identical rows within 30 seconds of each other
        var csv = ValidHeader +
                  "2026-06-07T10:00:00Z,Walmart,Groceries,50.00\n" +
                  "2026-06-07T10:00:30Z,Walmart,Groceries,50.00\n";

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.Accepted.Should().Be(1);
        result.Flagged.Should().Be(1);

        // Ledger reflects only the first accepted row
        harness.Categories.GetByPeriodId(periodId).First().AccumulatedSpending.Should().Be(50m);
    }

    // Threshold alerts fire during import
    [Fact]
    public async Task Import_LargeExpense_TriggersThresholdAlerts()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Dining Out", 500m)]);

        // 480/500 = 96% → Warning + Critical
        var csv = ValidHeader + "2026-06-07T19:00:00Z,Restaurant,Dining Out,480.00\n";

        await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        harness.ThresholdAlerts.GetByPeriodId(periodId).Should().HaveCount(2);
    }

    // Unresolved ledger populated for rejected rows
    [Fact]
    public async Task Import_RejectedRows_RoutedToUnresolvedLedger()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var csv = ValidHeader +
                  "2026-06-07T10:00:00Z,Amazon,Groceries,0\n" +     // zero
                  "2026-06-07T10:01:00Z,Shop,Groceries,-5.00\n";    // negative

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.Rejected.Should().Be(2);
        harness.UnresolvedLog.GetByPeriodId(periodId).Should().HaveCount(2);
    }

    // Empty CSV body
    [Fact]
    public async Task Import_EmptyContent_ReturnsZeroCounts()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, "   "));

        result.TotalRows.Should().Be(0);
        result.Accepted.Should().Be(0);
    }

    // Malformed row (too few columns)
    [Fact]
    public async Task Import_MalformedRow_Rejected()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Groceries", 800m)]);

        var csv = ValidHeader + "2026-06-07T10:00:00Z,Walmart\n";   // only 2 columns

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.TotalRows.Should().Be(1);
        result.Rejected.Should().Be(1);
        result.Rows[0].Reason.Should().NotBeNullOrWhiteSpace();
    }

    // Row result contains correct metadata
    [Fact]
    public async Task Import_RowResults_ContainCorrectMetadata()
    {
        var harness = new TestHarness();
        var (periodId, _) = await harness.CreatePeriodAsync(categories: [("Transport", 200m)]);

        var csv = ValidHeader + "2026-06-07T12:00:00Z,Uber,Transport,22.00\n";

        var result = await harness.Mediator.Send(new ImportTransactionsCommand(periodId, csv));

        result.Rows[0].RowNumber.Should().Be(1);
        result.Rows[0].Merchant.Should().Be("Uber");
        result.Rows[0].Category.Should().Be("Transport");
        result.Rows[0].Amount.Should().Be(22m);
        result.Rows[0].Status.Should().Be("Accepted");
        result.Rows[0].Reason.Should().BeNull();
    }
}
