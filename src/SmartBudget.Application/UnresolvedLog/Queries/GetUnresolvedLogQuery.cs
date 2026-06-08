using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.UnresolvedLog.Queries;

public sealed record GetUnresolvedLogQuery(
    Guid PeriodId,
    string Filter = "all") : IRequest<GetUnresolvedLogResult>;

public sealed record GetUnresolvedLogResult(bool Success, string? Error, IReadOnlyList<UnresolvedLedgerEntry>? Entries);

public sealed class GetUnresolvedLogQueryHandler : IRequestHandler<GetUnresolvedLogQuery, GetUnresolvedLogResult>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;
    private readonly IUnresolvedLedgerRepository _unresolvedLedgerRepository;

    public GetUnresolvedLogQueryHandler(
        IBudgetPeriodRepository budgetPeriodRepository,
        IUnresolvedLedgerRepository unresolvedLedgerRepository)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
        _unresolvedLedgerRepository = unresolvedLedgerRepository;
    }

    public Task<GetUnresolvedLogResult> Handle(GetUnresolvedLogQuery request, CancellationToken cancellationToken)
    {
        if (_budgetPeriodRepository.GetById(request.PeriodId) is null)
            return Task.FromResult(new GetUnresolvedLogResult(false, "Budget period not found.", null));

        var entries = _unresolvedLedgerRepository.GetByPeriodId(request.PeriodId);

        // FR-017: filter support
        if (string.Equals(request.Filter, "unresolved", StringComparison.OrdinalIgnoreCase))
            entries = entries.Where(e => e.Status == UnresolvedEntryStatus.Unresolved);

        return Task.FromResult(new GetUnresolvedLogResult(true, null, entries.ToList()));
    }
}
