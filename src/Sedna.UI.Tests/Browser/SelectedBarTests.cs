using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// The bar at the inline start of a selected row is a box of its own, on every row that has one.
/// </summary>
/// <remarks>
/// It was <c>box-shadow: inset 3px 0 0</c>. A phone that zooms or scrolls to a fraction of a pixel
/// showed a sliver of that shadow along the row's top or bottom edge. Desktop engines do not
/// reproduce it, so the shadow is banned by its form.
/// </remarks>
public class SelectedBarTests : ScriptTestBase
{
    // An inset shadow moved sideways with no blur and no spread: a bar drawn as a shadow.
    private static readonly Regex Sideways = new(
        @"inset\s+(?!0(?:px)?\s)(?:var\([^;]*?\)|calc\([^;]*?\)|-?[\d.]+\w*)\s+0(?:px)?\s+0(?:px)?\s+(?!-?[\d.])",
        RegexOptions.Compiled);

    [Theory]
    [InlineData("box-shadow: inset 3px 0 0 var(--selected);", true)]
    [InlineData("box-shadow: inset var(--bar-x, 3px) 0 0 var(--selected);", true)]
    [InlineData("box-shadow: inset 1px 0 0 var(--surface-strong);", true)]
    [InlineData("box-shadow: inset 0 0 0 1px var(--selected);", false)]
    [InlineData("box-shadow: 0 1px 0 var(--border);", false)]
    [InlineData("box-shadow: inset 0 1px 2px var(--border);", false)]
    public void The_scan_knows_a_bar_drawn_as_a_shadow(string css, bool bar) => Assert.Equal(bar, Sideways.IsMatch(css));

    [Fact]
    public void No_bar_is_drawn_as_an_inset_shadow()
    {
        var found = Sideways.Matches(Assets.Css).Select(m => m.Value).ToList();
        Assert.True(found.Count == 0,
            "An inset shadow shows a sliver along the box's other edges on a phone. Draw the bar as a pseudo-element, as "
            + $"69-selected-bar.css does:{Environment.NewLine}{string.Join(Environment.NewLine, found)}");
    }

    private const string Rows = """
        <div dir="DIR" style="width:360px">
          <aside class="sidebar"><nav class="nav"><a class="nav-link" id="link" href="#a" aria-current="page"><i class="ri-inbox-line"></i><span>Orders</span></a></nav></aside>
          <aside class="sidebar sidebar--areas">
            <div class="nav-areas"><nav class="nav-areas-list">
              <button class="nav-area" id="area" type="button" aria-expanded="true"><i class="ri-inbox-line"></i><span>Orders</span></button>
              <a class="nav-area" id="area-link" href="#b" aria-current="true"><i class="ri-inbox-line"></i><span>Stock</span></a>
              <button class="nav-area" id="area-off" type="button" aria-expanded="false"><i class="ri-inbox-line"></i><span>People</span></button>
            </nav></div>
            <nav class="nav"><a class="nav-link" id="in-area" href="#c" aria-current="page"><i class="ri-inbox-line"></i><span>Open</span></a></nav>
          </aside>
          <ul class="list">
            <li><a class="list-row" id="row" href="#d" aria-current="true">Row</a></li>
            <li class="list-item" id="item"><a class="list-row" id="item-row" href="#e" aria-current="true">Row</a><button class="btn" type="button">More</button></li>
          </ul>
          <ul class="list list--cards">
            <li><a class="list-row" id="card" href="#f" aria-current="true">Row</a></li>
            <li class="list-item" id="card-item"><a class="list-row" href="#g" aria-current="true">Row</a></li>
          </ul>
          <details class="media-transcript" open><summary>Transcript</summary><ol><li id="line" aria-current="true"><span>0:01</span><span>Words</span></li></ol></details>
          <table class="table"><tbody><tr aria-selected="true"><td id="cell">One</td><td>Two</td></tr></tbody></table>
          <table class="table table--stack"><tbody><tr aria-selected="true"><td id="stack-cell" data-label="Name">One</td><td>Two</td></tr></tbody></table>
        </div>
        """;

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Every_selected_row_has_one_bar_at_its_inline_start(string dir)
    {
        var (page, _) = await OpenStyled(Rows.Replace("DIR", dir, StringComparison.Ordinal));
        var faults = await page.EvaluateAsync<string[]>("""
            dir => {
                const out = [], start = dir === 'rtl' ? 'right' : 'left';
                const colour = name => { const p = document.createElement('i'); p.style.color = `var(${name})`; document.body.append(p); const c = getComputedStyle(p).color; p.remove(); return c; };
                const bar = id => getComputedStyle(document.getElementById(id), id === 'item-row' ? '::after' : '::before');
                const has = { link: '--sidebar-active', area: '--sidebar-active', 'area-link': '--sidebar-active',
                    row: '--selected', 'item-row': '--selected', line: '--selected', cell: '--selected', 'stack-cell': '--selected' };
                for (const [id, token] of Object.entries(has)) {
                    const e = document.getElementById(id), s = bar(id);
                    if (s.content === 'none' || s.position !== 'absolute') { out.push(`${id}: no bar`); continue; }
                    if (s.width !== '3px' || s[start] !== '0px') out.push(`${id}: ${s.width} wide, ${s[start]} from the ${start}`);
                    if (s.backgroundColor !== colour(token)) out.push(`${id}: ${s.backgroundColor}, not ${token}`);
                    if (parseFloat(s.height) < e.clientHeight - 0.5) out.push(`${id}: ${s.height} of ${e.clientHeight}`);
                    if (getComputedStyle(id === 'item-row' ? e.parentElement : e).position === 'static') out.push(`${id}: the bar is placed against something else`);
                }
                for (const id of ['area-off', 'in-area', 'item', 'card', 'card-item'])
                    if (bar(id).content !== 'none') out.push(`${id}: a bar it should not have`);
                return out;
            }
            """, dir);
        Assert.True(faults.Length == 0, string.Join("\n", faults));
    }

