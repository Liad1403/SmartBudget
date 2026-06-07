using SmartBudget.Domain.Enums;

namespace SmartBudget.Domain.Entities;

public sealed class BudgetPeriod
{
    private readonly List<CategoryBudget> _categories = new();

    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = string.Empty;
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public BudgetPeriodStatus Status { get; private set; } = BudgetPeriodStatus.Active;
    public int DuplicateDetectionWindowMinutes { get; init; } = 2;
    public IReadOnlyList<CategoryBudget> Categories => _categories.AsReadOnly();

    public void AddCategory(CategoryBudget category) => _categories.Add(category);

    public void Close() => Status = BudgetPeriodStatus.Closed;
}
