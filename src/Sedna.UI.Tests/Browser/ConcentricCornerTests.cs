using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A fill or a row inside its parent's padding has the parent's radius less the room between the two,
/// never below zero, so the two curves share one centre. The parent declares <c>--outer-radius</c> and
/// <c>--nest-gap</c> on its direct children and the part reads <c>--radius-inner</c>; a part outside its
/// parent takes <c>--radius-small</c>.
/// </summary>
/// <remarks>
/// Measured in the browser from the computed corner, not from the rule: the part's corner is the declared
/// outer radius less the declared gap; the outer radius is the radius of the box the part is in; and the
/// gap is the real distance from that box's corner to the part, past the part's own margin, the smaller
/// side. A part with a pseudo-element corner is read on the element the pseudo belongs to, and its room
/// is where the pseudo is drawn.
/// </remarks>
public class ConcentricCornerTests : ScriptTestBase
{
    public static IEnumerable<object[]> Sites => Where(_ => true);

    private static IEnumerable<object[]> Where(Func<NestedCorner, bool> of) =>
        NestedCorner.All.Where(s => s.Html.Length > 0 && of(s)).Select(s => new object[] { s.Name });

    private const string Measure = """
        ([corner, pseudo]) => {
            const q = id => document.getElementById(id);
            const t = q('t') || q('outer'), outer = q('outer');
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
            const left = corner.endsWith('left'), top = corner.startsWith('top');
            let dx = left ? r.left - o.left - side('Left') : o.right - r.right - side('Right');
            let dy = top ? r.top - o.top - side('Top') : o.bottom - r.bottom - side('Bottom');
            if (pseudo) {
                const p = getComputedStyle(t, pseudo);
                const bx = parseFloat(m[left ? 'borderLeftWidth' : 'borderRightWidth']), by = parseFloat(m[top ? 'borderTopWidth' : 'borderBottomWidth']);
                if (p.position === 'absolute') {
                    dx += bx + parseFloat(p[left ? 'left' : 'right']);
                    dy += by + parseFloat(p[top ? 'top' : 'bottom']);
                } else {
                    dx += bx + parseFloat(m[left ? 'paddingLeft' : 'paddingRight']);
                    dy += by + parseFloat(m[top ? 'paddingTop' : 'paddingBottom']);
                }
            }
            const inside = pseudo !== '';
            return {
                part: radius(t, pseudo),
                outerVar: probe(t, inside ? '--inside-radius' : '--outer-radius'),
                gapVar: probe(t, inside ? '--inside-gap' : '--nest-gap'),
                box: radius(outer, ''),
                room: Math.min(dx, dy),
                token: probe(t, inside ? '--radius-inside' : '--radius-inner'),
            };
        }
        """;

    private const string Widen = """
        ([gap, pseudo]) => { (document.getElementById('t') || document.getElementById('outer')).style.setProperty(pseudo ? '--inside-gap' : '--nest-gap', gap); }
        """;

    /// <summary>The part on its own, in a card's body and in a modal's body, where no parent declares anything for it.</summary>
    private const string Alone = """
        ([corner, pseudo]) => {
            const t = document.getElementById('t') || document.getElementById('outer');
            const out = {};
            const hosts = {
                card: '<div class="card" style="width:400px"><div class="card-body" data-host></div></div>',
                modal: '<dialog class="modal" open style="position:static;margin:0;inset:auto"><div class="modal-body" data-host></div></dialog>',
                // Directly in the panel, where its head and foot are: a part that is not the panel's takes nothing from it.
                modalDirect: '<dialog class="modal" open style="position:static;margin:0;inset:auto"><div data-host></div></dialog>',
            };
            for (const [name, html] of Object.entries(hosts)) {
                const wrap = document.createElement('div'); wrap.innerHTML = html; document.body.append(wrap);
                const clone = t.cloneNode(true); clone.removeAttribute('id'); clone.style.position = 'static';
                wrap.querySelector('[data-host]').append(clone);
                out[name] = parseFloat(getComputedStyle(clone, pseudo).getPropertyValue('border-' + corner + '-radius'));
                clone.style.outlineOffset = pseudo ? 'var(--radius-inside)' : 'var(--radius-inner)';
                out[name + 'Token'] = parseFloat(getComputedStyle(clone).outlineOffset);
            }
            const probe = document.createElement('div'); probe.style.cssText = 'position:absolute;visibility:hidden;width:var(--radius-small)'; document.body.append(probe);
            out.small = probe.getBoundingClientRect().width;
            return out;
        }
        """;

