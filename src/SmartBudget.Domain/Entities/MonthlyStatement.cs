using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class CategorySummaryRow
{
    public string CategoryName { get; init; } = string.Empty;
    public decimal Allowance { get; init; }
    public decimal Spent { get; init; }
    public decimal Remaining { get; init; }
    public decimal PercentageUsed { get; init; }
    public CategoryStatus Status { get; init; }
}

public sealed class BreachEvent
{
    public string CategoryName { get; init; } = string.Empty;
    public AlertSeverity Severity { get; init; }
    public DateTimeOffset TriggeredAt { get; init; }
}

public sealed class MonthlyStatement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid BudgetPeriodId { get; init; }
    public string PeriodLabel { get; init; } = string.Empty;
    public StatementPeriodStatus PeriodStatus { get; init; }
    public decimal TotalSpending { get; init; }
    public IReadOnlyList<CategorySummaryRow> CategorySummaries { get; init; } = [];
    public IReadOnlyList<BreachEvent> BreachEvents { get; init; } = [];
    public IReadOnlyList<string> OverBudgetCategories { get; init; } = [];
    public IReadOnlyList<string> Insights { get; init; } = [];
    public int UnresolvedLedgerEntryCount { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }
}
