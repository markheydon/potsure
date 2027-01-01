using System.Diagnostics;
using Microsoft.Playwright;

namespace Potsure.Web.Tests;

[Collection("Playwright")]
[Trait("Category", "Playwright")]
public sealed class ImportPlaywrightTests
{
    private const string FileInputSelector =
        "section[aria-labelledby='import-heading'] input[type='file']";

    private readonly PlaywrightWebHostFixture _host;

    public ImportPlaywrightTests(PlaywrightWebHostFixture host) => _host = host;

    [Fact(DisableParallelization = true)]
    public async Task Import_GoldenCsv_ShowsAcceptedTransactionCount()
    {
        AssertSkipPlaywrightWhenOptedOut();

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
            Assert.Contains("Net new stored", pageText, StringComparison.Ordinal);
            Assert.Contains("8", pageText, StringComparison.Ordinal);
        }
    }

    [Fact(DisableParallelization = true)]
    public async Task Import_GoldenCsv_CompletesWithinThirtySeconds()
    {
        AssertSkipPlaywrightWhenOptedOut();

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

            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), $"Import took {stopwatch.Elapsed.TotalSeconds:F1}s");
        }
    }

    private static void AssertSkipPlaywrightWhenOptedOut()
    {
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
            BaseURL = _host.ServerAddress,
        });
        IPage page = await context.NewPageAsync();
        await _host.AuthenticateNewUserAsync(page, TestContext.Current.CancellationToken);
        await page.GotoAsync("/import");
        await page.GetByText("Upload CSV files").WaitForAsync();
        return context;
    }

    private static async Task UploadAndCompleteImportAsync(IPage page, string fixturePath)
    {
        await page.GotoAsync("/import");
        await page.GetByText("Upload CSV files").WaitForAsync();

        ILocator fileInput = page.Locator(FileInputSelector).Last;
        await fileInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 60_000,
        });
        await WaitForSizedFileInputAsync(page);

        IFileChooser chooser = await page.RunAndWaitForFileChooserAsync(async () =>
        {
            await fileInput.ClickAsync(new LocatorClickOptions { Timeout = 60_000 });
        });
        await chooser.SetFilesAsync(fixturePath);
        await page.GetByRole(AriaRole.Button, new() { Name = "Confirm mapping and import" })
            .WaitForAsync(new LocatorWaitForOptions { Timeout = 120_000 });
        await page.GetByRole(AriaRole.Button, new() { Name = "Confirm mapping and import" })
            .ClickAsync(new LocatorClickOptions { Timeout = 60_000 });
    }

    /// <summary>
    /// Waits until the dropzone file input has been laid out.
    /// </summary>
    /// <remarks>
    /// The upload input is an absolutely positioned transparent overlay on the dropzone, so it
    /// has no size until the dropzone has been laid out. The wizard is prerendered, so the
    /// "Upload CSV files" text can be observed before the overlay has any dimensions. A click
    /// on a zero-sized element fails outright, so the upload would fail intermittently.
    /// </remarks>
    private static Task<IJSHandle> WaitForSizedFileInputAsync(IPage page) =>
        page.WaitForFunctionAsync(
            $$"""
            () => {
                const input = document.querySelector("{{FileInputSelector}}");
                if (!input) {
                    return false;
                }
                const rect = input.getBoundingClientRect();
                return rect.width > 0 && rect.height > 0;
            }
            """,
            null,
            new PageWaitForFunctionOptions { Timeout = 60_000, PollingInterval = 50 });
}
