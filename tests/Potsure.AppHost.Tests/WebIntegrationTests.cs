namespace Potsure.AppHost.Tests;

[Collection("PotsureAppHost")]
public sealed class WebIntegrationTests(PotsureAppHostFixture host)
{
    [Fact]
    public async Task Web_Health_ReturnsOk()
    {
        AspireE2ETestSkips.AssertWhenOptedOut();
        if (!host.IsStarted)
        {
            Assert.Skip("Aspire AppHost was not started.");
        }

        using HttpClient client = host.App.CreateHttpClient("web", "http");
        using HttpResponseMessage response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
