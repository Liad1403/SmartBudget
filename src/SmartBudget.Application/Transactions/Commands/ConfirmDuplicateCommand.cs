using MediatR;
using SmartBudget.Application.Transactions.Notifications;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.Transactions.Commands;

public sealed record ConfirmDuplicateCommand(Guid TransactionId) : IRequest<RecordExpenseResult>;

public sealed class ConfirmDuplicateCommandHandler : IRequestHandler<ConfirmDuplicateCommand, RecordExpenseResult>
{
    private readonly IExpenseTransactionRepository _transactionRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;
    private readonly IThresholdAlertRepository _thresholdAlertRepository;
    private readonly IPublisher _publisher;

    public ConfirmDuplicateCommandHandler(
        IExpenseTransactionRepository transactionRepository,
        ICategoryBudgetRepository categoryBudgetRepository,
        IThresholdAlertRepository thresholdAlertRepository,
        IPublisher publisher)
    {
        _transactionRepository = transactionRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
        _thresholdAlertRepository = thresholdAlertRepository;
        _publisher = publisher;
    }

    public async Task<RecordExpenseResult> Handle(ConfirmDuplicateCommand request, CancellationToken cancellationToken)
    {
        var transaction = _transactionRepository.GetById(request.TransactionId);
        if (transaction is null)
            return new RecordExpenseResult(false, "Transaction not found.", 404, null, null, []);

        if (transaction.Status != TransactionStatus.SuspiciousDuplicate)
            return new RecordExpenseResult(false, "Only SuspiciousDuplicate transactions can be confirmed.", 422, null, null, []);

        // FR-012: confirm and apply to ledger
        transaction.Confirm(DateTimeOffset.UtcNow);
        _transactionRepository.Update(transaction);

        var category = _categoryBudgetRepository.GetById(transaction.CategoryBudgetId);
        if (category is null)
            return new RecordExpenseResult(false, "Category not found.", 422, null, null, []);

        category.ApplyExpense(transaction.Amount);
        _categoryBudgetRepository.Update(category);

        // Snapshot existing alert IDs before publishing
        var existingAlertIds = _thresholdAlertRepository
            .GetByCategoryId(category.Id)
            .Select(a => a.Id)
            .ToHashSet();

        // Publish same notification as a fresh expense — triggers full threshold evaluation
        await _publisher.Publish(
            new ExpenseRecordedNotification(transaction.Id, transaction.BudgetPeriodId, category.Id),
            cancellationToken);

        var newAlerts = _thresholdAlertRepository
            .GetByCategoryId(category.Id)
            .Where(a => !existingAlertIds.Contains(a.Id))
            .ToList();

        return new RecordExpenseResult(true, null, 200, transaction, category, newAlerts);
    }
}
