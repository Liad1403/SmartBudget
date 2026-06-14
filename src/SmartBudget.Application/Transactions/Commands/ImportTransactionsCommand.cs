using MediatR;
using SmartBudget.Domain.Enums;

namespace SmartBudget.Application.Transactions.Commands;

public sealed record ImportRowResult(
    int RowNumber,
    string? Merchant,
    string? Category,
    decimal? Amount,
    string Status,
    string? Reason);

public sealed record ImportTransactionsResult(
    int TotalRows,
    int Accepted,
    int Rejected,
    int Flagged,
    IReadOnlyList<ImportRowResult> Rows);

public sealed record ImportTransactionsCommand(
    Guid PeriodId,
    string CsvContent) : IRequest<ImportTransactionsResult>;

public sealed class ImportTransactionsCommandHandler : IRequestHandler<ImportTransactionsCommand, ImportTransactionsResult>
{
    private readonly ISender _sender;

    public ImportTransactionsCommandHandler(ISender sender)
    {
        _sender = sender;
    }

    public async Task<ImportTransactionsResult> Handle(ImportTransactionsCommand request, CancellationToken cancellationToken)
    {
        var parsedRows = ParseCsv(request.CsvContent);
        var results = new List<ImportRowResult>();
        int accepted = 0, rejected = 0, flagged = 0;

        foreach (var (rowNumber, timestamp, merchant, category, rawAmount) in parsedRows)
        {
            // Parse timestamp
            if (!DateTimeOffset.TryParse(timestamp, null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsedTs))
            {
                results.Add(new ImportRowResult(rowNumber, merchant, category, null, "Rejected", "Invalid timestamp format."));
                rejected++;
                continue;
            }

            // Parse amount
            decimal? amount = null;
            if (rawAmount is not null)
            {
                if (!decimal.TryParse(rawAmount,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var parsedAmount))
                {
                    results.Add(new ImportRowResult(rowNumber, merchant, category, null, "Rejected", "Invalid amount format."));
                    rejected++;
                    continue;
                }
                amount = parsedAmount;
            }

            var command = new RecordExpenseCommand(request.PeriodId, parsedTs, merchant, category, amount);
            var result = await _sender.Send(command, cancellationToken);

            if (!result.Success)
            {
                results.Add(new ImportRowResult(rowNumber, merchant, category, amount, "Rejected", result.Error));
                rejected++;
            }
            else if (result.Transaction?.Status == TransactionStatus.SuspiciousDuplicate)
            {
                results.Add(new ImportRowResult(rowNumber, merchant, category, amount, "SuspiciousDuplicate", "Flagged as potential duplicate — confirm if legitimate."));
                flagged++;
            }
            else
            {
                results.Add(new ImportRowResult(rowNumber, merchant, category, amount, "Accepted", null));
                accepted++;
            }
        }

        return new ImportTransactionsResult(parsedRows.Count, accepted, rejected, flagged, results);
    }

    /// <summary>
    /// Parses CSV content into (rowNumber, timestamp, merchant, category, amount) tuples.
    /// Accepts comma-separated values. Skips empty lines, comment lines (#), and the header row.
    /// Handles values quoted with double-quotes.
    /// </summary>
    private static List<(int RowNumber, string? Timestamp, string? Merchant, string? Category, string? Amount)> ParseCsv(string csvContent)
    {
        var rows = new List<(int, string?, string?, string?, string?)>();
        int rowNumber = 0;

        foreach (var raw in csvContent.Split('\n'))
        {
            var line = raw.Trim().TrimEnd('\r');

            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                continue;

            // Skip header row (first non-empty, non-comment line that contains column names)
            if (line.StartsWith("timestamp", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("date", StringComparison.OrdinalIgnoreCase))
                continue;

            rowNumber++;
            var parts = SplitCsvLine(line);

            if (parts.Length < 4)
            {
                // Malformed row — record with nulls so RecordExpenseCommand produces "Missing transactional value."
                rows.Add((rowNumber, null, null, null, null));
                continue;
            }

            rows.Add((rowNumber, parts[0], parts[1], parts[2], parts[3]));
        }

        return rows;
    }

    private static string[] SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;

        foreach (char c in line)
        {
            if (c == '"') { inQuotes = !inQuotes; }
            else if (c == ',' && !inQuotes) { result.Add(current.ToString().Trim()); current.Clear(); }
            else { current.Append(c); }
        }
        result.Add(current.ToString().Trim());
        return result.ToArray();
    }
}
