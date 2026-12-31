namespace Potsure.Web.Tests;

public sealed class HostReconnectMarkupTests
{
    [Fact]
    public void AppRazor_IncludesBlazorBlueprintReconnectDialogMarkup()
    {
        string path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "src", "Potsure.Web", "App.razor"));

        string markup = File.ReadAllText(path);

        Assert.Contains("id=\"components-reconnect-modal\"", markup, StringComparison.Ordinal);
        Assert.Contains("class=\"bb-reconnect-dialog\"", markup, StringComparison.Ordinal);
        Assert.Contains("data-when=\"show retrying\"", markup, StringComparison.Ordinal);
        Assert.Contains("id=\"components-reconnect-current-attempt\"", markup, StringComparison.Ordinal);
    }
}
