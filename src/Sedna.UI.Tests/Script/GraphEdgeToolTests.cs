using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A button on a link: copies of the app's <c>&lt;template data-graph-edge-tool&gt;</c>, one per
/// link on screen, each held on its link's midpoint as the view and the records move, and
/// pressing one dispatching <c>sedna-graph-edge</c>.
/// </summary>
/// <remarks>
/// Where a copy is placed is read against the engine's own midpoint for the link — the copy's
/// centre on the viewport and the midpoint taken onto the viewport through the canvas's own
/// box — so nothing here assumes how the engine routes a line.
/// </remarks>
public class GraphEdgeToolTests : GraphTestBase
{
    private const string Tool = """
        <template data-graph-edge-tool>
          <span class="graph-edge-tool">
            <button class="btn btn--sm btn--icon" type="button" value="remove">
              <span class="visually-hidden">Remove <span data-graph-field="label"></span></span>
            </button>
            <button class="btn btn--sm btn--icon" type="button" value="insert">
              <span class="visually-hidden">Insert a step</span>
            </button>
          </span>
        </template>
        """;

    /// <summary>Every copy's link, and how far its centre is from that link's midpoint, in pixels.</summary>
    private const string Offsets = """
        () => {
            const cy = cyOf('g');
            const host = document.querySelector('#g .graph-canvas').getBoundingClientRect();
            const out = [];
            document.querySelectorAll('#g [data-graph-edge-id]').forEach(copy => {
                const id = copy.getAttribute('data-graph-edge-id');
                const m = cy.getElementById(id).midpoint();
                const b = copy.getBoundingClientRect();
                const x = host.left + m.x * cy.zoom() + cy.pan().x, y = host.top + m.y * cy.zoom() + cy.pan().y;
                out.push([id, copy.hidden ? -1 : Math.hypot(b.left + b.width / 2 - x, b.top + b.height / 2 - y)]);
            });
            return JSON.stringify(out);
        }
        """;

    private static async Task<Dictionary<string, double>> CopiesAt(Microsoft.Playwright.IPage page)
    {
        using var json = JsonDocument.Parse(await page.EvaluateAsync<string>(Offsets));
        return json.RootElement.EnumerateArray().ToDictionary(p => p[0].GetString()!, p => p[1].GetDouble());
    }

    // How far a copy may sit from its link's midpoint, in pixels: a copy is placed on a whole pixel, which is
    // at most a little over half a pixel off on each axis, and nothing else may add to it.
    private const double Within = 1.0;

    /// <summary>Every copy that is shown sits on its link, and at least one is shown: with every copy hidden, none is off.</summary>
    private static void AssertOnTheirLinks(Dictionary<string, double> at)
    {
        Assert.Contains(at, p => p.Value >= 0);
        Assert.All(at, p => Assert.True(p.Value <= Within, $"{p.Key} is {p.Value}px off its link"));
    }

