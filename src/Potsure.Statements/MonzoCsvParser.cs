using System.Globalization;
using CsvHelper;

namespace Potsure.Statements;

/// <summary>
/// Parses Monzo CSV exports with auto-detected column maps (FR-M002).
/// </summary>
public static class MonzoCsvParser
{
    private static readonly string[] RequiredHeaders =
    [
        "Date",
        "Type",
        "Name",
        "Amount",
        "Currency",
    ];

    public static Task<MonzoParseResult> ParseAsync(
        Stream csvStream,
        CancellationToken cancellationToken = default) =>
        ParseAsync(csvStream, columnMap: null, cancellationToken);

    public static async Task<MonzoParseResult> ParseAsync(
        Stream csvStream,
        IReadOnlyDictionary<string, string>? columnMap,
        CancellationToken cancellationToken = default)
    {
        CsvReaderOptions options = CsvReaderOptions.Default with
        {
            HasHeader = true,
            MissingField = CsvMissingFieldHandling.ReturnEmpty,
            TrackLineNumbers = true,
        };

        using CsvReader csv = CsvReader.Create(csvStream, options, leaveOpen: true);
        await csv.ReadHeaderAsync(cancellationToken);
        if (csv.Headers.Count == 0)
        {
            return new MonzoParseResult([], [new MonzoParseError(0, "Empty file")], TotalDataLineCount: 0);
        }

        IReadOnlyList<string> headers = csv.Headers;
        foreach (string required in RequiredHeaders)
        {
            string mapped = MapHeader(columnMap, required);
            if (!headers.Contains(mapped, StringComparer.Ordinal))
            {
                return new MonzoParseResult([], [new MonzoParseError(1, $"Missing required header '{mapped}'")], TotalDataLineCount: 0);
            }
        }

        List<MonzoCsvRow> rows = new();
        List<MonzoParseError> errors = new();
        int totalDataLineCount = 0;
        while (await csv.ReadAsync(cancellationToken))
        {
            totalDataLineCount++;
            int rowNumber = Convert.ToInt32(csv.LineNumber);
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                string dateText = csv.GetString(MapHeader(columnMap, "Date"));
                string name = csv.GetString(MapHeader(columnMap, "Name"));
                string amountText = csv.GetString(MapHeader(columnMap, "Amount"));
                string currency = csv.GetString(MapHeader(columnMap, "Currency"));
                DateOnly? parsedDate = TryParseDate(dateText);
                decimal? parsedAmount = TryParseAmount(amountText);
                string? payeeOrName = string.IsNullOrWhiteSpace(name) ? null : name;

                if (!string.Equals(currency, "GBP", StringComparison.Ordinal))
                {
                    errors.Add(new MonzoParseError(
                        rowNumber,
                        "Currency must be GBP.",
                        parsedDate,
                        parsedAmount,
                        payeeOrName));
                    continue;
                }

                if (parsedDate is not DateOnly date)
                {
                    errors.Add(new MonzoParseError(
                        rowNumber,
                        "Date is invalid or not in dd/MM/yyyy format.",
                        parsedDate,
                        parsedAmount,
                        payeeOrName));
                    continue;
                }

                TimeOnly? time = null;
                if (csv.TryGetFieldIndex(MapHeader(columnMap, "Time"), out int timeIndex) && !csv.IsEmpty(timeIndex))
                {
                    string timeText = csv.GetString(timeIndex);
                    if (TimeOnly.TryParseExact(timeText, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly parsedTime))
                    {
                        time = parsedTime;
                    }
                }

                if (parsedAmount is not decimal amount)
                {
                    errors.Add(new MonzoParseError(
                        rowNumber,
                        "Amount is invalid.",
                        date,
                        parsedAmount,
                        payeeOrName));
                    continue;
                }

                if (!TryGetOptionalDecimal(
                        csv,
                        MapHeader(columnMap, "Money Out"),
                        rowNumber,
                        date,
                        amount,
                        payeeOrName,
                        errors,
                        out decimal? moneyOut))
                {
                    continue;
                }

                if (!TryGetOptionalDecimal(
                        csv,
                        MapHeader(columnMap, "Money In"),
                        rowNumber,
                        date,
                        amount,
                        payeeOrName,
                        errors,
                        out decimal? moneyIn))
                {
                    continue;
                }

                string? transactionId = null;
                if (csv.TryGetFieldIndex(MapHeader(columnMap, "Transaction ID"), out int transactionIdIndex) && !csv.IsEmpty(transactionIdIndex))
                {
                    transactionId = csv.GetString(transactionIdIndex);
                }

                string? description = null;
                if (csv.TryGetFieldIndex(MapHeader(columnMap, "Description"), out int descriptionIndex) && !csv.IsEmpty(descriptionIndex))
                {
                    description = csv.GetString(descriptionIndex);
                }

                rows.Add(new MonzoCsvRow(
                    transactionId,
                    date,
                    time,
                    csv.GetString(MapHeader(columnMap, "Type")),
                    name,
                    amount,
                    currency,
                    description,
                    moneyOut,
                    moneyIn,
                    rowNumber));
            }
            catch (KeyNotFoundException)
            {
                errors.Add(new MonzoParseError(rowNumber, "A required column could not be read."));
            }
            catch (InvalidOperationException)
            {
                errors.Add(new MonzoParseError(rowNumber, "Type or Name could not be read."));
            }
        }

