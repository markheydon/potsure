using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Potsure.Infrastructure;
using Potsure.Infrastructure.Identity;
using Potsure.Infrastructure.Persistence;

namespace Potsure.Web.Tests;

/// <summary>
/// Kestrel-only factory so Playwright can drive the app over real HTTP (no in-process TestServer).
/// Uses file document stores instead of the AppHost <c>userdata</c> blob reference for fast UI smoke; see <c>Potsure.AppHost.Tests</c> AspireE2E tier.
/// </summary>
public sealed class PlaywrightPotsureWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string dataDirectory = Path.Combine(Path.GetTempPath(), "potsure-playwright", Guid.NewGuid().ToString());
    private string? serverAddress;

    public string ServerAddress =>
        serverAddress ?? throw new InvalidOperationException("Playwright Kestrel host has not started.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Deployment:Mode", "Hosted");
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            RemoveService<IUserDocumentStore>(services);
            RemoveService<IIdentityDocumentStore>(services);
            services.AddPotsureFileDocumentStores(options => options.DataDirectory = dataDirectory);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureWebHost(webHostBuilder =>
        {
            webHostBuilder.UseKestrel();
            webHostBuilder.UseUrls("http://127.0.0.1:0");
        });

        IHost host = builder.Build();
        host.Start();

        IServer server = host.Services.GetRequiredService<IServer>();
        IServerAddressesFeature? addresses = server.Features.Get<IServerAddressesFeature>();
        serverAddress = NormalizeLoopback(addresses?.Addresses.FirstOrDefault()
            ?? throw new InvalidOperationException("Kestrel did not bind a listener."));

        return host;
    }

    private static string NormalizeLoopback(string address) =>
        address.Replace("://[::]", "://127.0.0.1", StringComparison.Ordinal)
            .Replace("://0.0.0.0", "://127.0.0.1", StringComparison.Ordinal)
            .TrimEnd('/');

    private static void RemoveService<TService>(IServiceCollection services)
    {
        foreach (ServiceDescriptor descriptor in services.Where(d => d.ServiceType == typeof(TService)).ToList())
        {
            services.Remove(descriptor);
        }
    }
}
