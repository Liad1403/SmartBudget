using SmartBudget.Domain.Entities;

namespace SmartBudget.Domain.Interfaces;

public interface IThresholdAlertRepository
{
    void Add(ThresholdAlert alert);
    IEnumerable<ThresholdAlert> GetByPeriodId(Guid periodId);
    IEnumerable<ThresholdAlert> GetByCategoryId(Guid categoryId);
}
