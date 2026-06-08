using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.Statements.Queries;

public sealed record GetMonthlyStatementQuery(Guid PeriodId) : IRequest<GetMonthlyStatementResult>;

public sealed record GetMonthlyStatementResult(bool Success, string? Error, MonthlyStatement? Statement);

public sealed class GetMonthlyStatementQueryHandler : IRequestHandler<GetMonthlyStatementQuery, GetMonthlyStatementResult>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;
    private readonly IExpenseTransactionRepository _transactionRepository;
    private readonly IThresholdAlertRepository _thresholdAlertRepository;
    private readonly IUnresolvedLedgerRepository _unresolvedLedgerRepository;

    public GetMonthlyStatementQueryHandler(
        IBudgetPeriodRepository budgetPeriodRepository,
        ICategoryBudgetRepository categoryBudgetRepository,
        IExpenseTransactionRepository transactionRepository,
        IThresholdAlertRepository thresholdAlertRepository,
        IUnresolvedLedgerRepository unresolvedLedgerRepository)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
        _transactionRepository = transactionRepository;
        _thresholdAlertRepository = thresholdAlertRepository;
        _unresolvedLedgerRepository = unresolvedLedgerRepository;
    }

    public Task<GetMonthlyStatementResult> Handle(GetMonthlyStatementQuery request, CancellationToken cancellationToken)
    {
        var period = _budgetPeriodRepository.GetById(request.PeriodId);
        if (period is null)
            return Task.FromResult(new GetMonthlyStatementResult(false, "Budget period not found.", null));

        // Accepted transactions only (FR-015)
        var accepted = _transactionRepository.GetByPeriodId(request.PeriodId)
            .Where(t => t.Status == TransactionStatus.Accepted || t.Status == TransactionStatus.ManuallyConfirmed)
            .ToList();

        var totalSpending = accepted.Sum(t => t.Amount);
        var categories = _categoryBudgetRepository.GetByPeriodId(request.PeriodId).ToList();

        // Per-category summary rows
        var summaries = categories.Select(cat => new CategorySummaryRow
        {
            CategoryName = cat.Name,
            Allowance = cat.MonthlyAllowance,
            Spent = cat.AccumulatedSpending,
            Remaining = cat.RemainingBalance,
            PercentageUsed = cat.PercentageUsed,
            Status = cat.Status
        }).ToList();

        // Breach events from ThresholdAlert repository
        var breachEvents = _thresholdAlertRepository.GetByPeriodId(request.PeriodId)
            .Select(a =>
            {
                var catName = categories.FirstOrDefault(c => c.Id == a.CategoryBudgetId)?.Name ?? string.Empty;
                return new BreachEvent
                {
                    CategoryName = catName,
                    Severity = a.Severity,
                    TriggeredAt = a.TriggeredAt
                };
            })
            .OrderBy(b => b.TriggeredAt)
            .ToList();

        // Over-budget categories
        var overBudget = categories
            .Where(c => c.AccumulatedSpending > c.MonthlyAllowance)
            .Select(c => c.Name)
            .ToList();

        // Unresolved count
        var unresolvedCount = _unresolvedLedgerRepository.GetByPeriodId(request.PeriodId)
            .Count(e => e.Status == UnresolvedEntryStatus.Unresolved);

        // Insights
        var insights = InsightTemplateEvaluator.Evaluate(categories, accepted.Count > 0);

        // Period status
        var periodStatus = period.Status == BudgetPeriodStatus.Closed
            ? StatementPeriodStatus.Closed
            : StatementPeriodStatus.InProgress;

        var label = $"{period.Name} ({period.StartDate:yyyy-MM-dd} \u2013 {period.EndDate:yyyy-MM-dd})";

        var statement = new MonthlyStatement
        {
            Id = Guid.NewGuid(),
            BudgetPeriodId = period.Id,
            PeriodLabel = label,
            PeriodStatus = periodStatus,
            TotalSpending = totalSpending,
            CategorySummaries = summaries,
            BreachEvents = breachEvents,
            OverBudgetCategories = overBudget,
            Insights = insights,
            UnresolvedLedgerEntryCount = unresolvedCount,
            GeneratedAt = DateTimeOffset.UtcNow
        };

        return Task.FromResult(new GetMonthlyStatementResult(true, null, statement));
    }
}
