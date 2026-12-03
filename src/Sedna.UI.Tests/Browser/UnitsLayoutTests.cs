using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What the units do in a layout engine at the default text size and at a larger one: a dot that is
/// round, a grid that keeps its rows, a sticky reach that adds up, a graph whose names follow the text.
/// </summary>
public class UnitsLayoutTests : GraphTestBase
{
    private static Task Root(IPage page, int px) =>
        Js.Run(page, $"() => {{ document.documentElement.style.fontSize = '{px}px'; }}");

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task An_empty_count_badge_is_a_square_dot_at_every_text_size(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <span class="count-host" id="host"><i class="ri-mail-line"></i><span class="count-badge" id="dot"></span></span>
            <span class="count-host"><i class="ri-mail-line"></i><span class="count-badge count-badge--lg" id="dot-lg"></span></span>
            """);
        await Root(page, root);

        foreach (var id in new[] { "dot", "dot-lg" })
        {
            var box = await page.EvaluateAsync<double[]>("id => { const r = document.getElementById(id).getBoundingClientRect(); return [r.width, r.height]; }", id);
            Assert.True(Math.Abs(box[0] - box[1]) < 0.5, $"#{id} is {box[0]} by {box[1]} pixels at a root of {root}px.");
        }
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_holiday_in_a_weekday_heading_is_as_tall_as_its_line()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="cal-weekday" id="day"><span class="cal-holiday" id="h"><i class="ri-flag-2-line"></i><span class="cal-holiday-name">Bank holiday</span></span></div>
            """);

