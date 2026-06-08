using MediatR;

namespace SmartBudget.Application.Transactions.Notifications;

public sealed record ExpenseRecordedNotification(
    Guid TransactionId,
    Guid BudgetPeriodId,
    Guid CategoryBudgetId) : INotification;
