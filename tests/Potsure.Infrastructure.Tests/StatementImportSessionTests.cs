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
        Assert.True(result.AcceptedCount > 0);
        Assert.Equal(FileImportStatus.Completed, result.Files[0].Status);
        Assert.Equal(FileImportStatus.RejectedLayout, result.Files[1].Status);
        RowMessage layoutMessage = Assert.Single(
            result.Files[1].RowMessages,
            m => m.RowNumber == 0);
        Assert.Contains("Missing required columns", layoutMessage.Reason, StringComparison.Ordinal);
        Assert.Contains("Date", layoutMessage.Reason, StringComparison.Ordinal);
        Assert.Contains("Currency", layoutMessage.Reason, StringComparison.Ordinal);
        StatementUploadEntity? rejectedUpload = await db.StatementUploads
            .SingleOrDefaultAsync(u => u.Id == result.Files[1].UploadId, TestContext.Current.CancellationToken);
        Assert.NotNull(rejectedUpload);
        Assert.Contains("Missing required columns", rejectedUpload.SkippedReasonsJson, StringComparison.Ordinal);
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
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("alpha.csv", new MemoryStream(csvBytes)),
                new ImportSessionFileRequest("beta.csv", new MemoryStream(csvBytes)),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Files[0].AcceptedCount > 0);
        Assert.True(result.Files[1].DuplicateCount > 0);
        List<RowMessage> duplicates =
            result.Files[1].RowMessages.Where(m => m.Kind == RowImportKind.Duplicate).ToList();
        Assert.NotEmpty(duplicates);
        Assert.All(
            duplicates,
            m => Assert.Contains("alpha.csv", m.Reason, StringComparison.Ordinal));

        StatementUploadEntity? secondUpload = await db.StatementUploads
            .SingleOrDefaultAsync(u => u.Id == result.Files[1].UploadId, TestContext.Current.CancellationToken);
        Assert.NotNull(secondUpload);
        Assert.Contains("alpha.csv", secondUpload.SkippedReasonsJson, StringComparison.Ordinal);
        Assert.Contains("Row ", secondUpload.SkippedReasonsJson, StringComparison.Ordinal);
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
        int acceptedFirst = first.AcceptedCount;
        Assert.True(acceptedFirst > 0);

        StatementImportSessionResult second = await importService.ImportSessionAsync(
            [
                new ImportSessionFileRequest("second.csv", new MemoryStream(csvBytes)),
                new ImportSessionFileRequest("third.csv", new MemoryStream(csvBytes)),
            ],
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, second.Files[0].AcceptedCount);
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
        Assert.Equal(0, result.Files[1].AcceptedCount);
        Assert.True(result.Files[0].AcceptedCount > 0);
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
            Assert.True(result.Files[0].AcceptedCount > 0);
            Assert.Equal(FileImportStatus.RolledBack, result.Files[1].Status);
            Assert.Equal(0, result.Files[1].AcceptedCount);

            int storedCount = await db.Transactions.CountAsync(TestContext.Current.CancellationToken);
            Assert.Equal(result.Files[0].AcceptedCount, storedCount);

            List<TransactionEntity> storedTransactions =
                await db.Transactions.ToListAsync(TestContext.Current.CancellationToken);
            int failedFileRows = storedTransactions.Count(t => t.UploadBatchId == result.Files[1].UploadId);
            Assert.Equal(0, failedFileRows);

            StatementUploadEntity? failedUpload = await db.StatementUploads
                .SingleOrDefaultAsync(u => u.Id == result.Files[1].UploadId, TestContext.Current.CancellationToken);
            Assert.NotNull(failedUpload);
            Assert.Equal(StatementUploadStatus.RolledBack, failedUpload.Status);
            Assert.Contains(
                "No transactions were kept from this file.",
                failedUpload.SkippedReasonsJson,
                StringComparison.Ordinal);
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
        Assert.Equal(0, file.AcceptedCount);
        Assert.Equal(0, await db.Transactions.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FallbackMatch_AcceptedWithAmbiguity_WhenMultipleCandidatesExist()
    {
        const string owner = "session-ambiguity-owner";
        const string payee = "Ambiguous Cafe";
        DateOnly date = new(2026, 10, 5);
        const decimal amount = -4.50m;
        Guid seedUploadId = Guid.NewGuid();

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        await db.EnsureLoadedAsync(TestContext.Current.CancellationToken);
        db.StatementUploads.Add(new StatementUploadEntity
        {
            Id = seedUploadId,
            OwnerKey = owner,
            FileName = "seed.csv",
            Status = StatementUploadStatus.Completed,
            CreatedAt = DateTimeOffset.UtcNow,
        });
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
                UploadBatchId = seedUploadId,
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
        Assert.Equal(1, file.AcceptedCount);
        Assert.Equal(1, file.AmbiguityWarningCount);
        Assert.Equal(0, file.FailedRowCount);
        RowMessage ambiguity = Assert.Single(
            file.RowMessages,
            m => m.Kind == RowImportKind.AcceptedWithAmbiguity);
        Assert.True(ambiguity.RowNumber > 0);
        Assert.Equal(2, ambiguity.RowNumber);

        StatementUploadEntity? upload = await db.StatementUploads
            .SingleOrDefaultAsync(u => u.Id == file.UploadId, TestContext.Current.CancellationToken);
        Assert.NotNull(upload);
        Assert.Contains("Multiple existing transactions match", upload.SkippedReasonsJson, StringComparison.Ordinal);
        Assert.Contains("Row 2", upload.SkippedReasonsJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HeaderOnlyFile_PersistsZeroRowGuidanceInSkippedReasons()
    {
        const string owner = "session-header-only";
        const string csv = "Transaction ID,Date,Time,Type,Name,Amount,Currency\n";

        ServiceProvider provider = DocumentStoreTestHarness.BuildProvider(owner);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        StatementImportService importService = scope.ServiceProvider.GetRequiredService<StatementImportService>();
        PotsureUserStateContext db = scope.ServiceProvider.GetRequiredService<PotsureUserStateContext>();

        StatementImportSessionResult result = await importService.ImportSessionAsync(
            [new ImportSessionFileRequest("header-only.csv", new MemoryStream(Encoding.UTF8.GetBytes(csv)))],
            cancellationToken: TestContext.Current.CancellationToken);

        FileImportResult file = Assert.Single(result.Files);
        Assert.Equal(0, file.AcceptedCount);
        StatementUploadEntity? upload = await db.StatementUploads
            .SingleOrDefaultAsync(u => u.Id == file.UploadId, TestContext.Current.CancellationToken);
        Assert.NotNull(upload);
        Assert.Contains("Download a fresh CSV export from Monzo", upload.SkippedReasonsJson, StringComparison.Ordinal);
    }
}
