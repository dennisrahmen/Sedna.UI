using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The parts that draw with a shadow, a gradient or a transparent fill are still there in forced colours:
/// each is read back from the computed style the mode leaves it.
/// </summary>
public class ForcedColorsPartsTests : ScriptTestBase
{
    private const string Fixture = """
        <div style="padding:30px;display:grid;gap:20px;max-width:500px">
          <div class="spotlight-hole" id="hole" style="position:relative;width:60px;height:30px"></div>
          <button class="btn btn--brand btn--solid" id="busy" type="button" aria-busy="true">Send</button>
          <button class="btn" id="press" type="button">Press</button>
          <label class="switch"><input type="checkbox" id="off"><span>Off</span></label>
          <label class="switch"><input type="checkbox" id="on" checked><span>On</span></label>
          <input class="form-range" id="range" type="range" aria-label="Level">
          <span class="avatar avatar--viz-3" id="avatar">PN</span>
          <div class="progress" id="track"><div class="progress-bar" style="width:40%"></div></div>
          <span class="progress-ring" id="ring" style="--progress: 40%"></span>
          <span class="graph-swatch" id="swatch"></span>
        </div>
        """;

    private async Task<string> Computed(Microsoft.Playwright.IPage page, string id, string property, string pseudo = "") =>
        await page.EvaluateAsync<string>("([id, p, ps]) => getComputedStyle(document.getElementById(id), ps || null)[p]", new[] { id, property, pseudo });

    [Fact]
    public async Task A_tour_steps_hole_is_an_outline_a_busy_buttons_label_stays_hidden_and_a_press_is_drawn()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var (page, _) = await OpenStyled(Fixture);
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        Assert.Equal("solid", await Computed(page, "hole", "outlineStyle"));
        Assert.Equal("2px", await Computed(page, "hole", "outlineWidth"));

        // The busy button paints its words transparent through a fill the mode would override.
        Assert.Equal("none", await Computed(page, "busy", "forcedColorAdjust"));
        Assert.Equal(0, await ColourReader.Alpha(page, await Computed(page, "busy", "webkitTextFillColor")));

        // A press: an outline while the button is down.
        await page.Mouse.MoveAsync(0, 0);
        var box = (await page.Locator("#press").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 5, box.Y + 5);
        await page.Mouse.DownAsync();
        Assert.Equal("2px", await Computed(page, "press", "outlineWidth"));
        await page.Mouse.UpAsync();
    }

    [Fact]
    public async Task A_switch_a_range_an_avatar_and_the_marks_of_a_bar_are_painted()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var (page, _) = await OpenStyled(Fixture);
        await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        // An off switch has a knob, and it is not its track's colour.
        var track = await Computed(page, "off", "backgroundColor");
        var knob = await Computed(page, "off", "backgroundColor", "::after");
        Assert.NotEqual(track, knob);
        Assert.Equal("none", await Computed(page, "off", "forcedColorAdjust"));

        // An on switch is the reader's Highlight, an off one is not.
        Assert.NotEqual(await Computed(page, "on", "backgroundColor"), track);

        // The range's track and the progress track are the reader's grey, not Canvas.
        await page.EvaluateAsync<object?>("() => { const p = document.createElement('i'); p.id = 'grey'; p.style.cssText = 'forced-color-adjust:none;background-color:GrayText'; document.body.append(p); }");
        var grey = await Computed(page, "grey", "backgroundColor");
        Assert.Equal(grey, await Computed(page, "track", "backgroundColor"));
        Assert.Equal("none", await Computed(page, "range", "forcedColorAdjust"));

        // The avatar is drawn as a disc by an outline; rings, swatches and bars keep their paint.
        Assert.Equal("solid", await Computed(page, "avatar", "outlineStyle"));
        Assert.Equal("none", await Computed(page, "ring", "forcedColorAdjust"));
        Assert.Equal("none", await Computed(page, "swatch", "forcedColorAdjust"));
        Assert.Equal("none", await Computed(page, "track", "forcedColorAdjust"));
    }
}