    private async Task<JsonElement> Read(NestedCorner site, string? gap = null)
    {
        var (page, _) = await OpenStyled(site.Html);
        await page.AddStyleTagAsync(new() { Content = "*, ::before, ::after { transition: none !important; animation: none !important; }" });
        if (gap is not null) await Js.Run(page, Widen, new[] { gap, site.Pseudo });
        return await page.EvaluateAsync<JsonElement>(Measure, new[] { site.Corner, site.Pseudo });
    }

    private static double D(JsonElement e, string n) => e.GetProperty(n).GetDouble();
    private static NestedCorner Site(string name) => NestedCorner.All.Single(s => s.Name == name);

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task A_nested_corner_is_the_outer_radius_less_the_gap(string name)
    {
        if (NoBrowser) return;
        var site = Site(name);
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
        var site = Site(name);
        var m = await Read(site);
        Assert.True(Math.Abs(D(m, "outerVar") - D(m, "box")) <= 0.05,
            $"{site}: the parent declares an outer radius of {D(m, "outerVar")}px but the box it is in is rounded {D(m, "box")}px.");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task The_declared_gap_is_the_room_the_part_has_from_the_corner(string name)
    {
        if (NoBrowser) return;
        var site = Site(name);
        var m = await Read(site);
        Assert.True(Math.Abs(D(m, "gapVar") - D(m, "room")) <= 0.5,
            $"{site}: the part is {D(m, "room")}px from the corner of its box, past its own margin, and the parent declares a gap of {D(m, "gapVar")}px.");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public async Task A_gap_wider_than_the_radius_leaves_the_corner_square(string name)
    {
        if (NoBrowser) return;
        var site = Site(name);
        var m = await Read(site, "999px");
        Assert.True(Math.Abs(D(m, "part")) <= 0.05, $"{site}: with a gap of 999px the corner is {D(m, "part")}px, not 0.");
        Assert.True(Math.Abs(D(m, "token")) <= 0.05, $"{site}: with a gap of 999px --radius-inner is {D(m, "token")}px, not 0; it is a length others compute from.");
    }

    /// <summary>
    /// Without a pseudo-element's pair, which is its own element's, declared on the form control that
    /// draws it, and without the colour input, a part of the group only through the group's own end rule.
    /// </summary>
    public static IEnumerable<object[]> MovableSites => Where(s =>
        !(s.Pseudo.Length > 0 && s.Name != "card corner grip") && !(s.Direct && s.Selectors.Length == 0));

    /// <summary>The parts an element can be put around: a real element, and not one its parent names as a direct child.</summary>
    public static IEnumerable<object[]> WrappableSites => Where(s =>
        !s.Direct && s.Pseudo.Length == 0 && s.Html.Contains("id=\"t\"", StringComparison.Ordinal));

    [BrowserTheory]
    [MemberData(nameof(MovableSites))]
    public async Task A_part_outside_its_parent_takes_the_small_radius(string name)
    {
        var site = Site(name);
        var (page, _) = await OpenStyled(site.Html);
        var m = await page.EvaluateAsync<JsonElement>(Alone, new[] { site.Corner, site.Pseudo });
        // A modal's head and foot are the panel's wherever they sit in it; the other parts must not take its pair.
        var ownHosts = site.Name.StartsWith("modal ", StringComparison.Ordinal);
        foreach (var host in new[] { "card", "modal", "modalDirect" }.Where(h => !ownHosts || h == "card"))
        {
            Assert.True(Math.Abs(D(m, host + "Token") - D(m, "small")) <= 0.05,
                $"{site}: in a {host} --radius-inner is {D(m, host + "Token")}px, not --radius-small ({D(m, "small")}px); it took a pair that is not its parent's.");
            if (site.Pseudo.Length == 0)
                Assert.True(Math.Abs(D(m, host) - D(m, "small")) <= 0.05 || Math.Abs(D(m, host)) <= 0.05,
                    $"{site}: in a {host} its corner is {D(m, host)}px, not --radius-small ({D(m, "small")}px).");
        }
    }

    private const string Wrapped = """
        ([corner, pseudo]) => {
            const t = document.getElementById('t');
            for (const tag of ['div', 'form']) {
                const w = document.createElement(tag); w.style.display = 'contents'; w.dataset.wrap = '';
                t.parentElement.insertBefore(w, t); w.append(t);
            }
            const was = t.style.outlineOffset;
            const probe = prop => { t.style.outlineOffset = 'var(' + prop + ')'; const v = parseFloat(getComputedStyle(t).outlineOffset); t.style.outlineOffset = was; return v; };
            return { part: parseFloat(getComputedStyle(t).getPropertyValue('border-' + corner + '-radius')), outerVar: probe('--outer-radius'), gapVar: probe('--nest-gap') };
        }
        """;

    /// <summary>A wrapper between the parent and the part — a form, a div — changes nothing: the parent names its parts.</summary>
    [BrowserTheory]
    [MemberData(nameof(WrappableSites))]
    public async Task A_wrapper_between_the_parent_and_the_part_leaves_its_corner_as_it_was(string name)
    {
        var site = Site(name);
        var plain = await Read(site);
        var (page, _) = await OpenStyled(site.Html);
        var m = await page.EvaluateAsync<JsonElement>(Wrapped, new[] { site.Corner, site.Pseudo });
        var want = Math.Max(0, D(m, "outerVar") - D(m, "gapVar"));
        Assert.True(D(m, "gapVar") > 0 && Math.Abs(D(m, "part") - want) <= 0.05 && Math.Abs(D(m, "part") - D(plain, "part")) <= 0.05,
            $"{site}: with a div and a form round it the corner is {D(m, "part")}px (pair {D(m, "outerVar")} − {D(m, "gapVar")}), not the {D(plain, "part")}px it is without.");
    }

    /// <summary>Where two parents name one element, the nearer parent's pair is the one it takes, whichever is later in the stylesheet.</summary>
    [Fact]
    public async Task Where_two_parents_name_one_part_the_nearer_parent_wins()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="menu" style="width:300px"><div class="input-group"><label class="form-check" id="check"><input type="checkbox"> Name</label><input class="form-input" aria-label="x"></div></div>
            <div class="menu" style="width:300px"><label class="form-check" id="plain-check"><input type="checkbox"> Name</label></div>
            <div class="listbox" role="listbox" aria-label="Pick"><div class="form-combo-panel" style="position:static;display:block"><div class="form-combo-option" id="option" role="option">Alex</div></div></div>
            <div class="form-combo-panel" style="position:static;display:block"><div class="listbox" role="listbox" aria-label="Pick"><div class="form-combo-option" id="option2" role="option">Alex</div></div></div>
            """);
        async Task<double> Radius(string id) => await page.EvaluateAsync<double>(
            "id => { const e = document.getElementById(id); e.style.outlineOffset = 'var(--radius-inner)'; return parseFloat(getComputedStyle(e).outlineOffset); }", id);
        // A choice row first in an input group in a menu follows the group (5px control radius less the 1px border), not the menu.
        Assert.Equal(4, await Radius("check"));
        Assert.Equal(1, await Radius("plain-check"));
        // A combo option in a combo panel inside a listbox follows the panel; in a listbox inside a panel it follows the listbox.
        Assert.Equal(1, await Radius("option"));
        Assert.Equal(0, await Radius("option2"));
    }

    /// <summary>The input group names its two ends, not every first or last child inside it.</summary>
    [Fact]
    public async Task A_part_nested_deeper_in_an_input_group_gets_nothing_from_it()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="input-group" style="width:320px"><div class="form-combo"><div class="form-combo-box"><span class="chip" id="deep-first">Alex</span></div></div><span class="input-affix" id="end">.com</span></div>
            """);
        async Task<double> Radius(string id) => await page.EvaluateAsync<double>(
            "id => { const e = document.getElementById(id); e.style.outlineOffset = 'var(--radius-inner)'; return parseFloat(getComputedStyle(e).outlineOffset); }", id);
        Assert.Equal(4, await Radius("end"));
        // First child of its own parent, three levels in: no pair, so the small radius.
        Assert.Equal(3, await Radius("deep-first"));
    }
}