    [Fact]
    public async Task Every_link_on_screen_gets_a_copy_on_its_midpoint_filled_with_its_fields()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool));
        await Ready(page);

        var at = await CopiesAt(page);
        Assert.Equal(await ShownLinks(page), at.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.All(at, p => Assert.InRange(p.Value, 0, Within));

        // The app's slots, filled as text; the template itself is left as it was.
        Assert.Equal("Remove reads", (await page.Locator("#g [data-graph-edge-id=\"api→db\"] button[value=remove]").TextContentAsync())!.Trim());
        Assert.Equal(1, await page.Locator("#g template[data-graph-edge-tool]").CountAsync());
        AssertQuiet();
    }

    [Fact]
    public async Task A_copy_follows_the_view_and_a_layout_and_hides_off_the_frame()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool + """
            <div class="graph-tools"><button type="button" data-graph-action="arrange" id="arrange" aria-label="Arrange"></button></div>
            """));
        await Ready(page);

        await Js.Run(page, "() => cyOf('g').panBy({ x: 37, y: -21 })");
        await Js.Run(page, "() => readerZoom('g', cyOf('g').zoom() * 1.4)");
        await Js.Run(page, "() => resizeDelivered('g', true)");
        AssertOnTheirLinks(await CopiesAt(page));

        // Panned far away, every copy is hidden rather than drawn outside the frame.
        await Js.Run(page, "() => cyOf('g').panBy({ x: 5000, y: 0 })");
        Assert.All(await CopiesAt(page), p => Assert.Equal(-1, p.Value));

        // A layout that moves every record takes every copy with it, in the view the reader left.
        await Js.Run(page, "() => cyOf('g').panBy({ x: -5000, y: 0 })");
        var before = await page.EvaluateAsync<string>("() => JSON.stringify(cyOf('g').nodes().map(n => n.position()))");
        await page.Locator("#arrange").ClickAsync();
        await page.WaitForFunctionAsync(
            "before => JSON.stringify(cyOf('g').nodes().map(n => n.position())) !== before && !cyOf('g').animated() && !cyOf('g').nodes().some(n => n.animated())", before);
        // The records take their size for the zoom when the view settles, which moves a link's
        // midpoint; the copies are placed again when it moves.
        await page.WaitForFunctionAsync($"() => {{ const at = JSON.parse(({Offsets})()).map(p => p[1]); return at.some(d => d >= 0) && at.every(d => d <= {Within.ToString(System.Globalization.CultureInfo.InvariantCulture)}); }}");
        AssertOnTheirLinks(await CopiesAt(page));
        AssertQuiet();
    }

    [Fact]
    public async Task No_frame_after_a_layout_is_drawn_with_a_copy_off_its_link()
    {
        if (NoBrowser) return;
        // On the page clock, so every frame and timer after the layout has run whatever the load of the runner.
        var page = await OpenGraph(Graph(inside: Services + Tool + """
            <div class="graph-tools"><button type="button" data-graph-action="arrange" id="arrange" aria-label="Arrange"></button></div>
            """), onClock: true);
        await Ready(page);
        // Zoomed in past full size, where a record is held at its size on screen. The layout measures records at their
        // own size, and they take the held one again after the last of them has been moved.
        await Js.Run(page, "() => readerZoom('g', cyOf('g').zoom() * 2.6)");
        await page.Clock.RunForAsync(1000);

        // Read as each frame ends, not once the copies have come right: a copy that is off for a few frames is seen to jump.
        await Js.Run(page, $"() => {{ window.frames = []; cyOf('g').on('render', () => frames.push(Math.max(...JSON.parse(({Offsets})()).map(p => p[1])))); }}");
        await Js.Run(page, "() => { window.moved = false; cyOf('g').one('position', 'node', () => { moved = true; }); }");
        await page.Locator("#arrange").ClickAsync();
        await page.WaitForFunctionAsync("() => moved && cyOf('g').getElementById('api').data('zoom') > 1");
        await page.Clock.RunForAsync(1000);

        var frames = await page.EvaluateAsync<double[]>("() => frames");
        Assert.Contains(frames, off => off >= 0);
        Assert.All(frames, off => Assert.True(off <= Within, $"A copy was {off}px off its link"));
        AssertQuiet();
    }

    [Fact]
    public async Task A_copy_follows_its_link_when_a_record_changes_size()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool));
        await Ready(page);
        // Quiet first: the engine draws once more, in a way that moves nothing, so what the start left waiting for a draw has had it.
        await Js.Run(page, "() => cyOf('g').getElementById('web').addClass('quiet-draw')");
        await Js.Frames(page, 6);
        var before = await page.EvaluateAsync<double[]>("() => { const m = cyOf('g').getElementById('api→db').midpoint(); return [m.x, m.y]; }");

        // A record that takes its size from its label: a longer label is a wider record, and a link that ends on its edge ends further out.
        await Js.Run(page, "() => cyOf('g').getElementById('db').data('size', 120)");
        await page.WaitForFunctionAsync("([x, y]) => { const m = cyOf('g').getElementById('api→db').midpoint(); return Math.hypot(m.x - x, m.y - y) > 2; }", before);

        // The frames the engine draws the record's new size in, and the copy is placed after them.
        await Js.Frames(page, 3);
        Assert.InRange((await CopiesAt(page))["api→db"], 0, Within);
        AssertQuiet();
    }

    [Fact]
    public async Task A_link_a_filter_hides_has_no_copy_and_a_kind_named_on_the_template_limits_it()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool.Replace("data-graph-edge-tool", "data-graph-edge-tool=\"reads calls\"", StringComparison.Ordinal) + """
            <input type="checkbox" data-graph-filter="group" value="shop" checked id="shop" aria-label="Shop" />
            """));
        await Ready(page);
        Assert.Equal(["api→db", "web→api", "web→cache"], (await CopiesAt(page)).Keys.Order(StringComparer.Ordinal));

        await page.Locator("#shop").UncheckAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('#g [data-graph-edge-id=\"web→api\"]')");
        Assert.Equal(["api→db"], (await CopiesAt(page)).Keys);
        AssertQuiet();
    }

    [Fact]
    public async Task Pressing_a_button_dispatches_the_link_and_its_value_and_the_app_keeps_its_data()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool));
        await Ready(page);
        await ClearLog(page);

        await page.Locator("#g [data-graph-edge-id=\"api→db\"] button[value=insert]").ClickAsync();
        await Heard(page, "sedna-graph-edge");
        var e = (await Log(page, "sedna-graph-edge")).Single();
        Assert.True(e.Cancelable);
        Assert.Equal("g", e.On);
        Assert.Equal("api→db", e.Detail.GetProperty("id").GetString());
        Assert.Equal("api", e.Detail.GetProperty("source").GetString());
        Assert.Equal("db", e.Detail.GetProperty("target").GetString());
        Assert.Equal("reads", e.Detail.GetProperty("kind").GetString());
        Assert.Equal("insert", e.Detail.GetProperty("value").GetString());

        // Without data-graph-managed the drawing is the app's to change: remove changes nothing.
        await page.Locator("#g [data-graph-edge-id=\"api→db\"] button[value=remove]").ClickAsync();
        await Heard(page, "sedna-graph-edge", 2);
        Assert.Contains("api→db", await ShownLinks(page));
        AssertQuiet();
    }

    [Fact]
    public async Task A_managed_graph_removes_the_link_unless_the_event_is_cancelled()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool, attrs: "data-graph-eager data-graph-managed"));
        await Ready(page);

        await Js.Run(page, "() => document.addEventListener('sedna-graph-edge', e => { if (e.detail.id === 'web→api') e.preventDefault(); }, { once: true })");
        await page.Locator("#g [data-graph-edge-id=\"web→api\"] button[value=remove]").ClickAsync();
        await Heard(page, "sedna-graph-edge");
        Assert.Contains("web→api", await ShownLinks(page));

        await page.Locator("#g [data-graph-edge-id=\"api→db\"] button[value=remove]").ClickAsync();
        await page.WaitForFunctionAsync("() => cyOf('g').getElementById('api→db').empty()");
        await page.WaitForFunctionAsync("() => !document.querySelector('#g [data-graph-edge-id=\"api→db\"]')");
        Assert.DoesNotContain("api→db", await ShownLinks(page));
        AssertQuiet();
    }

    [Fact]
    public async Task A_graph_taken_down_takes_its_copies_with_it()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services + Tool));
        await Ready(page);
        Assert.True(await page.Locator("#g [data-graph-edge-id]").CountAsync() > 0);

        await Js.Run(page, "() => sednaUi.graph.get('g').then(g => g.destroy())");
        Assert.Equal(0, await page.Locator("#g [data-graph-edge-id]").CountAsync());
        AssertQuiet();
    }
}
