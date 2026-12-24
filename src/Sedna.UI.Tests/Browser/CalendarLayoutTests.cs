using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The calendar's geometry is all custom properties and grid lines the app writes, so what
/// has to be proved is that they land where they say: a pill over exactly its days, a
/// continuing pill flush with the week's edge, "+N more" below the lanes, and a block at its
/// hour and in its lane.
/// </summary>
public class CalendarLayoutTests : ScriptTestBase
{
    private static string Days(int count, string extra = "") =>
        string.Concat(Enumerable.Range(1, count).Select(i => $"""<div class="cal-day"{extra}><span class="cal-day-num">{i}</span></div>"""));

    [BrowserFact]
    public async Task A_pill_covers_exactly_its_days_and_more_sits_below_the_lanes()
    {
        var (page, _) = await OpenStyled($"""
            <div class="cal-month" style="--cal-lanes: 2; width: 700px">
              <div class="cal-row" id="row">
                {Days(7)}
                <div class="cal-row-events">
                  <a class="cal-event" id="span" href="#" style="grid-column: 2 / span 3; grid-row: 1">Stocktake</a>
                  <a class="cal-event cal-event--continues-end" id="cont" href="#" style="grid-column: 6 / span 2; grid-row: 2">Rehearsal</a>
                  <span class="cal-more" id="more" style="grid-column: 1">+3 more</span>
                </div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const days = [...document.querySelectorAll('#row .cal-day')].map(d => d.getBoundingClientRect());
                const r = id => document.getElementById(id).getBoundingClientRect();
                const row = document.getElementById('row').getBoundingClientRect();
                return [r('span').left - days[1].left, days[3].right - r('span').right,
                        row.right - r('cont').right,
                        r('more').top - r('cont').bottom,
                        days[0].bottom - r('more').bottom];
            }
            """);

        // Inset by its margin on both ends, and no further: it covers days 2–4.
        Assert.InRange(m[0], 0, 6);
        Assert.InRange(m[1], 0, 6);
        // The continuing edge has no margin: flush with the week's edge.
        Assert.Equal(0, m[2], 1.0);
        // "+3 more" is in the row after the last lane, and still inside the day.
        Assert.True(m[3] >= 0, $"+N more overlaps the last lane by {-m[3]}px.");
        Assert.True(m[4] >= 0, $"+N more hangs {-m[4]}px out of the day.");
    }

    [BrowserFact]
    public async Task A_block_sits_at_its_hour_and_side_by_side_in_its_lane()
    {
        var (page, _) = await OpenStyled("""
            <div class="cal-week" style="--cal-days: 1; --cal-hours: 8; --cal-hour-height: 40px; width: 400px">
              <div class="cal-week-body">
                <div class="cal-hours"></div>
                <div class="cal-day-col" id="col">
                  <div class="cal-block" id="a" style="--cal-start: 2.5; --cal-span: 1.5; --cal-lane: 0; --cal-lanes: 2">A</div>
                  <div class="cal-block" id="b" style="--cal-start: 3; --cal-span: 1; --cal-lane: 1; --cal-lanes: 2">B</div>
                  <div class="cal-now" id="now" style="--cal-at: 1.25"></div>
                </div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const col = document.getElementById('col').getBoundingClientRect();
                const r = id => document.getElementById(id).getBoundingClientRect();
                return [r('a').top - col.top, r('a').height, r('b').top - col.top,
                        r('b').left - col.left, col.width, r('a').right <= r('b').left ? 1 : 0,
                        r('now').top - col.top, col.height];
            }
            """);

        Assert.Equal(100, m[0], 1.0);            // 2.5 h × 40 px
        Assert.InRange(m[1], 56, 60);          // 1.5 h, less the gap between blocks
        Assert.Equal(120, m[2], 1.0);
        Assert.Equal(m[4] / 2, m[3], 1.0);       // lane 1 of 2 starts half way
        Assert.Equal(1, m[5]);                 // and the two do not overlap
        Assert.Equal(50, m[6], 1.0);             // the now line at 1.25 h
        Assert.Equal(320, m[7], 1.0);            // 8 hours of axis
    }

    [BrowserFact]
    public async Task A_range_is_solid_at_its_ends_and_a_band_between()
    {
        var (page, _) = await OpenStyled("""
            <div class="cal-month cal-month--mini" style="width: 280px">
              <div class="cal-row">
                <button class="cal-day cal-day--range-start" id="s" type="button" aria-label="Monday 21 September 2026" aria-pressed="true">21</button>
                <button class="cal-day cal-day--in-range" id="i" type="button" aria-label="Tuesday 22 September 2026" aria-pressed="true">22</button>
                <button class="cal-day cal-day--range-end" id="e" type="button" aria-label="Wednesday 23 September 2026" aria-pressed="true">23</button>
                <button class="cal-day" id="n" type="button" aria-label="Thursday 24 September 2026" aria-pressed="false">24</button>
                <button class="cal-day" id="d" type="button" aria-label="Friday 25 September 2026" disabled>25</button>
                <span class="cal-day"></span><span class="cal-day"></span>
              </div>
            </div>
            """);

        var s = await page.EvaluateAsync<string[]>("""
            () => ['s', 'i', 'e', 'n'].map(id => getComputedStyle(document.getElementById(id)).backgroundColor)
                .concat([getComputedStyle(document.getElementById('i')).borderTopLeftRadius,
                         getComputedStyle(document.getElementById('d')).textDecorationLine,
                         String(document.getElementById('s').getBoundingClientRect().width === document.getElementById('s').getBoundingClientRect().height)])
            """);

        Assert.Equal(s[0], s[2]);                  // both ends are the same solid
        Assert.NotEqual(s[0], s[1]);               // the band is a different, lighter fill
        Assert.Equal(0, await ColourReader.Alpha(page, s[3]));    // an unchosen day has none
        Assert.Equal("0px", s[4]);                 // the band runs edge to edge
        Assert.Equal("line-through", s[5]);        // an unavailable day is struck, not only faded
        Assert.Equal("True", s[6], ignoreCase: true); // square days
    }

