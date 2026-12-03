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
          <div class="card" style="width:300px"><div class="card-head"><h3>Orders</h3><button class="btn btn--pill btn--sm" id="head"><i class="ri-check-line"></i><span>Approve</span></button></div></div>
        </div>
        """;

    private static readonly string[] Ids =
        ["first", "last", "both", "only", "sm-first", "sm-last", "sm-only", "lg-first", "lg-last", "lg-only", "brand", "head"];

    private const string Measure = """
        id => {
            const b = document.getElementById(id), cs = getComputedStyle(b), rtl = getComputedStyle(b).direction === 'rtl';
            const len = (prop) => { const d = document.createElement('div'); d.style.cssText = 'position:absolute;visibility:hidden;height:1px;width:' + prop; b.append(d); const v = d.getBoundingClientRect().width; d.remove(); return v; };
            const r = b.getBoundingClientRect();
            const icons = [...b.querySelectorAll(':scope > i')].map(i => i.getBoundingClientRect());
            const start = e => rtl ? r.right - e.right : e.left - r.left;
            const end = e => rtl ? e.left - r.left : r.right - e.right;
            const kids = [...b.children];
            const first = kids[0] || { tagName: '' }, last = kids[kids.length - 1] || { tagName: '' };
            const label = kids.find(k => k.tagName === 'SPAN');
            const lr = label ? label.getBoundingClientRect() : null;
            const il = icons[0];
            return {
                height: r.height, width: r.width, h: len('var(--btn-h)'), padX: len('var(--btn-px)'), tierPadX: len('var(--btn-pad-x)'),
                lh: parseFloat(cs.lineHeight), fontSize: parseFloat(cs.fontSize), cap: len('1cap'),
                padStart: parseFloat(cs.paddingInlineStart), padEnd: parseFloat(cs.paddingInlineEnd),
                gap: parseFloat(cs.columnGap),
                iconFirst: first.tagName === 'I', iconLast: last.tagName === 'I' && kids.length > 1,
                iconW: il ? il.width : 0, iconH: il ? il.height : 0,
                insetStart: il ? start(icons[0]) : null,
                insetEnd: icons.length ? end(icons[icons.length - 1]) : null,
                insetTop: il ? il.top - r.top : null,
                insetBottom: il ? r.bottom - il.bottom : null,
                labelGapStart: lr && icons.length ? (rtl ? icons[0].left - lr.right : lr.left - icons[0].right) : null,
                labelGapEnd: lr && icons.length ? (rtl ? lr.left - icons[icons.length - 1].right : icons[icons.length - 1].left - lr.right) : null,
                radius: parseFloat(cs.borderTopLeftRadius),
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
        foreach (var (id, m) in await Read(dir))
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
        foreach (var (id, m) in await Read(dir))
        {
            var want = D(m, "padX") + D(m, "h") / 2 * (1 - Math.PI / 4);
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
        foreach (var (id, m) in await Read(dir))
        {
            if (id.EndsWith("only", StringComparison.Ordinal) || id == "both") continue;
            var py = (D(m, "h") - D(m, "lh")) / 2 - 1;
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
    public async Task A_pill_in_a_card_head_follows_the_height_the_head_gives_it()
    {
        if (NoBrowser) return;
        var m = (await Read("ltr"))["head"];
        var sm = (await Read("ltr"))["sm-first"];
        Assert.True(Math.Abs(D(m, "h") - D(sm, "h")) <= 0.01, $"The head's button is {D(m, "h")}px, a small one {D(sm, "h")}px.");
        Assert.True(Math.Abs(D(m, "height") - D(m, "h")) <= 0.5, $"The head's button is {D(m, "height")}px tall, not {D(m, "h")}px.");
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
            Assert.True(Math.Abs(D(m, "height") - height) <= 0.01, $"#{id}: {D(m, "height")}px tall, not {height}px.");
            Assert.True(Math.Abs(D(m, "padStart") - start) <= 0.01 && Math.Abs(D(m, "padEnd") - end) <= 0.01,
                $"#{id}: padding {D(m, "padStart")}/{D(m, "padEnd")}px, not {start}/{end}px.");
            Assert.True(Math.Abs(D(m, "gap") - 8) <= 0.01, $"#{id}: gap {D(m, "gap")}px, not 8px.");
            Assert.True(Math.Abs(D(m, "radius") - 5) <= 0.01, $"#{id}: corner {D(m, "radius")}px, not 5px.");
            if (width > 0) Assert.True(Math.Abs(D(m, "width") - width) <= 0.01, $"#{id}: {D(m, "width")}px wide, not {width}px.");
            Assert.True(D(m, "iconW") == 0 || Math.Abs(D(m, "iconW") - D(m, "iconH")) <= 0.01 && D(m, "iconW") < D(m, "lh"),
                $"#{id}: the icon box is {D(m, "iconW")}×{D(m, "iconH")}px.");
        }
    }
}
