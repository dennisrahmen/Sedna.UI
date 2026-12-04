using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// A link to somewhere on the page being read keeps the reader on it, in the running
/// Blazor app.
/// </summary>
/// <remarks>
/// The host page's <c>&lt;base href="/"&gt;</c> resolves a bare <c>#id</c> against the
/// root, and the router follows it: a skip link and a validation summary both opened
/// the landing page, and every <c>href="#"</c> placeholder in a demo did the same. The
/// library's fixture tests prove the script with a base and no Blazor; these prove it
/// against Blazor's own link interception, which is the half a fixture cannot have.
///
/// The short settle after the clicks is the one wait here that is not on a signal:
/// the assertion is that nothing happens, and the router answers a click it
/// intercepted within a few milliseconds.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class SamePageLinkTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task The_skip_link_moves_focus_to_the_content_without_leaving_the_page()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/button");

        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("skip-link", await page.EvaluateAsync<string>("() => document.activeElement.className"));

        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 'main'");

        Assert.Equal("/button", await page.EvaluateAsync<string>("() => location.pathname"));
        Assert.Equal("main", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await page.CloseAsync();
    }

    [Fact]
    public async Task A_validation_summary_link_focuses_its_field()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/alert");

        await page.Locator(".ex-demo a[href='#vs-email']").ClickAsync();
        await page.WaitForFunctionAsync("() => document.activeElement.id === 'vs-email'");

        Assert.Equal("/alert", await page.EvaluateAsync<string>("() => location.pathname"));
        Assert.Equal("vs-email", await page.EvaluateAsync<string>("() => document.activeElement.id"));

        await page.CloseAsync();
    }

    public static TheoryData<string> Routes()
    {
        var data = new TheoryData<string>();
        // Off the landing page, because a link that goes to "/" from "/" cannot be seen
        // to have gone anywhere.
        foreach (var route in RoutedPages.All.Where(r => r != "/")) data.Add(route);
        Assert.NotEmpty(data);
        return data;
    }

    /// <summary>
    /// One page per test, so a page that stalls is the one test that names it and every other page
    /// still reports; a single test that walked every page was silent until the last one answered.
    /// Each call that waits on the browser is bounded and says what it waited for.
    /// </summary>
    [Theory]
    [MemberData(nameof(Routes))]
    public async Task A_placeholder_link_in_a_demo_does_not_leave_the_page(string route)
    {
        if (app.NoBrowser) return;

        var page = await Bounded.Within(app.OpenAsync(route), Bounded.Start, $"{route}: opening the page");
        try
        {
            var count = await Bounded.Within(page.Locator(".ex-demo a[href='#']").CountAsync(), Bounded.Stop, $"{route}: counting the placeholder links");
            if (count == 0) return;

            await page.WaitForSelectorAsync("[data-interactive='true']", new() { Timeout = 15_000 });
            await Bounded.Within(Js.Run(page,
                "() => document.querySelectorAll('.ex-demo a[href=\"#\"]').forEach(a => a.click())"), Bounded.Stop, $"{route}: clicking the placeholder links");
            // A navigation would have begun by now: the page's own time, not the test's.
            await Bounded.Within(Js.Frames(page, 10), Bounded.Stop, $"{route}: waiting for the page to settle");

            var path = await Bounded.Within(page.EvaluateAsync<string>("() => location.pathname"), Bounded.Stop, $"{route}: reading where the page is");
            Assert.True(path == route, $"{route}: a placeholder link in a demo went to {path}");
        }
        finally
        {
            await Bounded.Within(page.CloseAsync(), Bounded.Stop, $"{route}: closing the page");
        }
    }

    /// <summary>The vacuity guard: examples that stopped writing a placeholder link would pass every page above.</summary>
    [Fact]
    public void Enough_examples_write_a_placeholder_link_to_click()
    {
        var written = Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*.razor", SearchOption.AllDirectories)
            .Sum(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "<a\\b[^>]*\\bhref=\"#\"").Count);
        Assert.True(written >= 20, $"Only {written} placeholder links were found in the examples.");
    }
}
