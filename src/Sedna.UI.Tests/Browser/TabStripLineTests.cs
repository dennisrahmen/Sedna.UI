using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A tab strip's line runs its whole width, the active tab's indicator is drawn whole and over
/// that line, and the strip does not scroll up and down — on its own and in a card head, in
/// either direction, and in forced colours.
/// </summary>
/// <remarks>
/// The line used to be the strip's bottom border and the tab was pulled 1px over it. A scroller
/// clips what it holds at its padding edge, which is above its border, so the indicator lost its
/// lower pixel and the strip held a pixel of vertical overflow a trackpad scrolled. The line is
/// now painted in the strip's own bottom row.
/// </remarks>
public class TabStripLineTests : ScriptTestBase
{
    private const string Tabs = """
        <div class="tabs" id="strip" role="tablist">
          <button class="tab tab--active" id="on" type="button" role="tab" aria-selected="true">Open</button>
          <button class="tab" id="off" type="button" role="tab" aria-selected="false">Assigned to me</button>
        </div>
        """;

    [BrowserTheory]
    [InlineData("strip", "ltr")]
    [InlineData("card head", "ltr")]
    [InlineData("strip", "rtl")]
    [InlineData("card head", "rtl")]
    public Task The_indicator_lies_over_the_line_and_the_strip_does_not_scroll_vertically(string where, string dir) =>
        IndicatorOverLine(where, dir, forced: false);

    [BrowserTheory(Needs = Capability.ForcedColors)]
    [InlineData("strip", "ltr")]
    [InlineData("card head", "ltr")]
    [InlineData("strip", "rtl")]
    [InlineData("card head", "rtl")]
    public Task The_indicator_lies_over_the_line_in_forced_colours(string where, string dir) =>
        IndicatorOverLine(where, dir, forced: true);

    private async Task IndicatorOverLine(string where, string dir, bool forced)
    {
        var body = where == "strip"
            ? $"""<div dir="{dir}" style="padding:16px; width:480px" id="frame">{Tabs}</div>"""
            : $"""<div dir="{dir}" style="padding:16px; width:480px"><div class="card" id="frame"><div class="card-head card-head--tabs" id="head">{Tabs}</div><div class="card-body">Twelve orders wait for a first response.</div></div></div>""";
        var page = await Open(body, head: StylesheetTag, forcedColors: forced ? ForcedColors.Active : ForcedColors.None, deviceScaleFactor: Ink.Scale);
        await page.AddStyleTagAsync(new() { Content = "*, *::before, *::after { transition: none !important; }" });

        // [scrollHeight - clientHeight, strip bottom, active tab bottom, line's bottom (the head's
        // border or the strip's own), strip box, active tab box, inactive tab box]
        var m = await page.EvaluateAsync<double[]>("""
            () => {
              const strip = document.getElementById('strip').getBoundingClientRect();
              const on = document.getElementById('on').getBoundingClientRect();
              const off = document.getElementById('off').getBoundingClientRect();
              const head = document.getElementById('head');
              const s = document.getElementById('strip');
              return [s.scrollHeight - s.clientHeight, strip.bottom, on.bottom,
                      head ? head.getBoundingClientRect().bottom : strip.bottom,
                      strip.left, strip.top, strip.width, strip.height,
                      on.left, on.width, off.left, off.right];
            }
            """);
        var tag = $"{where}, {dir}{(forced ? ", forced colours" : "")}";
        Assert.True(m[0] <= 0, $"{tag}: the strip scrolls {m[0]}px vertically.");
        Assert.True(Math.Abs(m[2] - m[3]) < 0.5, $"{tag}: the indicator ends at {m[2]:0.##}, the line at {m[3]:0.##}.");

        // The paint, at four device pixels to the CSS pixel: the indicator's two rows under the
        // active tab, the line's one row past the last tab, and the strip's background above it.
        var shot = Ink.Png.Decode(await page.ScreenshotAsync(new() { FullPage = true }));
        const int k = Ink.Scale;
        int Row(double y) => (int)Math.Floor(y * k);
        int under = (int)((m[8] + m[9] / 2) * k);
        // Past the last tab, at the inline end, whichever side that is.
        int past = (int)((dir == "rtl" ? (m[4] + m[10]) / 2 : (m[11] + m[4] + m[6]) / 2) * k);
        var indicator = shot.Pixel(under, Row(m[1]) - 1);
        var indicatorTop = shot.Pixel(under, Row(m[1] - 1.75));
        var line = shot.Pixel(past, Row(m[1]) - 1);
        var ground = shot.Pixel(past, Row(m[1] - 3));
        // In forced colours the selected tab is told by its outline and both lines are
        // CanvasText; what has to hold there is that the line is still drawn.
        if (!forced)
        {
            Assert.True(Ink.Same(indicatorTop, indicator, 3), $"{tag}: the indicator is not drawn 2px high: {indicatorTop} over {indicator}.");
            Assert.False(Ink.Same(indicator, line, 3), $"{tag}: the indicator {indicator} is the line's colour {line}: it is not drawn over it.");
        }
        Assert.False(Ink.Same(line, ground, 3), $"{tag}: no line is painted past the tabs: {line} on {ground}.");
    }
}
