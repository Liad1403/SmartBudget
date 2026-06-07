using FluentAssertions;
using SmartBudget.Application.BudgetPeriods.Commands;
using SmartBudget.Infrastructure.Repositories;

namespace SmartBudget.Tests.BudgetPeriods;

/// <summary>
/// US0 — Budget Period &amp; Category Budget Setup
/// Covers FR-018, FR-019, FR-020, FR-021, FR-022 and spec scenarios 1–4.
/// </summary>
public sealed class CreateBudgetPeriodTests
{
    private static CreateBudgetPeriodCommandHandler BuildHandler(
        out InMemoryBudgetPeriodRepository periodRepo,
        out InMemoryCategoryBudgetRepository categoryRepo)
    {
        periodRepo = new InMemoryBudgetPeriodRepository();
        categoryRepo = new InMemoryCategoryBudgetRepository();
        return new CreateBudgetPeriodCommandHandler(periodRepo, categoryRepo);
    }

    // Scenario 1: period created with $0.00 spending / full allowance / OnTrack status (FR-022)
    [Fact]
    public async Task Handle_ValidCommand_CreatesPeriodWithZeroSpendingAndOnTrackStatus()
    {
        var handler = BuildHandler(out var periodRepo, out var categoryRepo);

        var categories = new List<CreateBudgetPeriodCategoryDto>
        {
            new("Groceries", 800m),
            new("Dining Out", 500m),
            new("Transport", 200m)
        };

        var command = new CreateBudgetPeriodCommand(
            "June 2026",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            DuplicateDetectionWindowMinutes: 2,
            categories);

        var result = await handler.Handle(command, CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Period.Should().NotBeNull();
        result.Period!.Name.Should().Be("June 2026");
        result.Period.Categories.Should().HaveCount(3);

        foreach (var cat in result.Period.Categories)
        {
            cat.AccumulatedSpending.Should().Be(0m, "all categories should start with $0.00 spending");
            cat.RemainingBalance.Should().Be(cat.MonthlyAllowance, "remaining should equal allowance at start");
            cat.Status.ToString().Should().Be("OnTrack");
        }

        // Verify persisted in repository
        var persisted = periodRepo.GetById(result.Period.Id);
        persisted.Should().NotBeNull();
        categoryRepo.GetByPeriodId(result.Period.Id).Should().HaveCount(3);
    }

    // Scenario 2: duplicate name rejected (FR-019)
    [Fact]
    public async Task Handle_DuplicateName_ReturnsConflictError()
    {
        var handler = BuildHandler(out _, out _);

        var command = new CreateBudgetPeriodCommand(
            "June 2026",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            2,
            [new("Groceries", 500m)]);

        // First creation succeeds
        var first = await handler.Handle(command, CancellationToken.None);
        first.Success.Should().BeTrue();

        // Second creation with same name fails
        var second = await handler.Handle(command, CancellationToken.None);
        second.Success.Should().BeFalse();
        second.Error.Should().Be("Budget Period already exists for this name.");
        second.Period.Should().BeNull();
    }

    // Scenario 3: negative allowance rejected (FR-021)
    [Fact]
    public async Task Handle_NegativeAllowance_ReturnsValidationError()
    {
        var handler = BuildHandler(out _, out _);

        var command = new CreateBudgetPeriodCommand(
            "July 2026",
            new DateOnly(2026, 7, 1),
            new DateOnly(2026, 7, 31),
            2,
            [new("Groceries", -100m)]);

        var result = await handler.Handle(command, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Allowance must be a non-negative value.");
    }

    // Scenario 4: duplicate category name within period rejected (FR-018)
    [Fact]
    public async Task Handle_DuplicateCategoryName_ReturnsValidationError()
    {
        var handler = BuildHandler(out _, out _);

        var command = new CreateBudgetPeriodCommand(
            "August 2026",
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 8, 31),
            2,
            [new("Groceries", 800m), new("Groceries", 500m)]);

        var result = await handler.Handle(command, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Error.Should().Be("Category name already exists for this period.");
    }

    // Extra: zero allowance is valid (edge case — non-negative includes zero)
    [Fact]
    public async Task Handle_ZeroAllowance_Succeeds()
    {
        var handler = BuildHandler(out _, out _);

        var command = new CreateBudgetPeriodCommand(
            "September 2026",
            new DateOnly(2026, 9, 1),
            new DateOnly(2026, 9, 30),
            2,
            [new("Misc", 0m)]);

        var result = await handler.Handle(command, CancellationToken.None);

        result.Success.Should().BeTrue();
        result.Period!.Categories[0].MonthlyAllowance.Should().Be(0m);
        result.Period.Categories[0].RemainingBalance.Should().Be(0m);
    }
}
