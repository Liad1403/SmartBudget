using SmartBudget.Domain.Entities;

namespace SmartBudget.Domain.Interfaces;

public interface ISafetyStatementRepository
{
    void Add(SafetyStatementReport report);
    IEnumerable<SafetyStatementReport> GetByPeriodId(Guid periodId);
}
