using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Infrastructure.Repositories;

public sealed class InMemoryExpenseTransactionRepository : IExpenseTransactionRepository
{
    private readonly Dictionary<Guid, ExpenseTransaction> _store = new();
    private readonly object _lock = new();

    public void Add(ExpenseTransaction transaction)
    {
        lock (_lock) _store[transaction.Id] = transaction;
    }

    public void Update(ExpenseTransaction transaction)
    {
        lock (_lock) _store[transaction.Id] = transaction;
    }

    public ExpenseTransaction? GetById(Guid id)
    {
        lock (_lock) return _store.GetValueOrDefault(id);
    }

    public IEnumerable<ExpenseTransaction> GetByPeriodId(Guid periodId)
    {
        lock (_lock) return _store.Values.Where(t => t.BudgetPeriodId == periodId).ToList();
    }

    public IEnumerable<ExpenseTransaction> GetByCategoryId(Guid categoryId)
    {
        lock (_lock) return _store.Values.Where(t => t.CategoryBudgetId == categoryId).ToList();
    }
}
