using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The settings panel on <c>/script</c> through a real Blazor circuit: the contrast choice reaches the
/// document's <c>data-contrast</c> through <c>ISednaSettings</c>, and "Back to the defaults" hands it back to the system.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class SettingsPanelBlazorTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task The_contrast_choice_sets_the_attribute_and_the_defaults_give_it_back_to_the_system()
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.Url("/script"), new() { WaitUntil = WaitUntilState.Load });
        await page.WaitForSelectorAsync("[data-interactive='true']", new() { Timeout = 15_000 });
        var attribute = "() => document.documentElement.getAttribute('data-contrast')";

        await page.Locator("label:has(input[name='ex-contrast'])", new() { HasText = "High" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.documentElement.getAttribute('data-contrast') === 'more'");

        await page.Locator("label:has(input[name='ex-contrast'])", new() { HasText = "Normal" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.documentElement.getAttribute('data-contrast') === 'off'");

        await page.GetByRole(AriaRole.Button, new() { Name = "Back to the defaults" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !document.documentElement.hasAttribute('data-contrast')");
        Assert.Null(await page.EvaluateAsync<string?>(attribute));

        await context.CloseAsync();
    }
}
