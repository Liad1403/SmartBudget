using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Infrastructure.Repositories;

public sealed class InMemoryThresholdAlertRepository : IThresholdAlertRepository
{
    private readonly Dictionary<Guid, ThresholdAlert> _store = new();
    private readonly object _lock = new();

    public void Add(ThresholdAlert alert)
    {
        lock (_lock) _store[alert.Id] = alert;
    }

    public IEnumerable<ThresholdAlert> GetByPeriodId(Guid periodId)
    {
        lock (_lock) return _store.Values.Where(a => a.BudgetPeriodId == periodId).ToList();
    }

    public IEnumerable<ThresholdAlert> GetByCategoryId(Guid categoryId)
    {
        lock (_lock) return _store.Values.Where(a => a.CategoryBudgetId == categoryId).ToList();
    }
}
