using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Potsure.Web.Tests;

[CollectionDefinition("Playwright")]
public sealed class PlaywrightTestSuite : ICollectionFixture<PlaywrightWebHostFixture>;

public sealed class PlaywrightWebHostFixture : IDisposable
{
    private readonly PlaywrightPotsureWebApplicationFactory factory = new();
    private bool started;

    public string ServerAddress
    {
        get
        {
            EnsureStarted();
            return factory.ServerAddress;
        }
    }

    public async Task AuthenticateNewUserAsync(IPage page, CancellationToken cancellationToken)
    {
        string email = $"import-e2e-{Guid.NewGuid():N}@example.com";
        const string password = "Password1";
        CookieContainer cookieJar = new();
        using HttpClientHandler handler = new()
        {
            CookieContainer = cookieJar,
            UseCookies = true,
            AllowAutoRedirect = false,
        };
        using HttpClient client = new(handler) { BaseAddress = new Uri(ServerAddress) };

        string registerToken = await GetAntiforgeryTokenAsync(client, "/Account/Register", cancellationToken);
        using HttpResponseMessage registerPost = await client.PostAsync(
            "/Account/Register",
            BuildRegisterForm(email, password, registerToken),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, registerPost.StatusCode);

        Uri baseUri = new(ServerAddress);
        List<Microsoft.Playwright.Cookie> playwrightCookies = [];
        foreach (System.Net.Cookie cookie in cookieJar.GetCookies(baseUri))
        {
            playwrightCookies.Add(new Microsoft.Playwright.Cookie
            {
                Name = cookie.Name,
                Value = cookie.Value,
                Domain = baseUri.Host,
                Path = cookie.Path,
                HttpOnly = cookie.HttpOnly,
                Secure = cookie.Secure,
            });
        }

        await page.Context.AddCookiesAsync(playwrightCookies);
    }

    public void Dispose() => factory.Dispose();

    private void EnsureStarted()
    {
        if (started)
        {
            return;
        }

        try
        {
            _ = factory.CreateClient();
        }
        catch (InvalidCastException)
        {
            // Kestrel-only host; listening address is set in CreateHost.
        }

        _ = factory.ServerAddress;
        started = true;
    }

    private static async Task<string> GetAntiforgeryTokenAsync(
        HttpClient client,
        string path,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.GetAsync(path, cancellationToken);
        response.EnsureSuccessStatusCode();
        string html = await response.Content.ReadAsStringAsync(cancellationToken);
        return ExtractAntiforgeryToken(html);
    }

    private static FormUrlEncodedContent BuildRegisterForm(string email, string password, string antiforgeryToken)
    {
        Dictionary<string, string> fields = new()
        {
            ["_handler"] = "register",
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.ConfirmPassword"] = password,
            ["__RequestVerificationToken"] = antiforgeryToken,
        };

        return new FormUrlEncodedContent(fields);
    }

    private static string ExtractAntiforgeryToken(string html)
    {
        Match match = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }

        match = Regex.Match(
            html,
            "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups[1].Value : string.Empty;
    }
}
