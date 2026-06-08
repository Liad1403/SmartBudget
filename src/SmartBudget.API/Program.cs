using SmartBudget.Application.BudgetPeriods.Commands;
using SmartBudget.Domain.Interfaces;
using SmartBudget.Infrastructure.Repositories;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// MediatR — scan Application assembly for all handlers and notification handlers
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssemblyContaining<CreateBudgetPeriodCommand>());

// In-memory repositories registered as singletons (Storage Agnosticism — Constitution VII)
builder.Services.AddSingleton<IBudgetPeriodRepository, InMemoryBudgetPeriodRepository>();
builder.Services.AddSingleton<ICategoryBudgetRepository, InMemoryCategoryBudgetRepository>();
builder.Services.AddSingleton<IExpenseTransactionRepository, InMemoryExpenseTransactionRepository>();
builder.Services.AddSingleton<IUnresolvedLedgerRepository, InMemoryUnresolvedLedgerRepository>();
builder.Services.AddSingleton<IThresholdAlertRepository, InMemoryThresholdAlertRepository>();
builder.Services.AddSingleton<ISafetyStatementRepository, InMemorySafetyStatementRepository>();

var app = builder.Build();

app.UseHttpsRedirection();
app.MapControllers();
app.Run();


