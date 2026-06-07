using SmartBudget.Domain.Entities;

namespace SmartBudget.Domain.Interfaces;

public interface IExpenseTransactionRepository
{
    void Add(ExpenseTransaction transaction);
    void Update(ExpenseTransaction transaction);
    ExpenseTransaction? GetById(Guid id);
    IEnumerable<ExpenseTransaction> GetByPeriodId(Guid periodId);
    IEnumerable<ExpenseTransaction> GetByCategoryId(Guid categoryId);
}
