var builder = DistributedApplication.CreateBuilder(args);

var aca = builder.AddAzureContainerAppEnvironment("aca");

var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(azurite => azurite
        .WithDataVolume("potsure-userdata")
        .WithLifetime(ContainerLifetime.Persistent));

var userdata = storage.AddBlobContainer("userdata", blobContainerName: "potsure-userdata");

var web = builder.AddDotnetProject("web", "../Potsure.Web/Potsure.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithEndpoint("http", endpoint => endpoint.Port = 5191)
    .WithHttpHealthCheck("/health", statusCode: 200, endpointName: "http")
    .WithReference(userdata)
    .WaitFor(userdata)
    .WithEnvironment("Deployment__Mode", "Hosted")
    .WithComputeEnvironment(aca)
    .PublishAsAzureContainerApp((_, _) => { });

bool disableHttpsForIntegrationTests =
    string.Equals(Environment.GetEnvironmentVariable("POTSURE_ASPIRE_INTEGRATION_TESTS"), "1", StringComparison.Ordinal)
    || string.Equals(builder.Configuration["Testing:DisableHttpsRedirection"], "true", StringComparison.OrdinalIgnoreCase);

if (disableHttpsForIntegrationTests)
{
    web.WithEnvironment("Testing__DisableHttpsRedirection", "true");
}

builder.Build().Run();