    [BrowserTheory]
    [InlineData("", 1)]
    [InlineData("", 1.5)]
    [InlineData("", 0.5)]
    [InlineData("cal-event--outline", 1)]
    [InlineData("cal-event--tentative", 2)]
    public async Task A_block_shows_whole_lines_and_never_half_of_one(string variant, double span)
    {
        // The 14:00 block that overflowed on the catalogue: a time and a title that wraps,
        // in a block too short for all of it.
        var (page, _) = await OpenStyled($$"""
            <div class="cal-week" style="--cal-days: 1; --cal-hours: 4; --cal-hour-height: 40px; width: 180px">
              <div class="cal-week-body">
                <div class="cal-hours"></div>
                <div class="cal-day-col">
                  <a class="cal-block cal-event--go {{variant}}" id="b" href="#" style="--cal-start: 0; --cal-span: {{span.ToString(System.Globalization.CultureInfo.InvariantCulture)}}"><span class="cal-event-time">14:00</span> Dispatch ORD-4209 to the north hub, with the carrier, the dock and the driver named in a title far too long for any block</a>
                </div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const b = document.getElementById('b');
                const s = getComputedStyle(b);
                const box = b.getBoundingClientRect();
                // What shows is the content box, and every line box is one line-height tall
                // from its top: so whole lines show exactly when that height is a multiple.
                const clipTop = box.top + parseFloat(s.borderTopWidth) + parseFloat(s.paddingTop);
                const clipBottom = box.bottom - parseFloat(s.borderBottomWidth) - parseFloat(s.paddingBottom);
                const lines = (clipBottom - clipTop) / parseFloat(s.lineHeight);
                return [Math.abs(lines - Math.round(lines)), Math.round(lines), clipBottom - box.bottom,
                        (a => Math.abs(parseFloat(a.height) - parseFloat(s.paddingBottom)) < 0.5 && a.backgroundColor === s.backgroundColor && a.backgroundImage === s.backgroundImage)(getComputedStyle(b, '::after')) ? 1 : 0,
                        b.scrollHeight > b.clientHeight ? 1 : 0];
            }
            """);

        Assert.True(m[0] < 0.05, $"The block's edge cuts a line {m[0]:0.00} of the way through.");
        Assert.True(m[1] >= 1, "The block shows no line at all.");
        Assert.True(m[2] <= 0, "The clip edge is outside the block.");
        Assert.Equal(1, m[3]);                 // the padding below the last line is covered in the block's own background
        Assert.Equal(1, m[4]);                 // and the fixture does overflow, or this proves nothing
    }

    [BrowserFact]
    public async Task Week_numbers_take_a_column_of_their_own_and_the_lanes_stay_over_the_days()
    {
        var (page, _) = await OpenStyled($"""
            <div class="cal-month cal-month--weeknums" style="--cal-lanes: 2; width: 740px">
              <div class="cal-weekdays" id="head"><span class="cal-weekday"></span>{string.Concat(Enumerable.Range(1, 7).Select(i => $"<span class=\"cal-weekday\">D{i}</span>"))}</div>
              <div class="cal-row" id="row">
                <span class="cal-weeknum" id="wk">38</span>
                {Days(7)}
                <div class="cal-row-events">
                  <a class="cal-event" id="first" href="#" style="grid-column: 1; grid-row: 1">Stand-up</a>
                  <a class="cal-event" id="last" href="#" style="grid-column: 7; grid-row: 1">Rota</a>
                </div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const days = [...document.querySelectorAll('#row .cal-day')].map(d => d.getBoundingClientRect());
                const heads = [...document.querySelectorAll('#head .cal-weekday')].map(d => d.getBoundingClientRect());
                const r = id => document.getElementById(id).getBoundingClientRect();
                return [r('wk').width, days[0].left - r('wk').right,
                        r('first').left - days[0].left, days[6].right - r('last').right,
                        heads[1].left - days[0].left, days[0].width - days[6].width];
            }
            """);

        Assert.Equal(40, m[0], 1.0);      // --cal-weeknum-width
        Assert.Equal(0, m[1], 1.0);       // the days start where it ends
        Assert.InRange(m[2], 0, 6);       // column 1 is the first day, not the week number
        Assert.InRange(m[3], 0, 6);
        Assert.Equal(0, m[4], 1.0);       // the heading still sits over its day
        Assert.Equal(0, m[5], 1.0);
    }

    [BrowserFact]
    public async Task A_growing_row_is_as_tall_as_its_last_lane_and_keeps_its_days_in_place()
    {
        string Lanes(int n) => string.Concat(Enumerable.Range(1, n).Select(i =>
            $"""<a class="cal-event" href="#" style="grid-column: 3; grid-row: {i}">Event {i}</a>"""));

        var (page, _) = await OpenStyled($"""
            <div class="cal-month cal-month--grow cal-month--weeknums" style="--cal-lanes: 1; width: 740px">
              <div class="cal-row" id="busy">
                <span class="cal-weeknum">38</span>
                {Days(7)}
                <div class="cal-row-events">{Lanes(6)}<a class="cal-event" id="span" href="#" style="grid-column: 2 / span 3; grid-row: 7">Inspection</a></div>
              </div>
              <div class="cal-row" id="quiet">
                <span class="cal-weeknum">39</span>
                {Days(7)}
                <div class="cal-row-events"></div>
              </div>
            </div>
            <div class="cal-month" style="--cal-lanes: 1; width: 740px">
              <div class="cal-row" id="fixed">
                {Days(7)}
                <div class="cal-row-events">{Lanes(6)}</div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = el => el.getBoundingClientRect();
                const busy = document.getElementById('busy'), quiet = document.getElementById('quiet');
                const bd = [...busy.querySelectorAll('.cal-day')].map(r), qd = [...quiet.querySelectorAll('.cal-day')].map(r);
                const last = r(busy.querySelector('.cal-row-events').lastElementChild);
                const aligned = bd.every((d, i) => Math.abs(d.left - qd[i].left) < 1 && Math.abs(d.top - bd[0].top) < 1) ? 1 : 0;
                return [r(busy).bottom - last.bottom, r(busy).height, r(quiet).height,
                        r(document.getElementById('fixed')).height, aligned, bd[6].height - r(busy).height,
                        r(document.getElementById('span')).left - bd[1].left];
            }
            """);

        Assert.InRange(m[0], 0, 12);                          // the last lane is inside the row, near its foot
        Assert.True(m[1] > 7 * 20, $"The busy row is {m[1]}px, too short for seven lanes.");
        Assert.True(m[2] < m[1], "A quiet row grew as well.");
        Assert.True(m[3] < m[1], "The fixed-row month grew with its lanes.");
        Assert.Equal(1, m[4]);                                // days in their columns, in one row
        Assert.Equal(0, m[5], 1.0);                           // and as tall as the row
        Assert.InRange(m[6], 0, 6);                           // a span still starts on its day
    }

