using SmartBudget.Domain.Entities;

namespace SmartBudget.Domain.Interfaces;

public interface IUnresolvedLedgerRepository
{
    void Add(UnresolvedLedgerEntry entry);
    void Update(UnresolvedLedgerEntry entry);
    UnresolvedLedgerEntry? GetById(Guid id);
    IEnumerable<UnresolvedLedgerEntry> GetByPeriodId(Guid periodId);
}
