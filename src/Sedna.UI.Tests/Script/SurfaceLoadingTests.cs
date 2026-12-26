using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// What every shipped surface's front door owns, held to every surface with a module of its own: a
/// module that does not arrive is tried again and then said to have failed, an element that leaves
/// and comes back starts again, a change of theme reaches what is painted, and paper gets the light
/// variant.
/// </summary>
public class SurfaceLoadingTests : ScriptTestBase
{
    /// <summary>Each surface's markup, by its module's name.</summary>
    private static readonly Dictionary<string, string> Markup = new(StringComparer.Ordinal)
    {
        ["graph"] = """
            <div class="graph" data-graph data-graph-eager id="s" aria-label="Services">
              <ul class="graph-data" data-graph-data><li data-node="a">Orders API</li><li data-node="b">Stock</li><li data-edge data-source="a" data-target="b">reads</li></ul>
              <div class="graph-canvas"></div><div class="graph-wait skeleton skeleton-block"></div>
            </div>
            """,
        ["chart"] = """
            <div class="chart" data-chart="column" data-chart-eager id="s" aria-label="Orders">
              <table class="chart-data" data-chart-data><thead><tr><th>Day</th><th>Orders</th></tr></thead><tbody><tr><th>Mon</th><td>3</td></tr></tbody></table>
              <div class="chart-plot"></div><div class="chart-wait skeleton skeleton-block"></div>
            </div>
            """,
        ["editor"] = """
            <div class="editor" data-editor data-editor-eager id="s">
              <div class="editor-toolbar" role="toolbar" aria-label="Formatting"><button type="button" data-editor-format="bold" aria-label="Bold"></button></div>
              <div class="editor-body prose" data-editor-body></div>
              <textarea data-editor-value hidden aria-label="Note">&lt;p&gt;A note&lt;/p&gt;</textarea>
            </div>
            """,
        ["orb"] = """<span class="orb" data-orb data-orb-eager id="s" role="img" aria-label="Agent"></span>""",
        ["signature"] = """
            <div class="form-signature" data-signature data-signature-eager id="s">
              <div class="form-signature-pad" data-signature-pad role="img" aria-label="Signature"></div>
              <input type="hidden" data-signature-value>
            </div>
            """,
        ["crop"] = """
            <div class="form-crop" data-crop data-crop-eager id="s">
              <div class="form-crop-stage" data-crop-stage>
                <img alt="" src="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='200' height='100'/%3E">
                <div class="form-crop-frame" data-crop-frame aria-label="Area"></div>
              </div>
              <input type="hidden" data-crop-value>
            </div>
            """,
        ["qr"] = """<span class="qr" data-qr="https://example.com/" data-qr-eager id="s" aria-label="Code"></span>""",
        ["barcode"] = """<span class="barcode" data-barcode="PK-4711" data-barcode-eager id="s" aria-label="Barcode"></span>""",
        ["json-view"] = """<div class="json-view" data-json-view data-json-view-eager id="s" data-json-view-label="Order"><pre>{"a":1}</pre></div>""",
        ["gantt"] = """<div class="gantt" data-gantt data-gantt-eager id="s" data-gantt-label="Plan"><table class="table"><tbody><tr data-gantt-task="a" data-gantt-start="2026-03-02"><th scope="row">Pack</th></tr></tbody></table></div>""",
    };

    private static readonly string[] Names = Surfaces.All
        .Select(s => s.Scripts.SingleOrDefault(p => p.EndsWith("-parts/", StringComparison.Ordinal)))
        .OfType<string>().Select(p => p[..^"-parts/".Length]).ToArray();

    public static TheoryData<string> Modules() => [.. Names];

    // An orb has no state of its own to say: it is there once its canvas is.
    private static Task Started(IPage page, string name) =>
        page.WaitForFunctionAsync(name == "orb"
            ? "() => document.querySelector('#s > canvas') && !document.getElementById('s').hasAttribute('data-orb-state')"
            : $"() => {{ const s = document.getElementById('s').getAttribute('data-{name}-state'); return s && s !== 'loading' && s !== 'error'; }}");

    [Fact]
    public void Every_surface_with_a_module_has_its_markup_here() =>
        Assert.Equal(Names.Order(), Markup.Keys.Order());

    [BrowserTheory]
    [MemberData(nameof(Modules))]
    public async Task A_module_that_never_arrives_leaves_the_text_alternative_and_starts_when_the_browser_is_back(string name)
    {
        var blocked = true;
        var asked = 0;
        var page = await Open("<main></main>", head: StylesheetTag);
        await page.RouteAsync(new Regex($@"/js/Sedna\.UI\.{name}\.js"), route =>
        {
            asked++;
            return blocked ? route.AbortAsync() : route.FallbackAsync();
        });
        await Js.Run(page, "html => { document.querySelector('main').innerHTML = html; }", Markup[name]);

        await page.WaitForFunctionAsync($"() => document.getElementById('s').getAttribute('data-{name}-state') === 'error'");
        Assert.True(asked > 1, $"{name}: the module was asked for {asked} time(s) before it was given up.");
        Assert.NotNull(await page.GetAttributeAsync("#s", "data-surface-fallback"));

        blocked = false;
        await Js.Run(page, "() => window.dispatchEvent(new Event('online'))");
        await Started(page, name);
        Assert.Null(await page.GetAttributeAsync("#s", "data-surface-fallback"));
    }

