using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>.btn--pill</c>: an icon one line square stands concentric in the round end, the side with
/// the label takes the room the curve cuts away, and the gap to the label is measured to the
/// letters. Every tier, icon first, last, at both ends or alone, and in both directions; and
/// a button without the modifier is exactly what it was.
/// </summary>
public class PillButtonTests : ScriptTestBase
{
    private const string Img = "data:image/svg+xml;utf8,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'%3E%3Ccircle cx='5' cy='5' r='4' fill='gray'/%3E%3C/svg%3E";
    private const string Svg = "<svg viewBox='0 0 10 10' width='12' height='12'><circle cx='5' cy='5' r='4' fill='currentColor'/></svg>";

    private static string Page(string dir) => $"""
        <div dir="{dir}" style="display:flex;flex-direction:column;align-items:flex-start;gap:12px;padding:16px;width:420px">
          <button class="btn btn--pill" id="first"><i class="ri-check-line"></i><span>Approve</span></button>
          <button class="btn btn--pill" id="last"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
          <button class="btn btn--pill" id="both"><i class="ri-add-line"></i><span>Approve</span><i class="ri-arrow-right-line"></i></button>
          <button class="btn btn--pill" id="text">Approve</button>
          <button class="btn btn--pill btn--icon" id="only" aria-label="Approve"><i class="ri-check-line"></i></button>
          <button class="btn btn--pill btn--sm" id="sm-first"><i class="ri-check-line"></i><span>Approve</span></button>
          <button class="btn btn--pill btn--sm" id="sm-last"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
          <button class="btn btn--pill btn--sm btn--icon" id="sm-only" aria-label="Approve"><i class="ri-check-line"></i></button>
          <button class="btn btn--pill btn--lg" id="lg-first"><i class="ri-check-line"></i><span>Approve</span></button>
          <button class="btn btn--pill btn--lg" id="lg-last"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
          <button class="btn btn--pill btn--lg btn--icon" id="lg-only" aria-label="Approve"><i class="ri-check-line"></i></button>
          <button class="btn btn--pill btn--brand btn--solid" id="brand"><i class="ri-check-line"></i><span>Approve</span></button>
          <button class="btn btn--pill" id="svg-first">{Svg}<span>Approve</span></button>
          <button class="btn btn--pill" id="img-last"><span>Approve</span><img src="{Img}" alt=""></button>
          <button class="btn" id="plain"><i class="ri-check-line"></i><span>Approve</span></button>
          <button class="btn btn--sm" id="sm-plain"><i class="ri-check-line"></i><span>Approve</span></button>
          <button class="btn btn--lg" id="lg-plain"><i class="ri-check-line"></i><span>Approve</span></button>
          <div class="card" style="width:300px"><div class="card-head"><h3>Orders</h3><button class="btn btn--pill" id="head"><i class="ri-check-line"></i><span>Approve</span></button></div></div>
        </div>
        """;

    private static readonly string[] Ids =
        ["first", "last", "both", "only", "sm-first", "sm-last", "sm-only", "lg-first", "lg-last", "lg-only", "brand", "svg-first", "img-last", "plain", "sm-plain", "lg-plain", "head"];

