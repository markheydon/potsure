using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Potsure.Budgeting;
using Potsure.Data.Documents;
using Potsure.Infrastructure.Persistence;

namespace Potsure.AppHost.Tests;

[Collection("PotsureAppHost")]
public sealed class BlobUserDocumentStoreIntegrationTests(PotsureAppHostFixture host)
{
    [Fact]
    public async Task BlobUserDocumentStore_Save_IfMatchFailure_WhenEtagStale()
    {
        AspireE2ETestSkips.AssertWhenOptedOut();
        if (!host.IsStarted)
        {
            Assert.Skip("Aspire AppHost was not started.");
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string connectionString = await host.App.GetConnectionStringAsync("userdata", cancellationToken)
            ?? throw new InvalidOperationException("Aspire did not supply a connection string for 'userdata'.");

        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:userdata"] = connectionString });
        builder.AddAzureBlobContainerClient("userdata");
        using IHost aspireBlobHost = builder.Build();
        BlobUserDocumentStore store = new(aspireBlobHost.Services.GetRequiredService<Azure.Storage.Blobs.BlobContainerClient>());
        await RunConcurrencyScenarioAsync(store, cancellationToken);
    }

    private static async Task RunConcurrencyScenarioAsync(BlobUserDocumentStore store, CancellationToken cancellationToken)
    {
        string userId = $"blob-concurrency-{Guid.NewGuid():N}";
        DocumentLoadResult first = await store.LoadAsync(userId, cancellationToken);
        first.Document.IncomeSources.Add(new()
        {
            Id = Guid.NewGuid(),
            OwnerKey = userId,
            SourceLabel = "Salary",
            Cadence = IncomeCadence.Monthly,
            State = PatternConfirmationState.Confirmed,
        });
        await store.SaveAsync(userId, first.Document, first.ETag, cancellationToken);

        DocumentLoadResult second = await store.LoadAsync(userId, cancellationToken);
        await Assert.ThrowsAsync<DocumentStoreConcurrencyException>(() =>
            store.SaveAsync(userId, second.Document, first.ETag, cancellationToken));
    }
}