    /// <summary>Each file a surface imports beside its own module.</summary>
    [BrowserTheory]
    [InlineData("graph", "cytoscape/cytoscape")]
    [InlineData("editor", "quill/quill")]
    public async Task An_engine_that_never_arrives_is_asked_for_again_when_the_browser_is_back(string name, string engine)
    {
        var blocked = true;
        var page = await Open("<main></main>", head: StylesheetTag);
        await page.RouteAsync(new Regex($@"/lib/{engine}\.js"), route =>
            blocked ? route.FulfillAsync(new() { Status = 503 }) : route.FallbackAsync());
        await Js.Run(page, "html => { document.querySelector('main').innerHTML = html; }", Markup[name]);
        await page.WaitForFunctionAsync($"() => document.getElementById('s').getAttribute('data-{name}-state') === 'error'");

        blocked = false;
        await Js.Run(page, "() => window.dispatchEvent(new Event('online'))");
        await Started(page, name);
        Assert.Null(await page.GetAttributeAsync("#s", "data-surface-fallback"));
    }

    [Fact]
    public void Every_engine_a_module_imports_is_lost_in_the_test_above()
    {
        var engines = Names.Where(n => Directory.GetFiles(Path.Combine(Assets.ProjectDir, n + "-parts"), "00-*.js")
            .Any(f => File.ReadAllText(f).Contains("import(", StringComparison.Ordinal)));
        Assert.Equal(["editor", "graph"], engines.Order());
    }
    [BrowserTheory]
    [MemberData(nameof(Modules))]
    public async Task One_lost_request_is_made_again(string name)
    {
        var first = true;
        var page = await Open("<main></main>", head: StylesheetTag);
        await page.RouteAsync(new Regex($@"/js/Sedna\.UI\.{name}\.js"), route =>
        {
            if (!first) return route.FallbackAsync();
            first = false;
            return route.AbortAsync();
        });
        await Js.Run(page, "html => { document.querySelector('main').innerHTML = html; }", Markup[name]);

        await Started(page, name);
        Assert.False(first);
    }

    [BrowserTheory]
    [MemberData(nameof(Modules))]
    public async Task An_element_that_left_the_page_starts_again_when_it_comes_back(string name)
    {
        var page = await Open($"<main>{Markup[name]}</main>", head: StylesheetTag);
        await Started(page, name);

        await Js.Run(page, "() => { window.kept = document.getElementById('s'); kept.remove(); }");
        // Let go of: the state it was given is gone with what was drawn.
        await page.WaitForFunctionAsync($"() => !kept.hasAttribute('data-{name}-state') && !kept.querySelector(':scope > canvas')");

        await Js.Run(page, "() => { document.querySelector('main').append(kept); }");
        await Started(page, name);
    }

    [Fact]
    public void The_theme_is_every_attribute_the_settings_write_on_the_root()
    {
        var settings = File.ReadAllText(Path.Combine(Assets.ProjectDir, "js-parts", "10-settings.js"));
        var written = Regex.Matches(settings, @"(?:root\.setAttribute|put)\('(data-[a-z]+)'").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.NotEmpty(written);

        var loader = File.ReadAllText(Path.Combine(Assets.ProjectDir, "js-parts", "42-surfaces.js"));
        var list = Regex.Match(loader, @"THEME_ATTRIBUTES = \[([^\]]+)\]").Groups[1].Value;
        Assert.All(written, name => Assert.Contains($"'{name}'", list, StringComparison.Ordinal));

        // The one list: a surface that watched the root for itself would miss the next setting.
        foreach (var dir in Directory.GetDirectories(Assets.ProjectDir, "*-parts"))
            foreach (var file in Directory.GetFiles(dir, "*.js").Where(f => Path.GetFileName(f) != "42-surfaces.js"))
                Assert.DoesNotMatch(@"attributeFilter:[^\]]*'data-(?:variant|contrast|cvd)'", File.ReadAllText(file));
    }

    [BrowserTheory]
    [InlineData("graph")]
    [InlineData("chart")]
    [InlineData("orb")]
    [InlineData("signature")]
    public async Task Paper_gets_the_light_variant_and_the_screen_its_own_back(string name)
    {
        var page = await Open($"<main>{Markup[name]}</main>", head: StylesheetTag + "<script>document.documentElement.dataset.variant = 'dark'</script>");
        await Started(page, name);
        const string ink = "() => { const p = document.createElement('i'); p.style.color = 'var(--fg)'; document.getElementById('s').append(p); const [r, g, b] = sednaColour.rgb(getComputedStyle(p).color); p.remove(); return r + g + b; }";
        var screen = await page.EvaluateAsync<double>(ink);

        await Js.Run(page, "() => window.dispatchEvent(new Event('beforeprint'))");
        Assert.True(await page.EvaluateAsync<double>(ink) < 200, "The ink on paper is not dark.");

        await Js.Run(page, "() => window.dispatchEvent(new Event('afterprint'))");
        Assert.Equal(screen, await page.EvaluateAsync<double>(ink));
        Assert.Null(await page.GetAttributeAsync("#s", "data-variant"));
    }
}
