using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A field and two buttons in the action slot of a head stay inside it at phone width: the slot
/// wraps, the field keeps a usable width, and a dialog's close button keeps its corner.
/// </summary>
public class HeadControlsTests : ScriptTestBase
{
    private const string Select = """<select class="form-select form-select--sm" data-c data-field aria-label="Warehouse"><option>All warehouses and depots</option></select>""";
    private const string Search = """<div class="input-group input-group--sm" data-c data-field><span class="input-affix"><i class="ri-search-line"></i></span><input class="form-input" type="search" aria-label="Search"></div>""";
    private const string Input = """<input class="form-input form-input--sm" data-c data-field type="search" aria-label="Search">""";
    private const string Buttons = """<button class="btn btn--sm" data-c type="button">Export</button><button class="btn btn--sm" data-c type="button">New order</button>""";

    private static readonly Dictionary<string, string> Heads = new(StringComparer.Ordinal)
    {
        ["card"] = """<div class="card"><div class="card-head" data-head><h3 data-title>Open orders</h3><div class="card-head-right">CONTROLS</div></div></div>""",
        ["page"] = """<div class="page-head" data-head><div class="page-head-text" data-title><h1>Orders</h1></div><div class="page-head-actions">CONTROLS</div></div>""",
        ["toolbar actions"] = """<div class="toolbar" data-head><div class="toolbar-actions">CONTROLS</div></div>""",
        ["toolbar filters"] = """<div class="toolbar" data-head><div class="toolbar-filters">CONTROLS</div></div>""",
        ["modal"] = """<div class="modal-header" data-head><h3 data-title>Edit the order</h3>CONTROLS<button class="modal-close" data-close aria-label="Close"></button></div>""",
        ["drawer"] = """<div class="drawer-header" data-head><h3 data-title>Edit the order</h3>CONTROLS<button class="modal-close" data-close aria-label="Close"></button></div>""",
        ["output"] = """<div class="output-head" data-head><span data-title>orders-console-01</span>CONTROLS</div>""",
        ["artifact"] = """<div class="artifact-head" data-head><div class="artifact-head-text" data-title><h3 class="artifact-title">Plan</h3></div><div class="artifact-actions"><button class="btn btn--sm" data-c>Version 3 of 4</button><button class="btn btn--sm" data-c>Download</button>BUTTONS</div></div>""",
    };

