using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A label that ends in an ellipsis, or a clamp to lines, holds in the places the components put it: nested in a flex row of a
/// bar, inside a button, in a bar's accessory, in a chip, an option, an event. Each is given far more text than its container
/// holds, and must end inside the container, with what is past the end clipped on the axis it clips — the block axis too, for a
/// clamp.
/// </summary>
public class ClipHoldsTests : ScriptTestBase
{
    private const string Text = "Dispatch Console gjpqy for the distribution services team that goes on and on and on for a long while and then some more words to fill a few lines";

    // name, markup (the labelled element has id t, its container id c), how many lines a clamp keeps (0: one line, ellipsis).
    public static TheoryData<string, string, int> Cases() => new()
    {
        { "a topbar section, nested in a flex row", $"""<header class="topbar" style="width:300px"><div class="topbar-section" id="c"><div style="display:flex;gap:8px"><i class="ri-home-line"></i><span id="t">{Text}</span></div></div></header>""", 0 },
        { "a button in a topbar section", $"""<header class="topbar" style="width:300px"><div class="topbar-section" id="c"><button class="btn" style="max-width:160px"><i class="ri-home-line"></i><span id="t">{Text}</span></button></div></header>""", 0 },
        { "a bottom bar accessory", $"""<nav class="bottombar" style="position:static;width:320px"><div class="bottombar-accessory" id="c"><i class="ri-music-line"></i><span class="bottombar-accessory-text" id="t">{Text}</span></div></nav>""", 0 },
        { "a bottom bar accessory that wraps", $"""<nav class="bottombar" style="position:static;width:320px"><div class="bottombar-accessory bottombar-accessory--wrap" id="c"><i class="ri-music-line"></i><span class="bottombar-accessory-text" id="t">{Text}</span></div></nav>""", 2 },
        { "a chip", $"""<span class="chip" id="c" style="max-width:140px"><span class="chip-label" id="t">{Text}</span></span>""", 0 },
        { "an event block", $"""<div style="position:relative;width:200px;height:300px" id="c"><a class="cal-block" href="#" style="--cal-span:1"><span class="cal-event-title" id="t">{Text}</span></a></div>""", 0 },
        { "an option's note", $"""<div class="form-combo-option" style="width:200px" id="c"><span><span class="form-combo-option-text">Name</span><span class="form-combo-option-note" id="t">{Text}</span></span></div>""", 0 },
        { "a truncated inline block", $"""<p id="c" style="width:300px">Before <span class="text-truncate" style="display:inline-block;max-width:120px" id="t">{Text}</span> after</p>""", 0 },
        { "a link preview's summary", $"""<div style="width:360px" id="c"><a class="link-preview" href="#"><span class="link-preview-body"><strong>Title</strong><span id="t">{Text} {Text}</span></span></a></div>""", 2 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task A_label_that_ends_in_an_ellipsis_or_a_clamp_holds(string name, string markup, int lines)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($"<div style=\"padding:60px\">{markup}</div>");
        await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
        await Js.Settle(page);
        var m = await page.EvaluateAsync<double[]>("""
            () => { const t = document.getElementById('t'), c = document.getElementById('c'), s = getComputedStyle(t), r = t.getBoundingClientRect(), k = c.getBoundingClientRect();
                    const clipped = v => v === 'hidden' || v === 'clip';
                    return [r.right - k.right, r.width, k.width, clipped(s.overflowX) ? 1 : 0, clipped(s.overflowY) ? 1 : 0, r.height, parseFloat(s.lineHeight) || 0, t.scrollWidth - t.clientWidth, t.scrollHeight - t.clientHeight]; }
            """);
        Assert.True(m[0] <= 1, $"{name}: the label ends {m[0]:0.0}px past its container ({m[1]:0.0}px wide in {m[2]:0.0}px).");
        Assert.True(m[3] > 0.5, $"{name}: nothing clips the label on the inline axis.");
        if (lines > 0)
        {
            Assert.True(m[4] > 0.5, $"{name}: the label is clamped to {lines} lines and its block axis is not clipped, so the lines past them are painted.");
            Assert.True(m[5] <= lines * m[6] + 1, $"{name}: the clamp to {lines} lines is {m[5]:0.0}px high, over {lines} lines of {m[6]:0.0}px.");
        }
        Assert.Empty(errors);
    }
}
