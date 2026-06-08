using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.BudgetPeriods.Queries;

public sealed record GetBudgetSummaryQuery(Guid PeriodId) : IRequest<GetBudgetSummaryResult>;

public sealed record GetBudgetSummaryResult(bool Success, string? Error, BudgetPeriod? Period, IReadOnlyList<CategoryBudget>? Categories);

public sealed class GetBudgetSummaryQueryHandler : IRequestHandler<GetBudgetSummaryQuery, GetBudgetSummaryResult>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;

    public GetBudgetSummaryQueryHandler(
        IBudgetPeriodRepository budgetPeriodRepository,
        ICategoryBudgetRepository categoryBudgetRepository)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
    }

    public Task<GetBudgetSummaryResult> Handle(GetBudgetSummaryQuery request, CancellationToken cancellationToken)
    {
        var period = _budgetPeriodRepository.GetById(request.PeriodId);
        if (period is null)
            return Task.FromResult(new GetBudgetSummaryResult(false, "Budget period not found.", null, null));

        // FR-013, FR-014: read-only — no writes
        var categories = _categoryBudgetRepository.GetByPeriodId(request.PeriodId).ToList();

        return Task.FromResult(new GetBudgetSummaryResult(true, null, period, categories));
    }
}
