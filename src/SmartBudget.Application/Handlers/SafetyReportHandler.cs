using MediatR;
using SmartBudget.Application.Transactions.Notifications;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.Handlers;

/// <summary>
/// Handles <see cref="SuspiciousDuplicateDetectedNotification"/> by persisting a
/// <see cref="SafetyStatementReport"/> with the computed potential duplicate charge (FR-011).
/// </summary>
public sealed class SafetyReportHandler : INotificationHandler<SuspiciousDuplicateDetectedNotification>
{
    private readonly ISafetyStatementRepository _safetyStatementRepository;

    public SafetyReportHandler(ISafetyStatementRepository safetyStatementRepository)
    {
        _safetyStatementRepository = safetyStatementRepository;
    }

    public Task Handle(SuspiciousDuplicateDetectedNotification notification, CancellationToken cancellationToken)
    {
        // PotentialDuplicateCharge = the total amount that could be wrongly charged
        // (number of flagged duplicates × amount, excluding the original accepted one)
        var flaggedCount = notification.FlaggedTransactionIds.Count - 1; // minus the accepted original
        var potentialCharge = Math.Max(flaggedCount, 1) * notification.OriginalAmount;

        var report = new SafetyStatementReport
        {
            Id = Guid.NewGuid(),
            BudgetPeriodId = notification.BudgetPeriodId,
            Merchant = notification.Merchant,
            OriginalAmount = notification.OriginalAmount,
            PotentialDuplicateCharge = potentialCharge,
            FlaggedEventCount = notification.FlaggedTransactionIds.Count,
            DetectionWindowMinutes = notification.DetectionWindowMinutes,
            FlaggedTransactionIds = notification.FlaggedTransactionIds,
            GeneratedAt = DateTimeOffset.UtcNow
        };

        _safetyStatementRepository.Add(report);
        return Task.CompletedTask;
    }
}
