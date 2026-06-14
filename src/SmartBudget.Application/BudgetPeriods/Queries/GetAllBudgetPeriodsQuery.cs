using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.BudgetPeriods.Queries;

public sealed record GetAllBudgetPeriodsQuery : IRequest<IReadOnlyList<BudgetPeriod>>;

public sealed class GetAllBudgetPeriodsQueryHandler : IRequestHandler<GetAllBudgetPeriodsQuery, IReadOnlyList<BudgetPeriod>>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;

    public GetAllBudgetPeriodsQueryHandler(IBudgetPeriodRepository budgetPeriodRepository)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
    }

    public Task<IReadOnlyList<BudgetPeriod>> Handle(GetAllBudgetPeriodsQuery request, CancellationToken cancellationToken)
    {
        var periods = _budgetPeriodRepository.GetAll().ToList();
        return Task.FromResult<IReadOnlyList<BudgetPeriod>>(periods);
    }
}
