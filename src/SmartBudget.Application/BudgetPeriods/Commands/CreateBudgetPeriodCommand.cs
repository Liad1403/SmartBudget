using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.BudgetPeriods.Commands;

public sealed record CreateBudgetPeriodCategoryDto(string Name, decimal MonthlyAllowance);

public sealed record CreateBudgetPeriodCommand(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    int DuplicateDetectionWindowMinutes,
    IReadOnlyList<CreateBudgetPeriodCategoryDto> Categories) : IRequest<CreateBudgetPeriodResult>;

public sealed record CreateBudgetPeriodResult(bool Success, string? Error, BudgetPeriod? Period);

public sealed class CreateBudgetPeriodCommandHandler : IRequestHandler<CreateBudgetPeriodCommand, CreateBudgetPeriodResult>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;

    public CreateBudgetPeriodCommandHandler(
        IBudgetPeriodRepository budgetPeriodRepository,
        ICategoryBudgetRepository categoryBudgetRepository)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
    }

    public Task<CreateBudgetPeriodResult> Handle(CreateBudgetPeriodCommand request, CancellationToken cancellationToken)
    {
        // FR-019: unique name
        if (_budgetPeriodRepository.GetByName(request.Name) is not null)
            return Task.FromResult(new CreateBudgetPeriodResult(false, "Budget Period already exists for this name.", null));

        // FR-021: non-negative allowances
        if (request.Categories.Any(c => c.MonthlyAllowance < 0m))
            return Task.FromResult(new CreateBudgetPeriodResult(false, "Allowance must be a non-negative value.", null));

        // FR-018: unique category names within period
        var names = request.Categories.Select(c => c.Name).ToList();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
            return Task.FromResult(new CreateBudgetPeriodResult(false, "Category name already exists for this period.", null));

        // FR-022: persist with all categories initialised at $0.00 / OnTrack
        var period = new BudgetPeriod
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            DuplicateDetectionWindowMinutes = request.DuplicateDetectionWindowMinutes
        };

        foreach (var dto in request.Categories)
        {
            var category = new CategoryBudget
            {
                Id = Guid.NewGuid(),
                BudgetPeriodId = period.Id,
                Name = dto.Name,
                MonthlyAllowance = dto.MonthlyAllowance
            };
            period.AddCategory(category);
            _categoryBudgetRepository.Add(category);
        }

        _budgetPeriodRepository.Add(period);

        return Task.FromResult(new CreateBudgetPeriodResult(true, null, period));
    }
}
