using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class LedgerAnnotation
{
    public DateTimeOffset AnnotatedAt { get; init; }
    public string Note { get; init; } = string.Empty;
    public bool MarkedResolved { get; init; }
}

public sealed class UnresolvedLedgerEntry
{
    private readonly List<LedgerAnnotation> _annotations = new();

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid BudgetPeriodId { get; init; }
    public DateTimeOffset RejectedAt { get; init; }
    public string OriginalEventData { get; init; } = string.Empty;
    public string RejectionReason { get; init; } = string.Empty;
    public UnresolvedEntryStatus Status { get; private set; } = UnresolvedEntryStatus.Unresolved;
    public IReadOnlyList<LedgerAnnotation> Annotations => _annotations.AsReadOnly();

    public void AddAnnotation(LedgerAnnotation annotation)
    {
        _annotations.Add(annotation);
        if (annotation.MarkedResolved)
            Status = UnresolvedEntryStatus.Resolved;
    }
}
