using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartBudget.Application.BudgetPeriods.Commands;
using SmartBudget.Application.BudgetPeriods.Queries;
using SmartBudget.Domain.Entities;

namespace SmartBudget.API.Controllers;

[ApiController]
[Route("api/v1/budget-periods")]
public sealed class BudgetPeriodsController : ControllerBase
{
    private readonly IMediator _mediator;

    public BudgetPeriodsController(IMediator mediator) => _mediator = mediator;

    // GET /api/v1/budget-periods
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var periods = await _mediator.Send(new GetAllBudgetPeriodsQuery());
        return Ok(periods.Select(MapPeriodToResponse).ToList());
    }

    // POST /api/v1/budget-periods
    [HttpPost]
    public async Task<IActionResult> CreateBudgetPeriod([FromBody] CreateBudgetPeriodRequest request)
    {
        var categories = request.Categories
            .Select(c => new CreateBudgetPeriodCategoryDto(c.Name, c.MonthlyAllowance))
            .ToList();

        var command = new CreateBudgetPeriodCommand(
            request.Name,
            request.StartDate,
            request.EndDate,
            request.DuplicateDetectionWindowMinutes,
            categories);

        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return result.Error switch
            {
                "Budget Period already exists for this name." => Conflict(new { error = result.Error }),
                _ => BadRequest(new { error = result.Error })
            };
        }

        return CreatedAtAction(nameof(CreateBudgetPeriod), MapPeriodToResponse(result.Period!));
    }

    // POST /api/v1/budget-periods/{periodId}/categories
    [HttpPost("{periodId:guid}/categories")]
    public async Task<IActionResult> AddCategory(Guid periodId, [FromBody] AddCategoryRequest request)
    {
        var command = new AddCategoryBudgetCommand(periodId, request.Name, request.MonthlyAllowance);
        var result = await _mediator.Send(command);

        if (!result.Success)
        {
            return result.StatusCode switch
            {
                404 => NotFound(new { error = result.Error }),
                409 => Conflict(new { error = result.Error }),
                422 => UnprocessableEntity(new { error = result.Error }),
                _ => BadRequest(new { error = result.Error })
            };
        }

        return StatusCode(201, MapCategoryToResponse(result.Category!));
    }

    // GET /api/v1/budget-periods/{periodId}/summary
    [HttpGet("{periodId:guid}/summary")]
    public async Task<IActionResult> GetSummary(Guid periodId)
    {
        var result = await _mediator.Send(new GetBudgetSummaryQuery(periodId));

        if (!result.Success)
            return NotFound(new { error = result.Error });

        var period = result.Period!;
        var categories = result.Categories!;

        return Ok(new BudgetSummaryResponse(
            period.Id,
            period.Name,
            period.Status.ToString(),
            categories.Select(c => new BudgetSummaryCategory(
                c.Name,
                c.MonthlyAllowance.ToString("F2"),
                c.AccumulatedSpending.ToString("F2"),
                c.RemainingBalance.ToString("F2"),
                c.PercentageUsed.ToString("F1"),
                c.Status.ToString())).ToList()));
    }

    private static BudgetPeriodResponse MapPeriodToResponse(BudgetPeriod period) =>
        new(
            period.Id,
            period.Name,
            period.StartDate,
            period.EndDate,
            period.Status.ToString(),
            period.DuplicateDetectionWindowMinutes,
            period.Categories.Select(MapCategoryToResponse).ToList());

    private static CategoryBudgetResponse MapCategoryToResponse(Domain.Entities.CategoryBudget cat) =>
        new(
            cat.Id,
            cat.Name,
            cat.MonthlyAllowance.ToString("F2"),
            cat.AccumulatedSpending.ToString("F2"),
            cat.RemainingBalance.ToString("F2"),
            cat.PercentageUsed.ToString("F1"),
            cat.Status.ToString());
}

// Request DTOs
public sealed record CreateBudgetPeriodRequest(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    int DuplicateDetectionWindowMinutes,
    List<CategoryRequestDto> Categories);

public sealed record CategoryRequestDto(string Name, decimal MonthlyAllowance);

public sealed record AddCategoryRequest(string Name, decimal MonthlyAllowance);

// Response DTOs
public sealed record BudgetPeriodResponse(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    int DuplicateDetectionWindowMinutes,
    List<CategoryBudgetResponse> Categories);

public sealed record CategoryBudgetResponse(
    Guid Id,
    string Name,
    string MonthlyAllowance,
    string AccumulatedSpending,
    string RemainingBalance,
    string PercentageUsed,
    string Status);

public sealed record BudgetSummaryResponse(
    Guid PeriodId,
    string PeriodName,
    string PeriodStatus,
    List<BudgetSummaryCategory> Categories);

public sealed record BudgetSummaryCategory(
    string Name,
    string Allowance,
    string Spent,
    string Remaining,
    string PercentageUsed,
    string Status);
