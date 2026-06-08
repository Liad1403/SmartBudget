using MediatR;

namespace SmartBudget.Application.Transactions.Notifications;

public sealed record SuspiciousDuplicateDetectedNotification(
    string Merchant,
    decimal OriginalAmount,
    IReadOnlyList<Guid> FlaggedTransactionIds,
    int DetectionWindowMinutes,
    Guid BudgetPeriodId) : INotification;
