using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>The tabs an app opens and closes, through a real circuit: the keyboard, the cross, the button in the panel and the last one gone.</summary>
[Collection(CatalogueAppCollection.Name)]
public class ClosableTabsDemoTests(CatalogueAppFixture app)
{
    private async Task<(IBrowserContext, IPage)> Open()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await app.GotoInteractiveAsync(page, "/tabs");
        return (context, page);
    }

    [BrowserFact]
    public async Task Orders_open_and_close_and_the_neighbour_takes_over()
    {
        var (context, page) = await Open();
        var list = page.GetByRole(AriaRole.Tablist, new() { Name = "Open orders" });
        ILocator Tab(string order) => list.GetByRole(AriaRole.Tab, new() { Name = order });
        async Task Selected(string order) => await Assertions.Expect(Tab(order)).ToHaveAttributeAsync("aria-selected", "true");

        await Tab("ORD-4244").ClickAsync();
        await Selected("ORD-4244");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open another order" }).ClickAsync();
        await Selected("ORD-4251");

        // By the key, by the cross and by the button in the panel.
        await Tab("ORD-4251").FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        await Assertions.Expect(Tab("ORD-4251")).ToHaveCountAsync(0);
        await Selected("ORD-4250");
        await list.Locator(".tab-item", new() { HasText = "ORD-4250" }).Locator(".tab-close").ClickAsync();
        await Selected("ORD-4244");
        await page.GetByRole(AriaRole.Button, new() { Name = "Close ORD-4244" }).ClickAsync();
        await Selected("ORD-4209");
        await page.GetByRole(AriaRole.Button, new() { Name = "Close ORD-4209" }).ClickAsync();
        await Assertions.Expect(page.Locator("p.lede", new() { HasText = "No order is open." })).ToBeVisibleAsync();

        await context.CloseAsync();
    }
}
