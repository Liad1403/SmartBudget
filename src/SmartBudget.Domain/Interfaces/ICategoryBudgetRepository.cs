using SmartBudget.Domain.Entities;

namespace SmartBudget.Domain.Interfaces;

public interface ICategoryBudgetRepository
{
    void Add(CategoryBudget category);
    void Update(CategoryBudget category);
    CategoryBudget? GetById(Guid id);
    IEnumerable<CategoryBudget> GetByPeriodId(Guid periodId);
}
