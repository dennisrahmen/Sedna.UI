using Microsoft.Playwright;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The Tokens and Branding pages read every token's value in the browser and send it through the circuit.
/// A colour worked out from a main colour is a formula a thousand characters long, and all of them together
/// were over what SignalR carries in one message, which took the circuit down.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class TokenValuesTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task A_colour_crosses_the_circuit_as_the_colour_it_paints_and_the_page_stays_up()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/tokens");

        var values = await page.EvaluateAsync<Dictionary<string, string>>(
            "names => sednaUiCatalogue.readTokenValues(names)", TokenGroups.AllTokens.ToArray());

        Assert.Matches("^#[0-9a-f]{6}$", values["--coral-600"]);
        Assert.Matches("^#[0-9a-f]{6}$", values["--on-solid"]);
        Assert.DoesNotContain(values, v => v.Value.Contains("color(from", StringComparison.Ordinal) || v.Value.Contains("oklch(", StringComparison.Ordinal) || v.Value.Contains("srgb-linear", StringComparison.Ordinal));
        Assert.True(values.Sum(v => v.Key.Length + v.Value.Length) < 24_000, "The values are too large for one message.");

        // The circuit is up: the page answers a click after it has rendered the values.
        await page.Locator("#cat-search").ClickAsync();
        Assert.Empty(await page.Locator(".components-reconnect-show:visible").AllAsync());
        await page.CloseAsync();
    }

    [Fact]
    public async Task The_branding_page_shows_no_formula()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/branding");
        await page.WaitForFunctionAsync("() => /#[0-9a-f]{6}/.test(document.querySelector('main').innerText)");
        Assert.DoesNotContain("color(", await page.Locator("main").InnerTextAsync(), StringComparison.Ordinal);
        await page.CloseAsync();
    }
}
