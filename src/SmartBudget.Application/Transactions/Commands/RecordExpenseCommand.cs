using System.Text.Json;
using MediatR;
using SmartBudget.Application.Transactions.Notifications;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.Transactions.Commands;

public sealed record RecordExpenseCommand(
    Guid PeriodId,
    DateTimeOffset Timestamp,
    string? Merchant,
    string? Category,
    decimal? Amount) : IRequest<RecordExpenseResult>;

public sealed record RecordExpenseResult(
    bool Success,
    string? Error,
    int StatusCode,
    ExpenseTransaction? Transaction,
    CategoryBudget? UpdatedCategory,
    IReadOnlyList<ThresholdAlert> AlertsPublished);

public sealed class RecordExpenseCommandHandler : IRequestHandler<RecordExpenseCommand, RecordExpenseResult>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;
    private readonly IExpenseTransactionRepository _transactionRepository;
    private readonly IUnresolvedLedgerRepository _unresolvedLedgerRepository;
    private readonly IThresholdAlertRepository _thresholdAlertRepository;
    private readonly IPublisher _publisher;

    public RecordExpenseCommandHandler(
        IBudgetPeriodRepository budgetPeriodRepository,
        ICategoryBudgetRepository categoryBudgetRepository,
        IExpenseTransactionRepository transactionRepository,
        IUnresolvedLedgerRepository unresolvedLedgerRepository,
        IThresholdAlertRepository thresholdAlertRepository,
        IPublisher publisher)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
        _transactionRepository = transactionRepository;
        _unresolvedLedgerRepository = unresolvedLedgerRepository;
        _thresholdAlertRepository = thresholdAlertRepository;
        _publisher = publisher;
    }

    public async Task<RecordExpenseResult> Handle(RecordExpenseCommand request, CancellationToken cancellationToken)
    {
        var originalData = JsonSerializer.Serialize(new
        {
            timestamp = request.Timestamp,
            merchant = request.Merchant,
            category = request.Category,
            amount = request.Amount
        });

        // FR-007: required fields
        if (string.IsNullOrWhiteSpace(request.Merchant) || string.IsNullOrWhiteSpace(request.Category) || request.Amount is null)
        {
            return await RejectAsync(request.PeriodId, originalData, "Missing transactional value.",
                400, cancellationToken);
        }

        // FR-008: amount must be > 0
        if (request.Amount.Value == 0m)
        {
            return await RejectAsync(request.PeriodId, originalData, "Zero-value transaction not permitted.",
                400, cancellationToken);
        }

        // FR-009: negative amount without reversal reference
        if (request.Amount.Value < 0m)
        {
            return await RejectAsync(request.PeriodId, originalData,
                "Negative amount without reversal reference — manual review required.",
                400, cancellationToken);
        }

        // FR-016: timestamp within 7-day forward tolerance
        if (request.Timestamp > DateTimeOffset.UtcNow.AddDays(7))
        {
            return await RejectAsync(request.PeriodId, originalData,
                "Future-dated anomaly — timestamp exceeds 7-day forward tolerance.",
                400, cancellationToken);
        }

        // Period must exist
        var period = _budgetPeriodRepository.GetById(request.PeriodId);
        if (period is null)
            return new RecordExpenseResult(false, "Budget period not found.", 404, null, null, []);

        // Category must exist in period
        var category = _categoryBudgetRepository.GetByPeriodId(request.PeriodId)
            .FirstOrDefault(c => string.Equals(c.Name, request.Category, StringComparison.OrdinalIgnoreCase));
        if (category is null)
        {
            return await RejectAsync(request.PeriodId, originalData,
                "Missing category — manual assignment required.",
                422, cancellationToken);
        }

        // Duplicate detection (FR-010): check for same merchant + amount within detection window
        var windowStart = request.Timestamp.AddMinutes(-period.DuplicateDetectionWindowMinutes);
        var recentDuplicates = _transactionRepository.GetByPeriodId(request.PeriodId)
            .Where(t => t.Status == TransactionStatus.Accepted
                     && string.Equals(t.Merchant, request.Merchant, StringComparison.OrdinalIgnoreCase)
                     && t.Amount == request.Amount.Value
                     && t.Timestamp >= windowStart
                     && t.Timestamp <= request.Timestamp)
            .ToList();

        if (recentDuplicates.Count > 0)
        {
            var flagged = new ExpenseTransaction
            {
                Id = Guid.NewGuid(),
                CategoryBudgetId = category.Id,
                BudgetPeriodId = request.PeriodId,
                Timestamp = request.Timestamp,
                Merchant = request.Merchant,
                Amount = request.Amount.Value
            };
            flagged.FlagAsDuplicate();
            _transactionRepository.Add(flagged);

            var flaggedIds = recentDuplicates.Select(t => t.Id).Concat([flagged.Id]).ToList();
            await _publisher.Publish(new SuspiciousDuplicateDetectedNotification(
                request.Merchant,
                request.Amount.Value,
                flaggedIds,
                period.DuplicateDetectionWindowMinutes,
                request.PeriodId), cancellationToken);

            return new RecordExpenseResult(true, null, 200, flagged, category, []);
        }

        // FR-001, FR-006: accept transaction and update ledger
        category.ApplyExpense(request.Amount.Value);
        _categoryBudgetRepository.Update(category);

        var transaction = new ExpenseTransaction
        {
            Id = Guid.NewGuid(),
            CategoryBudgetId = category.Id,
            BudgetPeriodId = request.PeriodId,
            Timestamp = request.Timestamp,
            Merchant = request.Merchant,
            Amount = request.Amount.Value
        };
        _transactionRepository.Add(transaction);

        // Snapshot existing alert IDs before publishing notification
        var existingAlertIds = _thresholdAlertRepository
            .GetByCategoryId(category.Id)
            .Select(a => a.Id)
            .ToHashSet();

        await _publisher.Publish(
            new ExpenseRecordedNotification(transaction.Id, request.PeriodId, category.Id),
            cancellationToken);

        // Collect newly published alerts
        var newAlerts = _thresholdAlertRepository
            .GetByCategoryId(category.Id)
            .Where(a => !existingAlertIds.Contains(a.Id))
            .ToList();

        return new RecordExpenseResult(true, null, 200, transaction, category, newAlerts);
    }

    private async Task<RecordExpenseResult> RejectAsync(
        Guid periodId,
        string originalData,
        string reason,
        int statusCode,
        CancellationToken cancellationToken)
    {
        var entry = new UnresolvedLedgerEntry
        {
            Id = Guid.NewGuid(),
            BudgetPeriodId = periodId,
            RejectedAt = DateTimeOffset.UtcNow,
            OriginalEventData = originalData,
            RejectionReason = reason
        };
        _unresolvedLedgerRepository.Add(entry);

        return new RecordExpenseResult(false, reason, statusCode, null, null, []);
    }
}
