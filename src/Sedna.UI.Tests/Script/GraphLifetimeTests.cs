using System.Collections.Concurrent;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The graph across time: a call that overtakes another, a plugin that arrives after the graph has
/// gone, a source that fails before the records come by call, and a list a render replaces.
/// </summary>
public class GraphLifetimeTests : GraphTestBase
{
    private const string Folds = """
        <ul class="graph-data" data-graph-data>
          <li data-node="p">Platform team</li><li data-node="q">Shop team</li>
          <li data-node="a" data-parent="p">build-runner-04</li><li data-node="b" data-parent="p">src-db-14</li>
          <li data-node="c" data-parent="q">Web shop</li><li data-node="d" data-parent="q">Page cache</li>
          <li data-edge data-source="a" data-target="c"></li>
        </ul>
        """;

    [Fact]
    public async Task Two_folds_asked_for_at_once_send_one_event_each()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: Folds));
        await Ready(page);
        var ids = await Eval<string[]>(page, """
            async () => {
                const g = await sednaUi.graph.get('g');
                await Promise.all([g.collapse('p'), g.collapse('q')]);
                await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
                return graphLog.filter(e => e.name === 'sedna-graph-collapse').map(e => e.detail.id).sort();
            }
            """);
        Assert.Equal(["p", "q"], ids);
        AssertQuiet();
    }

    [Fact]
    public async Task Outlines_turned_off_while_they_load_do_not_appear()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph());
        await Ready(page);
        var paths = await Eval<int>(page, """
            async () => {
                const g = await sednaUi.graph.get('g');
                await Promise.all([g.hulls(true), g.hulls(false)]);
                await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
                return document.querySelectorAll('#g svg path').length;
            }
            """);
        Assert.Equal(0, paths);
        AssertQuiet();
    }

    [Theory]
    [InlineData("data-graph-layout=\"dagre\"", "cytoscape-dagre.js")]
    [InlineData("data-graph-hulls", "cytoscape-layers.js")]
    [InlineData("data-graph-collapse", "cytoscape-expand-collapse.js")]
    [InlineData("data-graph-connect", "cytoscape-edgehandles.js")]
    public async Task A_graph_removed_while_a_plugin_loads_goes_quietly(string attrs, string file)
    {
        if (NoBrowser) return;
        var page = await OpenGraph("""<div id="slot"></div>""");
        // Held until the graph has gone, then let through: no clock decides which comes first.
        var asked = new TaskCompletionSource();
        var gone = new TaskCompletionSource();
        await page.RouteAsync("**/" + file + "*", async route =>
        {
            asked.TrySetResult();
            await gone.Task;
            await route.FallbackAsync();
        });
        await Js.Run(page, "html => { document.getElementById('slot').innerHTML = html; }", Graph(attrs: "data-graph-eager " + attrs));
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await Js.Run(page, "() => { document.getElementById('slot').innerHTML = ''; }");
        await Js.Frames(page);
        var arrived = page.WaitForResponseAsync(r => r.Url.Contains(file, StringComparison.Ordinal));
        gone.SetResult();
        await (await arrived).FinishedAsync();
        await page.EvaluateAsync("() => new Promise(r => setTimeout(() => requestAnimationFrame(() => requestAnimationFrame(r)), 0))");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        AssertQuiet();
    }

    [Fact]
    public async Task Records_set_after_a_source_failed_are_shown()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: "", attrs: "data-graph-eager data-graph-src=\"/none.json\""),
            serve: new Dictionary<string, Served> { ["/none.json"] = new("{}", Status: 404) });
        await State(page, "g", "error");
        await Js.Run(page, "() => sednaUi.graph.get('g').then(g => g.set({ nodes: [{ id: 'a', label: 'Orders API' }], edges: [] }))");
        Assert.Equal("ready", await StateOf(page));
    }

    [Fact]
    public async Task A_list_a_render_replaces_or_brings_late_is_read_and_followed()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(inside: "") + Graph(id: "h"));
        await Ready(page);
        await Ready(page, "h");
        const string Count = "([id, n]) => cyOf(id).nodes().length === n";

        await Js.Run(page, "() => { document.getElementById('g').insertAdjacentHTML('beforeend', '<ul class=\"graph-data\" data-graph-data><li data-node=\"a\">Orders API</li></ul>'); }");
        await page.WaitForFunctionAsync(Count, new object[] { "g", 1 });
        await State(page, "g", "ready");

        await Js.Run(page, """
            () => {
                const old = document.querySelector('#h .graph-data'), next = old.cloneNode(true);
                next.insertAdjacentHTML('beforeend', '<li data-node="z">Mail relay</li>');
                old.replaceWith(next);
            }
            """);
        await page.WaitForFunctionAsync(Count, new object[] { "h", 8 });
        await Js.Run(page, "() => { document.querySelector('#h .graph-data').insertAdjacentHTML('beforeend', '<li data-node=\"y\">Proxy</li>'); }");
        await page.WaitForFunctionAsync(Count, new object[] { "h", 9 });
        AssertQuiet();
    }
}
