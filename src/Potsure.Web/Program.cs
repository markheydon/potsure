using System.Globalization;
using Azure.Extensions.AspNetCore.DataProtection.Blobs;
using Azure.Storage.Blobs;
using BlazorBlueprint.Components;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Potsure.Data.Tenancy;
using Potsure.Infrastructure;
using Potsure.Infrastructure.Identity;
using Potsure.Infrastructure.Persistence;
using Potsure.Infrastructure.Tenancy;
using Potsure.Web.Components;
using Potsure.Web.Components.Account;
using Potsure.Web.Configuration;
using Potsure.Web.Features.Privacy;
using Potsure.Web.Services;
using Potsure.Web.Telemetry;
using Potsure.Web.Tenancy;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.ConfigurePotsureOpenTelemetry();

builder.Services.AddHttpContextAccessor();

builder.Services.Configure<DeploymentModeOptions>(
    builder.Configuration.GetSection(DeploymentModeOptions.SectionName));

DeploymentModeOptions deployment = builder.Configuration
    .GetSection(DeploymentModeOptions.SectionName)
    .Get<DeploymentModeOptions>() ?? new DeploymentModeOptions();

DeploymentModeStartupValidation.EnsureValid(deployment);

builder.Services.Configure<DocumentStoreOptions>(
    builder.Configuration.GetSection(DocumentStoreOptions.SectionName));

bool useBlobPersistence = !string.IsNullOrEmpty(builder.Configuration.GetConnectionString("userdata"));

if (useBlobPersistence)
{
    builder.AddAzureBlobContainerClient("userdata");
    builder.Services.AddSingleton<IUserDocumentStore, BlobUserDocumentStore>();
    builder.Services.AddSingleton<IIdentityDocumentStore, BlobIdentityDocumentStore>();
}
else
{
    builder.Services.AddPotsureFileDocumentStores();
}

IDataProtectionBuilder dataProtection = builder.Services.AddDataProtection();
if (useBlobPersistence)
{
    builder.Services.AddSingleton(sp =>
    {
        BlobContainerClient container = sp.GetRequiredService<BlobContainerClient>();
        return container.GetBlobClient(UserDocumentPathValidator.DataProtectionBlobName());
    });
    dataProtection.PersistKeysToAzureBlobStorage(sp =>
        sp.GetRequiredService<BlobClient>());
}
else
{
    string keysDirectory = Path.Combine(
        builder.Configuration.GetSection(DocumentStoreOptions.SectionName).Get<DocumentStoreOptions>()?.DataDirectory
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Potsure", "data"),
        "system");
    Directory.CreateDirectory(keysDirectory);
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));
}

if (deployment.Mode == DeploymentMode.LocalOnly)
{
    builder.Services.AddSingleton<ICurrentOwnerAccessor, LocalOnlyOwnerAccessor>();
    builder.Services.AddAuthorization();
    builder.Services.AddCascadingAuthenticationState();
}
else if (deployment.Mode == DeploymentMode.Hosted)
{
    builder.Services.AddSingleton<ICurrentOwnerAccessor, HttpContextOwnerAccessor>();
    builder.Services.AddHostedIdentity(builder.Configuration);
}

builder.Services.AddScoped<ReportDateRangeSessionState>();
builder.Services.AddScoped<ReauthenticationService>();
builder.Services.AddScoped<PasswordReauthenticationService>();
builder.Services.AddScoped<Potsure.Infrastructure.Features.Export.IExportReauthenticationGate, ExportReauthenticationGateAdapter>();
builder.Services.AddPotsureInfrastructureServices();

builder.Services.AddHealthChecks()
    .AddCheck("potsure-ready", () => HealthCheckResult.Healthy(), tags: ["ready"]);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddBlazorBlueprintComponents();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-GB");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-GB");

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    CultureInfo[] supported = [CultureInfo.GetCultureInfo("en-GB")];
    options.DefaultRequestCulture = new RequestCulture("en-GB");
    options.SupportedCultures = supported;
    options.SupportedUICultures = supported;
});

if (deployment.Mode == DeploymentMode.Hosted)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor
            | ForwardedHeaders.XForwardedProto
            | ForwardedHeaders.XForwardedHost;

        if (builder.Environment.IsDevelopment())
        {
            // Dev tunnels, GitHub Codespaces, and Aspire proxies are not in default known-proxy lists.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        }
    });
}

var app = builder.Build();

if (useBlobPersistence)
{
    BlobContainerClient blobContainer = app.Services.GetRequiredService<BlobContainerClient>();
    blobContainer.CreateIfNotExistsAsync().GetAwaiter().GetResult();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

if (deployment.Mode == DeploymentMode.Hosted)
{
    app.UseForwardedHeaders();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseRequestLocalization();

if (!app.Configuration.GetValue("Testing:DisableHttpsRedirection", false))
{
    app.UseHttpsRedirection();
}
app.UseAntiforgery();

if (deployment.Mode == DeploymentMode.Hosted)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapStaticAssets().AllowAnonymous();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

if (deployment.Mode == DeploymentMode.Hosted)
{
    app.MapAdditionalIdentityEndpoints();
}

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
}).AllowAnonymous();
app.MapHealthChecks("/alive", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("live"),
}).AllowAnonymous();

if (deployment.Mode == DeploymentMode.LocalOnly && !deployment.BindPublicEndpoints)
{
    app.Urls.Clear();
    app.Urls.Add("http://127.0.0.1:0");
}

app.Run();

public partial class Program;
