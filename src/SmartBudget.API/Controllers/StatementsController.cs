using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartBudget.Application.Statements.Queries;
using SmartBudget.Domain.Entities;

namespace SmartBudget.API.Controllers;

[ApiController]
[Route("api/v1/budget-periods")]
public sealed class StatementsController : ControllerBase
{
    private readonly IMediator _mediator;

    public StatementsController(IMediator mediator) => _mediator = mediator;

    // GET /api/v1/budget-periods/{periodId}/statement
    [HttpGet("{periodId:guid}/statement")]
    public async Task<IActionResult> GetStatement(Guid periodId)
    {
        var result = await _mediator.Send(new GetMonthlyStatementQuery(periodId));

        if (!result.Success)
            return NotFound(new { error = result.Error });

        return Ok(MapToResponse(result.Statement!));
    }

    private static MonthlyStatementResponse MapToResponse(MonthlyStatement s) =>
        new(
            s.BudgetPeriodId,
            s.PeriodLabel,
            s.PeriodStatus.ToString(),
            s.TotalSpending.ToString("F2"),
            s.CategorySummaries.Select(c => new CategorySummaryDto(
                c.CategoryName,
                c.Allowance.ToString("F2"),
                c.Spent.ToString("F2"),
                c.Remaining.ToString("F2"),
                c.PercentageUsed.ToString("F1"),
                c.Status.ToString())).ToList(),
            s.BreachEvents.Select(b => new BreachEventDto(
                b.CategoryName,
                b.Severity.ToString(),
                b.TriggeredAt)).ToList(),
            s.OverBudgetCategories.ToList(),
            s.Insights.ToList(),
            s.UnresolvedLedgerEntryCount,
            s.GeneratedAt);
}

// Response DTOs
public sealed record MonthlyStatementResponse(
    Guid PeriodId,
    string PeriodLabel,
    string PeriodStatus,
    string TotalSpending,
    List<CategorySummaryDto> CategorySummaries,
    List<BreachEventDto> BreachEvents,
    List<string> OverBudgetCategories,
    List<string> Insights,
    int UnresolvedLedgerEntryCount,
    DateTimeOffset GeneratedAt);

public sealed record CategorySummaryDto(
    string CategoryName,
    string Allowance,
    string Spent,
    string Remaining,
    string PercentageUsed,
    string Status);

public sealed record BreachEventDto(
    string CategoryName,
    string Severity,
    DateTimeOffset TriggeredAt);
