using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What a finger and a long row need from the stylesheet: grips that claim the touch, buttons
/// that do not zoom, deck dots a finger can tell apart, a strip that shows it goes on, a
/// contents list that keeps a focused link clear of its fade, and rows whose stagger is their
/// own place.
/// </summary>
public class TouchAndStripTests : ScriptTestBase
{
    [Fact]
    public async Task Every_grip_a_script_drags_claims_the_touch_whatever_class_it_has()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div id="a" class="app-grip" data-resize="--w" role="separator" aria-orientation="vertical" tabindex="0"></div>
            <canvas id="b" class="app-minimap" data-graph-minimap></canvas>
            <button id="c" type="button">Go</button>
            """);
        var r = await page.EvaluateAsync<string[]>("""
            () => ['a', 'b', 'c'].map(id => getComputedStyle(document.getElementById(id)).touchAction)
            """);
        Assert.Equal(["none", "none", "manipulation"], r);
    }

    [Fact]
    public async Task Button_deck_dots_are_at_least_24px_apart_centre_to_centre()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="deck-dots" style="width:300px">
              <button class="deck-dot" type="button" aria-label="1" aria-current="true"></button>
              <button class="deck-dot" type="button" aria-label="2"></button>
              <button class="deck-dot" type="button" aria-label="3"></button>
            </div>
            """);
        var centres = await page.EvaluateAsync<double[]>("""
            () => [...document.querySelectorAll('.deck-dot')].map(d => { const r = d.getBoundingClientRect(); return r.left + r.width / 2; })
            """);
        for (var i = 1; i < centres.Length; i++)
            Assert.True(centres[i] - centres[i - 1] >= 24, $"Dots {i} and {i + 1} are {centres[i] - centres[i - 1]}px apart.");
    }

    [Fact]
    public async Task A_strip_fades_the_end_that_has_more_past_it()
    {
        if (NoBrowser) return;
        var tabs = string.Concat(Enumerable.Range(1, 12).Select(i => $"<button class=\"tab\" type=\"button\">Section number {i}</button>"));
        var (page, _) = await OpenStyled($"<div class=\"tabs\" id=\"strip\" style=\"width:300px\">{tabs}</div>");
        if (await page.EvaluateAsync<bool>("() => !CSS.supports('animation-timeline: scroll()')")) return;

        string Read(string name) => $"() => getComputedStyle(document.getElementById('strip')).getPropertyValue('{name}')";
        await Js.Frames(page);
        Assert.Equal("0px", await page.EvaluateAsync<string>(Read("--strip-fade-start")));
        Assert.Equal("32px", await page.EvaluateAsync<string>(Read("--strip-fade-end")));

        await Js.Run(page, "() => { const s = document.getElementById('strip'); s.scrollLeft = s.scrollWidth; }");
        await Js.Frames(page);
        Assert.Equal("32px", await page.EvaluateAsync<string>(Read("--strip-fade-start")));
        Assert.Equal("0px", await page.EvaluateAsync<string>(Read("--strip-fade-end")));
    }

    [Fact]
    public async Task A_stagger_counts_a_rows_own_place_and_not_one_inherited()
    {
        if (NoBrowser) return;
        // The rows from the thirteenth on have no place of their own to name, so they would take
        // the one their parent row carries.
        var rows = string.Concat(Enumerable.Range(1, 14).Select(i => $"<li>r{i}</li>"));
        var (page, _) = await OpenStyled($"""
            <ul class="list list--stagger">
              <li style="--row-index: 7"><ul class="list list--stagger" id="inner">{rows}</ul></li>
            </ul>
            """);
        var delays = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('#inner > li')].map(li => getComputedStyle(li).animationDelay)
            """);
        var step = await page.EvaluateAsync<string>("""
            () => { const p = document.createElement('i'); p.style.transitionDelay = 'var(--stagger-step)'; document.body.append(p); const v = getComputedStyle(p).transitionDelay; p.remove(); return v; }
            """);
        var one = double.Parse(step.TrimEnd('s'), System.Globalization.CultureInfo.InvariantCulture);
        // The first is 0, the second one step, and from the thirteenth on twelve steps together.
        Assert.Equal(new[] { 0, one, 12 * one, 12 * one }.Select(n => n.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
            new[] { delays[0], delays[1], delays[12], delays[13] }.Select(Normalise));
    }

    private static string Normalise(string seconds) => double.Parse(seconds.TrimEnd('s'), System.Globalization.CultureInfo.InvariantCulture).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task A_strip_does_not_fade_in_forced_colours()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var tabs = string.Concat(Enumerable.Range(1, 12).Select(i => $"<button class=\"tab\" type=\"button\">Section number {i}</button>"));
        var page = await Open($"<div class=\"tabs\" id=\"strip\" style=\"width:300px\">{tabs}</div>", head: StylesheetTag, forcedColors: Microsoft.Playwright.ForcedColors.Active);
        if (await page.EvaluateAsync<bool>("() => !CSS.supports('animation-timeline: scroll()') || !matchMedia('(forced-colors: active)').matches")) return;
        await Js.Frames(page);
        Assert.Equal("0px", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('strip')).getPropertyValue('--strip-fade-end')"));
        Assert.Equal("0px", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('strip')).getPropertyValue('--strip-fade-start')"));
    }

    [Fact]
    public async Task A_strip_fade_is_released_when_the_strip_stops_overflowing()
    {
        if (NoBrowser) return;
        var tabs = string.Concat(Enumerable.Range(1, 12).Select(i => $"<button class=\"tab\" type=\"button\">Section number {i}</button>"));
        var (page, _) = await OpenStyled($"<div class=\"tabs\" id=\"strip\" style=\"width:300px\">{tabs}</div>");
        if (await page.EvaluateAsync<bool>("() => !CSS.supports('animation-timeline: scroll()')")) return;
        await Js.Run(page, "() => { const s = document.getElementById('strip'); s.scrollLeft = s.scrollWidth; }");
        await Js.Frames(page);
        Assert.Equal("32px", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('strip')).getPropertyValue('--strip-fade-start')"));

        await Js.Run(page, "() => { document.getElementById('strip').style.width = '4000px'; }");
        await Js.Frames(page);
        Assert.Equal("0px", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('strip')).getPropertyValue('--strip-fade-start')"));
    }
}
