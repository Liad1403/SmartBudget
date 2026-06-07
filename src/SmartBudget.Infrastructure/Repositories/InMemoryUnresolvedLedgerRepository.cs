using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Infrastructure.Repositories;

public sealed class InMemoryUnresolvedLedgerRepository : IUnresolvedLedgerRepository
{
    private readonly Dictionary<Guid, UnresolvedLedgerEntry> _store = new();
    private readonly object _lock = new();

    public void Add(UnresolvedLedgerEntry entry)
    {
        lock (_lock) _store[entry.Id] = entry;
    }

    public void Update(UnresolvedLedgerEntry entry)
    {
        lock (_lock) _store[entry.Id] = entry;
    }

    public UnresolvedLedgerEntry? GetById(Guid id)
    {
        lock (_lock) return _store.GetValueOrDefault(id);
    }

    public IEnumerable<UnresolvedLedgerEntry> GetByPeriodId(Guid periodId)
    {
        lock (_lock) return _store.Values.Where(e => e.BudgetPeriodId == periodId).ToList();
    }
}