    [BrowserFact]
    public async Task A_busy_day_gets_the_width_and_its_heading_follows()
    {
        string Heads(string lanes) => string.Concat(Enumerable.Range(0, 7).Select(i =>
            $"""<span class="cal-weekday" style="--cal-lanes: {(i == 1 ? lanes : "1")}">D{i}</span>"""));
        string Cols(string lanes) => string.Concat(Enumerable.Range(0, 7).Select(i =>
            $"""<div class="cal-day-col" style="--cal-lanes: {(i == 1 ? lanes : "1")}"></div>"""));
        string Week(string id, string modifier, string style) => $"""
            <div class="cal-week {modifier}" id="{id}" style="--cal-hours: 2; {style}">
              <div class="cal-week-head"><span></span>{Heads("3")}</div>
              <div class="cal-week-body" style="overflow: hidden"><div class="cal-hours"></div>{Cols("3")}</div>
            </div>
            """;

        var (page, _) = await OpenStyled(
            Week("weighted", "cal-week--by-lanes", "--cal-day-min: 0px; width: 506px")
            + Week("floored", "cal-week--by-lanes", "--cal-day-min: 60px; width: 506px")
            + Week("even", "", "width: 506px")
            + $"""<div style="width: 300px">{Week("narrow", "cal-week--by-lanes", "--cal-day-min: 60px")}</div>""");

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const widths = id => [...document.querySelectorAll(`#${id} .cal-day-col`)].map(c => c.getBoundingClientRect().width);
                const offset = id => {
                    const h = [...document.querySelectorAll(`#${id} .cal-week-head .cal-weekday`)].map(e => e.getBoundingClientRect());
                    const c = [...document.querySelectorAll(`#${id} .cal-day-col`)].map(e => e.getBoundingClientRect());
                    return Math.max(...h.map((r, i) => Math.abs(r.left - c[i].left) + Math.abs(r.width - c[i].width)));
                };
                const w = widths('weighted'), f = widths('floored'), e = widths('even'), n = widths('narrow');
                const col = document.querySelector('#weighted .cal-day-col'), cs = getComputedStyle(col);
                const base = col.offsetWidth - col.clientWidth + parseFloat(cs.paddingLeft) + parseFloat(cs.paddingRight);
                return [(w[1] - base) / (w[0] - base), offset('weighted'), Math.max(...e) - Math.min(...e), Math.min(...f), Math.min(...n),
                        document.getElementById('narrow').scrollWidth];
            }
            """);

        Assert.Equal(3, m[0], 0.05);            // three lanes, three times the width
        Assert.True(m[1] < 1, $"A heading is {m[1]}px off its column.");
        Assert.True(m[2] < 1, "Without the modifier the days are no longer even.");
        Assert.True(m[3] >= 59.5, $"A day is {m[3]}px, under --cal-day-min.");
        Assert.True(m[4] >= 59.5, $"A day in a narrow scroller is {m[4]}px, under --cal-day-min.");
        Assert.True(m[5] >= 56 + 7 * 60 - 1, "The week shrank below its days' minimum instead of scrolling.");
    }

    private static string PhoneWeek(string width) => $"""
        <div class="cal-week" id="week" role="group" aria-label="Week" style="--cal-hours: 20; --cal-week-max-height: 300px; width: {width}">
          <div class="cal-week-head" id="head"><span></span>{string.Concat(Enumerable.Range(14, 7).Select(d => $"<span class=\"cal-weekday\">Thu {d}</span>"))}</div>
          <div class="cal-week-body"><div class="cal-hours" id="hours"><span class="cal-hour">07:00</span></div>
            {string.Concat(Enumerable.Range(0, 7).Select(d => $"<div class=\"cal-day-col\"><a class=\"cal-block\" href=\"#\" style=\"--cal-start: {d * 2}; --cal-span: 1.5\"><span class=\"cal-event-time\">09:30</span> <span>Stocktake</span></a><a class=\"cal-block\" href=\"#\" style=\"--cal-start: {d * 2 + 4}; --cal-span: 1\">Audit</a></div>"))}
          </div>
        </div>
        """;

    [BrowserFact]
    public async Task A_narrow_week_scrolls_in_its_own_frame_and_keeps_its_hours_its_heading_and_whole_words()
    {
        var (page, errors) = await OpenStyled(PhoneWeek("320px"));
        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const w = document.getElementById('week'), r = e => e.getBoundingClientRect();
                const lines = e => { const g = document.createRange(); g.selectNodeContents(e); return new Set([...g.getClientRects()].map(b => Math.round(b.top))).size; };
                const words = Math.max(...[...document.querySelectorAll('.cal-weekday, .cal-event-time')].map(lines));
                const day = Math.min(...[...document.querySelectorAll('.cal-day-col')].map(c => r(c).width));
                w.scrollLeft = 200; w.scrollTop = 150;
                return [words, day, w.scrollLeft, w.scrollTop, r(document.getElementById('hours')).left - r(w).left, r(document.getElementById('head')).top - r(w).top, r(w).width];
            }
            """);
        Assert.Equal(1, m[0]);
        Assert.True(m[1] >= 79.5, $"A day is {m[1]}px.");
        Assert.Equal(200, m[2], 1.0);
        Assert.Equal(150, m[3], 1.0);
        Assert.InRange(m[4], 0, 1.5);
        Assert.InRange(m[5], 0, 1.5);
        Assert.Equal(320, m[6], 1.0);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task What_the_keyboard_reaches_in_a_week_stands_clear_of_the_hours_and_the_heading()
    {
        var (page, _) = await OpenStyled(PhoneWeek("320px"));
        await Js.Frames(page, 3);
        var under = new List<string>();
        foreach (var key in Enumerable.Repeat("Tab", 14).Concat(Enumerable.Repeat("Shift+Tab", 13)))
        {
            await page.Keyboard.PressAsync(key.Replace("Tab", Keys.Tab, StringComparison.Ordinal));
            await Js.Frames(page, 3);
            var gap = await page.EvaluateAsync<double[]>("""
                () => { const e = document.activeElement.getBoundingClientRect(), r = id => document.getElementById(id).getBoundingClientRect(); return [e.left - r('hours').right, e.top - r('head').bottom]; }
                """);
            if (gap[0] < -1.5 || gap[1] < -1.5) under.Add($"{key}: {gap[0]:0.#}, {gap[1]:0.#}");
        }
        Assert.True(under.Count == 0, string.Join("; ", under));
    }

    [BrowserFact]
    public async Task The_now_line_runs_behind_an_event_and_its_dot_in_front()
    {
        var (page, _) = await OpenStyled("""
            <style>.cal-now { pointer-events: auto !important; }</style>
            <div class="cal-week" style="--cal-days: 1; --cal-hours: 4; width: 300px"><div class="cal-week-body"><div class="cal-hours"></div>
              <div class="cal-day-col"><a class="cal-block" id="block" href="#" style="--cal-start: 1; --cal-span: 2">Stocktake</a><div class="cal-now" id="now" style="--cal-at: 2"></div></div></div></div>
            """);
        var hits = await page.EvaluateAsync<string[]>("""
            () => { const n = document.getElementById('now').getBoundingClientRect(), at = x => document.elementFromPoint(x, n.top + 1).id; return [at(n.left + 60), at(n.left + 1)]; }
            """);
        Assert.Equal(["block", "now"], hits);
    }

    [BrowserFact]
    public async Task A_pill_too_narrow_for_its_time_and_its_title_keeps_the_title_and_says_the_time()
    {
        var (page, _) = await OpenStyled($"""
            <div class="cal-month" style="width: 340px"><div class="cal-row">{Days(7)}<div class="cal-row-events">
              <a class="cal-event" id="narrow" href="#" style="grid-column: 1; grid-row: 1"><span class="cal-event-time">09:00</span> <span>Carrier review</span></a>
              <a class="cal-event" id="wide" href="#" style="grid-column: 3 / span 3; grid-row: 1"><span class="cal-event-time">09:00</span> <span>Carrier review of the whole region</span></a>
            </div></div></div>
            """);
        var m = await page.EvaluateAsync<double[]>("""
            () => ['narrow', 'wide'].flatMap(id => { const [t, s] = document.getElementById(id).children; return [t.getBoundingClientRect().width, s.scrollWidth > s.clientWidth && getComputedStyle(s).textOverflow === 'ellipsis' ? 1 : 0]; })
            """);
        Assert.True(m[0] <= 1);
        Assert.Equal(1, m[1]);
        Assert.True(m[2] > 20);
        Assert.Equal(1, m[3]);
        await Microsoft.Playwright.Assertions.Expect(page.Locator("#narrow")).ToHaveAccessibleNameAsync("09:00 Carrier review");
    }

    public static IEnumerable<object[]> FillsAndHues()
    {
        foreach (var variant in new[] { "dark", "light" })
            yield return [variant];
    }

    [BrowserTheory]
    [MemberData(nameof(FillsAndHues))]
    public async Task Every_hue_changes_every_fill_and_filled_text_is_readable(string variant)
    {
        string[] hues = ["brand", "go", "warn", "danger", "info", "secret", "cyan", "orange", "teal"];
        string[] fills = ["", "filled", "outline", "tentative"];
        var body = string.Concat(fills.SelectMany(f => hues.Select(h =>
        {
            var cls = (f == "" ? "" : $" cal-event--{f}") + (h == "" ? "" : $" cal-event--{h}");
            return $"""
                <div class="cal-month" style="width: 300px"><div class="cal-row">{Days(7)}<div class="cal-row-events">
                  <a class="cal-event{cls}" data-f="{f}" data-h="{h}" href="#" style="grid-column: 1 / span 7; grid-row: 1"><span class="cal-event-time">09:00</span> Title</a>
                </div></div></div>
                """;
        })));

        var (page, _) = await OpenStyled(body);
        await Js.Run(page, $"() => document.documentElement.setAttribute('data-variant', '{variant}')");

        var rows = await page.EvaluateAsync<string[][]>("""
            () => {
                const ratio = sednaColour.ratio;
                return [...document.querySelectorAll('[data-f]')].map(e => {
                    const s = getComputedStyle(e), t = getComputedStyle(e.querySelector('.cal-event-time'));
                    return [e.dataset.f, e.dataset.h, s.backgroundColor + '|' + s.backgroundImage, s.borderInlineStartColor, s.borderTopStyle,
                            ratio(s.color, s.backgroundColor).toFixed(2), ratio(t.color, s.backgroundColor).toFixed(2)];
                });
            }
            """);

        foreach (var fill in new[] { "", "filled", "outline", "tentative" })
        {
            var set = rows.Where(r => r[0] == fill).ToList();
            // Each hue paints a different accent inside the same fill: a family is not
            // outranked by a variant.
            Assert.Equal(set.Count, set.Select(r => r[3]).Distinct().Count());
            if (fill is "" or "filled" or "tentative")
                Assert.Equal(set.Count, set.Select(r => r[2]).Distinct().Count());
        }

        Assert.All(rows.Where(r => r[0] == "outline" || r[0] == "tentative"), r => Assert.NotEqual("none", r[4]));
        Assert.All(rows.Where(r => r[0] == "tentative"), r => Assert.Equal("dashed", r[4]));
        Assert.All(rows.Where(r => r[0] == "filled"), r =>
        {
            Assert.True(double.Parse(r[5], System.Globalization.CultureInfo.InvariantCulture) >= 4.5,
                $"Filled {r[1]} title is {r[5]}:1 in {variant}.");
            Assert.True(double.Parse(r[6], System.Globalization.CultureInfo.InvariantCulture) >= 4.5,
                $"Filled {r[1]} time is {r[6]}:1 in {variant}.");
        });
    }

    [BrowserFact]
    public async Task Avatars_keep_the_trailing_edge_and_the_title_gives_way()
    {
        var (page, _) = await OpenStyled($"""
            <div class="cal-month" style="width: 420px"><div class="cal-row">{Days(7)}<div class="cal-row-events">
              <a class="cal-event" id="e" href="#" style="grid-column: 1 / span 2; grid-row: 1">
                <span class="cal-event-dot cal-event-dot--live" id="dot"></span>
                <span class="cal-event-title" id="t">Carrier onboarding with a title far too long for two days</span>
                <span class="avatar-group cal-event-avatars" id="g"><span class="avatar">AF</span><span class="avatar">PN</span></span>
              </a>
            </div></div></div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = id => document.getElementById(id).getBoundingClientRect();
                const e = document.getElementById('e'), t = document.getElementById('t');
                const pad = parseFloat(getComputedStyle(e).paddingRight);
                return [r('e').right - pad - r('g').right, r('g').height, r('e').height - r('g').height,
                        t.scrollWidth > t.clientWidth ? 1 : 0, r('g').left - r('t').right, r('dot').width];
            }
            """);

        Assert.Equal(0, m[0], 1.0);          // flush with the pill's end
        Assert.True(m[2] >= 0, "The avatars are taller than the pill.");
        Assert.Equal(1, m[3]);               // the title truncates
        Assert.True(m[4] >= 0, "The title runs under the avatars.");
        Assert.True(m[5] > 0);
    }

    [BrowserFact]
    public async Task A_holiday_name_steps_aside_for_its_hint_when_the_cell_is_narrow()
    {
        string Cell(string id, int width) => $"""
            <div class="cal-day cal-day--holiday" style="width: {width}px">
              <span class="cal-day-num">5</span>
              <span class="cal-holiday" id="{id}" role="img" aria-label="Holiday: Autumn bank holiday" data-tip="Autumn bank holiday">
                <i class="ri-flag-2-line"></i><span class="cal-holiday-name">Autumn bank holiday</span>
              </span>
            </div>
            """;

        // The hint's rest before it shows is a timer, run on the paused page clock.
        var (page, _) = await OpenStyled(
            $"""<div style="padding: 60px">{Cell("wide", 260)}{Cell("cut", 120)}{Cell("narrow", 64)}</div>""",
            clockPausedAt: new DateTime(2030, 1, 1));

        var shown = await page.EvaluateAsync<string[]>("""
            () => ['wide', 'cut', 'narrow'].map(id => getComputedStyle(document.querySelector(`#${id} .cal-holiday-name`)).display)
            """);
        Assert.NotEqual("none", shown[0]);
        Assert.NotEqual("none", shown[1]);
        Assert.Equal("none", shown[2]);

        async Task<bool> TipFor(string id)
        {
            await page.Mouse.MoveAsync(0, 0);
            await page.Clock.RunForAsync(1000);
            await page.HoverAsync($"#{id}");
            await page.Clock.RunForAsync(1000);
            return await page.EvaluateAsync<bool>("() => !!document.querySelector('.sedna-tip--visible')");
        }

        Assert.False(await TipFor("wide"), "The whole name is on screen, and the hint repeated it.");
        Assert.True(await TipFor("cut"), "The name is cut short, and no hint gave it back.");
        Assert.True(await TipFor("narrow"), "The name is hidden, and no hint gave it back.");
    }
    [BrowserFact]
    public async Task A_picker_s_time_row_and_its_levels_fit_the_panel_with_one_divider()
    {
        var picks = string.Concat(Enumerable.Range(1, 12).Select(n => $"<button class=\"cal-pick\" type=\"button\" aria-pressed=\"{(n == 9 ? "true" : "false")}\"{(n == 9 ? " aria-current=\"date\"" : "")}>{n}</button>"));
        var (page, _) = await OpenStyled($"""
            <div class="datepicker" id="panel" style="position: static">
              <div class="cal-months" id="months">{picks}</div>
              <div class="cal-years" id="years">{picks}</div>
              <div class="datepicker-time" id="time">
                <label for="from">From</label>
                <input class="form-input form-input--sm" id="from" type="time" value="14:00">
                <span aria-hidden="true">&ndash;</span>
                <input class="form-input form-input--sm" id="to" type="time" value="15:30" aria-label="Until">
              </div>
              <div class="datepicker-actions" id="actions"><button class="btn btn--sm" type="button">Set</button></div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const cols = id => getComputedStyle(document.getElementById(id)).gridTemplateColumns.split(' ').length;
                const from = document.getElementById('from').getBoundingClientRect();
                const to = document.getElementById('to').getBoundingClientRect();
                const panel = document.getElementById('panel').getBoundingClientRect();
                const chosenPick = getComputedStyle(document.querySelector('#months .cal-pick[aria-pressed="true"]'));
                const chosen = chosenPick.backgroundColor;
                const other = getComputedStyle(document.querySelector('#months .cal-pick[aria-pressed="false"]')).backgroundColor;
                const onSolid = getComputedStyle(document.querySelector('#months .cal-pick[aria-pressed="true"]')).color;
                const probe = document.createElement('span'); probe.style.color = 'var(--on-solid)'; document.body.append(probe);
                const expectedInk = getComputedStyle(probe).color; probe.remove();
                return [cols('months'), cols('years'), Math.abs(from.top - to.top), to.right <= panel.right ? 1 : 0,
                        parseFloat(getComputedStyle(document.getElementById('actions')).borderTopWidth),
                        chosen !== other ? 1 : 0, onSolid === expectedInk ? 1 : 0];
            }
            """);

        Assert.Equal(3, m[0]);            // twelve months in four rows of three
        Assert.Equal(4, m[1]);            // twelve years in three rows of four
        Assert.True(m[2] < 1, "A slot's two times wrapped onto two lines.");
        Assert.Equal(1, m[3]);            // and stay inside the panel
        Assert.Equal(0, m[4]);            // the actions share the time row's divider
        Assert.Equal(1, m[5]);            // a chosen month is filled
        Assert.Equal(1, m[6]);            // and this month chosen reads on-solid, not brand on brand
    }
    [BrowserFact]
    public async Task A_timeline_pill_covers_its_columns_the_label_stays_pinned_and_now_is_at_its_column()
    {
        string Row(string label, string events, int lanes = 0) =>
            "<div class=\"cal-timeline-row\"><span class=\"cal-timeline-label\"><span>" + label + "</span></span>"
            + "<div class=\"cal-timeline-cells\" aria-hidden=\"true\"></div>"
            + "<div class=\"cal-row-events\">" + events + "</div></div>";
        var heads = string.Concat(Enumerable.Range(1, 20).Select(n => $"<span class=\"cal-timeline-col\" id=\"c{n}\">{n}</span>"));
        var (page, _) = await OpenStyled($"""
            <div class="sedna-scroll-x" id="scroller" style="width: 600px">
              <div class="cal-timeline" id="t" style="--cal-columns: 20; --cal-lanes: 2; --cal-label-width: 120px; --cal-column-min: 40px">
                <div class="cal-timeline-head"><span class="cal-timeline-corner">Dock</span>{heads}</div>
                {Row("Dock 1", "<a class=\"cal-event\" id=\"pill\" href=\"#\" style=\"grid-column: 3 / span 4; grid-row: 1\">Inbound</a>")}
                <div class="cal-now" id="now" style="--cal-at: 2.5"></div>
              </div>
            </div>
            <div class="cal-timeline cal-timeline--grow" id="g" style="--cal-columns: 7; --cal-lanes: 1; width: 600px; margin-top: 24px">
              {Row("Busy", string.Concat(Enumerable.Range(1, 4).Select(n => $"<a class=\"cal-event\" href=\"#\" style=\"grid-column: 1 / span 2; grid-row: {n}\">E{n}</a>")))}
              {Row("Quiet", "")}
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = id => document.getElementById(id).getBoundingClientRect();
                const pill = r('pill'), c3 = r('c3'), c6 = r('c6'), now = r('now');
                const labelEl = document.querySelector('#t .cal-timeline-label');
                const label = () => labelEl.getBoundingClientRect().left;
                const before = label();
                const scroller = document.getElementById('scroller');
                scroller.scrollLeft = 300;
                scroller.dispatchEvent(new Event('scroll'));
                const after = label();
                const rows = [...document.querySelectorAll('#g .cal-timeline-row')].map(x => x.getBoundingClientRect().height);
                const last = [...document.querySelectorAll('#g .cal-event')].at(-1).getBoundingClientRect();
                const busy = document.querySelector('#g .cal-timeline-row').getBoundingClientRect();
                return [pill.left - c3.left, c6.right - pill.right, now.left - (c3.left + c3.width / 2),
                        scroller.scrollWidth > scroller.clientWidth ? 1 : 0, after - before,
                        rows[0] - rows[1], busy.bottom - last.bottom];
            }
            """);
        await Js.Frames(page, 3);
        var shadows = await page.EvaluateAsync<string[]>("""
            async () => {
                const labelEl = document.querySelector('#t .cal-timeline-label');
                const scroller = document.getElementById('scroller');
                const scrolled = getComputedStyle(labelEl).boxShadow;
                scroller.scrollLeft = 0;
                await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
                return [getComputedStyle(labelEl).boxShadow, scrolled];
            }
            """);

        Assert.InRange(m[0], 0, 6);          // the pill starts inside its first column
        Assert.InRange(m[1], 0, 6);          // and ends inside its last
        Assert.InRange(m[2], -2, 2);         // 2.5 columns is the middle of the third
        Assert.Equal(1, m[3]);               // the columns ran out of room and scroll
        Assert.InRange(m[4], -1.5, 0.5);     // and the label did not move with them — it pins at the
                                             // scroller's edge, one border-width left of where it started
        Assert.True(m[5] > 40, $"A growing row with four lanes is only {m[5]}px taller than a quiet one.");
        Assert.InRange(m[6], 0, 16);         // its last lane is inside it
        Assert.Equal("none", shadows[0]);    // no edge while nothing is under the label
        Assert.NotEqual("none", shadows[1]); // and an edge once columns are
    }

    // ── Agenda ─────────────────────────────────────────────────────────────────

    private const string AgendaBody = """
        <div class="cal-agenda" id="ag">
          <section class="cal-agenda-day" aria-current="date">
            <h3 class="cal-agenda-head" id="head"><span class="cal-agenda-weekday">Monday</span><span class="cal-agenda-date" id="date">14 September</span></h3>
            <ul class="cal-agenda-events">
              <li class="cal-agenda-event cal-event--go" id="row">
                <span class="cal-agenda-time" id="time">09:00 – 09:30</span>
                <span class="cal-event-dot" id="dot"></span>
                <a class="cal-agenda-title" id="title" href="#">Dispatch ORD-4209 to the north hub, with the carrier and the dock named in a title that wraps</a>
                <span class="cal-agenda-meta" id="meta">Dock 2</span>
              </li>
              <li class="cal-agenda-event cal-agenda-event--past" id="row2">
                <span class="cal-agenda-time" id="time2">12:00 – 13:00</span>
                <span class="cal-event-dot"></span>
                <a class="cal-agenda-title" id="title2" href="#">Audit</a>
              </li>
            </ul>
          </section>
          <section class="cal-agenda-day">
            <h3 class="cal-agenda-head" id="head2"><span class="cal-agenda-weekday">Tuesday</span><span class="cal-agenda-date">15 September</span></h3>
            <p class="cal-agenda-empty" id="empty">Nothing planned</p>
          </section>
        </div>
        """;

    [BrowserTheory]
    [InlineData("ltr", 640)]
    [InlineData("rtl", 640)]
    [InlineData("ltr", 320)]
    [InlineData("rtl", 320)]
    public async Task An_agenda_sets_time_dot_and_title_on_one_line_and_stacks_them_when_narrow(string dir, int width)
    {
        var (page, errors) = await OpenStyled($"""<div dir="{dir}" style="width: {width}px">{AgendaBody}</div>""");

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = id => document.getElementById(id).getBoundingClientRect();
                const flip = getComputedStyle(document.getElementById('ag')).direction === 'rtl' ? -1 : 1;
                // Distance from the row's start edge, in the direction of reading.
                const row = r('row');
                const from = x => flip > 0 ? x - row.left : row.right - x;
                const startOf = b => flip > 0 ? from(b.left) : from(b.right);
                const endOf = b => flip > 0 ? from(b.right) : from(b.left);
                const time = r('time'), dot = r('dot'), title = r('title'), meta = r('meta');
                const lh = parseFloat(getComputedStyle(document.getElementById('title')).lineHeight);
                const head = r('head'), date = r('date');
                const headStyle = getComputedStyle(document.getElementById('head'));
                const bar1 = getComputedStyle(document.getElementById('head'), '::before');
                const bar2 = getComputedStyle(document.getElementById('head2'), '::before');
                const bar = s => flip > 0 ? s.borderLeftColor : s.borderRightColor;
                return [
                    startOf(time), endOf(time), startOf(dot), endOf(dot), startOf(title), startOf(meta),
                    meta.top - title.bottom, (dot.top + dot.height / 2) - (title.top + lh / 2),
                    time.top - title.top,
                    flip > 0 ? head.right - date.right : date.left - head.left,
                    sednaColour.rgba(bar(bar1))[3] === 0 ? 0 : 1,
                    sednaColour.rgba(bar(bar2))[3] === 0 ? 0 : 1,
                    headStyle.position === 'sticky' ? 1 : 0,
                    getComputedStyle(document.getElementById('title2')).color === getComputedStyle(document.getElementById('title')).color ? 0 : 1,
                    r('empty').height,
                ];
            }
            """);

        if (width > 500)
        {
            // Time, then the dot, then the title, each after the last along the line.
            Assert.True(m[2] >= m[1], $"The dot ({m[2]}) starts before the time ends ({m[1]}).");
            Assert.True(m[4] >= m[3], $"The title ({m[4]}) starts before the dot ends ({m[3]}).");
            Assert.InRange(m[8], -2, 2);              // the time on the title's first line
            Assert.InRange(m[7], -1, 1);              // the dot in the middle of that line
        }
        else
        {
            // The time above the title, both in the column after the dot.
            Assert.True(m[8] < 0, "Narrow, the time should sit above the title.");
            Assert.InRange(m[0] - m[4], -1, 1);
            Assert.True(m[2] < m[0], "Narrow, the dot should still lead the row.");
        }
        Assert.InRange(m[5] - m[4], -1, 1);           // the detail lines up under the title
        Assert.True(m[6] >= 0, "The detail overlaps the title.");
        Assert.InRange(m[9], 0, 24);                  // the date at the heading's end
        Assert.Equal(1, m[10]);                       // today has its bar
        Assert.Equal(0, m[11]);                       // another day does not
        Assert.Equal(1, m[12]);                       // the headings pin
        Assert.Equal(1, m[13]);                       // an event that is over is muted
        Assert.True(m[14] > 20, "An empty day has no room for its words.");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task An_agenda_heading_stays_at_the_top_of_the_scroller_while_its_day_is_in_view()
    {
        var (page, _) = await OpenStyled($"""<div class="sedna-scroll" id="sc" style="width: 480px; height: 140px; overflow: auto">{AgendaBody}</div>""");

        var m = await page.EvaluateAsync<double[]>("""
            async () => {
                const sc = document.getElementById('sc');
                sc.scrollTop = 40;
                await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
                const head = document.getElementById('head').getBoundingClientRect();
                const row = document.getElementById('row').getBoundingClientRect();
                return [head.top - sc.getBoundingClientRect().top, sc.scrollTop, head.bottom > row.top ? 1 : 0];
            }
            """);

        Assert.Equal(40, m[1], 1.0);                  // it did scroll
        Assert.InRange(m[0], -1.5, 1.5);              // and the heading stayed at the scroller's top
        Assert.Equal(1, m[2]);                        // over the row that went under it
    }

    // ── Background events and closed hours ─────────────────────────────────────

    [BrowserTheory]
    [InlineData("ltr", false)]
    [InlineData("rtl", false)]
    [InlineData("ltr", true)]
    [InlineData("rtl", true)]
    public async Task A_background_event_covers_its_days_under_the_pills_and_takes_no_pointer(string dir, bool grow)
    {
        var (page, errors) = await OpenStyled($"""
            <div dir="{dir}" class="cal-month{(grow ? " cal-month--grow" : "")}" style="--cal-lanes: 2; width: 700px">
              <div class="cal-row" id="row">
                {Days(7)}
                <div class="cal-row-events">
                  <span class="cal-event cal-event--background cal-event--warn" id="bg" style="grid-column: 2 / span 2">Stock freeze</span>
                  <a class="cal-event" id="pill" href="#" style="grid-column: 2; grid-row: 1">Stand-up</a>
                  <a class="cal-event" id="low" href="#" style="grid-column: 3; grid-row: {(grow ? 4 : 2)}">Late</a>
                </div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const days = [...document.querySelectorAll('#row .cal-day')];
                const d = days.map(x => x.getBoundingClientRect());
                const r = id => document.getElementById(id).getBoundingClientRect();
                const bg = r('bg'), row = r('row'), pill = r('pill'), low = r('low');
                const flip = getComputedStyle(document.getElementById('row')).direction === 'rtl';
                const start = flip ? d[1].right : d[1].left, end = flip ? d[2].left : d[2].right;
                const hit = (x, y) => document.elementFromPoint(x, y);
                const text = document.createRange();
                text.selectNodeContents(document.getElementById('bg'));
                const t = text.getBoundingClientRect();
                const num = days[1].querySelector('.cal-day-num').getBoundingClientRect();
                return [
                    Math.abs((flip ? bg.right : bg.left) - start), Math.abs((flip ? bg.left : bg.right) - end),
                    bg.top - row.top, row.bottom - bg.bottom,
                    hit(pill.left + pill.width / 2, pill.top + pill.height / 2) === document.getElementById('pill') ? 1 : 0,
                    hit(low.left + low.width / 2, low.top + low.height / 2) === document.getElementById('low') ? 1 : 0,
                    hit(d[2].left + d[2].width / 2, bg.bottom - 4)?.closest('.cal-day') === days[2] ? 1 : 0,
                    flip ? num.left - t.right : t.left - num.right,
                    (t.top + t.height / 2) - (num.top + num.height / 2),
                ];
            }
            """);

        Assert.InRange(m[0], 0, 1.5);     // from the start of its first day
        Assert.InRange(m[1], 0, 1.5);     // to the end of its last
        Assert.InRange(m[2], -0.5, 1.5);  // over the day's head
        Assert.InRange(m[3], -0.5, 1.5);  // to the foot of the row, however many lanes it grew
        Assert.Equal(1, m[4]);            // a pill over it is the pill
        Assert.Equal(1, m[5]);            // a pill in a lower lane too
        Assert.Equal(1, m[6]);            // and a click on its tint reaches the day
        Assert.True(m[7] > 0, $"The title overlaps the day number by {-m[7]}px.");
        Assert.InRange(m[8], -2, 2);      // on the number's line
        Assert.Empty(errors);
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task On_a_phone_a_background_event_s_title_keeps_clear_of_the_day_numbers(string dir)
    {
        var (page, errors) = await OpenStyled($"""
            <div dir="{dir}" class="cal-month" style="--cal-lanes: 2; width: 320px">
              <div class="cal-row" id="row">
                {Days(7)}
                <div class="cal-row-events">
                  <span class="cal-event cal-event--background cal-event--warn" style="grid-column: 2 / span 2"><span id="bg">Stock freeze</span></span>
                </div>
              </div>
            </div>
            """);

        var overlaps = await page.EvaluateAsync<bool>("""
            () => {
                const text = document.createRange();
                text.selectNodeContents(document.getElementById('bg'));
                const t = text.getBoundingClientRect();
                return [...document.querySelectorAll('#row .cal-day-num')].some(n => {
                    const r = n.getBoundingClientRect();
                    return r.left < t.right && t.left < r.right && r.top < t.bottom && t.top < r.bottom;
                });
            }
            """);
        Assert.False(overlaps, "The title lies over a day number.");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task People_on_a_narrow_block_do_not_cover_its_time()
    {
        var (page, errors) = await OpenStyled("""
            <a class="cal-block" href="#" style="position: relative; display: block; inline-size: 122px; block-size: 80px">
              <span class="avatar-group cal-event-avatars" id="people"><span class="avatar">PN</span><span class="avatar">JW</span></span>
              <span class="cal-event-time" id="time">Live · 14:00–15:30</span>
              <span class="cal-event-title">Dispatch</span>
            </a>
            """);

        var overlaps = await page.EvaluateAsync<bool>("""
            () => {
                const text = document.createRange();
                text.selectNodeContents(document.getElementById('time'));
                const p = document.getElementById('people').getBoundingClientRect();
                return [...text.getClientRects()].some(r => r.right > p.left + 0.5 && r.left < p.right && r.bottom > p.top + 1 && r.top < p.bottom - 1);
            }
            """);
        Assert.False(overlaps, "The avatars lie over the time.");
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Closed_hours_and_a_background_block_sit_under_the_blocks_across_the_whole_column()
    {
        var (page, errors) = await OpenStyled("""
            <div class="cal-week" style="--cal-days: 2; --cal-hours: 8; --cal-hour-height: 40px; width: 500px">
              <div class="cal-week-body">
                <div class="cal-hours"></div>
                <div class="cal-day-col" id="col">
                  <div class="cal-closed" id="closed" style="--cal-start: 0; --cal-span: 2"></div>
                  <div class="cal-block cal-event--background cal-event--info" id="bg" style="--cal-start: 3; --cal-span: 3">Maintenance window</div>
                  <a class="cal-block" id="b" href="#" style="--cal-start: 4; --cal-span: 1; --cal-lane: 1; --cal-lanes: 2">Deploy</a>
                </div>
                <div class="cal-day-col cal-day-col--closed" id="shut"></div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = id => document.getElementById(id).getBoundingClientRect();
                const col = r('col'), closed = r('closed'), bg = r('bg'), b = r('b');
                const hit = (x, y) => document.elementFromPoint(x, y);
                const colEl = document.getElementById('col');
                return [
                    closed.top - col.top, closed.height, closed.width - col.width,
                    getComputedStyle(document.getElementById('closed')).backgroundImage === 'none' ? 0 : 1,
                    hit(closed.left + 10, closed.top + 10) === colEl ? 1 : 0,
                    bg.top - col.top, bg.height, bg.left - col.left, bg.width - col.width,
                    hit(b.left + b.width / 2, b.top + b.height / 2)?.closest('#b') ? 1 : 0,
                    hit(bg.left + 10, bg.top + bg.height - 10) === colEl ? 1 : 0,
                    getComputedStyle(document.getElementById('shut')).backgroundImage.split('gradient').length - 1,
                ];
            }
            """);

        Assert.Equal(0, m[0], 1.0);       // closed from the top of the axis
        Assert.Equal(80, m[1], 1.0);      // for two hours
        Assert.Equal(0, m[2], 1.0);       // across the whole day
        Assert.Equal(1, m[3]);            // hatched
        Assert.Equal(1, m[4]);            // and a click on it reaches the day
        Assert.Equal(120, m[5], 1.0);     // the background at 3 hours
        Assert.Equal(120, m[6], 1.0);     // for its full three, with no gap taken off
        Assert.Equal(0, m[7], 1.0);       // full width, whatever lanes the blocks take
        Assert.Equal(0, m[8], 1.0);
        Assert.Equal(1, m[9]);            // a block over it is the block
        Assert.Equal(1, m[10]);           // and it takes no pointer itself
        Assert.Equal(2, m[11]);           // a closed day keeps its hour lines under the hatch
        Assert.Empty(errors);
    }

    // ── More, opened ───────────────────────────────────────────────────────────

    [BrowserFact]
    public async Task More_opens_the_days_list_of_pills_each_on_a_line_of_its_own()
    {
        var (page, errors) = await OpenStyled($"""
            <div class="cal-month" style="--cal-lanes: 1; width: 700px">
              <div class="cal-row">
                {Days(7)}
                <div class="cal-row-events">
                  <a class="cal-event" href="#" style="grid-column: 3; grid-row: 1">Stand-up</a>
                  <button class="cal-more" id="more" type="button" data-popover="more-3" style="grid-column: 3" aria-label="2 more on day 3">+2 more</button>
                </div>
              </div>
            </div>
            <div class="popover" id="more-3" popover>
              <strong class="popover-title">Day 3</strong>
              <ul class="cal-event-list" id="list">
                <li><a class="cal-event" id="p1" href="#"><span class="cal-event-time">09:00</span> Stand-up</a></li>
                <li><a class="cal-event cal-event--go" id="p2" href="#"><span class="cal-event-time">14:00</span> Dispatch</a></li>
                <li><a class="cal-event cal-event--danger" id="p3" href="#">Audit</a></li>
              </ul>
            </div>
            """);

        await page.ClickAsync("#more");
        await Assertions.Expect(page.Locator("#more")).ToHaveAttributeAsync("aria-expanded", "true");
        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = id => document.getElementById(id).getBoundingClientRect();
                const list = r('list'), p1 = r('p1'), p2 = r('p2'), p3 = r('p3');
                const more = getComputedStyle(document.getElementById('more'));
                return [document.getElementById('more-3').matches(':popover-open') ? 1 : 0,
                        p1.width - list.width, p3.width - list.width, p2.top - p1.bottom, p3.top - p2.bottom, p1.height,
                        sednaColour.rgba(more.backgroundColor)[3] === 0 ? 0 : 1];
            }
            """);

        Assert.Equal(1, m[0]);
        Assert.Equal(0, m[1], 1.0);       // each pill the list's width
        Assert.Equal(0, m[2], 1.0);
        Assert.True(m[3] >= 0 && m[4] >= 0, "Pills in the list overlap.");
        Assert.Equal(24, m[5], 1.0);      // the list's own pill height
        Assert.Equal(1, m[6]);            // the open "+2 more" says so
        Assert.Empty(errors);
    }

    // ── Resizing ───────────────────────────────────────────────────────────────

    [BrowserFact]
    public async Task A_grip_lies_along_the_blocks_end_and_a_height_in_pixels_replaces_the_span()
    {
        var (page, errors) = await OpenStyled("""
            <div class="cal-week" style="--cal-days: 1; --cal-hours: 6; --cal-hour-height: 48px; width: 300px">
              <div class="cal-week-body">
                <div class="cal-hours"></div>
                <div class="cal-day-col" id="col">
                  <div class="cal-block" id="b" tabindex="0" style="--cal-start: 1; --cal-span: 1.5">Stand-up
                    <div class="cal-resize" id="g" role="separator" aria-orientation="horizontal" aria-label="End of Stand-up" aria-valuenow="72" tabindex="0"></div>
                  </div>
                </div>
              </div>
            </div>
            """);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
                const r = id => document.getElementById(id).getBoundingClientRect();
                const b = r('b'), g = r('g');
                const before = [b.bottom - g.bottom, g.width - document.getElementById('b').clientWidth, b.height,
                                document.elementFromPoint(g.left + g.width / 2, g.bottom - 2) === document.getElementById('g') ? 1 : 0];
                document.getElementById('b').style.setProperty('--cal-height', '120px');
                return before.concat([r('b').height, r('b').top - r('col').top]);
            }
            """);

        Assert.Equal(0, m[0], 0.5);       // at the very end of the block
        Assert.Equal(0, m[1], 0.5);       // across all of it inside its accent edge
        Assert.Equal(70, m[2], 0.5);      // 1.5 h less the gap between blocks
        Assert.Equal(1, m[3]);            // over the block's own last-line cover
        Assert.Equal(118, m[4], 0.5);     // 120px less the same gap
        Assert.Equal(48, m[5], 0.5);      // and its start has not moved
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task An_events_corners_are_two_pixels_from_one_token_and_a_continuing_edge_stays_square()
    {
        var (page, errors) = await OpenStyled("""
            <div class="cal-month" style="--cal-lanes: 2; width: 700px">
              <div class="cal-row"><div class="cal-day"><span class="cal-day-num">1</span></div>
                <div class="cal-row-events">
                  <a class="cal-event" id="a" href="#" style="grid-column: 1; grid-row: 1">Audit</a>
                  <a class="cal-event cal-event--continues-end" id="c" href="#" style="grid-column: 1; grid-row: 2">Audit</a>
                  <a class="cal-event" id="t" href="#" style="grid-column: 1; grid-row: 1; --cal-event-radius: 0px">Audit</a>
                </div>
              </div>
            </div>
            <div class="cal-week" style="--cal-hours: 4; width: 400px"><div class="cal-days"><div class="cal-col">
              <a class="cal-block" id="b" href="#" style="--cal-start: 1; --cal-span: 1">Audit</a></div></div></div>
            """);

        var r = await page.EvaluateAsync<string[]>("""
            () => ['a', 'c', 't', 'b'].map(id => { const s = getComputedStyle(document.getElementById(id)); return [s.borderStartStartRadius, s.borderStartEndRadius].join('|'); })
            """);
        Assert.Equal("2px|2px", r[0]);       // a pill rounds by the token's two pixels,
        Assert.Equal("2px|0px", r[1]);       // a continuing edge is square,
        Assert.Equal("0px|0px", r[2]);       // the token is what sets it,
        Assert.Equal("2px|2px", r[3]);       // and a block takes the same.
        Assert.Empty(errors);
    }
}
