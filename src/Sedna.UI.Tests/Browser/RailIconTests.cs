using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// In the collapsed rail, toggled or forced, only a link's words go: what stands in the icon's place stays, and a
/// count of up to three digits leaves the icon readable.
/// </summary>
public class RailIconTests : ScriptTestBase
{
    private static readonly string[] Icons =
    [
        "<i class='ri-inbox-line' data-icon></i>",
        "<span class='count-host' data-icon><i class='ri-inbox-line'></i><span class='count-badge'></span></span>",
        "<span class='avatar avatar--sm' data-icon>AF</span>",
    ];

    private static string Rail(bool forced) => $"""
        <div class="layout {(forced ? "layout--responsive" : "")}" style="height:800px"><aside class="sidebar {(forced ? "" : "collapsed")}"><nav class="nav"><div class="nav-scroll">
        {string.Concat(Icons.Select(i => $"<a class='nav-link' href='#'>{i}<span data-word>Orders</span></a><details class='nav-group'><summary>{i}<span data-word>Orders</span></summary></details>"))}
        {string.Concat(new[] { "3", "23", "128" }.Select(n => $"<a class='nav-link' href='#'>{Icons[0]}<span data-word>Orders</span><span class='nav-count'>{n}</span></a><details class='nav-group'><summary>{Icons[0]}<span data-word>Orders</span><span class='nav-count'>{n}</span></summary></details>"))}
        </div></nav></aside><div class="content"></div></div>
        """;

    [BrowserTheory]
    [InlineData(false, "ltr")]
    [InlineData(false, "rtl")]
    [InlineData(true, "ltr")]
    [InlineData(true, "rtl")]
    public async Task The_words_go_and_the_icon_stays_readable(bool forced, string dir)
    {
        var (page, errors) = await OpenStyled(Rail(forced));
        await page.SetViewportSizeAsync(forced ? 800 : 1100, 900);
        await Js.Run(page, "dir => { document.documentElement.dir = dir; }", dir);
        await Js.Settle(page);
        var wrong = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.nav-link, .nav-group > summary')].flatMap((row, i) => {
              const box = e => e.getBoundingClientRect(), out = [], r = box(row), icon = box(row.querySelector('[data-icon]'));
              const say = what => out.push(`${row.tagName} ${i}: ${what}`);
              if (icon.width < 12 || icon.height < 12) say(`its icon is ${icon.width} by ${icon.height}`);
              if (r.height < 28) say(`it is ${r.height} high`);
              if (Math.abs(icon.left + icon.width / 2 - r.left - r.width / 2) > 1.5) say('its icon is not in the middle');
              if (box(row.querySelector('[data-word]')).width > 1.5) say('its words show');
              const n = row.querySelector('.nav-count');
              if (n) {
                const c = box(n), w = Math.max(0, Math.min(c.right, icon.right) - Math.max(c.left, icon.left)), h = Math.max(0, Math.min(c.bottom, icon.bottom) - Math.max(c.top, icon.top));
                if (w * h > icon.width * icon.height / 3) say(`${n.textContent} covers ${Math.round(100 * w * h / icon.width / icon.height)}% of the icon`);
                if (c.left < r.left - 0.5 || c.right > r.right + 0.5 || c.top < r.top - 0.5) say(`${n.textContent} runs out of its row`);
              }
              return out;
            })
            """);
        Assert.True(wrong.Length == 0, string.Join(Environment.NewLine, wrong));
        Assert.Empty(errors);
    }
}
