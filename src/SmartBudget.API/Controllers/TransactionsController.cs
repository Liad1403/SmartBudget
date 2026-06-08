using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartBudget.Application.Transactions.Commands;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;

namespace SmartBudget.API.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class TransactionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public TransactionsController(IMediator mediator) => _mediator = mediator;

    // POST /api/v1/budget-periods/{periodId}/transactions
    [HttpPost("budget-periods/{periodId:guid}/transactions")]
    public async Task<IActionResult> RecordExpense(Guid periodId, [FromBody] RecordExpenseRequest request)
    {
        var command = new RecordExpenseCommand(
            periodId,
            request.Timestamp,
            request.Merchant,
            request.Category,
            request.Amount);

        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return result.StatusCode switch
            {
                404 => NotFound(new { error = result.Error }),
                422 => UnprocessableEntity(new { error = result.Error }),
                _ => BadRequest(new { error = result.Error })
            };
        }

        return Ok(MapToResponse(result));
    }

    // POST /api/v1/transactions/{transactionId}/confirm
    [HttpPost("transactions/{transactionId:guid}/confirm")]
    public async Task<IActionResult> ConfirmDuplicate(Guid transactionId)
    {
        var result = await _mediator.Send(new ConfirmDuplicateCommand(transactionId));

        if (!result.Success)
        {
            return result.StatusCode switch
            {
                404 => NotFound(new { error = result.Error }),
                422 => UnprocessableEntity(new { error = result.Error }),
                _ => BadRequest(new { error = result.Error })
            };
        }

        return Ok(MapToResponse(result));
    }

    private static RecordExpenseResponse MapToResponse(RecordExpenseResult result)
    {
        var transaction = result.Transaction!;
        var category = result.UpdatedCategory;

        UpdatedBalanceDto? balance = category is null ? null : new UpdatedBalanceDto(
            category.Name,
            category.AccumulatedSpending.ToString("F2"),
            category.RemainingBalance.ToString("F2"),
            category.PercentageUsed.ToString("F1"),
            category.Status.ToString());

        var alerts = result.AlertsPublished.Select(a => new AlertPublishedDto(
            a.Severity.ToString(),
            category?.Name ?? string.Empty,
            a.TotalSpent.ToString("F2"),
            a.Allowance.ToString("F2"),
            a.PercentageUsed.ToString("F1"),
            a.Remaining.ToString("F2"))).ToList();

        return new RecordExpenseResponse(
            transaction.Id,
            transaction.Status.ToString(),
            category?.Name ?? string.Empty,
            transaction.Amount.ToString("F2"),
            balance,
            alerts);
    }
}

// Request / Response DTOs
public sealed record RecordExpenseRequest(
    DateTimeOffset Timestamp,
    string? Merchant,
    string? Category,
    decimal? Amount);

public sealed record RecordExpenseResponse(
    Guid TransactionId,
    string Status,
    string Category,
    string Amount,
    UpdatedBalanceDto? UpdatedBalance,
    List<AlertPublishedDto> AlertsPublished);

public sealed record UpdatedBalanceDto(
    string CategoryName,
    string AccumulatedSpending,
    string RemainingBalance,
    string PercentageUsed,
    string CategoryStatus);

public sealed record AlertPublishedDto(
    string Severity,
    string Category,
    string TotalSpent,
    string Allowance,
    string PercentageUsed,
    string Remaining);
