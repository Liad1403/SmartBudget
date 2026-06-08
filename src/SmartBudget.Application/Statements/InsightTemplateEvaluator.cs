using SmartBudget.Domain.Entities;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Application.Statements;

/// <summary>
/// Evaluates insight templates INS-001 through INS-005 against category data.
/// Returns at most one string per template per category (FR-015).
/// </summary>
internal static class InsightTemplateEvaluator
{
    public static IReadOnlyList<string> Evaluate(
        IReadOnlyList<CategoryBudget> categories,
        bool hasAcceptedTransactions)
    {
        // INS-005: No accepted transactions in period
        if (!hasAcceptedTransactions)
            return ["No spending recorded for this period."];

        var insights = new List<string>();

        foreach (var cat in categories)
        {
            var pct = cat.PercentageUsed;

            if (pct > 100m)
            {
                // INS-001: Spent > Allowance
                var overspend = Math.Abs(cat.RemainingBalance);
                insights.Add(
                    $"{cat.Name} exceeded the monthly allowance of ${cat.MonthlyAllowance:F2} by ${overspend:F2}. " +
                    $"Consider raising the allowance or reducing discretionary spend.");
            }
            else if (pct == 100m)
            {
                // INS-002: Spent = Allowance exactly
                insights.Add(
                    $"{cat.Name} has reached its full monthly allowance of ${cat.MonthlyAllowance:F2}. " +
                    $"No further spending is available in this category.");
            }
            else if (pct >= 90m)
            {
                // INS-003: 90%–99%
                insights.Add(
                    $"{cat.Name} has used {pct:F1}% of its ${cat.MonthlyAllowance:F2} monthly allowance, " +
                    $"with only ${cat.RemainingBalance:F2} remaining.");
            }
            else if (pct >= 80m)
            {
                // INS-004: 80%–89%
                insights.Add(
                    $"{cat.Name} is approaching its monthly allowance. " +
                    $"{pct:F1}% of ${cat.MonthlyAllowance:F2} used, ${cat.RemainingBalance:F2} remaining.");
            }
        }

        return insights;
    }
}
