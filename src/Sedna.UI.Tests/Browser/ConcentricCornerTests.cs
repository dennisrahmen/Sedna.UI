using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A rounded part inside another's padding and border has the outer radius less the room
/// between them, never below zero, so the two curves share one centre. The parent declares
/// <c>--outer-radius</c> and <c>--nest-gap</c>; the part reads <c>--radius-inner</c>.
/// </summary>
/// <remarks>
/// Measured in the browser from the computed corner, not from the rule: the part's corner is
/// the parent's declared outer radius less its declared gap; the outer radius is the radius of
/// the box the part is in; and the gap is the real distance from that box's corner to the part, past the part's own
/// margin, the smaller side — so a parent that declares a number that is not its padding and
/// border fails too.
/// </remarks>
public class ConcentricCornerTests : ScriptTestBase
{
    public static IEnumerable<object[]> Sites => NestedCorner.All.Where(s => s.Html.Length > 0).Select(s => new object[] { s.Name });

    private const string Measure = """
        ([corner, pseudo]) => {
            const q = id => document.getElementById(id);
            const t = q('t') || q('outer'), outer = q('outer'), par = q('par') || outer;
            const probe = (el, prop) => {
                const was = el.style.outlineOffset;
                el.style.outlineOffset = 'var(' + prop + ')';
                const v = parseFloat(getComputedStyle(el).outlineOffset);
                el.style.outlineOffset = was; return v;
            };
            const radius = (el, ps) => parseFloat(getComputedStyle(el, ps).getPropertyValue('border-' + corner + '-radius'));
            const r = t.getBoundingClientRect(), o = outer.getBoundingClientRect();
            // The room is the padding and border, so the part's own margin is not part of it.
            const m = getComputedStyle(t), side = n => parseFloat(m['margin' + n]);
            const dx = corner.endsWith('left') ? r.left - o.left - side('Left') : o.right - r.right - side('Right');
            const dy = corner.startsWith('top') ? r.top - o.top - side('Top') : o.bottom - r.bottom - side('Bottom');
            return {
                part: radius(t, pseudo),
                outerVar: probe(par, '--outer-radius'),
                gapVar: probe(par, '--nest-gap'),
                box: radius(outer, ''),
                room: Math.min(dx, dy),
                own: probe(t, '--outer-radius'),
                token: probe(par, '--radius-inner'),
            };
        }
        """;

    private const string Widen = """
        gap => { const p = document.getElementById('par') || document.getElementById('outer'); p.style.setProperty('--nest-gap', gap); }
        """;

    private async Task<JsonElement> Read(NestedCorner site, string? gap = null)
    {
        var (page, _) = await OpenStyled(site.Html);
        await page.AddStyleTagAsync(new() { Content = "*, ::before, ::after { transition: none !important; animation: none !important; }" });
        if (gap is not null) await Js.Run(page, Widen, gap);
        return await page.EvaluateAsync<JsonElement>(Measure, new[] { site.Corner, site.Pseudo });
    }

    private static double D(JsonElement e, string n) => e.GetProperty(n).GetDouble();

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task A_nested_corner_is_the_outer_radius_less_the_gap(string name)
    {
        if (NoBrowser) return;
        var site = NestedCorner.All.Single(s => s.Name == name);
        var m = await Read(site);
        var want = Math.Max(0, D(m, "outerVar") - D(m, "gapVar"));
        Assert.True(Math.Abs(D(m, "part") - want) <= 0.05,
            $"{site}: the corner is {D(m, "part")}px, not max(0, {D(m, "outerVar")} − {D(m, "gapVar")}) = {want}px.");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task The_declared_outer_radius_is_the_radius_of_the_box_the_part_is_in(string name)
    {
        if (NoBrowser) return;
        var site = NestedCorner.All.Single(s => s.Name == name);
        var m = await Read(site);
        Assert.True(Math.Abs(D(m, "outerVar") - D(m, "box")) <= 0.05,
            $"{site}: the parent declares an outer radius of {D(m, "outerVar")}px but the box it is in is rounded {D(m, "box")}px.");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task The_declared_gap_is_the_room_the_part_has_from_the_corner(string name)
    {
        var site = NestedCorner.All.Single(s => s.Name == name);
        if (NoBrowser || site.Pseudo.Length > 0) return;
        var m = await Read(site);
        Assert.True(Math.Abs(D(m, "gapVar") - D(m, "room")) <= 0.5 + site.Slack,
            $"{site}: the part is {D(m, "room")}px from the corner of its box, past its own margin, and the parent declares a gap of {D(m, "gapVar")}px.");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task A_gap_wider_than_the_radius_leaves_the_corner_square(string name)
    {
        if (NoBrowser) return;
        var site = NestedCorner.All.Single(s => s.Name == name);
        var m = await Read(site, "999px");
        Assert.True(D(m, "part") == 0, $"{site}: with a gap of 999px the corner is {D(m, "part")}px, not 0.");
        Assert.True(D(m, "token") == 0, $"{site}: with a gap of 999px --radius-inner is {D(m, "token")}px, not 0; it is a length others compute from.");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task A_part_that_is_a_parent_declares_its_own_radius_for_its_children(string name)
    {
        var site = NestedCorner.All.Single(s => s.Name == name);
        if (NoBrowser || !site.Parent) return;
        var m = await Read(site);
        Assert.True(Math.Abs(D(m, "own") - D(m, "part")) <= 0.05,
            $"{site}: it is rounded {D(m, "part")}px and declares {D(m, "own")}px as the outer radius of what it holds.");
    }
}
