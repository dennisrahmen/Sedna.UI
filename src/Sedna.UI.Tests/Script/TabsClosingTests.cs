using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// Tabs that can be closed: Delete presses the tab's close button, the app removes the tab, and the focus and the
/// selection go to a tab that is still there.
/// </summary>
public class TabsClosingTests : ScriptTestBase
{
    private static string Item(int n, bool on) => $"""
        <span class="tab-item" role="presentation">
          <button class="tab" type="button" role="tab" id="t{n}" aria-controls="p{n}" aria-selected="{(on ? "true" : "false")}" tabindex="{(on ? 0 : -1)}"><span class="text-truncate">Order {n}</span></button>
          <button class="tab-close" type="button" id="c{n}" tabindex="-1" aria-hidden="true"><i class="ri-close-line"></i></button>
        </span>
        """;

    private static string Strip(int selected, int count = 3) => $"""
        <div class="tabs-bar" style="width:420px"><div class="tabs" id="strip" role="tablist" aria-label="Orders" data-tabs>
          {string.Concat(Enumerable.Range(1, count).Select(n => Item(n, n == selected)))}
        </div><button class="btn btn--icon btn--sm" type="button" id="add" aria-label="Add">+</button></div>
        {string.Concat(Enumerable.Range(1, count).Select(n => $"""<div class="tab-panel" role="tabpanel" id="p{n}"{(n == selected ? "" : " hidden")}><button type="button" data-tab-close id="in{n}">Close</button></div>"""))}
        <button type="button" id="elsewhere">Elsewhere</button>
        """;

    /// <summary>An app whose click handler removes the tab and its panel, or, with <c>window.keep</c>, does not.</summary>
    private async Task<IPage> OpenApp(int selected, int count = 3)
    {
        var page = await Open(Strip(selected, count), head: StylesheetTag);
        await Js.Run(page, """
            () => {
              window.closeTab = n => { document.getElementById('t' + n).closest('.tab-item').remove(); document.getElementById('p' + n).remove(); };
              window.pressed = 0;
              document.querySelectorAll('.tab-close, [data-tab-close]').forEach(b => b.addEventListener('click', () => {
                window.pressed++;
                if (!window.keep) closeTab(b.id.replace(/\D/g, ''));
              }));
            }
            """);
        return page;
    }

    private static Task<string> Focused(IPage page) => page.EvaluateAsync<string>("() => document.activeElement.id");

    private static Task<string> Selected(IPage page) =>
        page.EvaluateAsync<string>("() => [...document.querySelectorAll('[role=tab][aria-selected=true]')].map(t => t.id).join()");

    [BrowserTheory]
    [InlineData(1, "Delete", "t2")]
    [InlineData(2, "Backspace", "t3")]
    [InlineData(3, "Delete", "t2")]
    public async Task Delete_closes_the_tab_and_the_next_one_or_the_last_is_selected_and_focused(int at, string key, string next)
    {
        var page = await OpenApp(at);
        await page.Locator($"#t{at}").FocusAsync();
        await page.Keyboard.PressAsync(key);

        Assert.Equal(next, await Focused(page));
        Assert.Equal(next, await Selected(page));
        Assert.True(await page.Locator("#" + next.Replace('t', 'p')).IsVisibleAsync());
    }

    [BrowserFact]
    public async Task Closing_another_tab_keeps_the_selection()
    {
        var page = await OpenApp(1);
        await page.Locator("#c3").ClickAsync();

        Assert.Equal("t1", await Selected(page));
        Assert.Equal("t1", await Focused(page));
    }

    [BrowserFact]
    public async Task The_last_tab_gone_the_focus_is_on_the_button_after_the_strip()
    {
        var page = await OpenApp(1, count: 1);
        await page.Locator("#t1").FocusAsync();
        await page.Keyboard.PressAsync("Delete");

        Assert.Equal("add", await Focused(page));
    }

    [BrowserFact]
    public async Task A_button_in_the_panel_closes_its_tab_and_the_focus_goes_to_the_next()
    {
        var page = await OpenApp(2);
        await page.Locator("#in2").ClickAsync();

        Assert.Equal("t3", await Selected(page));
        Assert.Equal("t3", await Focused(page));
    }

