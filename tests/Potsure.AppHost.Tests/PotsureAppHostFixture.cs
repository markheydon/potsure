using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Potsure.AppHost.Tests;

[CollectionDefinition("PotsureAppHost")]
public sealed class PotsureAppHostTestSuite : ICollectionFixture<PotsureAppHostFixture>;

/// <summary>
/// Starts <see cref="Projects.Potsure_AppHost"/> once per test collection with Azurite and the modelled <c>userdata</c> reference.
/// </summary>
public sealed class PotsureAppHostFixture : Xunit.IAsyncLifetime, IAsyncDisposable
{
    private DistributedApplication? app;
    private string? serverAddress;

    public DistributedApplication App =>
        app ?? throw new InvalidOperationException("The Aspire AppHost has not been started for this collection.");

    public string ServerAddress =>
        serverAddress ?? throw new InvalidOperationException("The web resource address is not available.");

    public bool IsStarted => app is not null;

    public async ValueTask InitializeAsync()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("POTSURE_SKIP_ASPIRE_E2E"), "1", StringComparison.Ordinal))
        {
            return;
        }

        TimeSpan timeout = AspireIntegrationTestTimeouts.Default;
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        Environment.SetEnvironmentVariable("POTSURE_ASPIRE_INTEGRATION_TESTS", "1");

        IDistributedApplicationTestingBuilder appHost =
            await DistributedApplicationTestingBuilder.CreateAsync<Projects.Potsure_AppHost>(cancellationToken);

        DistributedApplication built = await appHost.BuildAsync(cancellationToken).WaitAsync(timeout, cancellationToken);
        app = built;

        await app.StartAsync(cancellationToken).WaitAsync(timeout, cancellationToken);

        using CancellationTokenSource resourceCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        resourceCts.CancelAfter(timeout);

        await app.ResourceNotifications.WaitForResourceHealthyAsync("userdata", resourceCts.Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("web", resourceCts.Token);

        using HttpClient webClient = app.CreateHttpClient("web", "http");
        serverAddress = webClient.BaseAddress?.ToString().TrimEnd('/') ?? throw new InvalidOperationException("Web client has no base address.");
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
            app = null;
        }
    }
}
