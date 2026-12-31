namespace Potsure.Statements;

/// <summary>
/// Documented v1 limits for Monzo CSV imports (FR-009).
/// </summary>
public static class MonzoImportLimits
{
    /// <summary>
    /// Maximum upload size in bytes (10 MiB).
    /// </summary>
    public const long MaxUploadBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Maximum data rows per file (header row excluded).
    /// </summary>
    public const int MaxDataRowsPerFile = 50_000;
}
