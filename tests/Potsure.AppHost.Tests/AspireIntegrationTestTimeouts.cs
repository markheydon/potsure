namespace Potsure.AppHost.Tests;

internal static class AspireIntegrationTestTimeouts
{
    public static TimeSpan Default { get; } =
        Environment.GetEnvironmentVariable("CI") is not null
            ? TimeSpan.FromMinutes(5)
            : TimeSpan.FromSeconds(30);

    public static TimeSpan ImportJourney { get; } =
        Environment.GetEnvironmentVariable("CI") is not null
            ? TimeSpan.FromSeconds(60)
            : TimeSpan.FromSeconds(30);
}
