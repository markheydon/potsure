using System.Diagnostics;
using Microsoft.Playwright;

namespace Potsure.Web.Tests;

[Trait("Category", "Playwright")]
public sealed class ImportPlaywrightTests : IClassFixture<PotsureWebApplicationFactory>
{
    private readonly PotsureWebApplicationFactory _factory;

    public ImportPlaywrightTests(PotsureWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Import_GoldenCsv_ShowsAcceptedTransactionCount()
    {
        if (ShouldSkipPlaywright())
        {
            return;
        }

        string fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        Assert.True(File.Exists(fixturePath));

        IPlaywright playwright = await Playwright.CreateAsync();
        IBrowser? browser = await TryLaunchChromiumAsync(playwright);
        if (browser is null)
        {
            return;
        }

        await using (browser)
        {
            await using IBrowserContext context = await CreateAuthenticatedContextAsync(browser);
            IPage page = await context.NewPageAsync();
            await UploadAndCompleteImportAsync(page, fixturePath);
            await page.GetByText("Import complete").WaitForAsync();

            string pageText = await page.InnerTextAsync("body");
            Assert.Contains("New transactions", pageText, StringComparison.Ordinal);
            Assert.Contains("8", pageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Import_GoldenCsv_CompletesWithinThirtySeconds()
    {
        if (ShouldSkipPlaywright())
        {
            return;
        }

        string fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        Stopwatch stopwatch = Stopwatch.StartNew();

        IPlaywright playwright = await Playwright.CreateAsync();
        IBrowser? browser = await TryLaunchChromiumAsync(playwright);
        if (browser is null)
        {
            return;
        }

        await using (browser)
        {
            await using IBrowserContext context = await CreateAuthenticatedContextAsync(browser);
            IPage page = await context.NewPageAsync();
            await UploadAndCompleteImportAsync(page, fixturePath);
            await page.GetByText("Import complete").WaitForAsync();
            stopwatch.Stop();

            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), $"Import took {stopwatch.Elapsed.TotalSeconds:F1}s");
        }
    }

    private static bool ShouldSkipPlaywright() =>
        string.Equals(Environment.GetEnvironmentVariable("POTSURE_SKIP_PLAYWRIGHT"), "1", StringComparison.Ordinal);

    private static async Task<IBrowser?> TryLaunchChromiumAsync(IPlaywright playwright)
    {
        try
        {
            return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        }
        catch (PlaywrightException)
        {
            return null;
        }
    }

    private async Task<IBrowserContext> CreateAuthenticatedContextAsync(IBrowser browser)
    {
        string baseAddress = _factory.Server.BaseAddress.ToString().TrimEnd('/');
        string email = $"import-e2e-{Guid.NewGuid():N}@example.com";
        const string password = "Password1";

        IBrowserContext context = await browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = baseAddress });
        IPage page = await context.NewPageAsync();
        await page.GotoAsync("/Account/Register");
        await page.FillAsync("input[name='Input.Email']", email);
        await page.FillAsync("input[name='Input.Password']", password);
        await page.FillAsync("input[name='Input.ConfirmPassword']", password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Register" }).ClickAsync();
        await page.WaitForURLAsync("**/");
        await page.GotoAsync("/import");
        return context;
    }

    private static async Task UploadAndCompleteImportAsync(IPage page, string fixturePath)
    {
        await page.Locator("input[type='file']").SetInputFilesAsync(fixturePath);
        await page.GetByRole(AriaRole.Button, new() { Name = "Confirm mapping and import" }).ClickAsync();
    }
}
