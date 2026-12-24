using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// axe-core over every page.
/// </summary>
/// <remarks>
/// <para>
/// It finds the WCAG failures a source scan cannot see at all: a missing accessible
/// name, a broken label association. The catalogue is the only place the library's markup is all rendered
/// at once, so this is the only place they can be found.
/// </para>
/// <para>
/// Best-practice rules are excluded deliberately. They flag things that are matters
/// of taste rather than conformance — a page-level landmark on a documentation
/// page, or a heading order that follows the content rather than the outline.
/// </para>
/// <para>
/// Runs after the circuit connects, so the DOM axe sees is the one a user gets.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
public class AccessibilityTests(CatalogueAppFixture app)
{
    private static List<string> Tags => ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"];

    /// <summary>
    /// The one finding that is filtered out, and why.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>button-name</c> fires on the <c>&lt;button&gt;</c> inside a customizable
    /// <c>&lt;select&gt;</c>. That button is not a control: with
    /// <c>appearance: base-select</c> the browser gives it <c>display: contents</c>,
    /// makes it unfocusable, and keeps it out of the accessibility tree entirely — the
    /// select is exposed as one <c>combobox</c> carrying the selected option's text,
    /// which is what a screen reader actually gets. Chromium's own tree was read to
    /// check: there is no button node there to name.
    /// </para>
    /// <para>
    /// So it is axe-core reading the DOM rather than the tree, on markup the rule
    /// predates. Filtered by NODE rather than by disabling the rule: a nameless button
    /// anywhere else on the page still fails, which is most of what the rule is for.
    /// Delete this once axe-core learns the element.
    /// </para>
    /// </remarks>
    private static bool IsTheSelectsOwnButton(AxeResultNode node) =>
        node.Target.ToString()!.Contains("select", StringComparison.Ordinal)
        && node.Target.ToString()!.Contains("button", StringComparison.Ordinal);

    [BrowserTheory]
    [Trait(ScanKind.Name, ScanKind.Scan)]
    [MemberData(nameof(RoutedPages.ScannedAsTheoryData), MemberType = typeof(RoutedPages))]
    public async Task Every_page_passes_axe(string route)
    {
        if (route.Length == 0) return;

        var page = await app.OpenInteractiveAsync(route);
        try
        {
            var result = await RouteWait.Of(route, page.RunAxe(new AxeRunOptions
            {
                RunOnly = new RunOnlyOptions { Type = "tag", Values = Tags },
                // ContrastScanTests asks this of the whole page in every theme; here axe would see the first screen of one.
                Rules = new Dictionary<string, RuleOptions> { ["color-contrast"] = new() { Enabled = false } },
            }), "running axe");

            // A rule that throws is reported as incomplete, not as a violation, with this check in it.
            var problems = result.Incomplete
                .SelectMany(r => r.Nodes.SelectMany(n => n.None).Where(c => c.Id == "error-occurred").Select(c => $"{r.Id} failed to run: {c.Data}"))
                .ToList();

            foreach (var violation in result.Violations)
            {
                var nodes = violation.Id == "button-name"
                    ? violation.Nodes.Where(n => !IsTheSelectsOwnButton(n)).ToList()
                    : violation.Nodes.ToList();
                if (nodes.Count == 0) continue;

                problems.Add($"{violation.Id} ({violation.Impact}) — {violation.Help} [{string.Join(", ", nodes.Take(3).Select(n => n.Target))}]");
            }

            Assert.True(problems.Count == 0, $"{route}:\n  " + string.Join("\n  ", problems));
        }
        finally { await page.CloseAsync(); }
    }

    [Fact]
    public async Task F6_moves_between_the_frames_regions_and_never_into_an_example()
    {
        if (app.NoBrowser) return;
        // The /frame page is full of example topbars, sidebars and bottom bars. Each sits
        // inside <main>, so none is a stop: F6 visits this site's own frame — the page's
        // contents beside it among them — and nothing else.
        var page = await app.OpenInteractiveAsync("/frame");

        var seen = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            await page.Keyboard.PressAsync("F6");
            seen.Add(await page.EvaluateAsync<string>("""
                () => {
                    const r = document.activeElement.closest('aside.sidebar, header.topbar, main, .cat-toc > nav, footer.cat-footer');
                    return r ? r.tagName.toLowerCase() : document.activeElement.tagName;
                }
                """));
        }

        Assert.Equal(["aside", "header", "main", "nav", "footer", "aside"], seen);

        await page.Keyboard.PressAsync("Shift+F6");
        Assert.Equal("footer", await page.EvaluateAsync<string>(
            "() => document.activeElement.closest('footer') ? 'footer' : document.activeElement.tagName"));

        await page.CloseAsync();
    }
}
