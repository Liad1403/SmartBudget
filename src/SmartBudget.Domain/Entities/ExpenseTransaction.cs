using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class ExpenseTransaction
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CategoryBudgetId { get; init; }
    public Guid BudgetPeriodId { get; init; }
    public DateTimeOffset Timestamp { get; init; }
    public string Merchant { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public TransactionStatus Status { get; private set; } = TransactionStatus.Accepted;
    public DateTimeOffset? ConfirmedAt { get; private set; }

    public void FlagAsDuplicate() => Status = TransactionStatus.SuspiciousDuplicate;

    public void Confirm(DateTimeOffset confirmedAt)
    {
        Status = TransactionStatus.ManuallyConfirmed;
        ConfirmedAt = confirmedAt;
    }
}
