using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Playwright;
using Sedna.UI.Catalogue.Health;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Single source of CSS, and the host page every consuming app copies.
/// </summary>
/// <remarks>
/// Replaces the old <c>StylesheetSourceTests</c>, which asserted these over 29
/// static pages. There is one host page now, so "every page" collapses — but the
/// last test here is stronger than anything the static catalogue could assert: it
/// compares the bytes the browser actually receives against the file in the repo,
/// rather than checking that a relative path resolves on disk.
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
public class HostPageTests(CatalogueAppFixture app)
{
    private const string ShippedCss = "_content/Sedna.UI/css/Sedna.UI.css";
    private const string ShippedJs = "_content/Sedna.UI/js/Sedna.UI.js";
    private const string BootJs = "_content/Sedna.UI/js/Sedna.UI.boot.js";
    private const string IconCss = "_content/Sedna.UI/lib/remixicon/remixicon.css";

    // Each @Assets["x"] read as x: the page writes its assets through the fingerprinting helper,
    // and the documented block they are compared with names the plain path.
    private static string AppRazor => HostPageAssets.Plain(
        File.ReadAllText(Path.Combine(CatalogueAssets.AppDir, "Components", "App.razor")));

    [Fact]
    public void The_host_page_links_the_shipped_stylesheet() =>
        Assert.Contains(ShippedCss, AppRazor, StringComparison.Ordinal);

    /// <summary>
    /// The viewport meta is the gate on the whole safe-area layer.
    /// </summary>
    /// <remarks>
    /// Without <c>viewport-fit=cover</c> the browser lays the page out inside the
    /// display's safe area and reports <c>0px</c> for all four
    /// <c>env(safe-area-inset-*)</c> values on every device — so every rule in the
    /// library that reads one is dead, silently, and a phone's home indicator crosses
    /// the bottom of a sheet. Nothing else in the stylesheet fails when this is
    /// missing, which is exactly why it is asserted here rather than left to a reader
    /// noticing.
    ///
    /// Both copies, because the documented block is what a consuming app pastes and
    /// this app's own host page is what proves the block runs.
    /// </remarks>
    /// <summary>
    /// The page declares its colour schemes in the markup, so the first frame, before the stylesheet,
    /// is drawn dark for a dark page. All three copies, as the viewport meta is.
    /// </summary>
    [Fact]
    public void The_host_page_declares_its_colour_schemes_before_the_stylesheet_arrives()
    {
        var documented = File.ReadAllText(Path.Combine(Assets.RepoRoot, "docs", "getting-started.md"));
        var snippet = File.ReadAllText(Path.Combine(CatalogueAssets.ExamplesDir, "Index", "HostPage.html"));

        foreach (var (name, source) in new[] { ("App.razor", AppRazor), ("getting-started.md", documented), ("Index/HostPage.html", snippet) })
        {
            var meta = source.IndexOf("""<meta name="color-scheme" content="dark light" />""", StringComparison.Ordinal);
            Assert.True(meta >= 0, $"{name} has no <meta name=\"color-scheme\">.");
            Assert.True(meta < source.IndexOf(IconCss, StringComparison.Ordinal), $"{name} declares it after the first stylesheet.");
        }
    }

    [Fact]
    public void The_host_page_opts_into_the_display_edges()
    {
        var documented = File.ReadAllText(
            Path.Combine(Assets.RepoRoot, "docs", "getting-started.md"));

        Assert.Contains("viewport-fit=cover", AppRazor, StringComparison.Ordinal);
        Assert.Contains("viewport-fit=cover", documented, StringComparison.Ordinal);
    }

    /// <summary>
    /// The five asset paths are relative, so a <c>&lt;base&gt;</c> is what makes them
    /// mean the same thing on every route.
    /// </summary>
    /// <remarks>
    /// Without it a browser resolves them against the current path, so a direct hit
    /// on a sub-route asks for each one under that route and gets a 404. The page
    /// renders unstyled and never becomes interactive, nothing is logged, and it
    /// happens only on the direct hit — reaching the same page by clicking a link
    /// looks correct, because the router never re-resolved the assets. That is why
    /// this is asserted rather than left to a reader noticing.
    ///
    /// All three copies: this app's own host page, the block a consuming app pastes,
    /// and the snippet the catalogue prints beside it.
    /// </remarks>
    [Fact]
    public void The_host_page_resolves_its_assets_against_the_root_on_every_route()
    {
        var documented = File.ReadAllText(
            Path.Combine(Assets.RepoRoot, "docs", "getting-started.md"));
        var snippet = File.ReadAllText(
            Path.Combine(CatalogueAssets.ExamplesDir, "Index", "HostPage.html"));

        foreach (var (name, source) in
                 new[] { ("App.razor", AppRazor), ("getting-started.md", documented),
                         ("Index/HostPage.html", snippet) })
        {
            var at = source.IndexOf(@"<base href=""/""", StringComparison.Ordinal);
            Assert.True(at >= 0, $"{name} declares no <base href=\"/\">.");

            // A <base> applies only to URLs after it, so being present is not enough.
            Assert.True(at < source.IndexOf(BootJs, StringComparison.Ordinal),
                $"{name} declares <base> after an asset it has to apply to.");
        }
    }

