namespace Potsure.Statements;

/// <summary>
/// Validates parsed Monzo rows before import (FR-M026).
/// </summary>
public static class MonzoImportValidator
{
    /// <summary>
    /// Returns a whole-file rejection reason when data row count exceeds the v1 cap.
    /// </summary>
    public static string? ValidateDataRowCount(int dataRowCount)
    {
        if (dataRowCount > MonzoImportLimits.MaxDataRowsPerFile)
        {
            return
                $"This file has {dataRowCount:N0} transaction rows, which exceeds the limit of {MonzoImportLimits.MaxDataRowsPerFile:N0} rows per file (maximum file size {MonzoImportLimits.MaxUploadBytes / (1024 * 1024)} MiB).";
        }

        return null;
    }

    /// <summary>
    /// Rejects non-GBP rows with clear errors; no user override path in v1.
    /// </summary>
    public static IReadOnlyList<MonzoImportValidationError> ValidateRows(IReadOnlyList<MonzoCsvRow> rows)
    {
        List<MonzoImportValidationError> errors = new();
        for (int index = 0; index < rows.Count; index++)
        {
            MonzoCsvRow row = rows[index];
            if (!string.Equals(row.Currency, "GBP", StringComparison.Ordinal))
            {
                errors.Add(new MonzoImportValidationError(index, "Currency must be GBP."));
            }
        }

        return errors;
    }
}

/// <summary>
/// A row-level import validation failure (zero-based index into the parsed row list).
/// </summary>
public sealed record MonzoImportValidationError(int RowIndex, string Reason);
