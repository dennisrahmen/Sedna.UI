using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A frame row's sentence may take two lines inside its bar and is cut after them; the text of a clickable
/// row and of a tree row can be selected; and the last line of a clamped code block can be read in full.
/// </summary>
public class WrapAndSelectTests : ScriptTestBase
{
    private const string Sentence = "Orders are read from the depot feed and may be a few minutes behind while the nightly import of every region is still running on the build server";

    [Fact]
    public async Task A_wrapping_topbar_section_shows_two_lines_inside_the_bar_and_a_plain_one_shows_one()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div style="inline-size: 420px">
              <header class="topbar" id="bar"><div class="topbar-section topbar-section--wrap" id="wrap"><span id="a">Orders are read from the <b>depot feed</b> and may be a few minutes behind while the <em>nightly import</em> of every region is still running on the build server</span></div>
              <div class="topbar-spacer"></div></header>
              <header class="topbar"><div class="topbar-section" id="plain"><span id="b">{Sentence}</span></div><div class="topbar-spacer"></div></header>
            </div>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            () => {
              // The lines shown: the distinct tops of the text that lies inside the element's box.
              const lines = id => {
                const e = document.getElementById(id), box = e.getBoundingClientRect();
                const range = document.createRange(); range.selectNodeContents(e);
                const centres = [...range.getClientRects()].filter(r => r.bottom <= box.bottom + 0.5 && r.height > 0).map(r => (r.top + r.bottom) / 2).sort((a, b) => a - b); return centres.filter((c, i) => i === 0 || c - centres[i - 1] > 4).length;
              };
              const bar = document.getElementById('bar').getBoundingClientRect(), a = document.getElementById('a').getBoundingClientRect();
              const shown = [lines('a'), lines('b'), a.top - bar.top, bar.bottom - a.bottom];
              // Without the clamp the text is taller: it was cut. Not read from scrollHeight, which leaves
              // out the lines a standard line-clamp cuts in an engine that has it.
              const text = document.getElementById('a');
              text.style.setProperty('-webkit-line-clamp', 'none'); text.style.setProperty('line-clamp', 'none');
              return [...shown, text.getBoundingClientRect().height > a.height + 1 ? 1 : 0];
            }
            """);
        Assert.Equal(2, r[0]);
        Assert.Equal(1, r[1]);
        Assert.True(r[2] >= -0.5 && r[3] >= -0.5, "The two lines stand inside the bar.");
        Assert.Equal(1, r[4]);
    }

    [Theory]
    [InlineData(1200)]
    [InlineData(575)]
    public async Task What_stands_beside_a_wrapping_section_keeps_its_width_and_the_text_keeps_its_size(int width)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div style="inline-size: {width}px"><header class="topbar">
              <div class="topbar-section topbar-section--wrap"><span id="a">Technical overview, the server has been running since the seventh of December at 08:15:42</span></div>
              <div class="topbar-section" data-beside><span>Alex Fischer</span></div>
              <button class="btn btn--ghost" type="button" data-beside>Members</button>
            </header></div>
            <header class="topbar" style="inline-size: 3000px"><div class="topbar-section" data-free><span id="plain">Alex Fischer</span></div><button class="btn btn--ghost" type="button" data-free>Members</button></header>
            """);
        var r = await page.EvaluateAsync<double[]>("""
            () => {
              const w = s => [...document.querySelectorAll(s)].map(e => e.getBoundingClientRect().width), size = i => parseFloat(getComputedStyle(document.getElementById(i)).fontSize);
              return [...w('[data-beside]'), ...w('[data-free]'), size('a'), size('plain')];
            }
            """);
        // Exact: a tenth of a pixel less ends the text in an ellipsis.
        Assert.Equal(r[2], r[0], 0.01);
        Assert.Equal(r[3], r[1], 0.01);
        Assert.Equal(r[5], r[4]);
    }

    [Fact]
    public async Task A_wide_voice_caption_keeps_a_sentence_on_one_line()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div class="voice-session" style="inline-size: 1200px"><p class="voice-caption" id="narrow"><span>The late truck is at dock 4 now, and the vacuum starts after it</span></p>
            <p class="voice-caption voice-caption--wide" id="wide"><span>The late truck is at dock 4 now, and the vacuum starts after it</span></p></div>
            """);
        var lines = await page.EvaluateAsync<int[]>("() => ['narrow', 'wide'].map(i => document.querySelector('#' + i + ' span').getClientRects().length)");
        Assert.True(lines[0] > 1);
        Assert.Equal(1, lines[1]);
    }

    [Fact]
    public async Task A_wrapping_bottombar_accessory_takes_two_lines()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div style="inline-size: 300px"><nav class="bottombar" style="position: static"><div class="bottombar-accessory bottombar-accessory--wrap">
              <i class="ri-upload-cloud-2-line"></i><span class="bottombar-accessory-text" id="t">{Sentence}</span></div></nav></div>
            """);
        var lines = await page.EvaluateAsync<int>("() => { const e = document.getElementById('t'), box = e.getBoundingClientRect(); const range = document.createRange(); range.selectNodeContents(e); const centres = [...range.getClientRects()].filter(r => r.bottom <= box.bottom + 0.5 && r.height > 0).map(r => (r.top + r.bottom) / 2).sort((a, b) => a - b); return centres.filter((c, i) => i === 0 || c - centres[i - 1] > 4).length; }");
        Assert.Equal(2, lines);
    }

    [Fact]
    public async Task The_text_of_a_clickable_row_and_a_tree_row_can_be_selected()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <table class="table"><tbody><tr class="tr-clickable" id="row" tabindex="0"><td>ORD-4212</td></tr></tbody></table>
            <ul class="tree" role="tree" aria-label="Teams"><li role="treeitem" tabindex="0"><div class="tree-row" id="tree"><span class="tree-toggle"></span>Operations</div></li></ul>
            """);
        var r = await page.EvaluateAsync<string[]>("() => ['row', 'tree'].map(id => { const c = getComputedStyle(document.getElementById(id)); return c.userSelect + '|' + c.webkitUserSelect; })");
        Assert.All(r, v => Assert.DoesNotContain("none", v, StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_last_line_of_a_clamped_code_block_stands_above_the_lip_at_the_end_of_the_scroll()
    {
        if (NoBrowser) return;
        var lines = string.Join("\n", Enumerable.Range(1, 30).Select(i => $"line {i}"));
        var (page, _) = await OpenStyled($"""
            <div class="code-block code-block--clamped" style="--code-clamp: 180px; inline-size: 400px">
              <pre tabindex="0" id="pre"><code id="code">{lines}</code></pre>
              <div class="code-block-lip"><button class="code-block-expand" type="button" data-code-expand aria-expanded="false"><span>Show all</span></button></div>
            </div>
            """);
        await Js.Run(page, "() => { const p = document.getElementById('pre'); p.scrollTop = p.scrollHeight; }");
        await Js.Frames(page, 3);
        var gap = await page.EvaluateAsync<double>("""
            () => {
              const range = document.createRange(); range.selectNodeContents(document.getElementById('code'));
              const rects = range.getClientRects(); const last = rects[rects.length - 1];
              return document.querySelector('.code-block-lip').getBoundingClientRect().top - last.bottom;
            }
            """);
        Assert.True(gap >= -0.5, $"The last line stands {-gap}px under the lip.");
    }
}