        return new MonzoParseResult(rows, errors, totalDataLineCount);
    }

    private static bool TryGetOptionalDecimal(
        CsvReader csv,
        string header,
        int rowNumber,
        DateOnly transactionDate,
        decimal amount,
        string? payeeOrName,
        List<MonzoParseError> errors,
        out decimal? value)
    {
        value = null;
        if (!csv.TryGetFieldIndex(header, out int index) || csv.IsEmpty(index))
        {
            return true;
        }

        string fieldValue = csv.GetString(index);
        if (string.IsNullOrWhiteSpace(fieldValue))
        {
            return true;
        }

        if (!decimal.TryParse(fieldValue, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed))
        {
            errors.Add(new MonzoParseError(
                rowNumber,
                $"{header} is invalid.",
                transactionDate,
                amount,
                payeeOrName));
            return false;
        }

        value = parsed;
        return true;
    }

    private static DateOnly? TryParseDate(string dateText)
    {
        if (DateOnly.TryParseExact(dateText, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
        {
            return date;
        }

        return null;
    }

    private static decimal? TryParseAmount(string amountText)
    {
        if (decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount))
        {
            return amount;
        }

        return null;
    }

    public static IReadOnlyList<string> StandardHeaders() => RequiredHeaders;

    private static string MapHeader(IReadOnlyDictionary<string, string>? columnMap, string logical) =>
        columnMap is not null && columnMap.TryGetValue(logical, out string? mapped) && !string.IsNullOrWhiteSpace(mapped)
            ? mapped
            : logical;

    /// <summary>
    /// Reads CSV headers and validates required Monzo columns for mapping confirmation (FR-M002).
    /// </summary>
    public static async Task<MonzoColumnMappingPreview> PreviewColumnMappingAsync(
        Stream csvStream,
        CancellationToken cancellationToken = default)
    {
        CsvReaderOptions options = CsvReaderOptions.Default with
        {
            HasHeader = true,
            MissingField = CsvMissingFieldHandling.ReturnEmpty,
        };

        using CsvReader csv = CsvReader.Create(csvStream, options, leaveOpen: true);
        await csv.ReadHeaderAsync(cancellationToken);
        if (csv.Headers.Count == 0)
        {
            return new MonzoColumnMappingPreview([], RequiredHeaders, RequiredHeaders, false);
        }

        IReadOnlyList<string> headers = csv.Headers;
        List<string> missing = RequiredHeaders
            .Where(required => !headers.Contains(required, StringComparer.Ordinal))
            .ToList();

        return new MonzoColumnMappingPreview(headers, RequiredHeaders, missing, missing.Count == 0);
    }
}
