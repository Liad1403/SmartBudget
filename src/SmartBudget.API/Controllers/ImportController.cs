using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartBudget.Application.Transactions.Commands;

namespace SmartBudget.API.Controllers;

[ApiController]
[Route("api/v1/budget-periods")]
public sealed class ImportController : ControllerBase
{
    private readonly IMediator _mediator;

    public ImportController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// POST /api/v1/budget-periods/{periodId}/import
    ///
    /// Accepts a CSV body (Content-Type: text/csv or text/plain) OR a multipart file upload.
    ///
    /// CSV format:
    ///   timestamp,merchant,category,amount
    ///   2026-06-07T10:00:00Z,Walmart,Groceries,85.50
    /// </summary>
    [HttpPost("{periodId:guid}/import")]
    [Consumes("text/csv", "text/plain", "multipart/form-data", "application/octet-stream")]
    public async Task<IActionResult> ImportTransactions(Guid periodId)
    {
        string csvContent;

        if (Request.HasFormContentType && Request.Form.Files.Count > 0)
        {
            using var reader = new StreamReader(Request.Form.Files[0].OpenReadStream());
            csvContent = await reader.ReadToEndAsync();
        }
        else
        {
            using var reader = new StreamReader(Request.Body);
            csvContent = await reader.ReadToEndAsync();
        }

        if (string.IsNullOrWhiteSpace(csvContent))
            return BadRequest(new { error = "CSV content is empty." });

        var result = await _mediator.Send(new ImportTransactionsCommand(periodId, csvContent));
        return Ok(result);
    }
}
