using System.Globalization;
using Potsure.Statements.Deduplication;

namespace Potsure.Statements;

/// <summary>
/// De-duplication key for imported Monzo transactions (FR-M004).
/// </summary>
public readonly record struct TransactionDedupeKey(string Value, bool IsTransactionId)
{
    public static TransactionDedupeKey FromMonzoTransactionId(string monzoTransactionId) =>
        new(monzoTransactionId.Trim(), IsTransactionId: true);

    public static TransactionDedupeKey FromDateAmountName(DateOnly date, decimal amount, string normalizedName) =>
        new(
            $"{date:yyyy-MM-dd}|{amount.ToString("0.00", CultureInfo.InvariantCulture)}|{normalizedName}",
            IsTransactionId: false);

    [Obsolete("Use FromDateAmountName for fallback keys.")]
    public static TransactionDedupeKey FromDateAmountDescription(DateOnly date, decimal amount, string normalizedDescription) =>
        FromDateAmountName(date, amount, normalizedDescription);
}

/// <summary>
/// De-duplicates Monzo rows by transaction ID, else date, amount, and normalised payee name (FR-M004).
/// </summary>
public static class TransactionDeduplicator
{
    /// <summary>
    /// Returns unique rows in order and the number of duplicates removed within the batch and against existing keys.
    /// </summary>
    public static TransactionDeduplicationResult Deduplicate(
        IReadOnlyList<MonzoCsvRow> rows,
        IReadOnlyCollection<TransactionDedupeKey>? existingKeys = null)
    {
        HashSet<TransactionDedupeKey> seen = existingKeys is null
            ? []
            : new HashSet<TransactionDedupeKey>(existingKeys);
        List<MonzoCsvRow> unique = new(rows.Count);
        int duplicateCount = 0;

        foreach (MonzoCsvRow row in rows)
        {
            TransactionDedupeKey key = CreateKey(row);
            if (!seen.Add(key))
            {
                duplicateCount++;
                continue;
            }

            unique.Add(row);
        }

        return new TransactionDeduplicationResult(unique, duplicateCount);
    }

    /// <summary>
    /// Builds the de-duplication key for a parsed row.
    /// </summary>
    public static TransactionDedupeKey CreateKey(MonzoCsvRow row)
    {
        if (!string.IsNullOrWhiteSpace(row.MonzoTransactionId))
        {
            return TransactionDedupeKey.FromMonzoTransactionId(row.MonzoTransactionId);
        }

        string normalizedName = DescriptionNormalizer.Normalize(row.Name);

        return TransactionDedupeKey.FromDateAmountName(
            row.TransactionDate,
            row.Amount,
            normalizedName);
    }

    /// <summary>
    /// De-duplicates within a single file: first row wins for duplicate transaction IDs and keys.
    /// </summary>
    public static TransactionWithinFileDeduplicationResult DeduplicateWithinFile(IReadOnlyList<MonzoCsvRow> rows)
    {
        HashSet<TransactionDedupeKey> seen = [];
        HashSet<string> seenTransactionIds = new(StringComparer.Ordinal);
        List<MonzoCsvRow> unique = new(rows.Count);
        List<WithinFileDuplicateSkip> skips = [];

        foreach (MonzoCsvRow row in rows)
        {
            if (!string.IsNullOrWhiteSpace(row.MonzoTransactionId))
            {
                string tid = row.MonzoTransactionId.Trim();
                if (!seenTransactionIds.Add(tid))
                {
                    skips.Add(new WithinFileDuplicateSkip(row, "Duplicate transaction ID in this file."));
                    continue;
                }
            }

            TransactionDedupeKey key = CreateKey(row);
            if (!seen.Add(key))
            {
                skips.Add(new WithinFileDuplicateSkip(row, "Duplicate row in this file."));
                continue;
            }

            unique.Add(row);
        }

        return new TransactionWithinFileDeduplicationResult(unique, skips);
    }
}

/// <summary>
/// A row skipped as an in-file duplicate.
/// </summary>
public sealed record WithinFileDuplicateSkip(MonzoCsvRow Row, string Reason);

/// <summary>
/// Within-file de-duplication outcome.
/// </summary>
public sealed record TransactionWithinFileDeduplicationResult(
    IReadOnlyList<MonzoCsvRow> UniqueRows,
    IReadOnlyList<WithinFileDuplicateSkip> SkippedDuplicates);

/// <summary>
/// Result of de-duplicating a batch of Monzo rows.
/// </summary>
public sealed record TransactionDeduplicationResult(
    IReadOnlyList<MonzoCsvRow> UniqueRows,
    int DuplicateCount);
