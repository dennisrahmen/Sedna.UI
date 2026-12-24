using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The site's own links that are no running text, its name in the topbar and a section's link icon, carry no
/// underline. The library underlines every link that is not one of its families, and these are the site's own classes.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class ChromeLinkTests(CatalogueAppFixture app)
{
    [Theory]
    [InlineData(390)]
    [InlineData(1280)]
    public async Task The_sites_name_and_the_section_links_are_not_underlined(int width)
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/button");
        try
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.Equal(width < 900, await page.Locator(".cat-topbrand").IsVisibleAsync());
            var links = page.Locator(".cat-topbrand, .cat-anchor");
            Assert.True(await links.CountAsync() > 1, "The page has no site name or no section links.");
            Assert.Equal(["none"], await links.EvaluateAllAsync<string[]>("all => [...new Set(all.map(a => getComputedStyle(a).textDecorationLine))]"));
        }
        finally { await page.CloseAsync(); }
    }
}
