using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The site's own frame: the header at every width, the navigation, search and appearance settings
/// without a circuit, and what a page looks like on a phone.
/// </summary>
/// <remarks>
/// "Without a circuit" is a request to its address refused, so a page that never connects: a slow
/// connection, a proxy that lets no WebSocket through, or a server that is restarting.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class SiteShellTests(CatalogueAppFixture app)
{
    private async Task<IPage> WithoutCircuit(int width, string route = "/table")
    {
        var page = await app.Browser!.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = 780 } });
        await page.RouteAsync("**/_blazor/**", r => r.AbortAsync());
        await page.GotoAsync(app.Url(route));
        return page;
    }

    [BrowserFact]
    public async Task The_header_fits_at_every_width()
    {
        var page = await app.OpenInteractiveAsync("/table");
        var problems = new List<string>();
        for (var width = 320; width <= 1280; width += 20)
        {
            await page.SetViewportSizeAsync(width, 700);
            await Js.Frames(page);
            problems.AddRange(await page.EvaluateAsync<string[]>("""
                () => {
                  const parts = [...document.querySelector('.layout > .content > .topbar').children]
                    .filter(e => e.getBoundingClientRect().width > 0);
                  const found = [];
                  parts.forEach((part, i) => {
                    const box = part.getBoundingClientRect(), before = i && parts[i - 1].getBoundingClientRect();
                    if (i && box.left < before.right - 1) found.push(`${innerWidth}: ${part.className} lies on ${parts[i - 1].className}`);
                    if (box.right > innerWidth + 1) found.push(`${innerWidth}: ${part.className} ends outside the window`);
                  });
                  return found;
                }
                """));
        }

        await page.CloseAsync();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [BrowserFact]
    public async Task On_a_phone_the_navigation_opens_and_closes_without_a_circuit()
    {
        var page = await WithoutCircuit(390);
        var drawer = page.Locator("#cat-nav");

        Assert.False(await drawer.IsVisibleAsync());
        await page.Locator(".cat-burger").ClickAsync();
        await drawer.Locator(".nav-link[href='/table']").WaitForAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('cat-nav').contains(document.activeElement)"));

        await page.Keyboard.PressAsync("Escape");
        await drawer.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('cat-burger')"));

        // The search is a dialog on a phone, and gives the focus back the same way.
        await page.Locator("[data-cat-search]").ClickAsync();
        var palette = page.Locator("dialog.palette");
        await palette.WaitForAsync();
        await page.Keyboard.PressAsync("Escape");
        await palette.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.matches('[data-cat-search]')"));
        await page.CloseAsync();
    }

    [BrowserTheory]
    [InlineData(390)]
    [InlineData(1280)]
    public async Task A_reader_searches_without_a_circuit(int width)
    {
        var page = await WithoutCircuit(width);
        var requests = new List<string>();
        page.Request += (_, r) => { if (r.Url.Contains("search-index", StringComparison.Ordinal)) requests.Add(r.Url); };

        if (width < 640) await page.Locator("[data-cat-search]").ClickAsync();
        else await page.Locator("#cat-search").FocusAsync();
        await page.Keyboard.TypeAsync("modal");
        var result = width < 640
            ? page.Locator("dialog.palette .palette-item", new() { Has = page.GetByText("Modal", new() { Exact = true }) }).First
            : page.Locator(".search-item[href='/modal']").First;
        await result.WaitForAsync();
        Assert.Single(requests);

        await result.ClickAsync();
        await page.WaitForURLAsync("**/modal");
        await page.CloseAsync();
    }

    [BrowserFact]
    public async Task The_theme_and_the_display_settings_change_without_a_circuit_and_stay()
    {
        var page = await WithoutCircuit(390);
        const string Applied = "() => [document.documentElement.dataset.variant, document.documentElement.dataset.density]";

        var before = await page.EvaluateAsync<string[]>(Applied);
        await page.Locator("button[data-cat-setting='variant']").ClickAsync();
        await page.Locator(".cat-display > button").ClickAsync();
        await page.Locator(".cat-display [data-cat-setting='density']").CheckAsync();
        var after = await page.EvaluateAsync<string[]>(Applied);
        Assert.NotEqual(before[0], after[0]);
        Assert.Equal("compact", after[1]);

        await page.ReloadAsync();
        Assert.Equal(after, await page.EvaluateAsync<string[]>(Applied));
        await page.CloseAsync();
    }

    [BrowserTheory]
    [InlineData(false, null)]
    [InlineData(true, "off")]
    public async Task High_contrast_is_switched_on_and_off_in_the_display_menu(bool systemAsks, string? off)
    {
        var page = await WithoutCircuit(390);
        if (systemAsks) await page.EmulateMediaAsync(new() { Contrast = Contrast.More });
        const string Applied = "() => document.documentElement.getAttribute('data-contrast')";
        const string Page = "() => getComputedStyle(document.documentElement).getPropertyValue('--sidebar-bg')";
        var normal = await page.EvaluateAsync<string>(Page);

        await page.Locator(".cat-display > button").ClickAsync();
        var box = page.Locator(".cat-display").GetByLabel("High contrast");
        await box.CheckAsync();
        Assert.Equal("more", await page.EvaluateAsync<string?>(Applied));
        if (!systemAsks) Assert.NotEqual(normal, await page.EvaluateAsync<string>(Page));

        await box.UncheckAsync();
        Assert.Equal(off, await page.EvaluateAsync<string?>(Applied));
        await page.CloseAsync();
    }

    [BrowserFact]
    public async Task On_a_phone_the_contents_are_folded_under_the_opening_text()
    {
        var page = await app.OpenInteractiveAsync("/table");
        var folded = page.Locator(".cat-toc-folded");
        Assert.False(await folded.IsVisibleAsync());

        await page.SetViewportSizeAsync(390, 780);
        await folded.WaitForAsync();
        Assert.False(await page.Locator(".cat-toc").IsVisibleAsync());
        var link = folded.Locator(".page-toc-link").First;
        Assert.False(await link.IsVisibleAsync());
        await folded.Locator("summary").ClickAsync();
        await link.ClickAsync();
        await page.WaitForFunctionAsync("id => document.activeElement.id === id || document.activeElement.querySelector('#' + id)",
            (await link.GetAttributeAsync("href"))![1..]);
        await page.CloseAsync();
    }

    [BrowserTheory]
    [InlineData(320)]
    [InlineData(390)]
    [InlineData(700)]
    [Trait(ScanKind.Name, ScanKind.Scan)]
    public async Task No_page_scrolls_sideways(int width)
    {
        var page = await app.Browser!.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = 800 } });
        var problems = new List<string>();
        foreach (var route in RoutedPages.Scanned)
        {
            await RouteWait.Of(route, page.GotoAsync(app.Url(route)), "opening the page");
            var wide = await RouteWait.Of(route, page.EvaluateAsync<int>("""
                () => Math.max(document.documentElement.scrollWidth - innerWidth,
                  document.querySelector('.layout > .content > .page').scrollWidth - document.querySelector('.layout > .content > .page').clientWidth)
                """), "reading the page");
            if (wide > 1) problems.Add($"{route} scrolls {wide}px sideways at {width}px");
        }

        await page.CloseAsync();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [BrowserFact]
    [Trait(ScanKind.Name, ScanKind.Scan)]
    public async Task No_two_elements_of_a_page_share_an_id()
    {
        var page = await app.Browser!.NewPageAsync();
        await page.RouteAsync("**/_blazor/**", r => r.AbortAsync());
        var problems = new List<string>();
        foreach (var route in RoutedPages.Scanned)
        {
            await RouteWait.Of(route, page.GotoAsync(app.Url(route)), "opening the page");
            var twice = await RouteWait.Of(route, page.EvaluateAsync<string[]>("""
                () => { const seen = new Set(), twice = new Set();
                  for (const e of document.querySelectorAll('[id]')) { if (seen.has(e.id)) twice.add(e.id); seen.add(e.id); }
                  return [...twice]; }
                """), "reading the page");
            problems.AddRange(twice.Select(id => $"{route}: #{id}"));
        }

        await page.CloseAsync();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }
}