    [BrowserFact]
    public async Task A_stacked_row_is_a_card_with_a_ring_and_keeps_its_label()
    {
        var (page, _) = await OpenStyled(Rows.Replace("DIR", "ltr", StringComparison.Ordinal));
        await page.SetViewportSizeAsync(390, 800);
        var state = await page.EvaluateAsync<string[]>("""
            () => {
                const cell = document.getElementById('stack-cell'), label = getComputedStyle(cell, '::before'), row = getComputedStyle(cell.parentElement);
                return [label.content, label.position, row.outlineStyle, String(row.outlineColor === row.borderTopColor)];
            }
            """);
        Assert.Equal(["\"Name\"", "static", "solid", "true"], state);
    }

    [BrowserTheory]
    [InlineData("dark", "")]
    [InlineData("light", "")]
    [InlineData("dark", "more")]
    [InlineData("light", "more")]
    public async Task The_current_area_opens_into_the_panel_and_the_rail_stands_apart(string theme, string contrast)
    {
        var (page, _) = await OpenStyled(Rows.Replace("DIR", "ltr", StringComparison.Ordinal));
        await page.AddStyleTagAsync(new() { Content = "* { transition: none !important; }" });
        await Js.Run(page, "([t, c]) => { const d = document.documentElement.dataset; if (t === 'light') d.variant = t; if (c) d.contrast = c; }",
            new[] { theme, contrast });
        var faults = await page.EvaluateAsync<string[]>("""
            () => {
                const out = [], paint = s => getComputedStyle(document.querySelector(s));
                const side = paint('.sidebar--areas').backgroundColor, area = paint('#area');
                if (area.backgroundColor !== side) out.push(`the area is ${area.backgroundColor}, the sidebar ${side}`);
                if (area.borderTopLeftRadius !== '0px') out.push('the area is rounded');
                const a = document.getElementById('area').getBoundingClientRect(), rail = document.querySelector('.nav-areas').getBoundingClientRect();
                if (a.left !== rail.left || a.right !== rail.right) out.push(`the area is ${a.left}-${a.right} in a rail of ${rail.left}-${rail.right}`);
                const wash = paint('.nav-areas').backgroundColor;
                if (/, 0\)|\/ 0\)|^transparent$/.test(wash)) out.push(`the rail has no shade: ${wash}`);
                return out;
            }
            """);
        Assert.True(faults.Length == 0, string.Join("\n", faults));
    }
}
