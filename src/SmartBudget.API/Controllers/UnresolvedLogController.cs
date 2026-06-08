using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartBudget.Application.UnresolvedLog.Commands;
using SmartBudget.Application.UnresolvedLog.Queries;
using SmartBudget.Domain.Entities;

namespace SmartBudget.API.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class UnresolvedLogController : ControllerBase
{
    private readonly IMediator _mediator;

    public UnresolvedLogController(IMediator mediator) => _mediator = mediator;

    // GET /api/v1/budget-periods/{periodId}/unresolved-log
    [HttpGet("budget-periods/{periodId:guid}/unresolved-log")]
    public async Task<IActionResult> GetUnresolvedLog(Guid periodId, [FromQuery] string filter = "all")
    {
        var result = await _mediator.Send(new GetUnresolvedLogQuery(periodId, filter));

        if (!result.Success)
            return NotFound(new { error = result.Error });

        var entries = result.Entries!.Select(MapEntryToResponse).ToList();
        return Ok(new { periodId, totalCount = entries.Count, entries });
    }

    // POST /api/v1/unresolved-log/{entryId}/annotate
    [HttpPost("unresolved-log/{entryId:guid}/annotate")]
    public async Task<IActionResult> Annotate(Guid entryId, [FromBody] AnnotateRequest request)
    {
        var command = new AnnotateLedgerEntryCommand(entryId, request.Note ?? string.Empty, request.MarkResolved);
        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return result.StatusCode switch
            {
                404 => NotFound(new { error = result.Error }),
                _ => BadRequest(new { error = result.Error })
            };
        }

        return Ok(MapEntryToResponse(result.Entry!));
    }

    private static UnresolvedEntryResponse MapEntryToResponse(UnresolvedLedgerEntry entry) =>
        new(entry.Id,
            entry.RejectedAt,
            entry.OriginalEventData,
            entry.RejectionReason,
            entry.Status.ToString(),
            entry.Annotations.Select(a => new AnnotationResponse(a.AnnotatedAt, a.Note, a.MarkedResolved)).ToList());
}

// DTOs
public sealed record AnnotateRequest(string? Note, bool MarkResolved);

public sealed record UnresolvedEntryResponse(
    Guid Id,
    DateTimeOffset RejectedAt,
    string OriginalEventData,
    string RejectionReason,
    string Status,
    List<AnnotationResponse> Annotations);

public sealed record AnnotationResponse(DateTimeOffset AnnotatedAt, string Note, bool MarkedResolved);
