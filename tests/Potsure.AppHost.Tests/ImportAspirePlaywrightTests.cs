using System.Diagnostics;
using Microsoft.Playwright;

namespace Potsure.AppHost.Tests;

[Collection("PotsureAppHost")]
[Trait("Category", "AspireE2E")]
public sealed class ImportAspirePlaywrightTests(PotsureAppHostFixture host)
{
    [Fact(DisableParallelization = true)]
    public async Task Import_GoldenCsv_ShowsAcceptedTransactionCount()
    {
        AssertSkipWhenOptedOut();
        if (!host.IsStarted)
        {
            Assert.Skip("Aspire AppHost was not started.");
        }

        string fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        Assert.True(File.Exists(fixturePath));

        IPlaywright playwright = await Playwright.CreateAsync();
        IBrowser browser = await RequireChromiumAsync(playwright);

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

    [Fact(DisableParallelization = true)]
    public async Task Import_GoldenCsv_CompletesWithinTimeBudget()
    {
        AssertSkipWhenOptedOut();
        if (!host.IsStarted)
        {
            Assert.Skip("Aspire AppHost was not started.");
        }

        TimeSpan budget = AspireIntegrationTestTimeouts.ImportJourney;
        string fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "monzo-golden-valid.csv");
        Stopwatch stopwatch = Stopwatch.StartNew();

        IPlaywright playwright = await Playwright.CreateAsync();
        IBrowser browser = await RequireChromiumAsync(playwright);

        await using (browser)
        {
            await using IBrowserContext context = await CreateAuthenticatedContextAsync(browser);
            IPage page = await context.NewPageAsync();
            await UploadAndCompleteImportAsync(page, fixturePath);
            await page.GetByText("Import complete").WaitForAsync();
            stopwatch.Stop();

            Assert.True(
                stopwatch.Elapsed < budget,
                $"Import took {stopwatch.Elapsed.TotalSeconds:F1}s (budget {budget.TotalSeconds:F0}s).");
        }
    }

    private static void AssertSkipWhenOptedOut()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("POTSURE_SKIP_ASPIRE_E2E"), "1", StringComparison.Ordinal))
        {
            Assert.Skip("Aspire E2E skipped (POTSURE_SKIP_ASPIRE_E2E=1).");
        }

        if (string.Equals(Environment.GetEnvironmentVariable("POTSURE_SKIP_PLAYWRIGHT"), "1", StringComparison.Ordinal))
        {
            Assert.Skip("Playwright E2E skipped (POTSURE_SKIP_PLAYWRIGHT=1).");
        }
    }

    private static async Task<IBrowser> RequireChromiumAsync(IPlaywright playwright)
    {
        try
        {
            return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        }
        catch (PlaywrightException ex)
        {
            Assert.Fail(
                "Chromium is not available for Playwright E2E. Install browsers (see CI) or set POTSURE_SKIP_PLAYWRIGHT=1 locally. "
                + ex.Message);
            throw;
        }
    }

    private async Task<IBrowserContext> CreateAuthenticatedContextAsync(IBrowser browser)
    {
        IBrowserContext context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = host.ServerAddress,
            IgnoreHTTPSErrors = true,
        });
        IPage page = await context.NewPageAsync();
        await PlaywrightHostedAuth.AuthenticateNewUserAsync(
            host.ServerAddress,
            page,
            TestContext.Current.CancellationToken);
        await page.GotoAsync("/import");
        await page.GetByText("Upload CSV files").WaitForAsync();
        return context;
    }

    private static async Task UploadAndCompleteImportAsync(IPage page, string fixturePath)
    {
        await page.GotoAsync("/import");
        await page.GetByText("Upload CSV files").WaitForAsync();

        IFileChooser chooser = await page.RunAndWaitForFileChooserAsync(async () =>
        {
            await page.Locator("section[aria-labelledby='import-heading'] input[type='file']")
                .ClickAsync(new LocatorClickOptions { Force = true });
        });
        await chooser.SetFilesAsync(fixturePath);
        await page.GetByText("file(s) selected.").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });

        ILocator confirmMapping = page.GetByRole(AriaRole.Button, new() { Name = "Confirm mapping and import" });
        if (await confirmMapping.CountAsync() > 0)
        {
            await confirmMapping.ClickAsync(new LocatorClickOptions { Timeout = 60_000 });
            return;
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Import" })
            .ClickAsync(new LocatorClickOptions { Timeout = 60_000 });
    }
}
