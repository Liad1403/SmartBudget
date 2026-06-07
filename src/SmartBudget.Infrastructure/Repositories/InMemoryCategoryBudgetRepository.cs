using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Infrastructure.Repositories;

public sealed class InMemoryCategoryBudgetRepository : ICategoryBudgetRepository
{
    private readonly Dictionary<Guid, CategoryBudget> _store = new();
    private readonly object _lock = new();

    public void Add(CategoryBudget category)
    {
        lock (_lock) _store[category.Id] = category;
    }

    public void Update(CategoryBudget category)
    {
        lock (_lock) _store[category.Id] = category;
    }

    public CategoryBudget? GetById(Guid id)
    {
        lock (_lock) return _store.GetValueOrDefault(id);
    }

    public IEnumerable<CategoryBudget> GetByPeriodId(Guid periodId)
    {
        lock (_lock) return _store.Values.Where(c => c.BudgetPeriodId == periodId).ToList();
    }
}
