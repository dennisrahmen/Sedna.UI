using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The two halves of the fixture every browser test here stands on: the browser and the running app.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class GateTests(CatalogueAppFixture app)
{
    [BrowserFact]
    public void A_browser_is_available() => Assert.Equal(BrowserEngine.Name, app.Browser.BrowserType.Name);

    [Fact]
    public async Task The_app_is_listening()
    {
        // Not gated on the browser: this is the other half of the fixture, and it
        // is worth knowing which one is broken.
        var response = await app.Client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.True(response.IsSuccessStatusCode,
            $"GET /health returned {(int)response.StatusCode}. Railway's healthcheck uses this, "
            + "and a deploy never goes live without it.");
    }
}
