using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Infrastructure.Repositories;

public sealed class InMemoryBudgetPeriodRepository : IBudgetPeriodRepository
{
    private readonly Dictionary<Guid, BudgetPeriod> _store = new();
    private readonly object _lock = new();

    public void Add(BudgetPeriod period)
    {
        lock (_lock) _store[period.Id] = period;
    }

    public void Update(BudgetPeriod period)
    {
        lock (_lock) _store[period.Id] = period;
    }

    public BudgetPeriod? GetById(Guid id)
    {
        lock (_lock) return _store.GetValueOrDefault(id);
    }

    public BudgetPeriod? GetByName(string name)
    {
        lock (_lock) return _store.Values.FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<BudgetPeriod> GetAll()
    {
        lock (_lock) return _store.Values.ToList();
    }
}
