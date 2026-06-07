using SmartBudget.Domain.Entities;

namespace SmartBudget.Domain.Interfaces;

public interface IBudgetPeriodRepository
{
    void Add(BudgetPeriod period);
    void Update(BudgetPeriod period);
    BudgetPeriod? GetById(Guid id);
    BudgetPeriod? GetByName(string name);
    IEnumerable<BudgetPeriod> GetAll();
}
