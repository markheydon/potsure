namespace Potsure.Infrastructure.Features.Import;

/// <summary>
/// Per-row import outcome kind aligned with the statement import outcome contract.
/// </summary>
public enum RowImportKind
{
    Accepted,
    Duplicate,
    Failed,
    AcceptedWithAmbiguity,
}

/// <summary>
/// A single row or file-level message for tests and flat serialisation; UI groups use <see cref="RowOutcomeGroup"/>.
/// </summary>
public sealed record RowMessage(
    int RowNumber,
    RowImportKind Kind,
    string Reason,
    DateOnly? TransactionDate = null,
    decimal? Amount = null,
    string? PayeeOrName = null);

/// <summary>
/// Contract-facing file status for ephemeral import results.
/// </summary>
public enum FileImportStatus
{
    Completed,
    Failed,
    RejectedLayout,
    RejectedLimits,
    RejectedAccount,
    RolledBack,
}

/// <summary>
/// Expanded row detail when a summary group is opened in the UI.
/// </summary>
public sealed record ExpandedRowLine(
    int RowNumber,
    DateOnly TransactionDate,
    decimal Amount,
    string PayeeOrName,
    string Reason);

/// <summary>
/// Collapsed row outcome summary with expandable lines sharing one stated reason.
/// </summary>
public sealed record RowOutcomeGroup(
    string Reason,
    int Count,
    RowImportKind Kind,
    IReadOnlyList<ExpandedRowLine> Rows);

/// <summary>
/// Per-file import outcome within a session.
/// </summary>
public sealed record FileImportResult(
    Guid UploadId,
    string FileName,
    FileImportStatus Status,
    int RowsProcessed,
    int NetNewStoredCount,
    int DuplicateCount,
    int FailedRowCount,
    int AmbiguityWarningCount,
    int TransferExcludedCount,
    IReadOnlyList<string> FileMessages,
    IReadOnlyList<RowOutcomeGroup> RowOutcomeGroups,
    IReadOnlyList<RowMessage> RowMessages);

/// <summary>
/// Session-level import outcome returned to the wizard.
/// </summary>
public sealed record StatementImportSessionResult(
    Guid SessionId,
    int RowsProcessed,
    int NetNewStoredCount,
    int DuplicateCount,
    int FailedRowCount,
    int AmbiguityWarningCount,
    IReadOnlyList<FileImportResult> Files,
    IReadOnlyList<string> Messages);

/// <summary>
/// Ordered file payload for a multi-file import session.
/// </summary>
public sealed record ImportSessionFileRequest(string FileName, Stream Content);
