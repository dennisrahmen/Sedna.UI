using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A frame row one --topbar-height high keeps its words on one line each, cut short with an
/// ellipsis, so nothing spills out of the row.
/// </summary>
/// <remarks>
/// On a 375px screen the catalogue's "Quiet text" header wrapped its eyebrow, its line of state
/// and "Last sync 2 minutes ago" onto second lines, and the bar clipped them in half. The brand
/// and the area panel's title, the other rows of that height, did the same with a long name.
/// </remarks>
public class FrameRowTextTests : ScriptTestBase
{
    private const string Markup =
        """
        <div style="inline-size: 375px">
          <header class="topbar" id="topbar">
            <div class="topbar-section">
              <span class="sedna-col sedna-gap-0">
                <span class="eyebrow">Technical overview of the north depot</span>
                <span class="text-sm">Server running since 08:14 without a restart</span>
              </span>
            </div>
            <div class="topbar-spacer"></div>
            <div class="topbar-section">
              <span class="text-muted">Last sync 2 minutes ago from the order feed</span>
              <div class="menu-anchor">
                <button class="btn btn--ghost btn--icon" type="button" data-menu-toggle aria-expanded="false" aria-label="More"><i class="ri-more-line"></i></button>
                <div class="menu" id="menu" hidden><button class="menu-item" type="button">Refresh every order feed and the depot board now</button></div>
              </div>
            </div>
          </header>
        </div>
        <aside class="sidebar" style="position: static; inline-size: 240px; display: flex; flex-direction: column">
          <div class="brand" id="brand">
            <div class="brand-logo" style="background: var(--brand-solid)"></div>
            <div class="brand-text"><strong>Dispatch Console for Regional Warehouses</strong><span class="brand-sub">Northwind Retail Distribution</span></div>
          </div>
          <div class="nav-area-title" id="title">Orders awaiting their first response today</div>
        </aside>
        """;

    public static TheoryData<string> Rows() => new() { "topbar", "brand", "title" };

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task Every_word_in_a_fixed_height_row_stays_inside_it(string id)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Markup);
        await Js.Settle(page);

        var spills = await page.EvaluateAsync<string[]>($$"""
            () => {
              const row = document.getElementById('{{id}}');
              const r = row.getBoundingClientRect();
              const out = [];
              if (row.scrollHeight > row.clientHeight + 0.5) out.push(`the row scrolls ${row.scrollHeight - row.clientHeight}px`);
              for (const el of row.querySelectorAll('*')) {
                if (el.closest('.menu')) continue;
                const b = el.getBoundingClientRect();
                if (b.height === 0) continue;
                if (b.top < r.top - 0.5 || b.bottom > r.bottom + 0.5)
                  out.push(`${el.className || el.tagName} spans ${b.top}–${b.bottom} in a row at ${r.top}–${r.bottom}`);
              }
              // A word that is the row's own text has no box of its own to spill: count its lines.
              for (const el of [row, ...row.querySelectorAll('*')]) {
                if (el.closest('.menu') || el.children.length > 0 || !el.textContent.trim()) continue;
                const range = document.createRange();
                range.selectNodeContents(el);
                const lines = new Set([...range.getClientRects()].map(q => Math.round(q.top)));
                if (lines.size > 1) out.push(`${el.className || el.tagName} wraps onto ${lines.size} lines`);
              }
              return out;
            }
            """);
        Assert.True(spills.Length == 0, $"#{id}: {string.Join("; ", spills)}");

        var cut = await page.EvaluateAsync<string[]>($$"""
            () => {
              const row = document.getElementById('{{id}}');
              const leaves = [row, ...row.querySelectorAll('*')]
                .filter(el => !el.closest('.menu') && el.children.length === 0 && el.textContent.trim() && el.scrollWidth > el.clientWidth + 0.5);
              return leaves.filter(el => getComputedStyle(el).textOverflow !== 'ellipsis').map(el => el.className || el.tagName);
            }
            """);
        Assert.True(cut.Length == 0, $"#{id}: cut short without an ellipsis: {string.Join(", ", cut)}");
        Assert.Empty(errors);
        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task A_menu_opened_from_the_bar_sets_its_own_lines()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Markup);
        await Js.Settle(page);
        var whiteSpace = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('menu')).whiteSpace");
        Assert.Equal("normal", whiteSpace);
        Assert.Empty(errors);
        await page.Context.CloseAsync();
    }
}
