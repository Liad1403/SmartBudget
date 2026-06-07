using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class ThresholdAlert
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CategoryBudgetId { get; init; }
    public Guid BudgetPeriodId { get; init; }
    public AlertSeverity Severity { get; init; }
    public decimal TotalSpent { get; init; }
    public decimal Allowance { get; init; }
    public decimal PercentageUsed { get; init; }
    public decimal Remaining { get; init; }
    public decimal? OverspendAmount { get; init; }
    public DateTimeOffset TriggeredAt { get; init; }
}
