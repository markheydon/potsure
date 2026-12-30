using Potsure.Statements;

namespace Potsure.Infrastructure.Features.Import;

internal static class StatementImportOutcomeBuilder
{
    public static FileImportResult BuildFileResult(
        Guid uploadId,
        string fileName,
        FileImportStatus status,
        int rowsProcessed,
        int netNewStored,
        int duplicateCount,
        int failedRowCount,
        int ambiguityWarningCount,
        int transferExcludedCount,
        IReadOnlyList<RowMessage> rowMessages) =>
        new(
            uploadId,
            fileName,
            status,
            rowsProcessed,
            netNewStored,
            duplicateCount,
            failedRowCount,
            ambiguityWarningCount,
            transferExcludedCount,
            FileMessagesFrom(rowMessages),
            RowOutcomeGroupsFrom(rowMessages),
            rowMessages);

    public static RowMessage RowFromCsv(MonzoCsvRow row, RowImportKind kind, string reason) =>
        new(row.SourceRowNumber, kind, reason, row.TransactionDate, row.Amount, row.Name);

    public static RowMessage RowFromParseError(MonzoParseError error) =>
        new(
            error.RowNumber,
            RowImportKind.Failed,
            error.Reason,
            error.TransactionDate,
            error.Amount,
            error.PayeeOrName);

    public static RowMessage FileLevelMessage(string reason) =>
        new(0, RowImportKind.Failed, reason);

    private static List<string> FileMessagesFrom(IReadOnlyList<RowMessage> rowMessages) =>
        rowMessages.Where(m => m.RowNumber == 0).Select(m => m.Reason).ToList();

    private static List<RowOutcomeGroup> RowOutcomeGroupsFrom(IReadOnlyList<RowMessage> rowMessages)
    {
        List<RowMessage> rowLevel = rowMessages.Where(m => m.RowNumber > 0).ToList();
        List<RowOutcomeGroup> groups = [];
        foreach (IGrouping<(RowImportKind Kind, string Reason), RowMessage> group in rowLevel.GroupBy(
                     m => (m.Kind, m.Reason)))
        {
            List<ExpandedRowLine> lines = group
                .Select(m => new ExpandedRowLine(
                    m.RowNumber,
                    m.TransactionDate ?? default,
                    m.Amount ?? 0m,
                    m.PayeeOrName ?? string.Empty,
                    m.Reason))
                .ToList();
            groups.Add(new RowOutcomeGroup(group.Key.Reason, lines.Count, group.Key.Kind, lines));
        }

        return groups;
    }
}
