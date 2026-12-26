using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>The picture crop in a Blazor app: the area reaches the app's field, and the app's shape reaches the frame.</summary>
[Collection(CatalogueAppCollection.Name)]
public class CropDemoTests(CatalogueAppFixture app)
{
    private async Task<(IBrowserContext, IPage)> Open()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await app.GotoInteractiveAsync(page, "/form-crop");
        return (context, page);
    }

    [BrowserFact]
    public async Task The_area_and_the_shape_go_both_ways()
    {
        var (context, page) = await Open();
        var demo = page.Locator(".sedna-stack", new() { HasText = "Photo by Hannes Egler" }).First;
        await demo.ScrollIntoViewIfNeededAsync();
        var frame = demo.Locator("[data-crop-frame]");
        await Assertions.Expect(demo).ToContainTextAsync("Keep 280 × 280 pixels, 0 from the left and 0 from the top.");

        await demo.GetByLabel("Wide").CheckAsync();
        await Assertions.Expect(demo).ToContainTextAsync(new Regex(@"Keep 280 × 15[78] pixels"));
        await frame.FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Assertions.Expect(demo).Not.ToContainTextAsync("61 from the top");
        await demo.GetByLabel("Any").CheckAsync();
        await page.WaitForFunctionAsync("() => [...document.querySelectorAll('.form-crop')].some(c => !c.hasAttribute('data-crop-ratio') && c.querySelectorAll('.form-crop-handle').length === 8)");

        await context.CloseAsync();
    }
}
