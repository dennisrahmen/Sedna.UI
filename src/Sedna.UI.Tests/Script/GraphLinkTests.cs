using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Whether a graph's links are seen: against their ground in either variant and at either contrast,
/// in a large graph fitted to its frame, and between two boxes with the link's name on it.
/// </summary>
public class GraphLinkTests : GraphTestBase
{
    private const string Ratio = """
        id => {
            const f = v => (v /= 255) <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
            const lum = ([r, g, b]) => 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b);
            let ground = null;
            for (let el = document.getElementById(id); el && !ground; el = el.parentElement) {
                const c = sednaColour.rgba(getComputedStyle(el).backgroundColor);
                if (c[3] > 0) ground = c.slice(0, 3);
            }
            // The faintest of them; a muted link is meant to stand back.
            return Math.min(...cyOf(id).edges().filter(e => !e.data('muted')).map(edge => {
                const line = sednaColour.rgb(edge.style('line-color')), o = edge.numericStyle('line-opacity') * edge.numericStyle('opacity');
                const seen = line.map((v, i) => v * o + ground[i] * (1 - o)), a = lum(seen), b = lum(ground);
                return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
            }));
        }
        """;

    [Theory]
    [InlineData("light", "off")]
    [InlineData("light", "more")]
    [InlineData("dark", "off")]
    [InlineData("dark", "more")]
    public async Task A_link_is_seen_against_its_ground(string variant, string contrast)
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph());
        await Ready(page);
        await Js.Run(page, "([v, c]) => { document.documentElement.dataset.variant = v; document.documentElement.dataset.contrast = c; }", new[] { variant, contrast });
        await page.WaitForFunctionAsync("() => flat(cyOf('g').edges()[0].style('line-color')) === paintOf('var(--field-border)')");

        var ratio = await page.EvaluateAsync<double>(Ratio, "g");
        Assert.True(ratio >= 3, $"{variant}, contrast {contrast}: a link is drawn at {ratio:0.00}:1.");
        AssertQuiet();
    }

    [Fact]
    public async Task The_contrast_setting_alone_repaints_a_graph()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph());
        await Ready(page);
        var before = await page.EvaluateAsync<string>("() => flat(cyOf('g').edges()[0].style('line-color'))");
        await Js.Run(page, "() => { document.documentElement.dataset.contrast = 'more'; }");
        await page.WaitForFunctionAsync("b => flat(cyOf('g').edges()[0].style('line-color')) !== b", before);
        AssertQuiet();
    }

    [Fact]
    public async Task A_large_graph_fitted_to_its_frame_keeps_lines_that_can_be_seen()
    {
        if (NoBrowser) return;
        var records = string.Concat(Enumerable.Range(0, 400).Select(i => $"<li data-node=\"n{i}\">Record {i}</li>"));
        var links = string.Concat(Enumerable.Range(1, 399).Select(i => $"<li data-edge data-source=\"n{i / 3}\" data-target=\"n{i}\">to</li>"));
        var page = await OpenGraph(Graph($"<ul class=\"graph-data\" data-graph-data>{records}{links}</ul>"));
        await Ready(page);
        await Js.Run(page, "() => cyOf('g').fit(20)");
        await page.WaitForFunctionAsync("() => { const cy = cyOf('g'); return cy.zoom() < 0.6 && cy.edges()[5].numericStyle('width') * cy.zoom() >= 0.7; }");
        AssertQuiet();
    }

    [Fact]
    public async Task Two_boxes_side_by_side_leave_their_links_name_a_line_and_an_arrow()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph("""
            <ul class="graph-data" data-graph-data>
              <li data-node="a">Orders API</li><li data-node="b">Orders database</li>
              <li data-edge data-source="a" data-target="b" data-label="reads and writes">reads</li>
            </ul>
            """, "data-graph-eager data-graph-layout=\"dagre\" data-graph-direction=\"LR\" data-graph-nodes=\"box\" data-graph-edge-labels"));
        await Ready(page);
        var room = await page.EvaluateAsync<double>("""
            () => {
                const cy = cyOf('g'), a = cy.getElementById('a'), b = cy.getElementById('b'), e = cy.edges()[0];
                const words = document.createElement('canvas').getContext('2d');
                words.font = e.numericStyle('font-size') + 'px ' + e.style('font-family');
                return Math.abs(a.position('x') - b.position('x')) - (a.outerWidth() + b.outerWidth()) / 2 - words.measureText('reads and writes').width;
            }
            """);
        Assert.True(room >= 24, $"{room:0}px are left of the link beside its name.");
        AssertQuiet();
    }

    [Fact]
    public async Task On_paper_a_name_is_outlined_with_the_paper_and_the_canvas_holds_pixels()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph());
        await Ready(page);
        await Js.Run(page, "() => { document.documentElement.dataset.variant = 'dark'; }");
        await page.WaitForFunctionAsync("() => sednaColour.rgb(cyOf('g').nodes()[0].style('text-outline-color'))[0] < 60");
        const string outline = "() => { const [r, g, b] = sednaColour.rgb(cyOf('g').nodes()[0].style('text-outline-color')); return r + g + b; }";
        Assert.True(await page.EvaluateAsync<double>(outline) < 200, "The dark page's outline is not dark.");

        // A canvas painted by commands while the page is printed is lost: Chromium replays them from the page's corner.
        var put = await page.EvaluateAsync<int>("""
            () => {
                let n = 0;
                const own = CanvasRenderingContext2D.prototype.putImageData;
                CanvasRenderingContext2D.prototype.putImageData = function (...a) { n++; return own.apply(this, a); };
                window.dispatchEvent(new Event('beforeprint'));
                CanvasRenderingContext2D.prototype.putImageData = own;
                return n;
            }
            """);
        Assert.True(put > 0, "The canvas was left as drawing commands.");
        Assert.True(await page.EvaluateAsync<double>(outline) > 700, "The names are not outlined with the paper.");

        await Js.Run(page, "() => window.dispatchEvent(new Event('afterprint'))");
        Assert.True(await page.EvaluateAsync<double>(outline) < 200, "The screen did not get its own outline back.");
        Assert.Null(await page.GetAttributeAsync("#g", "data-surface-paper"));
    }
}