    public static TheoryData<string, string, int, string> Cases()
    {
        var data = new TheoryData<string, string, int, string>();
        foreach (var head in Heads.Keys)
            foreach (var field in new[] { "select", "search", "input" })
                foreach (var width in new[] { 358, 288 })
                    foreach (var dir in new[] { "ltr", "rtl" })
                        if (head != "artifact" || field == "select") data.Add(head, field, width, dir);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Controls_stay_in_the_head_at_phone_width(string head, string field, int width, string dir)
    {
        if (NoBrowser) return;
        var markup = Heads[head]
            .Replace("CONTROLS", (field switch { "select" => Select, "search" => Search, _ => Input }) + Buttons, StringComparison.Ordinal)
            .Replace("BUTTONS", Buttons, StringComparison.Ordinal);
        var (page, errors) = await OpenStyled($"""<div dir="{dir}" style="width:{width}px">{markup}</div>""");

        var faults = await page.EvaluateAsync<string[]>("""
            () => {
                const head = document.querySelector('[data-head]'), cs = getComputedStyle(head), h = head.getBoundingClientRect();
                const lo = h.left + parseFloat(cs.paddingLeft), hi = h.right - parseFloat(cs.paddingRight);
                const all = [...head.querySelectorAll('[data-c]')], box = e => e.getBoundingClientRect(), out = [];
                const close = head.querySelector('[data-close]'), title = head.querySelector('[data-title]');
                for (const c of all) {
                    const r = box(c);
                    if (r.left < lo - 0.5 || r.right > hi + 0.5) out.push(`a control reaches ${r.left}..${r.right} of ${lo}..${hi}`);
                    if (r.bottom > h.bottom || r.top < h.top) out.push('a control leaves the head');
                }
                const parts = [...all, close, title].filter(Boolean);
                parts.forEach((a, i) => parts.slice(i + 1).forEach(b => {
                    const p = box(a), q = box(b);
                    if (Math.min(p.right, q.right) - Math.max(p.left, q.left) > 0.5 && Math.min(p.bottom, q.bottom) - Math.max(p.top, q.top) > 0.5)
                        out.push(`${a.className || a.tagName} overlaps ${b.className || b.tagName}`);
                }));
                const field = head.querySelector('[data-field]');
                if (field && box(field).width < 110) out.push(`the field is ${box(field).width}px wide`);
                if (field && !all.some(c => c !== field && Math.abs(box(c).top - box(field).top) < 8) && head.querySelector('.card-head-right')
                    && box(field).width < hi - lo - 0.5) out.push('the field is alone on its line and does not fill it');
                if (title && box(title).width < 80) out.push(`the title is ${box(title).width}px wide`);
                if (close) {
                    const r = box(close), end = cs.direction === 'rtl' ? r.left - h.left : h.right - r.right;
                    if (r.top - h.top > 24 || Math.abs(end - 20) > 1) out.push(`the close button stands ${end}px from the end, ${r.top - h.top}px down`);
                }
                return out;
            }
            """);
        Assert.True(faults.Length == 0, string.Join("\n", faults));
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("card")]
    [InlineData("page")]
    [InlineData("toolbar actions")]
    [InlineData("toolbar filters")]
    public async Task Where_there_is_room_the_field_stands_beside_the_buttons(string head)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""<div style="width:900px">{Heads[head].Replace("CONTROLS", Select + Buttons, StringComparison.Ordinal)}</div>""");
        var tops = await page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('[data-c]')].map(c => { const r = c.getBoundingClientRect(); return r.top + r.height / 2; })");
        Assert.InRange(tops.Max() - tops.Min(), 0, 1);
    }

    // The close button leaves the line in a header with controls: it has to land where it stands in one without.
    [Theory]
    [InlineData("modal-header", null)]
    [InlineData("modal-header", "compact")]
    [InlineData("modal-header", "touch")]
    [InlineData("drawer-header", null)]
    public async Task A_small_button_in_a_dialog_header_moves_nothing_but_the_title(string header, string? density)
    {
        if (NoBrowser) return;
        string Head(string id, string control) => $"""<div style="width:480px"><div class="{header}" id="{id}"><h3>Edit the order</h3>{control}<button class="modal-close" aria-label="Close"></button></div></div>""";
        var (page, _) = await OpenStyled(Head("plain", "") + Head("control", """<button class="btn btn--ghost btn--icon btn--sm" aria-label="Move"></button>"""));
        if (density is not null) await Js.Run(page, "d => document.documentElement.setAttribute('data-density', d)", density);
        await Js.Frames(page);
        var r = await page.EvaluateAsync<double[]>("""
            () => ['plain', 'control'].flatMap(id => {
                const h = document.getElementById(id).getBoundingClientRect(), c = document.querySelector('#' + id + ' .modal-close').getBoundingClientRect();
                const b = document.querySelector('#' + id + ' .btn')?.getBoundingClientRect() ?? c;
                return [h.right - c.right, (h.top + h.bottom) / 2 - (c.top + c.bottom) / 2, (c.top + c.bottom) / 2 - (b.top + b.bottom) / 2];
            })
            """);
        Assert.InRange(r[3] - r[0], -0.1, 0.1);
        Assert.InRange(r[4] - r[1], -0.6, 0.6);
        Assert.InRange(r[5], -0.6, 0.6);
    }

    /// <summary>Rows of controls that keep to one line on purpose.</summary>
    private static readonly Dictionary<string, string> OneLine = new(StringComparer.Ordinal)
    {
        ["card-head-lead"] = "a grip or an icon before the title",
        ["form-section-action"] = "stands on the frame's line",
        ["file-item-actions"] = "icon buttons in a row of the list",
        ["file-batch-actions"] = "icon buttons beside the progress",
        ["media-player-actions"] = "icon buttons; the player's body wraps",
        ["lightbox-actions"] = "icon buttons over the picture",
        ["agent-plan-actions"] = "icon buttons beside a step",
        ["form-combo-actions"] = "icon buttons inside the field",
        ["datepicker-actions"] = "two short buttons under a calendar",
        ["chat-actions"] = "icon buttons over a message",
        ["output-actions"] = "icon buttons over a line",
        ["spotlight-tip-actions"] = "built by the script",
        ["transfer-actions"] = "a column",
    };

    [Fact]
    public void Every_action_slot_wraps_or_keeps_to_one_line_for_a_reason()
    {
        var css = Assets.StripComments(Assets.Css);
        var slots = Regex.Matches(css, @"(?:^|[},])\s*\.(?<c>[a-z][a-z0-9-]*-(?:actions?|lead|right|filters))\s*\{(?<b>[^}]*display:\s*flex[^}]*)\}")
            .GroupBy(m => m.Groups["c"].Value, m => m.Groups["b"].Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Any(b => Regex.IsMatch(b, @"flex-wrap:\s*wrap")), StringComparer.Ordinal);
        Assert.True(slots.GetValueOrDefault("card-head-right"), ".card-head-right does not wrap.");
        var bad = slots.Where(s => !s.Value && !OneLine.ContainsKey(s.Key)).Select(s => s.Key).Order(StringComparer.Ordinal).ToList();
        Assert.True(bad.Count == 0, "Action slots that run out of a narrow row: " + string.Join(", ", bad));
    }
}
