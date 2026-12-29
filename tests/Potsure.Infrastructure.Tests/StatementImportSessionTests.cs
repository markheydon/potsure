using System.Text;
using Microsoft.Extensions.DependencyInjection;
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
        Assert.True(await db.Transactions.CountAsync(TestContext.Current.CancellationToken) > 0);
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
}
