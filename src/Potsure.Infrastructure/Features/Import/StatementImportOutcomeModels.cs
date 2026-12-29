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
/// A single row or file-level message for the import UI.
/// </summary>
public sealed record RowMessage(int RowNumber, RowImportKind Kind, string Reason);

/// <summary>
/// Contract-facing file status; whole-file rejection codes map to persisted <see cref="Potsure.Data.Entities.StatementUploadStatus"/>.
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
/// Per-file import outcome within a session.
/// </summary>
public sealed record FileImportResult(
    Guid UploadId,
    string FileName,
    FileImportStatus Status,
    int AcceptedCount,
    int DuplicateCount,
    int FailedRowCount,
    int AmbiguityWarningCount,
    IReadOnlyList<RowMessage> RowMessages);

/// <summary>
/// Session-level import outcome returned to the wizard.
/// </summary>
public sealed record StatementImportSessionResult(
    Guid SessionId,
    int AcceptedCount,
    int DuplicateCount,
    int FailedRowCount,
    int AmbiguityWarningCount,
    IReadOnlyList<FileImportResult> Files,
    IReadOnlyList<string> Messages);

/// <summary>
/// Ordered file payload for a multi-file import session.
/// </summary>
public sealed record ImportSessionFileRequest(string FileName, Stream Content);
