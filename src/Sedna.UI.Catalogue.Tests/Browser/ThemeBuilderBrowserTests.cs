using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// <c>/theme-builder</c> through a real circuit: picking a colour changes the printed
/// <c>brand.css</c> and the page's own tokens together, because the page applies what it prints.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class ThemeBuilderBrowserTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task Picking_a_brand_colour_rethemes_the_page_and_changes_the_brand_css()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/theme-builder");

        const string Brand = "getComputedStyle(document.documentElement).getPropertyValue('--brand').trim()";
        Assert.Equal("#ff6b4a", await page.EvaluateAsync<string>("() => " + Brand));
        var before = await page.Locator("#theme-css pre").InnerTextAsync();

        await page.Locator("#theme-main-brand").FillAsync("#16a34a");

        await page.WaitForFunctionAsync($"() => {Brand} === '#16a34a'");
        await page.WaitForFunctionAsync(
            "() => document.querySelector('#theme-css pre').textContent.includes('--brand: #16a34a;')");

        var after = await page.Locator("#theme-css pre").InnerTextAsync();
        Assert.NotEqual(before, after);
        Assert.Contains("brand #16a34a", after, StringComparison.Ordinal);
        Assert.Equal("#16a34a", await page.Locator("#theme-main-brand-hex").InputValueAsync());

        // --brand-solid follows the main colour, on the library's own primary button. Waited on rather
        // than read once: the button transitions its background.
        await page.WaitForFunctionAsync("""
            () => {
                const probe = document.createElement('i');
                probe.style.color = 'var(--brand-solid)';
                document.body.append(probe);
                const expected = getComputedStyle(probe).color;
                probe.remove();
                return getComputedStyle(document.querySelector('.btn--brand.btn--solid')).backgroundColor === expected;
            }
            """);

        await page.CloseAsync();
    }

    [Fact]
    public async Task Editing_one_token_applies_it_writes_only_it_and_reset_takes_it_back()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/theme-builder");

        const string Radius = "getComputedStyle(document.documentElement).getPropertyValue('--radius-control').trim()";
        Assert.Equal("5px", await page.EvaluateAsync<string>("() => " + Radius));
        Assert.DoesNotContain("--radius-control", await page.Locator("#theme-css pre").InnerTextAsync(), StringComparison.Ordinal);

        // Found by name across every group, then set for dark: one declaration at :root.
        await page.Locator("#theme-filter").FillAsync("radius-control");
        var field = page.Locator("input[data-token='--radius-control'][data-token-variant='dark']");
        await field.FillAsync("12px");
        await field.PressAsync(Keys.Tab);

        await page.WaitForFunctionAsync($"() => {Radius} === '12px'");
        await page.WaitForFunctionAsync(
            "() => document.querySelector('#theme-css pre').textContent.includes('--radius-control: 12px;')");
        var css = await page.Locator("#theme-css pre").InnerTextAsync();
        Assert.DoesNotContain("data-variant", css, StringComparison.Ordinal);
        Assert.Contains("1 token changed", await page.Locator("#theme-changed").InnerTextAsync(), StringComparison.Ordinal);

        // A value that would end the declaration is refused on the field, and nothing changes.
        await field.FillAsync("1px; } body { display: none");
        await field.PressAsync(Keys.Tab);
        await page.Locator("#theme-editor .form-error").WaitForAsync();
        Assert.Equal("12px", await page.EvaluateAsync<string>("() => " + Radius));

        await page.Locator("#theme-reset-all").ClickAsync();
        await page.WaitForFunctionAsync($"() => {Radius} === '5px'");
        await page.WaitForFunctionAsync(
            "() => !document.querySelector('#theme-css pre').textContent.includes('--radius-control')");

        await page.CloseAsync();
    }
}