    private const string Measure = """
        id => {
            const b = document.getElementById(id), cs = getComputedStyle(b), rtl = cs.direction === 'rtl';
            const len = (prop) => { const d = document.createElement('div'); d.style.cssText = 'position:absolute;visibility:hidden;height:1px;width:' + prop; b.append(d); const v = d.getBoundingClientRect().width; d.remove(); return v; };
            const r = b.getBoundingClientRect();
            const pos = x => rtl ? r.right - x : x - r.left;
            const span = e => rtl ? [pos(e.right), pos(e.left)] : [pos(e.left), pos(e.right)];
            const isIcon = k => ['I', 'svg', 'IMG'].includes(k.tagName);
            const kids = [...b.children];
            const icons = kids.filter(isIcon).map(k => k.getBoundingClientRect());
            const first = kids[0] || { tagName: '' }, last = kids[kids.length - 1] || { tagName: '' };
            const iconFirst = isIcon(first) && kids.length > 1, iconLast = isIcon(last) && kids.length > 1;
            const label = kids.find(k => !isIcon(k));
            const lr = label ? label.getBoundingClientRect() : (kids.length === 0 ? (() => { const g = document.createRange(); g.selectNodeContents(b); return g.getBoundingClientRect(); })() : null);
            const il = icons[0];
            const bw = parseFloat(cs.borderInlineStartWidth), padS = parseFloat(cs.paddingInlineStart), padE = parseFloat(cs.paddingInlineEnd);
            const leftBound = iconFirst ? span(icons[0])[1] : bw + padS;
            const rightBound = iconLast ? span(icons[icons.length - 1])[0] : r.width - bw - padE;
            return {
                height: r.height, width: r.width, h: len('var(--btn-h)'), hh: len('var(--btn-hh)'), padX: len('var(--btn-px)'), tierPadX: len('var(--btn-pad-x)'),
                lh: parseFloat(cs.lineHeight), fontSize: parseFloat(cs.fontSize), cap: len('1cap'),
                padStart: padS, padEnd: padE, gap: parseFloat(cs.columnGap),
                iconFirst, iconLast,
                iconW: il ? il.width : 0, iconH: il ? il.height : 0,
                insetStart: il ? span(icons[0])[0] : null,
                insetEnd: icons.length ? r.width - span(icons[icons.length - 1])[1] : null,
                insetTop: il ? il.top - r.top : null,
                insetBottom: il ? r.bottom - il.bottom : null,
                labelGapStart: lr && iconFirst ? span(lr)[0] - span(icons[0])[1] : null,
                labelGapEnd: lr && iconLast ? span(icons[icons.length - 1])[0] - span(lr)[1] : null,
                labelCentre: lr ? (span(lr)[0] + span(lr)[1]) / 2 : null,
                freeBefore: lr ? span(lr)[0] - leftBound : null,
                freeAfter: lr ? rightBound - span(lr)[1] : null,
                radius: parseFloat(cs.borderTopLeftRadius),
                iconInside: icons.every(i => i.left >= r.left - 0.5 && i.right <= r.right + 0.5 && i.top >= r.top - 0.5 && i.bottom <= r.bottom + 0.5),
            };
        }
        """;

    private static double D(JsonElement e, string n) => e.GetProperty(n).GetDouble();
    private static bool B(JsonElement e, string n) => e.GetProperty(n).GetBoolean();

