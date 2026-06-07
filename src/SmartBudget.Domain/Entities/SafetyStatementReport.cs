using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class SafetyStatementReport
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid BudgetPeriodId { get; init; }
    public string Merchant { get; init; } = string.Empty;
    public decimal OriginalAmount { get; init; }
    public decimal PotentialDuplicateCharge { get; init; }
    public int FlaggedEventCount { get; init; }
    public int DetectionWindowMinutes { get; init; }
    public string Recommendation { get; init; } = "Verify with merchant before accepting";
    public DateTimeOffset GeneratedAt { get; init; }
    public IReadOnlyList<Guid> FlaggedTransactionIds { get; init; } = [];
}