    [Fact]
    public void The_host_page_links_no_copy_of_the_design_system()
    {
        var hrefs = Regex.Matches(AppRazor, @"<link[^>]*rel=""stylesheet""[^>]*href=""([^""]+)""")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal([IconCss, ShippedCss, "catalogue.css"], hrefs);
    }

    [Fact]
    public void The_host_page_loads_the_assets_in_the_documented_order()
    {
        // The block in docs/getting-started.md, in its order. The app's own
        // catalogue.css stands in for a consuming app's brand.css, so only the
        // library's five lines are compared — but they are compared against the
        // text the documentation actually contains, so the two cannot drift.
        var documented = File.ReadAllText(
            Path.Combine(Assets.RepoRoot, "docs", "getting-started.md"));

        AssertOrder(documented, BootJs, IconCss, ShippedCss);
        AssertOrder(AppRazor, BootJs, IconCss, ShippedCss);

        // The script comes after the document, in both.
        Assert.True(documented.IndexOf(ShippedJs, StringComparison.Ordinal)
                    > documented.IndexOf(ShippedCss, StringComparison.Ordinal));
        Assert.True(AppRazor.IndexOf(ShippedJs, StringComparison.Ordinal)
                    > AppRazor.IndexOf(ShippedCss, StringComparison.Ordinal));
    }

    [Fact]
    public void Blazor_loads_after_the_library_script()
    {
        // Otherwise an interactive component can run before window.sednaUi
        // exists, which fails intermittently and only under load.
        Assert.True(
            AppRazor.IndexOf("_framework/blazor.web.js", StringComparison.Ordinal)
            > AppRazor.IndexOf(ShippedJs, StringComparison.Ordinal),
            "blazor.web.js must come after Sedna.UI.js.");
    }

    [Fact]
    public void The_host_page_supplies_the_reconnect_banner_the_catalogue_documents()
    {
        // Blazor injects its own reconnect UI — unstyled, with inline styles — when the
        // host page has no #components-reconnect-modal. The library ships styles for
        // all three rows and this site did not use them, so the one place a reader
        // would ever see a connection failure looked nothing like the documentation of
        // it. Comparing against the snippet keeps the page and the app the same markup.
        var documented = File.ReadAllText(Path.Combine(
            CatalogueAssets.ExamplesDir, "StatusBar", "HostPage.html"));

        // Comments are stripped from both sides: the snippet is HTML and carries
        // <!-- … -->, the host page is Razor and carries @* … *@, and the same note
        // cannot be written both ways at once. Everything else is compared verbatim.
        Assert.Contains(WithoutComments(documented), WithoutComments(AppRazor),
            StringComparison.Ordinal);
    }

    private static string WithoutComments(string source) =>
        Assets.Squash(Regex.Replace(source, @"<!--.*?-->|@\*.*?\*@", " ",
            RegexOptions.Singleline));

