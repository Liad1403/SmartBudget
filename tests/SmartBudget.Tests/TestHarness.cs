using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SmartBudget.Application.BudgetPeriods.Commands;
using SmartBudget.Domain.Interfaces;
using SmartBudget.Infrastructure.Repositories;

namespace SmartBudget.Tests;

/// <summary>
/// Wires up a real MediatR pipeline with in-memory repositories for integration-style handler tests.
/// Each test creates a fresh harness instance to ensure state isolation.
/// </summary>
internal sealed class TestHarness
{
    public InMemoryBudgetPeriodRepository BudgetPeriods { get; } = new();
    public InMemoryCategoryBudgetRepository Categories { get; } = new();
    public InMemoryExpenseTransactionRepository Transactions { get; } = new();
    public InMemoryUnresolvedLedgerRepository UnresolvedLog { get; } = new();
    public InMemoryThresholdAlertRepository ThresholdAlerts { get; } = new();
    public InMemorySafetyStatementRepository SafetyReports { get; } = new();
    public IMediator Mediator { get; }

    public TestHarness()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IBudgetPeriodRepository>(BudgetPeriods);
        services.AddSingleton<ICategoryBudgetRepository>(Categories);
        services.AddSingleton<IExpenseTransactionRepository>(Transactions);
        services.AddSingleton<IUnresolvedLedgerRepository>(UnresolvedLog);
        services.AddSingleton<IThresholdAlertRepository>(ThresholdAlerts);
        services.AddSingleton<ISafetyStatementRepository>(SafetyReports);
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateBudgetPeriodCommand>());

        Mediator = services.BuildServiceProvider().GetRequiredService<IMediator>();
    }

    /// <summary>Creates a budget period and returns (periodId, categoryName→categoryId map).</summary>
    public async Task<(Guid PeriodId, Dictionary<string, Guid> CategoryIds)> CreatePeriodAsync(
        string name = "Test Period",
        int detectionWindowMinutes = 2,
        params (string Name, decimal Allowance)[] categories)
    {
        if (categories.Length == 0)
            categories = [("Groceries", 800m), ("Dining Out", 500m)];

        var command = new CreateBudgetPeriodCommand(
            name,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            detectionWindowMinutes,
            categories.Select(c => new CreateBudgetPeriodCategoryDto(c.Name, c.Allowance)).ToList());

        var result = await Mediator.Send(command);
        var categoryIds = Categories.GetByPeriodId(result.Period!.Id)
            .ToDictionary(c => c.Name, c => c.Id);

        return (result.Period.Id, categoryIds);
    }

    /// <summary>Helper to record an expense at the given timestamp (defaults to yesterday).</summary>
    public Task<SmartBudget.Application.Transactions.Commands.RecordExpenseResult> RecordAsync(
        Guid periodId, string merchant, string category, decimal amount,
        DateTimeOffset? at = null) =>
        Mediator.Send(new SmartBudget.Application.Transactions.Commands.RecordExpenseCommand(
            periodId, at ?? DateTimeOffset.UtcNow.AddDays(-1), merchant, category, amount));
}
