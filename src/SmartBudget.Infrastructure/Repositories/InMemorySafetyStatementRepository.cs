using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Infrastructure.Repositories;

public sealed class InMemorySafetyStatementRepository : ISafetyStatementRepository
{
    private readonly Dictionary<Guid, SafetyStatementReport> _store = new();
    private readonly object _lock = new();

    public void Add(SafetyStatementReport report)
    {
        lock (_lock) _store[report.Id] = report;
    }

    public IEnumerable<SafetyStatementReport> GetByPeriodId(Guid periodId)
    {
        lock (_lock) return _store.Values.Where(r => r.BudgetPeriodId == periodId).ToList();
    }
}