    [Fact]
    public void The_health_check_covers_every_local_asset_the_host_page_loads()
    {
        // Parsed off disk with a plain attribute scan, against the endpoint's own
        // reading of the embedded copy. Two extractions of one truth, for the
        // reason build/css-inventory.sh has two: a single implementation agrees
        // with itself whatever it got wrong.
        // <base> carries an href and is not an asset, so it is removed before the
        // scan rather than filtered out of the results: the scan stays a plain
        // attribute sweep, independent of how HostPageAssets picks its tags.
        var markup = Regex.Replace(AppRazor, @"<base\b[^>]*>", " ");

        var referenced = Regex.Matches(markup, @"(?:src|href)=""(?<path>[^""@#]+)""")
            .Select(m => m.Groups["path"].Value)
            .Where(p => !p.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        Assert.Contains("_framework/blazor.web.js", HostPageAssets.All);
        Assert.Equal(referenced, HostPageAssets.All.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_health_check_reports_an_asset_the_app_is_not_serving() =>
        // Proof it can fail. A check only ever run against a correct web root is
        // indistinguishable from one that returns nothing.
        Assert.Equal(HostPageAssets.All, HostPageAssets.Missing(new NullFileProvider()));

    [Fact]
    public async Task The_running_app_reports_healthy()
    {
        // Not that the route exists — that every asset the host page names resolves
        // through the provider the static files middleware serves them from.
        var response = await app.Client.GetAsync(new Uri("health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_stylesheet_the_running_app_serves_is_the_file_that_ships()
    {
        var served = await app.Client.GetStringAsync(new Uri(ShippedCss, UriKind.Relative));

        // Not "a relative path resolves on disk" — the bytes the browser receives.
        // This is what catches a static-web-asset misconfiguration.
        Assert.Equal(Normalise(File.ReadAllText(Assets.CssPath)), Normalise(served));
    }

    [Fact]
    public async Task The_script_the_running_app_serves_is_the_file_that_ships()
    {
        var served = await app.Client.GetStringAsync(new Uri(ShippedJs, UriKind.Relative));

        Assert.Equal(Normalise(File.ReadAllText(Assets.JsPath)), Normalise(served));
    }

    private static string Normalise(string s) => s.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static void AssertOrder(string text, params string[] needles)
    {
        var previous = -1;
        foreach (var needle in needles)
        {
            var at = text.IndexOf(needle, StringComparison.Ordinal);
            Assert.True(at >= 0, $"\"{needle}\" is missing.");
            Assert.True(at > previous, $"\"{needle}\" is out of order.");
            previous = at;
        }
    }

    // ── Branding in the reader's own colours ──────────────────────────────────

    /// <summary>The css fence under "Branding" in the documented getting-started page: the block every app copies.</summary>
    private static string DocumentedBrandBlock()
    {
        var documented = File.ReadAllText(Path.Combine(Assets.RepoRoot, "docs", "getting-started.md"));
        var from = documented.IndexOf("Create `wwwroot/css/brand.css`", StringComparison.Ordinal);
        Assert.True(from >= 0, "getting-started.md no longer documents brand.css.");
        var open = documented.IndexOf("```css", from, StringComparison.Ordinal);
        var close = documented.IndexOf("```", open + 6, StringComparison.Ordinal);
        return documented[(open + 6)..close].Trim();
    }

    /// <summary>
    /// Every colour the block redefines is inside the two high-contrast wrappers and nothing else is: an unlayered
    /// token of the app's outranks the library's layered remap, so a colour outside them gives the reader's own palette
    /// and the library's measured high-contrast roles back to the app's brand, and a radius inside them would be lost
    /// to a Windows contrast theme.
    /// </summary>
    [Fact]
    public void The_documented_brand_block_has_colours_inside_both_wrappers_and_nothing_else_inside_them()
    {
        var block = DocumentedBrandBlock();
        var wrappers = Regex.Matches(block, @"@media \(forced-colors: none\) and (?<q>\(not \(prefers-contrast: more\)\)|\(prefers-contrast: more\)) \{(?<body>(?:[^{}]|\{[^{}]*\})*)\}");
        Assert.Equal(2, wrappers.Count);
        Assert.Contains("(not (prefers-contrast: more))", wrappers[0].Groups["q"].Value, StringComparison.Ordinal);
        Assert.Contains(":not([data-contrast=\"more\"])", wrappers[0].Groups["body"].Value, StringComparison.Ordinal);
        Assert.Contains("[data-contrast=\"off\"]", wrappers[1].Groups["body"].Value, StringComparison.Ordinal);

        var outside = Regex.Replace(block, @"@media[^{]*\{(?:[^{}]|\{[^{}]*\})*\}", "");
        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b", outside);      // no colour outside
        foreach (Match w in wrappers)
        {
            var colours = Regex.Replace(w.Groups["body"].Value, @"/\*.*?\*/", "", RegexOptions.Singleline);
            Assert.DoesNotMatch(@"--(radius|font|text|space|motion)", colours);   // nothing but colours inside
            Assert.Matches(@"--brand-text:\s*#", colours);
        }

        // The snippet the catalogue prints beside it is the same block.
        Assert.Equal(block, File.ReadAllText(Path.Combine(CatalogueAssets.ExamplesDir, "Index", "Rebrand.css")).Trim());
    }

    /// <summary>
    /// The documented block on a page: a radius survives a Windows contrast theme, and the app's brand colours stand
    /// aside in high contrast — the setting inside the app — and apply again when the app says data-contrast="off".
    /// </summary>
    [Fact]
    public async Task The_documented_brand_block_keeps_a_radius_in_forced_colours_and_gives_way_in_high_contrast()
    {
        if (app.NoBrowser) return;
        var read = "() => { const c = getComputedStyle(document.documentElement); return [c.getPropertyValue('--radius-control').trim(), c.getPropertyValue('--brand-text').trim(), c.getPropertyValue('--brand-soft').trim(), c.getPropertyValue('--accent').trim()]; }";
        var context = await app.Browser!.NewContextAsync(BrowserEngine.EmulatesForcedColors ? new() { ForcedColors = ForcedColors.Active, BypassCSP = true } : new() { BypassCSP = true });
        try
        {
            var page = await context.NewPageAsync();
            await page.GotoAsync(app.BaseAddress.ToString(), new() { WaitUntil = WaitUntilState.Load });
            await page.AddStyleTagAsync(new() { Content = DocumentedBrandBlock() });
            if (BrowserEngine.EmulatesForcedColors)
            {
                var forced = await page.EvaluateAsync<string[]>(read);
                Assert.Equal("10px", forced[0]);                 // a radius is the app's
                Assert.NotEqual("#ff9b93", forced[1]);           // a colour is the reader's
            }
        }
        finally { await context.CloseAsync(); }

        var plain = await app.Browser!.NewContextAsync(new() { BypassCSP = true });
        try
        {
            var page = await plain.NewPageAsync();
            await page.GotoAsync(app.BaseAddress.ToString(), new() { WaitUntil = WaitUntilState.Load });
            await page.AddStyleTagAsync(new() { Content = DocumentedBrandBlock() });
            await page.EvaluateAsync<bool>("() => { document.documentElement.setAttribute('data-variant', 'dark'); document.documentElement.setAttribute('data-contrast', 'off'); return true; }");
            var off = await page.EvaluateAsync<string[]>(read);
            Assert.Equal(["10px", "#ff9b93", "#ff7a70", "#ff7a70"], off);

            await page.EvaluateAsync<bool>("() => { document.documentElement.setAttribute('data-contrast', 'more'); return true; }");
            var more = await page.EvaluateAsync<string[]>(read);
            Assert.Equal("10px", more[0]);
            Assert.NotEqual("#ff9b93", more[1]);
            Assert.NotEqual("#ff7a70", more[2]);
            Assert.NotEqual("#ff7a70", more[3]);

            // Not set at all: the app's own brand, as before.
            await page.EvaluateAsync<bool>("() => { document.documentElement.removeAttribute('data-contrast'); return true; }");
            Assert.Equal("#ff9b93", (await page.EvaluateAsync<string[]>(read))[1]);
        }
        finally { await plain.CloseAsync(); }
    }

    /// <summary>
    /// The block the documentation shows, run on a page with forced colours on: the brand is still
    /// the reader's Highlight, and a solid button and a switch that is on still read as filled.
    /// </summary>
    [Fact]
    public async Task The_documented_brand_block_leaves_the_readers_palette_in_forced_colours()
    {
        if (app.NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var context = await app.Browser!.NewContextAsync(new() { ForcedColors = ForcedColors.Active, BypassCSP = true });
        try
        {
            var page = await context.NewPageAsync();
            await page.GotoAsync(app.BaseAddress.ToString(), new() { WaitUntil = WaitUntilState.Load });
            await page.AddStyleTagAsync(new() { Content = DocumentedBrandBlock() });

            var painted = await page.EvaluateAsync<string[]>("""
                () => {
                  const probe = (css) => {
                    const p = document.createElement('i');
                    p.style.cssText = 'forced-color-adjust:none;' + css;
                    document.body.append(p);
                    const v = getComputedStyle(p).backgroundColor;
                    p.remove();
                    return v;
                  };
                  const brand = probe('background-color:var(--brand)');
                  const highlight = probe('background-color:Highlight');
                  const solid = document.createElement('button');
                  solid.className = 'btn btn--brand btn--solid';
                  document.body.append(solid);
                  const fill = getComputedStyle(solid).backgroundColor;
                  solid.remove();
                  return [brand, highlight, fill];
                }
                """);

            Assert.Equal(painted[1], painted[0]);
            Assert.Equal(painted[1], painted[2]);
        }
        finally { await context.CloseAsync(); }
    }
}
