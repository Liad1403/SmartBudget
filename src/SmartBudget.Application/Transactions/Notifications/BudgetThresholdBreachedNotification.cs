using MediatR;

namespace SmartBudget.Application.Transactions.Notifications;

public sealed record BudgetThresholdBreachedNotification(
    Guid CategoryBudgetId,
    Guid BudgetPeriodId,
    SmartBudget.Domain.Enums.AlertSeverity Severity,
    decimal TotalSpent,
    decimal Allowance,
    decimal PercentageUsed,
    decimal Remaining,
    decimal? OverspendAmount) : INotification;
