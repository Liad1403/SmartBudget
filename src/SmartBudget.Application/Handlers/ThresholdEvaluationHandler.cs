using MediatR;
using SmartBudget.Application.Transactions.Notifications;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.Handlers;

/// <summary>
/// Evaluates which threshold severity levels have been newly crossed after an expense is recorded
/// and publishes a <see cref="BudgetThresholdBreachedNotification"/> for each new level (FR-004, FR-005).
/// </summary>
public sealed class ThresholdEvaluationHandler : INotificationHandler<ExpenseRecordedNotification>
{
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;
    private readonly IPublisher _publisher;

    public ThresholdEvaluationHandler(ICategoryBudgetRepository categoryBudgetRepository, IPublisher publisher)
    {
        _categoryBudgetRepository = categoryBudgetRepository;
        _publisher = publisher;
    }

    public async Task Handle(ExpenseRecordedNotification notification, CancellationToken cancellationToken)
    {
        var category = _categoryBudgetRepository.GetById(notification.CategoryBudgetId);
        if (category is null)
            return;

        // Determine which levels are newly crossed (not yet in AlertsPublished)
        var thresholds = new[]
        {
            (Severity: AlertSeverity.Warning,   Threshold: 80m),
            (Severity: AlertSeverity.Critical,  Threshold: 90m),
            (Severity: AlertSeverity.Exhausted, Threshold: 100m)
        };

        foreach (var (severity, threshold) in thresholds)
        {
            bool crossed = category.MonthlyAllowance == 0m
                ? category.AccumulatedSpending > 0m
                : category.PercentageUsed >= threshold;

            if (crossed && !category.AlertsPublished.Contains(severity))
            {
                decimal? overspend = severity == AlertSeverity.Exhausted && category.RemainingBalance < 0m
                    ? Math.Abs(category.RemainingBalance)
                    : null;

                await _publisher.Publish(new BudgetThresholdBreachedNotification(
                    category.Id,
                    notification.BudgetPeriodId,
                    severity,
                    category.AccumulatedSpending,
                    category.MonthlyAllowance,
                    category.PercentageUsed,
                    category.RemainingBalance,
                    overspend), cancellationToken);
            }
        }
    }
}
