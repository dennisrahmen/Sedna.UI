using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// Every grip the library ships is the top of its holder's local stacking, and the holder
/// isolates it (docs/architecture.md, "Z-order"). So a layer the app positions inside the
/// holder at <c>z-index: 2</c> — a panel's arrange layer, a positioned tile — lies under the
/// grip and the pointer still reaches it; and the grip never paints over something outside
/// its holder, such as a pinned column or a sticky header, at the bottom of the local band.
/// </summary>
public class GripStackingTests : ScriptTestBase
{
    // The app's own layer, covering the whole holder, written after the grip so a tie in
    // z-index would go to it.
    private const string Layer = """<div data-app-layer style="position: absolute; inset: 0; z-index: 2"></div>""";

    private static readonly Dictionary<string, string> Fixtures = new()
    {
        ["card-resize"] = $"""
            <section class="card card--resizable" data-holder style="width: 320px; --card-height: 200px">
              <div class="card-head"><h3>Open orders</h3></div><div class="card-body">Body</div>
              <div class="card-resize" data-grip data-resize="--card-height" role="separator" aria-orientation="horizontal" aria-label="Height" aria-valuenow="200" tabindex="0"></div>
              {Layer}
            </section>
            """,
        ["card-resize--inline"] = $"""
            <section class="card card--resizable" data-holder style="width: 320px; --card-height: 200px">
              <div class="card-head"><h3>Open orders</h3></div><div class="card-body">Body</div>
              <div class="card-resize card-resize--inline" data-grip data-resize="--card-width" role="separator" aria-orientation="vertical" aria-label="Width" aria-valuenow="320" tabindex="0"></div>
              {Layer}
            </section>
            """,
        ["card-resize--corner"] = $"""
            <section class="card card--resizable" data-holder style="width: 320px; --card-height: 200px">
              <div class="card-head"><h3>Open orders</h3></div><div class="card-body">Body</div>
              <div class="card-resize card-resize--corner" data-grip data-resize="--card-width --card-height" aria-hidden="true"></div>
              {Layer}
            </section>
            """,
        ["col-resize"] = $"""
            <table class="table table--fixed" style="width: 320px"><thead><tr>
              <th data-holder style="--col-width: 200px"><span>Rider</span>
                <div class="col-resize" data-grip data-resize="--col-width" role="separator" aria-orientation="vertical" aria-label="Resize Rider" aria-valuenow="200" tabindex="0"></div>
                {Layer}
              </th><th>Start</th></tr></thead>
              <tbody><tr><td>Alex Fischer</td><td>09:00</td></tr></tbody></table>
            """,
        ["split-resize"] = $"""
            <div class="sedna-split" data-holder style="position: relative; width: 640px; height: 160px">
              <aside class="sedna-split-aside">Filters</aside>
              <div class="split-resize" data-grip data-resize="--split-aside" data-resize-measure=".sedna-split-aside" role="separator" aria-orientation="vertical" aria-label="Resize filters" aria-valuenow="288" tabindex="0"></div>
              <main>Results</main>
              {Layer}
            </div>
            """,
        ["cal-resize"] = $"""
            <div style="position: relative; width: 240px; height: 240px; --cal-hour-height: 48px">
              <div class="cal-block" data-holder style="--cal-start: 1; --cal-span: 2">
                <span>Stand-up</span>
                <div class="cal-resize" data-grip data-resize="--cal-height" role="separator" aria-orientation="horizontal" aria-label="Length" aria-valuenow="96" tabindex="0"></div>
                {Layer}
              </div>
            </div>
            """,
        ["drag-handle"] = $"""
            <ul class="drag-list" data-drag-zone="queue" style="width: 320px">
              <li class="drag-item" data-drag-item="a" data-holder style="position: relative">
                <button class="drag-handle" data-grip type="button" data-drag-handle aria-label="Move ORD-4209"><i class="ri-draggable"></i></button>
                <span>ORD-4209</span>
                {Layer}
              </li>
            </ul>
            """,
    };

    // A grip that is a tier 3 surface's own, ordered inside that surface's frame by its own
    // documented values, is not one an app positions anything beside.
    private static readonly string[] Surfaces = ["graph-minimap", "gantt-grip", "gantt-knob"];

    /// <summary>
    /// Every class the stylesheet gives a resize or a grab cursor: what the reader takes hold of.
    /// </summary>
    private static ISet<string> GripClasses()
    {
        var css = Assets.StripComments(File.ReadAllText(Assets.Readable("Sedna.UI.css")));
        var grips = new SortedSet<string>(StringComparer.Ordinal);
        foreach (Match rule in Regex.Matches(css, @"([^{}]+)\{([^{}]*)\}"))
        {
            if (!Regex.IsMatch(rule.Groups[2].Value, @"cursor:\s*([a-z]+-resize|grab)\b")) continue;
            foreach (var selector in rule.Groups[1].Value.Split(','))
            {
                var m = Regex.Match(selector.Trim(), @"^\.([a-z][a-z0-9-]*)$");
                if (m.Success) grips.Add(m.Groups[1].Value);
            }
        }
        return grips;
    }

    [Fact]
    public void Every_grip_in_the_stylesheet_is_measured_here()
    {
        var grips = GripClasses();
        Assert.Contains("card-resize", grips);
        var missing = grips.Where(g => !Fixtures.ContainsKey(g) && !Surfaces.Contains(g)).ToList();
        Assert.True(missing.Count == 0,
            "A grip with no fixture here, so nothing holds it above an app's layer: " + string.Join(", ", missing));
    }

    public static IEnumerable<object[]> Grips => Fixtures.Keys.Select(k => new object[] { k });

    [BrowserTheory]
    [MemberData(nameof(Grips))]
    public async Task A_grip_is_above_an_app_layer_at_two_and_below_what_lies_over_its_holder(string grip)
    {
        // After the holder, a positioned box at 1 over the grip's point: what the holder
        // scrolls under. An isolated holder keeps the grip under it.
        var (page, errors) = await OpenStyled($"""
            <div style="position: relative; padding: 24px">{Fixtures[grip]}</div>
            <div data-over style="position: fixed; z-index: 1; width: 8px; height: 8px; display: none"></div>
            """);
        await Js.Frames(page);

        var result = await page.EvaluateAsync<string[]>("""
            () => {
                const grip = document.querySelector('[data-grip]');
                const r = grip.getBoundingClientRect();
                const x = (r.left + r.right) / 2, y = (r.top + r.bottom) / 2;
                const name = el => el ? (el.className || el.tagName) + (el.hasAttribute('data-app-layer') ? ' (the app layer)' : '') : 'nothing';
                const first = document.elementFromPoint(x, y);
                const over = document.querySelector('[data-over]');
                Object.assign(over.style, { display: 'block', left: (x - 4) + 'px', top: (y - 4) + 'px' });
                const second = document.elementFromPoint(x, y);
                return [String(r.width > 0 && r.height > 0), String(grip.contains(first)), name(first), String(second === over), name(second)];
            }
            """);

        Assert.True(result[0] == "true", $".{grip} has no box to take hold of.");
        Assert.True(result[1] == "true", $".{grip} is covered: the pointer at its centre reaches {result[2]}.");
        Assert.True(result[3] == "true", $".{grip} paints over a positioned box at 1 outside its holder: the pointer reaches {result[4]}.");
        Assert.Empty(errors);
    }
}