    private async Task<Dictionary<string, JsonElement>> Read(string dir)
    {
        var (page, _) = await OpenStyled(Page(dir));
        var all = new Dictionary<string, JsonElement>();
        foreach (var id in Ids) all[id] = await page.EvaluateAsync<JsonElement>(Measure, id);
        return all;
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task The_icon_is_one_line_square_and_concentric_in_the_round_end(string dir)
    {
        if (NoBrowser) return;
        foreach (var (id, m) in (await Read(dir)).Where(p => !p.Key.EndsWith("plain", StringComparison.Ordinal)))
        {
            Assert.True(Math.Abs(D(m, "iconW") - D(m, "lh")) <= 0.5 && Math.Abs(D(m, "iconH") - D(m, "lh")) <= 0.5,
                $"#{id}: the icon is {D(m, "iconW")}×{D(m, "iconH")}px, not one line ({D(m, "lh")}px) square.");
            var block = (D(m, "height") - D(m, "lh")) / 2;
            Assert.True(Math.Abs(D(m, "insetTop") - block) <= 0.5 && Math.Abs(D(m, "insetBottom") - block) <= 0.5,
                $"#{id}: the icon is {D(m, "insetTop")}px from the top and {D(m, "insetBottom")}px from the bottom; the line leaves {block}px.");
            if (B(m, "iconFirst"))
                Assert.True(Math.Abs(D(m, "insetStart") - block) <= 0.5,
                    $"#{id}: the first icon is {D(m, "insetStart")}px from the round end, the block inset is {block}px.");
            if (B(m, "iconLast"))
                Assert.True(Math.Abs(D(m, "insetEnd") - block) <= 0.5,
                    $"#{id}: the last icon is {D(m, "insetEnd")}px from the round end, the block inset is {block}px.");
        }
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task The_side_with_the_label_takes_the_room_the_curve_cuts_away(string dir)
    {
        if (NoBrowser) return;
        foreach (var (id, m) in (await Read(dir)).Where(p => !p.Key.EndsWith("plain", StringComparison.Ordinal)))
        {
            var want = D(m, "padX") + D(m, "hh") / 2 * (1 - Math.PI / 4);
            if (id.EndsWith("only", StringComparison.Ordinal)) continue;
            if (!B(m, "iconFirst")) Assert.True(Math.Abs(D(m, "padStart") - want) <= 0.1, $"#{id}: start padding is {D(m, "padStart")}px, not {want}px.");
            if (!B(m, "iconLast")) Assert.True(Math.Abs(D(m, "padEnd") - want) <= 0.1, $"#{id}: end padding is {D(m, "padEnd")}px, not {want}px.");
        }
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task The_gap_to_the_label_is_measured_to_the_letters(string dir)
    {
        if (NoBrowser) return;
        foreach (var (id, m) in (await Read(dir)).Where(p => !p.Key.EndsWith("plain", StringComparison.Ordinal)))
        {
            if (id.EndsWith("only", StringComparison.Ordinal) || id == "both") continue;
            var py = (D(m, "hh") - D(m, "lh")) / 2 - 1;
            var want = Math.Max(py, D(m, "padX") - (D(m, "lh") - D(m, "cap")) / 2);
            Assert.True(Math.Abs(D(m, "gap") - want) <= 0.1, $"#{id}: the gap is {D(m, "gap")}px, not {want}px (h {D(m, "h")}, lh {D(m, "lh")}, cap {D(m, "cap")}, padX {D(m, "padX")}).");
            var seen = B(m, "iconFirst") ? D(m, "labelGapStart") : D(m, "labelGapEnd");
            Assert.True(Math.Abs(seen - want) <= 0.5, $"#{id}: the label is {seen}px from its icon, not {want}px.");
        }
    }

    [Fact]
    public async Task The_gap_and_the_label_padding_follow_the_type_and_not_the_tier()
    {
        if (NoBrowser) return;
        var all = await Read("ltr");
        foreach (var (a, b, c) in new[] { ("sm-first", "first", "lg-first"), ("sm-last", "last", "lg-last") })
        {
            var gaps = new[] { a, b, c }.Select(id => D(all[id], "gap")).ToArray();
            Assert.True(gaps.Max() - gaps.Min() <= 1.5, $"The gap to the label is {string.Join(" / ", gaps)}px at small, default and large; it should read the same.");
        }
        foreach (var id in new[] { "sm-first", "first", "lg-first" })
        {
            var m = all[id];
            Assert.True(Math.Abs(D(m, "padX") - 1.25 * D(m, "fontSize")) <= 0.05, $"#{id}: the text's inline padding is {D(m, "padX")}px, not 1.25em of {D(m, "fontSize")}px.");
        }
    }

    [Fact]
    public async Task An_icon_only_pill_is_a_circle_with_its_icon_in_the_middle()
    {
        if (NoBrowser) return;
        var all = await Read("ltr");
        foreach (var id in new[] { "only", "sm-only", "lg-only" })
        {
            var m = all[id];
            Assert.True(Math.Abs(D(m, "width") - D(m, "height")) <= 0.5, $"#{id}: {D(m, "width")}×{D(m, "height")}px is not a circle.");
            Assert.True(D(m, "radius") >= D(m, "height") / 2, $"#{id}: its corner, {D(m, "radius")}px, is not round.");
            Assert.True(Math.Abs(D(m, "insetStart") - D(m, "insetTop")) <= 0.5, $"#{id}: the icon is not centred.");
        }
    }

    [Fact]
    public async Task A_default_pill_in_a_card_head_takes_the_height_the_head_gives_it()
    {
        if (NoBrowser) return;
        var all = await Read("ltr");
        var m = all["head"];
        var control = all["sm-first"];
        Assert.True(Math.Abs(D(m, "h") - D(control, "h")) <= LayoutUnit.Tolerance && D(m, "h") < D(all["first"], "h"),
            $"The head's button is {D(m, "h")}px, a small one {D(control, "h")}px and a default one {D(all["first"], "h")}px: a default pill in a head takes the head's height.");
        Assert.True(Math.Abs(D(m, "height") - D(m, "h")) <= 0.5, $"The head's button is {D(m, "height")}px tall, not {D(m, "h")}px.");
        Assert.True(Math.Abs(D(m, "insetStart") - D(m, "insetTop")) <= 0.5, $"The head's icon is {D(m, "insetStart")}px from the end and {D(m, "insetTop")}px from the top.");
    }

    [Theory]
    [InlineData("compact")]
    [InlineData("touch")]
    public async Task A_pill_is_as_tall_as_a_plain_button_of_its_tier_in_every_density(string density)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Page("ltr"));
        await Js.Run(page, "d => document.documentElement.setAttribute('data-density', d)", density);
        foreach (var id in Ids.Where(i => i != "head" && !i.EndsWith("plain", StringComparison.Ordinal)))
        {
            var m = await page.EvaluateAsync<JsonElement>(Measure, id);
            // The same height as a plain button of the tier, which is the tier's unless its own line and padding need more.
            var plain = await page.EvaluateAsync<JsonElement>(Measure, id.StartsWith("sm-", StringComparison.Ordinal) ? "sm-plain" : id.StartsWith("lg-", StringComparison.Ordinal) ? "lg-plain" : "plain");
            if (!id.EndsWith("only", StringComparison.Ordinal))
                Assert.True(Math.Abs(D(m, "height") - D(plain, "height")) <= 0.1, $"{density} #{id}: {D(m, "height")}px tall, a plain button of the tier {D(plain, "height")}px.");
            if (id.EndsWith("only", StringComparison.Ordinal))
                Assert.True(Math.Abs(D(m, "width") - D(m, "height")) <= 0.5, $"{density} #{id}: {D(m, "width")}×{D(m, "height")}px is not a circle.");
            var block = (D(m, "height") - D(m, "lh")) / 2;
            Assert.True(Math.Abs(D(m, "insetTop") - block) <= 0.5 && (!B(m, "iconFirst") || Math.Abs(D(m, "insetStart") - block) <= 0.5),
                $"{density} #{id}: the icon is not concentric.");
        }
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    public async Task A_pill_grows_with_type_that_outgrows_its_tier(int size)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div style="display:flex;flex-direction:column;align-items:flex-start;gap:12px;padding:16px;width:600px;font-size:{size}px">
              <button class="btn btn--pill" id="a" style="font-size:{size}px"><i class="ri-check-line"></i><span>Approve</span></button>
              <button class="btn btn--pill" id="b" style="font-size:{size}px"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
              <button class="btn btn--pill btn--icon" id="c" style="font-size:{size}px" aria-label="Approve"><i class="ri-check-line"></i></button>
              <button class="btn" id="plain" style="font-size:{size}px"><i class="ri-check-line"></i><span>Approve</span></button>
            </div>
            """);
        var reference = await page.EvaluateAsync<JsonElement>(Measure, "plain");
        foreach (var id in new[] { "a", "b", "c" })
        {
            var m = await page.EvaluateAsync<JsonElement>(Measure, id);
            Assert.True(Math.Abs(D(m, "height") - D(reference, "height")) <= 0.1, $"{size}px #{id}: {D(m, "height")}px tall, a plain button of the same type {D(reference, "height")}px.");
            Assert.True(B(m, "iconInside"), $"{size}px #{id}: the icon is outside the button.");
            Assert.True(Math.Abs(D(m, "height") - D(m, "hh")) <= 0.5, $"{size}px #{id}: {D(m, "height")}px tall, not the {D(m, "hh")}px it works its corners from.");
            Assert.True(Math.Abs(D(m, "radius") - D(m, "height") / 2) <= 0.5, $"{size}px #{id}: its corner is {D(m, "radius")}px, not half its height.");
            var block = (D(m, "height") - D(m, "lh")) / 2;
            Assert.True(Math.Abs(D(m, "insetTop") - block) <= 0.5 && Math.Abs(D(m, "insetBottom") - block) <= 0.5, $"{size}px #{id}: the icon is not centred.");
            if (id == "a") Assert.True(Math.Abs(D(m, "insetStart") - block) <= 0.5, $"{size}px #{id}: {D(m, "insetStart")}px from the end, not {block}px.");
            if (id == "b") Assert.True(Math.Abs(D(m, "insetEnd") - block) <= 0.5, $"{size}px #{id}: {D(m, "insetEnd")}px from the end, not {block}px.");
            if (id == "c") Assert.True(Math.Abs(D(m, "width") - D(m, "height")) <= 0.5, $"{size}px #{id}: {D(m, "width")}×{D(m, "height")}px is not a circle.");
        }
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_pill_that_fills_its_row_centres_its_label_in_the_whole_button_and_keeps_its_icon_in_the_end_cap(string dir)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div dir="{dir}" style="display:flex;flex-direction:column;align-items:stretch;gap:12px;padding:16px;width:420px">
              <button class="btn btn--pill btn--fill" id="fill-text">Approve</button>
              <button class="btn btn--pill btn--fill" id="fill-first"><i class="ri-check-line"></i><span>Approve</span></button>
              <button class="btn btn--pill btn--fill" id="fill-last"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
              <button class="btn btn--pill btn--fill" id="fill-both"><i class="ri-add-line"></i><span>Approve</span><i class="ri-arrow-right-line"></i></button>
              <button class="btn btn--pill btn--fill btn--lg" id="fill-lg"><i class="ri-check-line"></i><span>Approve</span></button>
              <button class="btn btn--pill btn--fill" id="narrow-first" style="width:150px"><i class="ri-check-line"></i><span>Approve now</span></button>
            </div>
            """);
        var centres = new List<double>();
        foreach (var id in new[] { "fill-text", "fill-first", "fill-last", "fill-both", "fill-lg" })
        {
            var m = await page.EvaluateAsync<JsonElement>(Measure, id);
            var block = (D(m, "height") - D(m, "lh")) / 2;
            if (B(m, "iconFirst")) Assert.True(Math.Abs(D(m, "insetStart") - block) <= 0.5, $"#{id}: the first icon is {D(m, "insetStart")}px from the end, not {block}px.");
            if (B(m, "iconLast")) Assert.True(Math.Abs(D(m, "insetEnd") - block) <= 0.5, $"#{id}: the last icon is {D(m, "insetEnd")}px from the end, not {block}px.");
            Assert.True(Math.Abs(D(m, "labelCentre") - D(m, "width") / 2) <= 0.6, $"#{id}: the label is centred {D(m, "labelCentre")}px in a button {D(m, "width")}px wide.");
            centres.Add(D(m, "labelCentre"));
        }
        Assert.True(centres.Max() - centres.Min() <= 1, $"The labels of stacked pills are centred at {string.Join(", ", centres)}px: they do not line up.");

        // Too narrow to centre: the label comes no nearer its icon than the gap, and does not run over it.
        var n = await page.EvaluateAsync<JsonElement>(Measure, "narrow-first");
        Assert.True(D(n, "freeBefore") >= D(n, "gap") - 0.5, $"#narrow-first: the label is {D(n, "freeBefore")}px from its icon, under the gap of {D(n, "gap")}px.");
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_pill_that_fills_its_row_keeps_the_gap_to_a_count_or_a_second_label(string dir)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div dir="{dir}" style="display:flex;flex-direction:column;align-items:stretch;gap:12px;padding:16px;width:420px">
              <button class="btn btn--pill btn--fill" id="plain-count"><span>Inbox</span><span class="count">3</span></button>
              <button class="btn btn--pill btn--fill" id="icon-count"><i class="ri-mail-line"></i><span>Inbox</span><span class="count">3</span></button>
              <button class="btn btn--pill btn--fill" id="icon-last-count"><span>Inbox</span><span class="count">3</span><i class="ri-arrow-right-line"></i></button>
              <button class="btn btn--pill" id="natural-count" style="align-self:flex-start"><span>Inbox</span><span class="count">3</span></button>
            </div>
            """);
        foreach (var id in new[] { "plain-count", "icon-count", "icon-last-count", "natural-count" })
        {
            var r = await page.EvaluateAsync<JsonElement>("""
                id => {
                    const b = document.getElementById(id), rtl = getComputedStyle(b).direction === 'rtl';
                    const [a, c] = [...b.querySelectorAll(':scope > span')].map(e => e.getBoundingClientRect());
                    return { distance: rtl ? a.left - c.right : c.left - a.right, gap: parseFloat(getComputedStyle(b).getPropertyValue('--btn-pill-gap')) || 0 };
                }
                """, id);
            var want = await page.EvaluateAsync<double>("""
                id => { const b = document.getElementById(id); const d = document.createElement('div'); d.style.cssText = 'position:absolute;visibility:hidden;width:var(--btn-pill-gap)'; b.append(d); const w = d.getBoundingClientRect().width; d.remove(); return w; }
                """, id);
            Assert.True(Math.Abs(D(r, "distance") - want) <= 0.5, $"#{id}: the label is {D(r, "distance")}px from the count, not the gap of {want}px.");
        }
    }

    [Fact]
    public async Task A_pill_narrower_than_its_content_overflows_at_its_end_with_the_icon_inside_the_border()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div style="display:flex;flex-direction:column;align-items:flex-start;gap:12px;padding:16px;width:300px">
              <button class="btn btn--pill btn--fill" id="fill" style="width:70px"><i class="ri-check-line"></i><span>Approve</span></button>
              <button class="btn btn--pill" id="plain" style="width:70px"><i class="ri-check-line"></i><span>Approve</span></button>
              <button class="btn btn--pill btn--fill" id="last" style="width:70px"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
            </div>
            """);
        foreach (var id in new[] { "fill", "plain" })
        {
            var m = await page.EvaluateAsync<JsonElement>(Measure, id);
            Assert.True(B(m, "iconInside"), $"#{id}: the icon is outside the button (first icon {D(m, "insetStart")}px from the end).");
            var block = (D(m, "height") - D(m, "lh")) / 2;
            Assert.True(Math.Abs(D(m, "insetStart") - block) <= 0.5, $"#{id}: the icon is {D(m, "insetStart")}px from the end, not {block}px.");
        }
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_pill_with_a_minimum_width_keeps_its_icon_in_the_end_cap_and_centres_its_label_between_its_icons(string dir)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div dir="{dir}" style="display:flex;flex-direction:column;align-items:flex-start;gap:12px;padding:16px;width:420px">
              <button class="btn btn--pill" id="min-first" style="min-width:300px"><i class="ri-check-line"></i><span>Approve</span></button>
              <button class="btn btn--pill btn--lg" id="min-last" style="min-width:300px"><span>Approve</span><i class="ri-arrow-right-line"></i></button>
            </div>
            """);
        foreach (var id in new[] { "min-first", "min-last" })
        {
            var m = await page.EvaluateAsync<JsonElement>(Measure, id);
            var block = (D(m, "height") - D(m, "lh")) / 2;
            if (B(m, "iconFirst")) Assert.True(Math.Abs(D(m, "insetStart") - block) <= 0.5, $"#{id}: the first icon is {D(m, "insetStart")}px from the end, not {block}px.");
            if (B(m, "iconLast")) Assert.True(Math.Abs(D(m, "insetEnd") - block) <= 0.5, $"#{id}: the last icon is {D(m, "insetEnd")}px from the end, not {block}px.");
            var before = D(m, "freeBefore") - (B(m, "iconFirst") ? D(m, "gap") : 0);
            var after = D(m, "freeAfter") - (B(m, "iconLast") ? D(m, "gap") : 0);
            Assert.True(Math.Abs(before - after) <= 0.5, $"#{id}: the label has {before}px of spare room before it and {after}px after it.");
        }
    }

    [Fact]
    public async Task A_pill_whose_label_wraps_keeps_the_radius_of_one_line_and_its_icon_in_the_first_line()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div style="padding:16px;width:260px">
              <button class="btn btn--pill btn--wrap" id="w" style="width:220px"><i class="ri-user-line"></i><span>Shared mailbox for the regional fulfilment team</span></button>
              <button class="btn btn--pill" id="one"><i class="ri-user-line"></i><span>Shared mailbox</span></button>
            </div>
            """);
        var w = await page.EvaluateAsync<JsonElement>(Measure, "w");
        var one = await page.EvaluateAsync<JsonElement>(Measure, "one");
        Assert.True(D(w, "height") > D(one, "height") + 10, $"The label did not wrap: {D(w, "height")}px.");
        Assert.True(Math.Abs(D(w, "radius") - D(one, "height") / 2) <= 0.5, $"A wrapped pill is rounded {D(w, "radius")}px, not the single line's {D(one, "height") / 2}px.");
        var block = (D(one, "height") - D(one, "lh")) / 2;
        Assert.True(Math.Abs(D(w, "insetTop") - block) <= 0.5 && Math.Abs(D(w, "insetStart") - block) <= 0.5,
            $"The wrapped pill's icon is {D(w, "insetTop")}px from the top and {D(w, "insetStart")}px from the end, not {block}px.");
    }

    [Fact]
    public async Task A_button_without_the_modifier_keeps_its_box()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div style="display:flex;flex-direction:column;align-items:flex-start;gap:12px;padding:16px">
              <button class="btn" id="text">Save</button>
              <button class="btn" id="first"><i class="ri-save-line"></i><span>Save</span></button>
              <button class="btn" id="last"><span>Save</span><i class="ri-arrow-right-line"></i></button>
              <button class="btn btn--sm" id="sm"><i class="ri-save-line"></i><span>Save</span></button>
              <button class="btn btn--lg" id="lg"><span>Save</span><i class="ri-arrow-right-line"></i></button>
              <button class="btn btn--icon" id="only" aria-label="Save"><i class="ri-save-line"></i></button>
            </div>
            """);
        var rows = new (string Id, double Height, double PadStart, double PadEnd, double Width)[]
        {
            ("text", 36, 16, 16, -1), ("first", 36, 12, 16, -1), ("last", 36, 16, 12, -1),
            ("sm", 28, 6, 10, -1), ("lg", 44, 24, 20, -1), ("only", 36, 0, 0, 36),
        };
        foreach (var (id, height, start, end, width) in rows)
        {
            var m = await page.EvaluateAsync<JsonElement>(Measure, id);
            Assert.True(Math.Abs(D(m, "height") - height) <= LayoutUnit.Tolerance, $"#{id}: {D(m, "height")}px tall, not {height}px.");
            Assert.True(Math.Abs(D(m, "padStart") - start) <= 0.01 && Math.Abs(D(m, "padEnd") - end) <= 0.01,
                $"#{id}: padding {D(m, "padStart")}/{D(m, "padEnd")}px, not {start}/{end}px.");
            Assert.True(Math.Abs(D(m, "gap") - 8) <= 0.01, $"#{id}: gap {D(m, "gap")}px, not 8px.");
            Assert.True(Math.Abs(D(m, "radius") - 5) <= 0.01, $"#{id}: corner {D(m, "radius")}px, not 5px.");
            if (width > 0) Assert.True(Math.Abs(D(m, "width") - width) <= LayoutUnit.Tolerance, $"#{id}: {D(m, "width")}px wide, not {width}px.");
            Assert.True(Math.Abs(D(m, "iconW")) <= LayoutUnit.Tolerance || (Math.Abs(D(m, "iconW") - D(m, "iconH")) <= LayoutUnit.Tolerance && D(m, "iconW") < D(m, "lh")),
                $"#{id}: the icon box is {D(m, "iconW")}×{D(m, "iconH")}px.");
        }
    }
}
