using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The graph's engine adds no <c>&lt;style&gt;</c> to the page.
/// </summary>
/// <remarks>
/// The engine puts one rule on its container in a <c>&lt;style&gt;</c> it inserts the first time it draws, unless an
/// element with its own id is there already. The rule is the library's (<c>.graph-canvas</c>), so a marker stands
/// in for the style and a page whose policy allows no inline style has nothing to allow. A policy scan of the pages
/// cannot tell a missing marker from a working one on every route, so the marker has a test of its own.
/// </remarks>
public class GraphEngineStyleTests : GraphTestBase
{
    [Fact]
    public async Task A_drawn_graph_leaves_a_marker_and_no_style_element_of_the_engines()
    {
        if (NoBrowser) return;
        var page = await OpenGraph(Graph(attrs: "data-graph-eager"));
        await Js.Run(page, "() => sednaUi.graph.get('g').then(g => g.set({ nodes: [{ id: 'a', label: 'Orders API' }], edges: [] }))");
        await Ready(page);

        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.querySelectorAll('style#__________cytoscape_stylesheet').length"));
        Assert.Equal("META", await page.EvaluateAsync<string>("() => document.getElementById('__________cytoscape_stylesheet')?.tagName ?? 'none'"));
        Assert.Equal("relative", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.graph-canvas')).position"));
    }
}
