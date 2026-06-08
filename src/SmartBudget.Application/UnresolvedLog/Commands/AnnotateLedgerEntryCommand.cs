using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.UnresolvedLog.Commands;

public sealed record AnnotateLedgerEntryCommand(
    Guid EntryId,
    string Note,
    bool MarkResolved) : IRequest<AnnotateLedgerEntryResult>;

public sealed record AnnotateLedgerEntryResult(bool Success, string? Error, int StatusCode, UnresolvedLedgerEntry? Entry);

public sealed class AnnotateLedgerEntryCommandHandler : IRequestHandler<AnnotateLedgerEntryCommand, AnnotateLedgerEntryResult>
{
    private readonly IUnresolvedLedgerRepository _unresolvedLedgerRepository;

    public AnnotateLedgerEntryCommandHandler(IUnresolvedLedgerRepository unresolvedLedgerRepository)
    {
        _unresolvedLedgerRepository = unresolvedLedgerRepository;
    }

    public Task<AnnotateLedgerEntryResult> Handle(AnnotateLedgerEntryCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Note))
            return Task.FromResult(new AnnotateLedgerEntryResult(false, "Annotation note must not be empty.", 400, null));

        var entry = _unresolvedLedgerRepository.GetById(request.EntryId);
        if (entry is null)
            return Task.FromResult(new AnnotateLedgerEntryResult(false, "Unresolved log entry not found.", 404, null));

        // FR-023: append annotation without modifying original data
        var annotation = new LedgerAnnotation
        {
            AnnotatedAt = DateTimeOffset.UtcNow,
            Note = request.Note,
            MarkedResolved = request.MarkResolved
        };
        entry.AddAnnotation(annotation);
        _unresolvedLedgerRepository.Update(entry);

        return Task.FromResult(new AnnotateLedgerEntryResult(true, null, 200, entry));
    }
}
