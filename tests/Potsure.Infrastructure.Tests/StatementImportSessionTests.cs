using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Potsure.Budgeting;
using Potsure.Data.Entities;
using Potsure.Infrastructure.Features.Import;
using Potsure.Infrastructure.Persistence;
using Potsure.Statements;

namespace Potsure.Infrastructure.Tests;

public sealed class StatementImportSessionTests
{
    [Fact]
    public async Task MultiFileSession_ValidSiblingSurvivesLayoutRejection()
    {
        const string owner = "session-layout-owner";
        string validPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        string invalidPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "not-monzo-layout.csv");

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        await using FileStream validStream = File.OpenRead(validPath);
        await using FileStream invalidStream = File.OpenRead(invalidPath);
        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("valid.csv", validStream),
                new ImportSessionFileRequest("invalid.csv", invalidStream),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Files.Count);
        Assert.True(result.NetNewStoredCount > 0);
        Assert.Equal(FileImportStatus.Completed, result.Files[0].Status);
        Assert.Equal(FileImportStatus.RejectedLayout, result.Files[1].Status);
        Assert.Contains("Missing required columns", result.Files[1].FileMessages[0], StringComparison.Ordinal);
        Assert.Contains("Date", result.Files[1].FileMessages[0], StringComparison.Ordinal);
        Assert.Contains("Currency", result.Files[1].FileMessages[0], StringComparison.Ordinal);
        Assert.True(await db.Transactions.CountAsync(TestContext.Current.CancellationToken) > 0);
    }

    [Fact]
    public async Task SessionOrder_SecondFileDuplicateNamesFirstFileInMessage()
    {
        const string owner = "session-dedupe-message";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("alpha.csv", new MemoryStream(csvBytes)),
                new ImportSessionFileRequest("beta.csv", new MemoryStream(csvBytes)),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Files[0].NetNewStoredCount > 0);
        Assert.True(result.Files[1].DuplicateCount > 0);
        RowOutcomeGroup duplicateGroup = Assert.Single(
            result.Files[1].RowOutcomeGroups,
            g => g.Kind == RowImportKind.Duplicate && g.Reason.Contains("alpha.csv", StringComparison.Ordinal));
        Assert.True(duplicateGroup.Count > 0);
        ExpandedRowLine line = duplicateGroup.Rows[0];
        Assert.True(line.RowNumber > 0);
        Assert.False(string.IsNullOrWhiteSpace(line.PayeeOrName));
    }

    [Fact]
    public async Task SessionOrder_SecondFileDuplicateUsesFirstStoredRow()
    {
        const string owner = "session-order-dedupe";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);
        StatementImportSessionResult first = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("first.csv", new MemoryStream(csvBytes))],
            cancellationToken: TestContext.Current.CancellationToken);
        int acceptedFirst = first.NetNewStoredCount;
        Assert.True(acceptedFirst > 0);

        StatementImportSessionResult second = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("second.csv", new MemoryStream(csvBytes)),
                new ImportSessionFileRequest("third.csv", new MemoryStream(csvBytes)),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, second.Files[0].NetNewStoredCount);
        Assert.True(second.Files[0].DuplicateCount > 0);
        Assert.Equal(acceptedFirst, await db.Transactions.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OverLimitFile_RejectsWithoutStoringRows()
    {
        const string owner = "session-limit-owner";
        StringBuilder builder = new();
        builder.AppendLine("Transaction ID,Date,Time,Type,Name,Amount,Currency");
        for (int i = 0; i <= MonzoImportLimits.MaxDataRowsPerFile; i++)
        {
            builder.Append("tx_limit_");
            builder.Append(i);
            builder.AppendLine(",01/10/2026,12:00:00,Card payment,Shop,-1.00,GBP");
        }

        byte[] overLimit = Encoding.UTF8.GetBytes(builder.ToString());
        string validPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        await using FileStream validStream = File.OpenRead(validPath);
        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("valid.csv", validStream),
                new ImportSessionFileRequest("huge.csv", new MemoryStream(overLimit)),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(FileImportStatus.RejectedLimits, result.Files[1].Status);
        Assert.Equal(MonzoImportLimits.MaxDataRowsPerFile + 1, result.Files[1].RowsProcessed);
        Assert.Equal(0, result.Files[1].NetNewStoredCount);
        Assert.True(result.Files[0].NetNewStoredCount > 0);
        Assert.True(await db.Transactions.CountAsync(TestContext.Current.CancellationToken) > 0);
    }

    [Fact]
    public async Task SimulatedMidFileFailure_RollsBackFailedFile_KeepsPriorFileInSession()
    {
        const string owner = "session-rollback-owner";
        const string faultFileName = "rollback-target.csv";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        string? previousFault = Environment.GetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE");
        Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE", faultFileName);
        try
        {
            ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
            PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

            StatementImportSessionResult result = await importService.ImportSessionAsync(
                [
                    new ImportSessionFileRequest("first.csv", new MemoryStream(csvBytes)),
                    new ImportSessionFileRequest(faultFileName, new MemoryStream(csvBytes)),
                ],
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, result.Files.Count);
            Assert.Equal(FileImportStatus.Completed, result.Files[0].Status);
            Assert.True(result.Files[0].NetNewStoredCount > 0);
            Assert.Equal(FileImportStatus.RolledBack, result.Files[1].Status);
            Assert.Equal(0, result.Files[1].NetNewStoredCount);
            Assert.Equal(result.Files[0].RowsProcessed, result.Files[1].RowsProcessed);
            Assert.True(result.Files[1].RowsProcessed > 0);

            int storedCount = await db.Transactions.CountAsync(TestContext.Current.CancellationToken);
            Assert.Equal(result.Files[0].NetNewStoredCount, storedCount);
            Assert.Contains(
                "No transactions were kept from this file.",
                result.Files[1].FileMessages[0],
                StringComparison.Ordinal);
            Assert.True(await db.MonzoAccounts.CountAsync(TestContext.Current.CancellationToken) > 0);
        }
        finally
        {
            Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE", previousFault);
        }
    }

    [Fact]
    public async Task RolledBackMiddleFile_DoesNotBlockLaterFileWithSameContent()
    {
        const string owner = "session-rollback-dedupe-keys";
        const string faultFileName = "rollback-middle.csv";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        string? previousFault = Environment.GetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE");
        Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE", faultFileName);
        try
        {
            ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
            PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

            const string uniqueCsv = """
                Transaction ID,Date,Time,Type,Name,Amount,Currency
                tx_rollback_unique,15/10/2026,09:30:00,Card payment,Rolled Back Cafe,-12.34,GBP
                """;
            byte[] uniqueBytes = Encoding.UTF8.GetBytes(uniqueCsv);

            StatementImportSessionResult result = await importService.ImportSessionAsync(
                [
                    new ImportSessionFileRequest("first.csv", new MemoryStream(csvBytes)),
                    new ImportSessionFileRequest(faultFileName, new MemoryStream(uniqueBytes)),
                    new ImportSessionFileRequest("retry.csv", new MemoryStream(uniqueBytes)),
                ],
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(3, result.Files.Count);
            Assert.Equal(FileImportStatus.Completed, result.Files[0].Status);
            Assert.Equal(FileImportStatus.RolledBack, result.Files[1].Status);
            Assert.Equal(FileImportStatus.Completed, result.Files[2].Status);
            Assert.Equal(1, result.Files[2].NetNewStoredCount);
            Assert.Equal(
                result.Files[0].NetNewStoredCount + 1,
                await db.Transactions.CountAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE", previousFault);
        }
    }

    [Fact]
    public async Task SimulatedSideEffectFailure_RollsBackSavedTransactions()
    {
        const string owner = "session-side-effect-rollback";
        const string faultFileName = "side-effect-failure.csv";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        string? previousFault = Environment.GetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_SIDE_EFFECT_FAILURE");
        Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_SIDE_EFFECT_FAILURE", faultFileName);
        try
        {
            ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
            PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

            StatementImportSessionResult result = await importService.ImportSessionAsync(
                [new ImportSessionFileRequest(faultFileName, new MemoryStream(csvBytes))],
                cancellationToken: TestContext.Current.CancellationToken);

            FileImportResult file = Assert.Single(result.Files);
            Assert.Equal(FileImportStatus.RolledBack, file.Status);
            Assert.Equal(0, await db.Transactions.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await db.MonzoAccounts.CountAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_SIDE_EFFECT_FAILURE", previousFault);
        }
    }

    [Fact]
    public async Task SimulatedMidFileFailure_DoesNotPersistMonzoAssociationWhenOnlyFileRollsBack()
    {
        const string owner = "session-rollback-no-association";
        const string faultFileName = "only-file-rollback.csv";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        string? previousFault = Environment.GetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE");
        Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE", faultFileName);
        try
        {
            ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
            PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

            StatementImportSessionResult result = await importService.ImportSessionAsync(
                [new ImportSessionFileRequest(faultFileName, new MemoryStream(csvBytes))],
                cancellationToken: TestContext.Current.CancellationToken);

            FileImportResult file = Assert.Single(result.Files);
            Assert.Equal(FileImportStatus.RolledBack, file.Status);
            Assert.Equal(0, await db.Transactions.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await db.MonzoAccounts.CountAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.SetEnvironmentVariable("POTSURE_SIMULATE_IMPORT_FAILURE", previousFault);
        }
    }

    [Fact]
    public async Task OverLimitInvalidCurrencyLines_RejectsWholeFile()
    {
        const string owner = "session-limit-invalid-rows";
        StringBuilder builder = new();
        builder.AppendLine("Transaction ID,Date,Time,Type,Name,Amount,Currency");
        for (int i = 0; i <= MonzoImportLimits.MaxDataRowsPerFile; i++)
        {
            builder.Append("tx_usd_");
            builder.Append(i);
            builder.AppendLine(",01/10/2026,12:00:00,Card payment,Shop,-1.00,USD");
        }

        byte[] overLimit = Encoding.UTF8.GetBytes(builder.ToString());

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("invalid-over-limit.csv", new MemoryStream(overLimit))],
            cancellationToken: TestContext.Current.CancellationToken);

        FileImportResult file = Assert.Single(result.Files);
        Assert.Equal(FileImportStatus.RejectedLimits, file.Status);
        Assert.Equal(MonzoImportLimits.MaxDataRowsPerFile + 1, file.RowsProcessed);
        Assert.Equal(0, file.NetNewStoredCount);
        Assert.Equal(0, await db.Transactions.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FallbackMatch_AcceptedWithAmbiguity_WhenMultipleCandidatesExist()
    {
        const string owner = "session-ambiguity-owner";
        const string payee = "Ambiguous Cafe";
        DateOnly date = new(2026, 10, 5);
        const decimal amount = -4.50m;
        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        await db.EnsureLoadedAsync(TestContext.Current.CancellationToken);
        for (int i = 0; i < 2; i++)
        {
            db.Transactions.Add(new TransactionEntity
            {
                Id = Guid.NewGuid(),
                OwnerKey = owner,
                MonzoTransactionId = null,
                TransactionDate = date,
                Amount = amount,
                Currency = "GBP",
                Type = "Card payment",
                Name = payee,
                Kind = TransactionKind.ExpenseDebit,
                DedupeKey = $"seed-{i}",
            });
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        string csv = string.Join(
            Environment.NewLine,
            "Transaction ID,Date,Time,Type,Name,Amount,Currency",
            $",05/10/2026,12:00:00,Card payment,{payee},{amount.ToString(System.Globalization.CultureInfo.InvariantCulture)},GBP");
        byte[] csvBytes = Encoding.UTF8.GetBytes(csv);

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("ambiguous.csv", new MemoryStream(csvBytes))],
            cancellationToken: TestContext.Current.CancellationToken);

        FileImportResult file = Assert.Single(result.Files);
        Assert.Equal(1, file.NetNewStoredCount);
        Assert.Equal(1, file.AmbiguityWarningCount);
        Assert.Equal(0, file.FailedRowCount);
        RowOutcomeGroup ambiguityGroup = Assert.Single(
            file.RowOutcomeGroups,
            g => g.Kind == RowImportKind.AcceptedWithAmbiguity);
        ExpandedRowLine line = Assert.Single(ambiguityGroup.Rows);
        Assert.Equal(2, line.RowNumber);
        Assert.Equal(payee, line.PayeeOrName);
        Assert.Contains("Multiple existing transactions match", line.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HeaderOnlyFile_ReturnsZeroRowGuidanceInFileMessages()
    {
        const string owner = "session-header-only";
        const string csv = "Transaction ID,Date,Time,Type,Name,Amount,Currency\n";

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("header-only.csv", new MemoryStream(Encoding.UTF8.GetBytes(csv)))],
            cancellationToken: TestContext.Current.CancellationToken);

        FileImportResult file = Assert.Single(result.Files);
        Assert.Equal(0, file.NetNewStoredCount);
        Assert.Contains(
            "Download a fresh CSV export from Monzo",
            Assert.Single(file.FileMessages),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllRowsFailValidation_DoesNotEmitNoTransactionRowsMessage()
    {
        const string owner = "session-all-rows-fail";
        const string csv = """
            Transaction ID,Date,Time,Type,Name,Amount,Currency
            ,01/10/2026,12:00:00,Card payment,Shop A,-1.00,USD
            ,02/10/2026,12:00:00,Card payment,Shop B,-2.00,USD
            """;

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("all-usd.csv", new MemoryStream(Encoding.UTF8.GetBytes(csv)))],
            cancellationToken: TestContext.Current.CancellationToken);

        FileImportResult file = Assert.Single(result.Files);
        Assert.Equal(FileImportStatus.Completed, file.Status);
        Assert.Equal(2, file.RowsProcessed);
        Assert.Equal(2, file.FailedRowCount);
        Assert.Equal(0, file.NetNewStoredCount);
        Assert.DoesNotContain(
            file.FileMessages,
            m => m.Contains(MonzoImportUserMessages.NoTransactionRowsInFile, StringComparison.Ordinal));
    }

    [Fact]
    public async Task NonGbpRow_FailedOutcomeCarriesSourceRowIdentityInExpandedLines()
    {
        const string owner = "session-non-gbp-expanded";
        string fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-non-gbp-row.csv");

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();

        await using FileStream stream = File.OpenRead(fixturePath);
        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("non-gbp.csv", stream)],
            cancellationToken: TestContext.Current.CancellationToken);

        FileImportResult file = Assert.Single(result.Files);
        Assert.Equal(1, file.FailedRowCount);
        RowOutcomeGroup failedGroup = Assert.Single(file.RowOutcomeGroups, g => g.Kind == RowImportKind.Failed);
        ExpandedRowLine line = Assert.Single(failedGroup.Rows);
        Assert.Equal(new DateOnly(2026, 10, 11), line.TransactionDate);
        Assert.Equal(-10.00m, line.Amount);
        Assert.Equal("Foreign Merchant", line.PayeeOrName);
    }

    [Fact]
    public async Task PreviewBatchAsync_SumsDataRowsAndMatchesImportSessionRollUp()
    {
        const string owner = "preview-batch-rollup-owner";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();

        List<(string FileName, Stream Content)> previewStreams =
        [
            ("a.csv", new MemoryStream(csvBytes)),
            ("b.csv", new MemoryStream(csvBytes)),
        ];
        try
        {
            StatementImportBatchPreview batch = await importService.PreviewBatchAsync(
                previewStreams,
                userConfirmedAccount: false,
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(batch.HasLayoutSupportedFile);
            Assert.True(batch.TotalDataRowCount > 0);
            Assert.Equal(
                batch.LayoutPreview.ColumnMapping.FileHeaders.Count,
                batch.LayoutPreview.ColumnMapping.FileHeaders.Distinct(StringComparer.Ordinal).Count());

            StatementImportSessionResult session = await importService.ImportSessionAsync(
                [
                    new ImportSessionFileRequest("a.csv", new MemoryStream(csvBytes)),
                    new ImportSessionFileRequest("b.csv", new MemoryStream(csvBytes)),
                ],
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(batch.TotalDataRowCount, session.RowsProcessed);
            Assert.Equal(session.Files.Sum(f => f.RowsProcessed), batch.TotalDataRowCount);
        }
        finally
        {
            foreach ((_, Stream stream) in previewStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task SessionRollUp_MatchesPerFileMetrics()
    {
        const string owner = "session-rollup-metrics";
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        byte[] csvBytes = await File.ReadAllBytesAsync(goldenPath, TestContext.Current.CancellationToken);

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("a.csv", new MemoryStream(csvBytes)),
                new ImportSessionFileRequest("b.csv", new MemoryStream(csvBytes)),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(result.Files.Sum(f => f.RowsProcessed), result.RowsProcessed);
        Assert.Equal(result.Files.Sum(f => f.NetNewStoredCount), result.NetNewStoredCount);
        Assert.Equal(result.Files.Sum(f => f.DuplicateCount), result.DuplicateCount);
        Assert.Equal(result.Files.Sum(f => f.FailedRowCount), result.FailedRowCount);
    }
}
