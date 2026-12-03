using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The text and control defaults every page gets: titles that balance their lines, running text that
/// avoids a last line of one word, the native controls' own accent, and a page that keeps room for its
/// scrollbar.
/// </summary>
public class TypographyDefaultsTests : ScriptTestBase
{
    private const string Fixture = """
        <div class="layout"><div class="content">
          <div class="page" id="page">
            <h1 id="h1">A long page title that has to wrap onto a second line somewhere</h1>
            <h2 id="h2">A section</h2>
            <div class="card"><div class="card-head"><h3 id="h3">Card title</h3></div></div>
            <div class="prose" id="prose"><p id="prose-p">Running text.</p><ul><li id="prose-li">An item</li></ul></div>
            <div class="markdown-body"><p id="md-p">Rendered text.</p></div>
            <div class="empty-state"><div class="empty-state-title" id="empty">Nothing here yet</div></div>
          </div>
        </div></div>
        """;

    [Fact]
    public async Task Titles_balance_and_running_text_avoids_a_lonely_last_word()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);

        var values = await page.EvaluateAsync<Dictionary<string, string>>("""
            () => Object.fromEntries(['h1', 'h2', 'h3', 'empty', 'prose-p', 'prose-li', 'md-p'].map(id => [id, getComputedStyle(document.getElementById(id)).textWrap]))
            """);

        foreach (var id in new[] { "h1", "h2", "h3", "empty" })
            Assert.Contains("balance", values[id], StringComparison.Ordinal);
        foreach (var id in new[] { "prose-p", "prose-li", "md-p" })
            Assert.Contains("pretty", values[id], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_page_keeps_room_for_its_scrollbar_and_native_controls_take_the_on_colour()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);

        Assert.Equal("stable", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('page')).scrollbarGutter"));

        var accent = await page.EvaluateAsync<string[]>("""
            () => {
              const probe = document.createElement('i');
              probe.style.color = 'var(--control-on)';
              document.body.append(probe);
              const on = getComputedStyle(probe).color;
              probe.remove();
              return [getComputedStyle(document.documentElement).accentColor, on];
            }
            """);
        Assert.Equal(accent[1], accent[0]);
    }

    [Fact]
    public async Task A_workflow_pans_both_ways_at_once_where_the_engine_has_the_property()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("<ol class=\"workflow\" id=\"w\"><li>One</li></ol>");

        // Chromium is the only engine that has scroll-axis-lock; elsewhere the line is ignored and nothing breaks.
        var supported = await page.EvaluateAsync<bool>("() => CSS.supports('scroll-axis-lock', 'none')");
        if (!supported) return;
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('w')).scrollAxisLock"));
    }
}
