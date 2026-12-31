namespace Potsure.AppHost.Tests;

internal static class AspireE2ETestSkips
{
    public static void AssertWhenOptedOut()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("POTSURE_SKIP_ASPIRE_E2E"), "1", StringComparison.Ordinal))
        {
            Assert.Skip("Aspire integration tests skipped (POTSURE_SKIP_ASPIRE_E2E=1).");
        }
    }
}
