using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>&lt;mark&gt;</c> picks a passage out of running text (06-base-elements.css): the brand tint under the page's
/// ink with a line beneath, both ends on every line of one that wraps, and a ring on the one
/// <c>aria-current</c> names. TintedTextContrastTests measures its contrast in every theme.
/// </summary>
public class MarkedPassageTests : ScriptTestBase
{
    private const string Fixture = """
        <div style="width:260px">
          <p id="plain">Refunds are paid within five working days of the item reaching the warehouse, by the method it was paid with.</p>
          <p id="marked">Refunds are paid <mark id="long">within five working days of the item reaching the warehouse, by the method it was paid with</mark>.</p>
          <div class="prose"><p>Returns are <mark id="in-prose">free within <a href="#t">30 days</a> <code>EU</code></mark> and <mark id="current" aria-current="true">free for members</mark>, <mark id="off" aria-current="false">always</mark>.</p></div>
          <div class="markdown-body"><p>Returns are <mark id="in-markdown">free within <a href="#t">30 days</a> <code>EU</code></mark>.</p></div>
          <div class="chat"><div class="chat-message"><div class="chat-body"><div class="chat-bubble">Returns are <mark id="in-chat">free</mark>.</div></div></div></div>
        </div>
        """;

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public async Task A_marked_passage_wears_the_tokens_wherever_it_stands(string variant)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await Js.Run(page, $"document.documentElement.dataset.variant = '{variant}'");

        var wrong = await page.EvaluateAsync<string[]>("""
            () => {
                const probe = document.createElement('i');
                document.body.append(probe);
                const token = t => { probe.style.color = `var(${t})`; return getComputedStyle(probe).color; };
                const out = [];
                for (const el of document.querySelectorAll('mark')) {
                    const s = getComputedStyle(el), is = (what, got, want) => { if (got !== want) out.push(`${el.id} ${what} ${got}, not ${want}`); };
                    is('ink', s.color, token('--fg'));
                    is('tint', s.backgroundColor, token('--brand-tint-strong'));
                    is('line', s.borderBottomWidth + ' ' + s.borderBottomStyle, '2px solid');
                    is('line colour', s.borderBottomColor, token('--brand-soft'));
                    is('ring', s.outlineStyle, el.id === 'current' ? 'solid' : 'none');
                    is('break', s.boxDecorationBreak || s.webkitBoxDecorationBreak, 'clone');
                    const a = el.querySelector('a');
                    if (a) { is('link', getComputedStyle(a).color, s.color); is('link line', getComputedStyle(a).textDecorationLine, 'underline'); }
                    const code = el.querySelector('code');
                    if (code) is('code', getComputedStyle(code).color, s.color);
                }
                return out;
            }
            """);

        Assert.True(wrong.Length == 0, $"{Engine}, {variant}: " + string.Join("; ", wrong));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_passage_that_wraps_leaves_the_line_height_alone()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);
        var read = await page.EvaluateAsync<double[]>("""
            () => {
                const p = document.getElementById('marked');
                return [document.getElementById('long').getClientRects().length, p.getBoundingClientRect().height / parseFloat(getComputedStyle(p).lineHeight),
                    document.getElementById('plain').getBoundingClientRect().height / parseFloat(getComputedStyle(p).lineHeight)];
            }
            """);
        Assert.True(read[0] > 1, "The passage did not wrap, so the fixture tests nothing about wrapping.");
        Assert.Equal(Math.Round(read[1]), read[1], 0.02);
        Assert.InRange(read[1], read[2], read[2] + 1.02);
    }

    [Fact]
    public async Task On_paper_the_line_stays()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);
        await Js.Run(page, "document.documentElement.dataset.variant = 'light'");
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        // A browser prints no backgrounds unless the reader asks for them; a border it does.
        var line = await page.EvaluateAsync<double>("""
            () => { const s = getComputedStyle(document.getElementById('in-prose')); return s.borderBottomStyle === 'solid' ? sednaColour.ratio(s.borderBottomColor, 'rgb(255, 255, 255)') : 0; }  // colour-literal: paper
            """);
        Assert.True(line >= 3, $"{Engine}: the line under a passage is {line:0.00}:1 on paper.");
    }

    [Fact]
    public async Task In_forced_colours_a_passage_is_told_from_the_text_and_the_current_one_from_the_rest()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open(Fixture, head: StylesheetTag, forcedColors: ForcedColors.Active);
        var read = await page.EvaluateAsync<string[]>("""
            () => ['in-prose', 'current'].map(id => {
                const s = getComputedStyle(document.getElementById(id));
                return `${s.borderBottomStyle} ${s.borderBottomColor === getComputedStyle(document.body).backgroundColor ? 'unseen' : 'seen'} ${s.outlineStyle}`;
            })
            """);
        Assert.Equal(["solid seen none", "solid seen solid"], read);
    }
}