        var minimum = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('h')).minBlockSize");
        Assert.Equal("0px", minimum);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task A_grid_with_a_height_keeps_its_rows_stretched(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="sedna-grid" id="grid" style="height:25rem">
              <div class="card" id="a"><div class="card-body">One</div></div>
              <div class="card"><div class="card-body">Two</div></div>
            </div>
            """);
        await Root(page, root);

        var cardHeight = await page.EvaluateAsync<double>("() => document.getElementById('a').getBoundingClientRect().height");
        var gridHeight = await page.EvaluateAsync<double>("() => document.getElementById('grid').getBoundingClientRect().height");
        Assert.True(cardHeight > gridHeight - 1, $"The card is {cardHeight}px of a grid {gridHeight}px tall.");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Cards_in_a_grid_hold_their_text_at_a_larger_root_size()
    {
        if (NoBrowser) return;
        // The catalogue's link cards: the grid's columns are a minimum in rem and its rows follow its cards.
        var (page, errors) = await OpenStyled("""
            <div class="sedna-grid sedna-grid--sm" id="grid">
              <a class="card" href="#"><div class="card-body"><i class="ri-store-2-line" aria-hidden="true"></i><h3>Webshops</h3><p>Catalogue, checkout and the back office behind it.</p></div></a>
              <a class="card" href="#"><div class="card-body"><i class="ri-route-line" aria-hidden="true"></i><h3>Logistics</h3><p>Stock, routes and handover, on one screen.</p></div></a>
              <a class="card" href="#"><div class="card-body"><i class="ri-customer-service-2-line" aria-hidden="true"></i><h3>Support</h3><p>Someone who knows the system answers the phone.</p></div></a>
            </div>
            """);
        foreach (var root in new[] { 20, 24, 32 })
        {
            await page.SetViewportSizeAsync(80 * root, 900);
            await Root(page, root);
            await Js.Settle(page);
            var cut = await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('#grid > .card')].filter(c => c.scrollHeight > c.clientHeight + 1)
                    .map(c => c.querySelector('h3').textContent + ': ' + c.scrollHeight + ' in ' + c.clientHeight)
                """);
            Assert.True(cut.Length == 0, $"At a root of {root}px a card is cut: {string.Join("; ", cut)}");
        }
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16, "")]
    [InlineData(20, "bottombar--tint")]
    [InlineData(24, "bottombar--icons")]
    [InlineData(24, "bottombar--card")]
    [InlineData(20, "")]
    public async Task The_bottom_bars_sticky_reach_is_its_height_at_a_phone_width_and_any_root_size(int root, string variant)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($"""
            <div class="layout layout--flow layout--bottombar" id="layout">
              <div class="content">
                <main class="page"><p>Page</p></main>
                <nav class="bottombar {variant}" id="bar" aria-label="Main">
                  <div class="bottombar-items">
                    <a class="bottombar-item active" href="#" aria-current="page"><span class="bottombar-icon"><i class="ri-home-line"></i></span><span class="bottombar-label">Home</span></a>
                    <a class="bottombar-item" href="#"><span class="bottombar-icon"><i class="ri-search-line"></i></span><span class="bottombar-label">Search</span></a>
                  </div>
                </nav>
              </div>
            </div>
            """);
        // A phone's width: the media query's rem is the browser's own size, so the window is 390 pixels.
        await page.SetViewportSizeAsync(390, 800);
        await Root(page, root);
        await Js.Settle(page);

        // The reach is what the layout sticky parts keep clear of; the bar is what it keeps clear of.
        var m = await page.EvaluateAsync<double[]>("""
            () => {
              const layout = document.getElementById('layout'), bar = document.getElementById('bar');
              const probe = document.createElement('div');
              probe.style.height = 'var(--bottombar-reach-items)';
              probe.style.position = 'absolute';
              layout.appendChild(probe);
              const reach = probe.getBoundingClientRect().height;
              probe.remove();
              const items = bar.querySelector('.bottombar-items').getBoundingClientRect().height;
              return [reach, items, bar.getBoundingClientRect().height];
            }
            """);
        // The bar's items plus the one-pixel border above them (a card bar: the space round it).
        var expected = variant == "bottombar--card" ? m[1] + 10 : m[1] + 1;
        Assert.True(Math.Abs(m[0] - expected) <= 1.01, $"{variant} at {root}px: reach {m[0]}px, bar items {m[1]}px, expected {expected}px.");
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task A_group_heads_unmeasured_reach_is_its_height(int root)
    {
        if (NoBrowser) return;
        // Without the script, which measures the heads, the reach is the head's own height.
        var page = await Open("""
            <ul class="list" id="list"><li class="sticky-group-head" id="head">Today</li><li><div class="list-row">A row</div></li></ul>
            """, head: StylesheetTag, withMainScript: false);
        var errors = new List<string>();
        await Root(page, root);

        var m = await page.EvaluateAsync<string[]>("""
            () => [getComputedStyle(document.getElementById('head')).getPropertyValue('--group-head-height').trim(),
                   getComputedStyle(document.getElementById('list')).getPropertyValue('--group-head-measured').trim()]
            """);
        Assert.True(m[0] == m[1] && m[0].Length > 0, $"The head is {m[0]} and the parent's reach {m[1]}.");
        Assert.Empty(errors);
    }

    private async Task<double> NameSize(int root)
    {
        var page = await OpenGraph(Graph(inside: Services, attrs: "data-graph-eager"),
            head: $"<style>html {{ font-size: {root}px; }}</style>");
        await Ready(page);
        // A record's name at the zoom of the drawing it is in, and the widest it may be.
        return await Eval<double>(page, "() => { const n = cyOf('g').nodes().filter(x => !x.isParent()).first(); return parseFloat(n.style('font-size')) * (n.data('zoom') ?? 1); }");
    }

    [Fact]
    public async Task A_graphs_names_follow_the_root_font_size()
    {
        if (NoBrowser) return;
        var normal = await NameSize(16);
        var larger = await NameSize(24);
        Assert.InRange(larger / normal, 1.45, 1.55);
    }

    private const string BoxText = """
        () => {
          const cy = cyOf('g');
          const n = cy.nodes().filter(x => !x.isParent() && x.data('boxW')).first();
          const ctx = document.createElement('canvas').getContext('2d');
          ctx.font = n.style('font-size') + ' ' + n.style('font-family');
          const longest = Math.max(...String(n.data('boxLabel')).split('\n').map(l => ctx.measureText(l).width));
          return [n.data('boxW'), longest, parseFloat(n.style('font-size'))];
        }
        """;

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    public async Task A_box_records_width_holds_its_text_at_any_root_size(int root)
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Services, attrs: "data-graph-eager data-graph-nodes=\"box\""),
            head: $"<style>html {{ font-size: {root}px; }}</style>");
        await Ready(page);

        var m = await Eval<double[]>(page, BoxText);
        Assert.True(m[0] >= m[1] + 14.0 * root / 16, $"A box is {m[0]}px wide for text {m[1]}px wide at a root of {root}px.");
        Assert.InRange(m[2] / (12.5 * root / 16), 0.99, 1.01);
    }

    [Fact]
    public async Task A_root_size_change_at_run_time_restyles_names_boxes_and_links()
    {
        if (NoBrowser) return;
        var dots = await OpenGraph(Graph(inside: Services, attrs: "data-graph-eager data-graph-edge-labels=\"always\""));
        await Ready(dots);
        // What a name draws at on the screen: its style, times the zoom the drawing is seen at.
        const string Names = "() => { const cy = cyOf('g'); const on = e => parseFloat(e.style('font-size')) * (e.data('zoom') ?? 1); return [on(cy.nodes().filter(x => !x.isParent()).first()), on(cy.edges().filter('[?label]').first())]; }";
        var before = await Eval<double[]>(dots, Names);
        await Root(dots, 32);
        await dots.WaitForFunctionAsync("() => parseFloat(cyOf('g').nodes().filter(x => !x.isParent()).first().style('font-size')) > 15");
        var after = await Eval<double[]>(dots, Names);
        Assert.InRange(after[0] / before[0], 1.9, 2.1);
        Assert.InRange(after[1] / before[1], 1.9, 2.1);

        var boxes = await OpenGraph(Graph(inside: Services, attrs: "data-graph-eager data-graph-nodes=\"box\""));
        await Ready(boxes);
        var small = await Eval<double[]>(boxes, BoxText);
        await Root(boxes, 32);
        await boxes.WaitForFunctionAsync("w => cyOf('g').nodes().filter(x => !x.isParent() && x.data('boxW')).first().data('boxW') > w * 1.6", small[0]);
        var large = await Eval<double[]>(boxes, BoxText);
        Assert.InRange(large[0] / small[0], 1.8, 2.2);
        Assert.True(large[0] >= large[1] + 28, $"A box is {large[0]}px wide for text {large[1]}px wide after the root grew.");
    }

    [Fact]
    public async Task A_root_size_change_at_run_time_keeps_the_arrangement_of_a_graph_with_groups()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: """
            <ul class="graph-data" data-graph-data>
              <li data-node="orders">Orders</li>
              <li data-node="api" data-parent="orders">Orders API</li>
              <li data-node="db" data-parent="orders">Orders database</li>
              <li data-node="queue" data-parent="orders">Order queue</li>
              <li data-node="web">Web shop</li>
              <li data-node="cache">Page cache</li>
              <li data-edge data-source="api" data-target="db" data-label="reads">Orders API reads the orders database</li>
              <li data-edge data-source="api" data-target="queue" data-label="publishes">Orders API publishes to the order queue</li>
              <li data-edge data-source="web" data-target="api" data-label="calls">Web shop calls the orders API</li>
              <li data-edge data-source="web" data-target="cache" data-label="caches">Web shop caches its pages</li>
            </ul>
            """, attrs: "data-graph-eager"));
        await Ready(page);
        const string Spread = "() => { const cy = cyOf('g'); const leaves = cy.nodes().filter(x => !x.isParent()); return { groups: cy.nodes().filter(x => x.isParent()).length, at: leaves.map(n => [n.id(), n.position().x, n.position().y]) }; }";
        var before = await Eval<System.Text.Json.JsonElement>(page, Spread);
        Assert.True(before.GetProperty("groups").GetInt32() > 0, "The graph has groups.");
        await Root(page, 32);
        await page.WaitForFunctionAsync("() => parseFloat(cyOf('g').nodes().filter(x => !x.isParent()).first().style('font-size')) > 15");
        await Js.Frames(page, 10);
        var after = await Eval<System.Text.Json.JsonElement>(page, Spread);
        Assert.Equal(before.GetProperty("groups").GetInt32(), after.GetProperty("groups").GetInt32());

        double[][] Points(System.Text.Json.JsonElement e) => e.GetProperty("at").EnumerateArray()
            .Select(a => new[] { a[1].GetDouble(), a[2].GetDouble() }).ToArray();
        var b = Points(before);
        var a = Points(after);
        Assert.Equal(b.Length, a.Length);
        for (var i = 0; i < b.Length; i++)
            for (var j = i + 1; j < b.Length; j++)
            {
                var was = Math.Sqrt(Math.Pow(b[i][0] - b[j][0], 2) + Math.Pow(b[i][1] - b[j][1], 2));
                var now = Math.Sqrt(Math.Pow(a[i][0] - a[j][0], 2) + Math.Pow(a[i][1] - a[j][1], 2));
                Assert.InRange(now / was, 1.9, 2.1);
            }
    }

    [Fact]
    public async Task The_x_height_adjustment_reaches_monospace_text_and_not_the_icons_or_sans_parts_inside_it()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <span class="badge badge--mono" id="badge"><i class="ri-file-copy-line" id="badge-icon"></i><span>ORD-1</span></span>
            <kbd class="kbd" id="kbd"><i class="ri-arrow-up-line" id="kbd-icon"></i> K</kbd>
            <dl class="kv"><dt class="k">Order</dt><dd class="v" id="v"><span class="badge badge--go" id="v-badge">Open</span> ORD-1</dd></dl>
            <dl class="kv kv--text"><dt class="k">Note</dt><dd class="v" id="text-v">Plain words</dd></dl>
            <p>Text with <code id="code">code <a href="#" id="code-link">link</a></code></p>
            """);
        var adjust = await page.EvaluateAsync<Dictionary<string, string>>("""
            () => Object.fromEntries(['badge','badge-icon','kbd','kbd-icon','v','v-badge','text-v','code'].map(id => [id, getComputedStyle(document.getElementById(id)).fontSizeAdjust]))
            """);
        foreach (var id in new[] { "badge", "kbd", "v", "code" }) Assert.Equal("0.52", adjust[id]);
        foreach (var id in new[] { "badge-icon", "kbd-icon", "v-badge", "text-v" }) Assert.Equal("none", adjust[id]);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public async Task The_chat_flyover_sits_a_gap_above_the_launcher_and_leaves_the_top_edge_clear(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <button class="chat-launcher" id="launcher" type="button" aria-label="Chat"><i class="ri-chat-3-line"></i></button>
            <div class="chat-flyover" id="flyover" popover="manual" role="dialog" aria-label="Chat"><div class="chat-flyover-head"><strong>Alex Fischer</strong></div><div class="chat"></div></div>
            """);
        await page.SetViewportSizeAsync(900, 500);
        await Root(page, root);
        await Js.Run(page, "() => document.getElementById('flyover').showPopover()");
        await Js.Settle(page);

        var m = await page.EvaluateAsync<double[]>("""
            () => { const l = document.getElementById('launcher').getBoundingClientRect(), f = document.getElementById('flyover').getBoundingClientRect();
                    return [l.top, f.bottom, f.top, parseFloat(getComputedStyle(document.documentElement).fontSize)]; }
            """);
        // The gap between them is the space-4 step, 8px; the flyover keeps two space-8 steps, 40px, clear of the top.
        Assert.InRange(m[0] - m[1], 7, 9);
        Assert.InRange(m[2], 39, 41);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    public async Task A_resize_by_one_step_moves_exactly_one_step_whatever_the_text_size(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="card card--resizable" id="card" style="--card-height: 4.5rem">
              <div class="card-body">Rows</div>
              <div class="card-resize" id="h" data-resize="--card-height" role="separator" aria-orientation="horizontal"
                   data-resize-step="1.5rem" style="--resize-min: 3rem; --resize-max: 30rem" aria-valuenow="3" tabindex="0"></div>
            </div>
            <script>window.events = []; document.addEventListener('sedna-resize', e => events.push(e.detail));</script>
            """);
        await Root(page, root);
        await Js.Settle(page);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
              const card = document.getElementById('card');
              const before = card.getBoundingClientRect().height;
              sednaUi.resize.step(document.getElementById('h'), 1);
              const after = card.getBoundingClientRect().height;
              const e = events[events.length - 1];
              return [before, after, e.value, e.step];
            }
            """);
        var step = 1.5 * root;
        Assert.Equal(step, m[3], 3);
        Assert.Equal(m[2] / m[3], Math.Round(m[2] / m[3]), 6);
        Assert.InRange(m[1] - m[0], step - 0.6, step + 0.6);
        Assert.Empty(errors);
    }

    private static string Step(string title) => $"""<li class="workflow-step"><article class="workflow-node"><div class="workflow-node-head"><span class="workflow-node-title">{title}</span><span class="workflow-node-meta">Detail of {title}</span></div></article></li>""";

    // Steps, with a loop and a fork — parts that carry padding of their own — every few of them.
    private static string Steps(int count) => """<ol class="workflow" id="wf" style="max-inline-size: 60rem">""" + string.Concat(Enumerable.Range(1, count).Select(i => i % 10 == 0
        ? $"""<li class="workflow-loop"><ol class="workflow-path">{Step("Ask " + i)}{Step("Check " + i)}</ol><span class="workflow-loop-count"><i class="ri-repeat-line"></i><span>Turn {i}</span></span></li>"""
        : i % 10 == 5
            ? $"""<li class="workflow-fork"><div class="workflow-branch"><span class="workflow-label">Yes</span><ol class="workflow-path">{Step("Yes " + i)}</ol></div><div class="workflow-branch"><span class="workflow-label">No</span><ol class="workflow-path">{Step("No " + i)}</ol></div></li>"""
            : Step("Step " + i))) + "</ol>";

    // What the diagram's size is with its parts out of view, against its size with every part drawn.
    private const string Extent = """
        async () => {
          const frames = async n => { for (let i = 0; i < n; i++) await new Promise(r => requestAnimationFrame(r)); };
          const d = document.getElementById('wf');
          await frames(30);
          const native = [d.scrollWidth, d.scrollHeight];
          let zero = 0;
          const sizes = [];
          for (const el of d.querySelectorAll(':scope > li')) { const r = el.getBoundingClientRect(); sizes.push([r.width, r.height]); if (r.width === 0 || r.height === 0) zero++; }
          const style = document.createElement('style');
          style.textContent = '.workflow > li { content-visibility: visible !important; }';
          document.head.append(style);
          await frames(3);
          const drawn = [d.scrollWidth, d.scrollHeight];
          // The most a part is off by, let go against drawn: a part let go is exactly its drawn size.
          let off = 0;
          [...d.querySelectorAll(':scope > li')].forEach((el, i) => { const r = el.getBoundingClientRect(); off = Math.max(off, Math.abs(r.width - sizes[i][0]), Math.abs(r.height - sizes[i][1])); });
          style.remove();
          await frames(3);
          return [Math.abs(native[0] - drawn[0]) / drawn[0], Math.abs(native[1] - drawn[1]) / drawn[1], zero, off];
        }
        """;

    [Fact]
    public async Task A_diagram_of_several_hundred_parts_out_of_view_has_the_size_it_has_drawn_and_never_folds()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Steps(400));
        await page.SetViewportSizeAsync(390, 800);
        await Js.Frames(page, 30);
        var m = await page.EvaluateAsync<double[]>(Extent);
        Assert.Equal(0, m[2]);
        Assert.True(m[3] < 0.05, $"A part let go is {m[3]:0.00}px off the size it has drawn.");
        var real = await page.EvaluateAsync<double[]>("() => { const r = document.querySelector('#wf > li').getBoundingClientRect(); return [r.width, r.height, parseFloat(getComputedStyle(document.documentElement).fontSize)]; }");
        // The parts nobody has drawn are taken to be the size of their kind: near enough that the extent is right.
        Assert.True(m[0] <= 0.1 && m[1] <= 0.1, $"Extent error {m[0]:0.00} by {m[1]:0.00}; a step is {real[0]} by {real[1]}px at a root of {real[2]}px.");
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(32)]
    public async Task A_root_size_change_at_run_time_is_followed_by_every_part_of_a_diagram(int root)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Steps(400));
        await page.SetViewportSizeAsync(390, 800);
        await Js.Frames(page, 30);
        await Root(page, root);
        await Js.Frames(page, 30);
        var m = await page.EvaluateAsync<double[]>(Extent);
        Assert.Equal(0, m[2]);
        Assert.True(m[3] < 0.05, $"A part let go is {m[3]:0.00}px off the size it has drawn.");
        Assert.InRange(m[0], 0, 0.1);
        Assert.InRange(m[1], 0, 0.1);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_sans_part_set_inside_monospace_text_is_as_wide_as_it_is_outside_it()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <p><span class="badge badge--go" id="out">Open orders</span> <button class="btn" id="out-btn" type="button">Dispatch now</button> <span class="chip" id="out-chip">Retiring</span></p>
            <dl class="kv"><dt class="k">Status</dt><dd class="v"><span class="badge badge--go" id="in">Open orders</span> <button class="btn" id="in-btn" type="button">Dispatch now</button> <span class="chip" id="in-chip">Retiring</span></dd></dl>
            """);
        var w = await page.EvaluateAsync<double[]>("""
            () => ['out', 'in', 'out-btn', 'in-btn', 'out-chip', 'in-chip'].map(id => document.getElementById(id).getBoundingClientRect().width)
            """);
        Assert.InRange(w[1] - w[0], -0.05, 0.05);
        Assert.InRange(w[3] - w[2], -0.05, 0.05);
        Assert.InRange(w[5] - w[4], -0.05, 0.05);
        Assert.Empty(errors);
    }
}
