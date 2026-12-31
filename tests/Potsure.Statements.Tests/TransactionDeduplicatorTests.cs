using System.Globalization;
using Potsure.Statements;

namespace Potsure.Statements.Tests;

public sealed class TransactionDeduplicatorTests
{
    [Fact]
    public void CreateKey_FallbackKey_IsInvariantUnderNonInvariantCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            MonzoCsvRow row = new(
                MonzoTransactionId: null,
                TransactionDate: new DateOnly(2026, 10, 1),
                TransactionTime: null,
                Type: "Card payment",
                Name: "Coffee shop",
                Amount: -12.5m,
                Currency: "GBP",
                Description: "Morning coffee",
                MoneyOut: null,
                MoneyIn: null,
                SourceRowNumber: 2);

            TransactionDedupeKey key = TransactionDeduplicator.CreateKey(row);

            Assert.Equal("2026-10-01|-12.50|coffee shop", key.Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void DeduplicateWithinFile_KeepsFirstDuplicateTransactionId()
    {
        MonzoCsvRow row1 = CreateRow("dup-id", "Shop A");
        MonzoCsvRow row2 = CreateRow("dup-id", "Shop B");
        TransactionWithinFileDeduplicationResult result =
            TransactionDeduplicator.DeduplicateWithinFile([row1, row2]);

        Assert.Single(result.UniqueRows);
        Assert.Single(result.SkippedDuplicates);
    }

    private static MonzoCsvRow CreateRow(string transactionId, string name) =>
        new(
            MonzoTransactionId: transactionId,
            TransactionDate: new DateOnly(2026, 10, 1),
            TransactionTime: null,
            Type: "Card payment",
            Name: name,
            Amount: -10m,
            Currency: "GBP",
            Description: null,
            MoneyOut: null,
            MoneyIn: null,
            SourceRowNumber: 2);
}
