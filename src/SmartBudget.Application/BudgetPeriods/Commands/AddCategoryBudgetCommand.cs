using MediatR;
using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;
using SmartBudget.Domain.Interfaces;

namespace SmartBudget.Application.BudgetPeriods.Commands;

public sealed record AddCategoryBudgetCommand(
    Guid PeriodId,
    string Name,
    decimal MonthlyAllowance) : IRequest<AddCategoryBudgetResult>;

public sealed record AddCategoryBudgetResult(bool Success, string? Error, int StatusCode, CategoryBudget? Category);

public sealed class AddCategoryBudgetCommandHandler : IRequestHandler<AddCategoryBudgetCommand, AddCategoryBudgetResult>
{
    private readonly IBudgetPeriodRepository _budgetPeriodRepository;
    private readonly ICategoryBudgetRepository _categoryBudgetRepository;

    public AddCategoryBudgetCommandHandler(
        IBudgetPeriodRepository budgetPeriodRepository,
        ICategoryBudgetRepository categoryBudgetRepository)
    {
        _budgetPeriodRepository = budgetPeriodRepository;
        _categoryBudgetRepository = categoryBudgetRepository;
    }

    public Task<AddCategoryBudgetResult> Handle(AddCategoryBudgetCommand request, CancellationToken cancellationToken)
    {
        var period = _budgetPeriodRepository.GetById(request.PeriodId);
        if (period is null)
            return Task.FromResult(new AddCategoryBudgetResult(false, "Budget period not found.", 404, null));

        // FR-020: period must be Active
        if (period.Status == BudgetPeriodStatus.Closed)
            return Task.FromResult(new AddCategoryBudgetResult(false, "Cannot add categories to a closed budget period.", 422, null));

        // FR-021: non-negative allowance
        if (request.MonthlyAllowance < 0m)
            return Task.FromResult(new AddCategoryBudgetResult(false, "Allowance must be a non-negative value.", 400, null));

        // FR-020: unique name within period
        var existing = _categoryBudgetRepository.GetByPeriodId(request.PeriodId);
        if (existing.Any(c => string.Equals(c.Name, request.Name, StringComparison.OrdinalIgnoreCase)))
            return Task.FromResult(new AddCategoryBudgetResult(false, "Category name already exists for this period.", 409, null));

        var category = new CategoryBudget
        {
            Id = Guid.NewGuid(),
            BudgetPeriodId = request.PeriodId,
            Name = request.Name,
            MonthlyAllowance = request.MonthlyAllowance
        };

        period.AddCategory(category);
        _categoryBudgetRepository.Add(category);
        _budgetPeriodRepository.Update(period);

        return Task.FromResult(new AddCategoryBudgetResult(true, null, 201, category));
    }
}
