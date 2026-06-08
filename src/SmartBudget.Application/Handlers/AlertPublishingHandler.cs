using MediatR;
using SmartBudget.Application.Transactions.Notifications;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.Handlers;

/// <summary>
/// Persists a <see cref="ThresholdAlert"/> and updates <see cref="Domain.Entities.CategoryBudget"/>
/// when a threshold breach notification is received (FR-004, FR-005).
/// </summary>
public sealed class AlertPublishingHandler : INotificationHandler<BudgetThresholdBreachedNotification>
{
    private readonly IThresholdAlertRepository _thresholdAlertRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;

    public AlertPublishingHandler(
        IThresholdAlertRepository thresholdAlertRepository,
        ICategoryBudgetRepository categoryBudgetRepository)
    {
        _thresholdAlertRepository = thresholdAlertRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
    }

    public Task Handle(BudgetThresholdBreachedNotification notification, CancellationToken cancellationToken)
    {
        var alert = new ThresholdAlert
        {
            Id = Guid.NewGuid(),
            CategoryBudgetId = notification.CategoryBudgetId,
            BudgetPeriodId = notification.BudgetPeriodId,
            Severity = notification.Severity,
            TotalSpent = notification.TotalSpent,
            Allowance = notification.Allowance,
            PercentageUsed = notification.PercentageUsed,
            Remaining = notification.Remaining,
            OverspendAmount = notification.OverspendAmount,
            TriggeredAt = DateTimeOffset.UtcNow
        };
        _thresholdAlertRepository.Add(alert);

        // Update category: record alert published and refresh status
        var category = _categoryBudgetRepository.GetById(notification.CategoryBudgetId);
        if (category is not null)
        {
            category.RecordAlertPublished(notification.Severity);
            _categoryBudgetRepository.Update(category);
        }

        return Task.CompletedTask;
    }
}
