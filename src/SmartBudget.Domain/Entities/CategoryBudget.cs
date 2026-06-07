using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class CategoryBudget
{
    private readonly List<AlertSeverity> _alertsPublished = new();

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid BudgetPeriodId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal MonthlyAllowance { get; init; }
    public decimal AccumulatedSpending { get; private set; }
    public CategoryStatus Status { get; private set; } = CategoryStatus.OnTrack;
    public IReadOnlyList<AlertSeverity> AlertsPublished => _alertsPublished.AsReadOnly();

    public decimal RemainingBalance => MonthlyAllowance - AccumulatedSpending;

    public decimal PercentageUsed =>
        MonthlyAllowance == 0m
            ? (AccumulatedSpending > 0m ? 100m : 0m)
            : Math.Round(AccumulatedSpending / MonthlyAllowance * 100m, 1, MidpointRounding.AwayFromZero);

    public void ApplyExpense(decimal amount)
    {
        AccumulatedSpending += amount;
        RefreshStatus();
    }

    public void RecordAlertPublished(AlertSeverity severity)
    {
        if (!_alertsPublished.Contains(severity))
            _alertsPublished.Add(severity);
    }

    private void RefreshStatus()
    {
        Status = PercentageUsed >= 100m ? CategoryStatus.Exhausted
            : PercentageUsed >= 90m ? CategoryStatus.Critical
            : PercentageUsed >= 80m ? CategoryStatus.Warning
            : CategoryStatus.OnTrack;
    }
}