    [BrowserFact]
    public async Task A_tab_the_app_keeps_stays_and_one_it_closes_later_leaves_a_reader_who_moved_on_alone()
    {
        var page = await OpenApp(2);
        await Js.Run(page, "() => { window.keep = true; }");
        await page.Locator("#t2").FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        Assert.Equal("t2", await Focused(page));
        Assert.Equal("t2", await Selected(page));

        await page.Locator("#elsewhere").FocusAsync();
        await Js.Run(page, "() => closeTab(2)");
        Assert.Equal("t3", await Selected(page));
        Assert.Equal("elsewhere", await Focused(page));
    }

    [BrowserFact]
    public async Task A_disabled_close_button_and_a_tab_without_one_leave_Delete_alone()
    {
        var page = await OpenApp(1);
        await Js.Run(page, "() => { document.getElementById('c1').disabled = true; document.getElementById('c2').remove(); }");
        await page.Locator("#t1").FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        await page.Locator("#t2").FocusAsync();
        await page.Keyboard.PressAsync("Delete");

        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.pressed"));
    }

    [BrowserFact]
    public async Task In_a_managed_list_the_app_selects_and_the_focus_follows()
    {
        var page = await OpenApp(2);
        await Js.Run(page, """
            () => {
              document.getElementById('strip').setAttribute('data-tabs', 'managed');
              const remove = window.closeTab;
              window.closeTab = n => { remove(n); document.getElementById('t1').setAttribute('aria-selected', 'true'); };
            }
            """);
        await page.Locator("#t2").FocusAsync();
        await page.Keyboard.PressAsync("Delete");

        Assert.Equal("t1", await Selected(page));
        Assert.Equal("t1", await Focused(page));
    }

    [BrowserFact]
    public async Task A_tab_opened_as_the_selected_one_is_scrolled_into_view_and_the_add_button_stays()
    {
        var page = await OpenApp(1, count: 9);
        var inView = await page.EvaluateAsync<bool[]>("""
            async item => {
              const strip = document.getElementById('strip'), bar = strip.parentElement;
              document.getElementById('t1').setAttribute('aria-selected', 'false');
              strip.insertAdjacentHTML('beforeend', item);
              await new Promise(r => setTimeout(r, 0));
              const s = strip.getBoundingClientRect(), t = document.getElementById('t10').getBoundingClientRect();
              const a = document.getElementById('add').getBoundingClientRect(), b = bar.getBoundingClientRect();
              return [strip.scrollWidth > strip.clientWidth, t.right <= s.right + 1 && t.left >= s.left - 1, a.right <= b.right + 1 && a.left >= s.right - 1];
            }
            """, Item(10, on: true));

        Assert.Equal([true, true, true], inView);
    }

    [BrowserTheory]
    [InlineData("ltr", false)]
    [InlineData("rtl", false)]
    [InlineData("ltr", true)]
    public async Task The_close_button_lies_over_the_tabs_end_clear_of_a_long_name_and_the_strip_has_one_line(string dir, bool card)
    {
        var bar = Strip(1).Replace("Order 1", "A quarterly stock report with a very long name", StringComparison.Ordinal);
        var page = await Open(card
            ? $"""<div class="card" dir="{dir}"><div class="card-head card-head--tabs">{bar[..bar.IndexOf("<div class=\"tab-panel\"", StringComparison.Ordinal)]}</div></div>"""
            : $"""<div dir="{dir}">{bar}</div>""", head: StylesheetTag);

        var m = await page.EvaluateAsync<double[]>("""
            () => {
              const r = q => document.querySelector(q).getBoundingClientRect();
              const tab = r('#t1'), close = r('#c1'), name = r('#t1 .text-truncate'), strip = r('#strip'), bar = r('.tabs-bar');
              const rtl = getComputedStyle(document.getElementById('strip')).direction === 'rtl';
              const s = document.getElementById('strip');
              return [
                rtl ? close.left - tab.left : tab.right - close.right,
                rtl ? name.left - close.right : close.left - name.right,
                Math.abs((close.top + close.bottom) / 2 - (tab.top + tab.bottom - 2) / 2),
                Math.abs(strip.bottom - bar.bottom),
                s.scrollHeight - s.clientHeight,
              ];
            }
            """);

        Assert.True(m[0] >= 0, $"The button is {-m[0]}px past the tab's end.");
        Assert.True(m[1] >= 0, $"The name runs {-m[1]}px under the button.");
        Assert.True(m[2] <= 1.5, $"The button is {m[2]}px off the tab's middle.");
        Assert.True(m[3] < 0.5, $"The strip ends {m[3]}px from the bar's line.");
        Assert.True(m[4] <= 0, $"The strip scrolls {m[4]}px up and down.");
    }
}
