using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// Where a rule for many parts meets a part with a rule of its own, the part keeps its own: the
/// rail's icons wait for the width, a bar in a card sticks beside a table, a refused link is not
/// followed.
/// </summary>
public class SharedStateReachTests : ScriptTestBase
{
    [BrowserFact]
    public async Task A_sidebars_icons_stay_in_place_while_its_width_moves()
    {
        var (page, errors) = await OpenStyled("""
            <aside class="sidebar" id="side"><nav class="nav"><div class="nav-section">
              <a class="nav-link" href="#a"><i id="icon">x</i><span>Orders</span></a>
            </div></nav></aside>
            """);
        // The transitions are held at a point of their own time, so no clock decides what is measured.
        var x = await page.EvaluateAsync<double[]>("""
            async () => {
              const side = document.getElementById('side'), icon = document.getElementById('icon');
              const at = () => icon.getBoundingClientRect().x;
              const out = [at()];
              side.classList.add('collapsed');
              side.getBoundingClientRect();
              const moves = document.getAnimations().filter(a => a.timeline === document.timeline);
              for (const m of moves) m.pause();
              for (const t of [20, 60]) { for (const m of moves) m.currentTime = t; out.push(at()); }
              for (const m of moves) m.finish();
              out.push(side.getBoundingClientRect().width);
              return out;
            }
            """);
        Assert.Equal(x[0], x[1], 1);
        Assert.Equal(x[0], x[2], 1);
        Assert.True(x[3] < 100, $"The sidebar did not collapse: {x[3]}px.");
        Assert.Empty(errors);
    }

    [BrowserTheory]
    [InlineData("card-body", "form-actions form-actions--sticky", false)]
    [InlineData("card-body", "toolbar toolbar--sticky", true)]
    [InlineData("tab-panel", "toolbar toolbar--sticky", true)]
    public async Task A_bar_that_sticks_beside_a_table_in_a_card_stays_in_view(string part, string bar, bool first)
    {
        var rows = string.Concat(Enumerable.Range(1, 60).Select(i => $"<tr><td>{i}</td></tr>"));
        var row = $"""<div class="{bar}" id="bar"><button class="btn" type="button">Save</button></div>""";
        var table = $"""<table class="table"><tbody>{rows}</tbody></table>""";
        var (page, errors) = await OpenStyled($"""
            <div class="sedna-scroll" id="box" style="height:400px"><div class="card"><div class="{part}">{(first ? row + table : table + row)}</div></div></div>
            """);
        await Js.Run(page, "() => { document.getElementById('box').scrollTop = 300; }");
        await Js.Frames(page, 3);
        Assert.True(await page.EvaluateAsync<bool>("""
            () => {
              const box = document.getElementById('box').getBoundingClientRect(), bar = document.getElementById('bar').getBoundingClientRect();
              return bar.top >= box.top - 1 && bar.bottom <= box.bottom + 1;
            }
            """));
        Assert.Empty(errors);
    }

    [BrowserTheory]
    [InlineData("page-link")]
    [InlineData("menu-item")]
    public async Task A_link_that_is_refused_is_not_followed_by_a_click(string part)
    {
        var (page, _) = await OpenStyled($"""<a class="{part}" id="link" href="#gone" aria-disabled="true">Next</a>""");
        var box = (await page.Locator("#link").BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        Assert.Equal("", await page.EvaluateAsync<string>("() => location.hash"));
    }

    [BrowserFact]
    public async Task A_part_keeps_its_own_padding_ring_and_colour()
    {
        var (page, errors) = await OpenStyled("""
            <table class="table"><tbody><tr class="tr-detail"><td id="cell">Detail</td></tr></tbody></table>
            <div class="gallery"><button class="media-open" type="button" id="open"><img alt="Plan"></button></div>
            <div class="series-danger"><span class="chip"><span class="chip-dot" id="dot"></span>Open</span></div>
            <span class="chip"><span class="chip-dot" id="plain"></span>Open</span>
            <div class="progress-ring" id="plain-ring"></div><div class="progress-ring series-brand" id="ring"></div>
            <div class="dropzone"><p><a href="#help" id="help">Which files?</a></p><input type="file" aria-label="Files"></div>
            """);
        await page.Keyboard.PressAsync(Keys.Tab);
        await page.FocusAsync("#open");
        var r = await page.EvaluateAsync<string[]>("""
            () => {
              const s = id => getComputedStyle(document.getElementById(id));
              const h = document.getElementById('help').getBoundingClientRect();
              return [s('cell').paddingInlineStart, s('open').outlineStyle, String(s('dot').backgroundColor === s('plain').backgroundColor),
                      String(s('ring').color === s('plain-ring').color), document.elementFromPoint(h.x + h.width / 2, h.y + h.height / 2).id];
            }
            """);
        Assert.Equal(["0px", "solid", "true", "true", "help"], r);
        Assert.Empty(errors);
    }
}
