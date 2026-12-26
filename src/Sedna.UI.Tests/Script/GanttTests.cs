using System.Text.Json;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>The Gantt chart: bars where their days are, and a plan changed by pointer, key and button, which the app saves.</summary>
public class GanttTests : ScriptTestBase
{
    private const string Rows = """
        <tr data-gantt-task="all" data-gantt-kind="group" data-gantt-start="2026-03-02" data-gantt-end="2026-03-13"><th scope="row">All</th><td>2 to 13 March</td></tr>
        <tr data-gantt-task="a" data-gantt-start="2026-03-02" data-gantt-end="2026-03-05" data-gantt-progress="50"><th scope="row">Count</th><td>2 to 5 March</td></tr>
        <tr data-gantt-task="b" data-gantt-start="2026-03-09" data-gantt-end="2026-03-12" data-gantt-progress="0" data-gantt-after="a"><th scope="row">Move</th><td>9 to 12 March</td></tr>
        <tr data-gantt-task="c" data-gantt-start="2026-03-10" data-gantt-end="2026-03-13" data-gantt-tone="go"><th scope="row">Test</th><td>10 to 13 March</td></tr>
        <tr data-gantt-task="m" data-gantt-kind="milestone" data-gantt-start="2026-03-16" data-gantt-after="b"><th scope="row">Open</th><td>16 March</td></tr>
        """;

    private async Task<IPage> OpenPlan(string attributes = "data-gantt-edit", string rows = Rows, string dir = "ltr", int width = 1100)
    {
        var page = await Open($"""
            <main dir="{dir}" data-gantt-frame style="max-inline-size: {width}px"><button id="before">Before</button>
            <button data-gantt-action="later">Later</button><button data-gantt-action="longer">Longer</button><button data-gantt-action="more">More</button><button data-gantt-action="link">Link</button><button data-gantt-action="today">Today</button>
            <div class="gantt" id="g" data-gantt data-gantt-eager data-gantt-label="Plan" data-gantt-today="2026-03-06" {attributes}>
            <table class="table"><thead><tr><th scope="col">Task</th><th scope="col">Dates</th></tr></thead><tbody>{rows}</tbody></table></div>
            <p id="said" data-gantt-announce="{"{task}: {start} to {end}, {progress}"}"></p><p id="linked" data-gantt-announce-link="{"{from} then {to}"}"></p><p id="unlinked" data-gantt-announce-unlink="{"{from} not {to}"}"></p></main>
            """, head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await Js.Run(page, """
            () => { window.log = []; ['change', 'link', 'select'].forEach(n => document.addEventListener('sedna-gantt-' + n, e => log.push(n + ' ' + JSON.stringify(e.detail)))); }
            """);
        await page.WaitForSelectorAsync("#g[data-gantt-state=ready], #g[data-gantt-state=empty]", new() { State = WaitForSelectorState.Attached });
        return page;
    }

    private static Task<string[]> Log(IPage page) => page.EvaluateAsync<string[]>("() => window.log.splice(0)");
    private static ILocator Bar(IPage page, string name) => page.Locator($".gantt-bar[aria-label^='{name}']");
    private static string Change(string task, string start, string end, int? progress) =>
        "change " + JsonSerializer.Serialize(new { task, start, end, progress });

    /// <summary>The first and last day a bar covers, read from where it is drawn.</summary>
    private static Task<string> Days(IPage page, string name) => page.EvaluateAsync<string>("""
        name => {
          const rtl = getComputedStyle(document.getElementById('g')).direction === 'rtl';
          const box = document.querySelector('.gantt-chart').getBoundingClientRect();
          const bar = [...document.querySelectorAll('.gantt-bar')].find(b => b.getAttribute('aria-label').startsWith(name)).getBoundingClientRect();
          const probe = document.querySelector('.gantt-off').getBoundingClientRect().width / 2;
          const at = rtl ? box.right - bar.right : bar.left - box.left;
          // The chart starts on Monday 23 February.
          const day = n => new Date(Date.UTC(2026, 1, 23 + n)).toISOString().slice(5, 10);
          return day(Math.round(at / probe)) + ' ' + day(Math.round((at + bar.width) / probe) - 1);
        }
        """, name);

    private static async Task Drag(IPage page, ILocator what, double days, bool drop = true)
    {
        var box = (await what.BoundingBoxAsync())!;
        var day = await page.EvaluateAsync<double>("() => document.querySelector('.gantt-off').getBoundingClientRect().width / 2");
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)(x + days * day), y, new() { Steps = 4 });
        if (drop) await page.Mouse.UpAsync();
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Each_bar_is_level_with_its_row_and_over_its_days(string dir)
    {
        var page = await OpenPlan("", dir: dir);

        Assert.Equal("03-02 03-05", await Days(page, "Count"));
        Assert.Equal("03-09 03-12", await Days(page, "Move"));
        Assert.Equal("03-02 03-13", await Days(page, "All"));
        Assert.Equal("", await page.EvaluateAsync<string>("""
            () => [...document.querySelectorAll('tbody tr')].map((tr, i) => {
              const r = tr.getBoundingClientRect(), b = document.querySelectorAll('.gantt-bar')[i].getBoundingClientRect();
              return Math.abs((r.top + r.bottom) / 2 - (b.top + b.bottom) / 2) <= 1.5 ? '' : tr.dataset.ganttTask + ' ';
            }).join('')
            """));
        // A milestone is in the middle of its day.
        Assert.Equal("16", await page.EvaluateAsync<string>("""
            () => { const m = document.querySelector('.gantt-bar--milestone').getBoundingClientRect(), x = (m.left + m.right) / 2;
              const box = document.querySelector('.gantt-chart').getBoundingClientRect(), day = document.querySelector('.gantt-off').getBoundingClientRect().width / 2;
              const n = (getComputedStyle(document.getElementById('g')).direction === 'rtl' ? box.right - x : x - box.left) / day;
              return Math.abs(n % 1 - 0.5) < 0.1 ? String(new Date(Date.UTC(2026, 1, 23 + Math.floor(n))).getUTCDate()) : 'at ' + n; }
            """));
        Assert.Equal(2, await page.Locator(".gantt-link").CountAsync());
    }

    [BrowserFact]
    public async Task A_task_that_starts_before_the_one_it_waits_for_has_ended_has_a_late_link()
    {
        var page = await OpenPlan("");
        Assert.Equal(0, await page.Locator(".gantt-link[data-gantt-late]").CountAsync());
        await Js.Run(page, "() => document.querySelector('[data-gantt-task=b]').setAttribute('data-gantt-start', '2026-03-05')");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('.gantt-link[data-gantt-late]').length === 1");
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task The_keys_move_resize_and_progress_a_task(string dir)
    {
        var page = await OpenPlan(dir: dir);
        var (later, earlier) = dir == "ltr" ? ("ArrowRight", "ArrowLeft") : ("ArrowLeft", "ArrowRight");
        await Bar(page, "Count").FocusAsync();

        await page.Keyboard.PressAsync(later);
        await page.Keyboard.PressAsync(later);
        Assert.Equal([Change("a", "2026-03-03", "2026-03-06", 50), Change("a", "2026-03-04", "2026-03-07", 50)], await Log(page));
        Assert.Equal("03-04 03-07", await Days(page, "Count"));
        Assert.Equal("Count: March 4 to March 7, 50", await page.InnerTextAsync("#said"));

        await page.Keyboard.PressAsync(earlier);
        await page.Keyboard.PressAsync("Shift+" + later);
        await page.Keyboard.PressAsync("Shift+" + earlier);
        await page.Keyboard.PressAsync("+");
        await page.Keyboard.PressAsync("-");
        Assert.Equal([Change("a", "2026-03-03", "2026-03-06", 50), Change("a", "2026-03-03", "2026-03-07", 50), Change("a", "2026-03-03", "2026-03-06", 50),
            Change("a", "2026-03-03", "2026-03-06", 55), Change("a", "2026-03-03", "2026-03-06", 50)], await Log(page));

        await page.Keyboard.PressAsync("ArrowDown");
        Assert.StartsWith("Move", await page.EvaluateAsync<string>("() => document.activeElement.getAttribute('aria-label')"), StringComparison.Ordinal);
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync(later);
        Assert.Empty(await Log(page));
        Assert.Equal(1, await page.Locator(".gantt-bar[tabindex='0']").CountAsync());
        // A milestone moves and has no length.
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Shift+" + later);
        await page.Keyboard.PressAsync(later);
        Assert.Equal([Change("m", "2026-03-17", "2026-03-17", null)], await Log(page));
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_bar_is_dragged_to_other_days_and_by_its_ends(string dir)
    {
        var page = await OpenPlan(dir: dir);
        var side = dir == "ltr" ? 1d : -1d;
        await Drag(page, Bar(page, "Move"), 3 * side);
        Assert.Equal([Change("b", "2026-03-12", "2026-03-15", 0)], await Log(page));
        Assert.Equal("03-12 03-15", await Days(page, "Move"));

        await Drag(page, Bar(page, "Test").Locator("[data-gantt-edge=end]"), 2 * side);
        await Drag(page, Bar(page, "Test").Locator("[data-gantt-edge=start]"), 9 * side);
        Assert.Equal([Change("c", "2026-03-10", "2026-03-15", null), Change("c", "2026-03-15", "2026-03-15", null)], await Log(page));

        await Bar(page, "Count").HoverAsync();
        await Drag(page, Bar(page, "Count").Locator(".gantt-knob"), side);
        Assert.Equal([Change("a", "2026-03-02", "2026-03-05", 75)], await Log(page));
        await Drag(page, Bar(page, "All"), 3 * side);
        Assert.Equal(["select {\"task\":\"all\"}"], await Log(page));
    }

    [BrowserTheory]
    [InlineData("ltr", "1.5")]
    [InlineData("rtl", "1.5")]
    [InlineData("ltr", "0.8")]
    public async Task Under_a_css_zoom_a_bar_is_level_with_its_row_and_follows_the_pointer(string dir, string zoom)
    {
        var page = await OpenPlan($"data-gantt-edit style='zoom: {zoom}'", dir: dir);

        Assert.Equal("03-02 03-05", await Days(page, "Count"));
        var off = await page.EvaluateAsync<double[]>("""
            () => [...document.querySelectorAll('.gantt-bar')].map((b, i) => {
              const row = document.querySelectorAll('#g tr[data-gantt-task]')[i].getBoundingClientRect(), bar = b.getBoundingClientRect();
              return Math.abs((row.top + row.bottom) / 2 - (bar.top + bar.bottom) / 2);
            })
            """);
        Assert.All(off, d => Assert.True(d < 1.5, $"{Engine}: a bar is {d:0.0}px off its row."));

        await Drag(page, Bar(page, "Move"), dir == "rtl" ? -3 : 3);
        Assert.Equal([Change("b", "2026-03-12", "2026-03-15", 0)], await Log(page));
    }

    [BrowserFact]
    public async Task A_step_right_after_a_render_acts_on_what_was_rendered()
    {
        var page = await OpenPlan();
        await Js.Run(page, """
            async () => {
              const press = (name, key) => { const bar = document.querySelector(`.gantt-bar[aria-label^='${name}']`); bar.focus(); bar.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true })); };
              const link = () => { press('Count', 'l'); press('Move', 'Enter'); };
              link();
              // The app renders the row without the link, and the reader goes on before the next frame.
              document.querySelector("tr[data-gantt-task='b']").setAttribute('data-gantt-after', '');
              await Promise.resolve();
              link();
            }
            """);

        Assert.Equal(["link {\"from\":\"a\",\"to\":\"b\",\"linked\":false}", "link {\"from\":\"a\",\"to\":\"b\",\"linked\":true}"], await Log(page));
    }

    [BrowserFact]
    public async Task A_second_finger_does_not_end_the_drag_of_the_first()
    {
        var page = await OpenPlan();
        await Drag(page, Bar(page, "Move"), 3, drop: false);
        await Js.Run(page, """
            () => { const bar = document.querySelector('.gantt-bar[data-gantt-held]');
                    ['pointerup', 'pointercancel'].forEach(t => bar.dispatchEvent(new PointerEvent(t, { bubbles: true, pointerId: 4242 }))); }
            """);
        Assert.Equal("Mar 12 – Mar 15", await page.InnerTextAsync(".gantt-tip"));
        await page.Mouse.UpAsync();

        Assert.Equal([Change("b", "2026-03-12", "2026-03-15", 0)], await Log(page));
    }

    [BrowserFact]
    public async Task Escape_gives_a_drag_up_and_the_dates_show_while_it_lasts()
    {
        var page = await OpenPlan();
        await Drag(page, Bar(page, "Move"), 3, drop: false);
        Assert.Equal("Mar 12 – Mar 15", await page.InnerTextAsync(".gantt-tip"));
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        Assert.Equal("03-09 03-12", await Days(page, "Move"));
        Assert.Equal(0, await page.Locator(".gantt-tip").CountAsync());
        Assert.DoesNotContain(await Log(page), l => l.StartsWith("change", StringComparison.Ordinal));
    }

    [BrowserFact]
    public async Task A_link_is_drawn_by_pointer_taken_away_again_and_no_circle_is_closed()
    {
        var page = await OpenPlan();
        async Task Draw(string from, string to)
        {
            await Bar(page, from).HoverAsync();
            var a = (await Bar(page, from).Locator(".gantt-port").BoundingBoxAsync())!;
            var b = (await Bar(page, to).BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(a.X + a.Width - 7, a.Y + a.Height / 2);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(b.X + 8, b.Y + b.Height / 2, new() { Steps = 4 });
            await page.Mouse.UpAsync();
        }

        await Draw("Count", "Test");
        Assert.Equal(["link {\"from\":\"a\",\"to\":\"c\",\"linked\":true}"], await Log(page));
        Assert.Equal("Count then Test", await page.InnerTextAsync("#linked"));
        await Draw("Count", "Move");
        Assert.Equal(["link {\"from\":\"a\",\"to\":\"b\",\"linked\":false}"], await Log(page));
        Assert.Equal("Count not Move", await page.InnerTextAsync("#unlinked"));
        await Draw("Move", "Count");
        await Draw("Move", "All");
        Assert.Empty(await Log(page));
        Assert.Equal(0, await page.Locator(".gantt-link--drawn, [data-gantt-over]").CountAsync());
    }

    [BrowserFact]
    public async Task A_link_is_made_from_the_keyboard_and_by_a_button_with_a_press()
    {
        var page = await OpenPlan();
        await Bar(page, "Count").FocusAsync();
        await page.Keyboard.PressAsync("l");
        Assert.NotNull(await Bar(page, "All").GetAttributeAsync("data-gantt-refused"));
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal(["link {\"from\":\"a\",\"to\":\"c\",\"linked\":true}"], await Log(page));

        await page.Keyboard.PressAsync("l");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("Escape");
        Assert.StartsWith("Test", await page.EvaluateAsync<string>("() => document.activeElement.getAttribute('aria-label')"), StringComparison.Ordinal);
        Assert.Null(await page.GetAttributeAsync("#g", "data-gantt-linking"));

        await page.ClickAsync("[data-gantt-action=link]");
        await Bar(page, "Open").ClickAsync();
        Assert.Equal(["link {\"from\":\"c\",\"to\":\"m\",\"linked\":true}"], await Log(page));
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal(["select {\"task\":\"m\"}"], await Log(page));
    }

    [BrowserFact]
    public async Task Buttons_act_on_the_task_last_chosen()
    {
        var page = await OpenPlan();
        await Bar(page, "Move").ClickAsync();
        await Log(page);
        await page.ClickAsync("[data-gantt-action=later]");
        await page.ClickAsync("[data-gantt-action=longer]");
        await page.ClickAsync("[data-gantt-action=more]");
        Assert.Equal([Change("b", "2026-03-10", "2026-03-13", 0), Change("b", "2026-03-10", "2026-03-14", 0), Change("b", "2026-03-10", "2026-03-14", 5)], await Log(page));
    }

    [BrowserFact]
    public async Task The_app_s_render_is_the_truth_and_an_answer_on_its_way_loses_no_step()
    {
        var page = await OpenPlan();
        await Bar(page, "Count").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");
        Task Render(string start, string end) => Js.Run(page, """
            async ([s, e]) => { const r = document.querySelector('[data-gantt-task=a]'); r.setAttribute('data-gantt-start', s); r.setAttribute('data-gantt-end', e);
              for (let i = 0; i < 3; i++) await new Promise(requestAnimationFrame); }
            """, new[] { start, end });

        // The first of the two arrives: the second still shows.
        await Render("2026-03-03", "2026-03-06");
        Assert.Equal("03-04 03-07", await Days(page, "Count"));
        await Render("2026-03-04", "2026-03-07");
        Assert.Equal("03-04 03-07", await Days(page, "Count"));

        // The app settles on other days.
        await page.Keyboard.PressAsync("ArrowRight");
        await Render("2026-03-09", "2026-03-12");
        Assert.Equal("03-09 03-12", await Days(page, "Count"));

        // One it does not render goes back.
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("03-10 03-13", await Days(page, "Count"));
        await page.WaitForFunctionAsync("before => document.querySelector(\".gantt-bar[aria-label^='Count']\").style.insetInlineStart !== before",
            await page.EvaluateAsync<string>("() => document.querySelector(\".gantt-bar[aria-label^='Count']\").style.insetInlineStart"));
        Assert.Equal("03-09 03-12", await Days(page, "Count"));
    }

    [BrowserFact]
    public async Task A_plan_to_read_and_a_locked_task_do_not_move()
    {
        var page = await OpenPlan("");
        await Drag(page, Bar(page, "Move"), 3);
        await Bar(page, "Move").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("l");
        Assert.DoesNotContain(await Log(page), l => !l.StartsWith("select", StringComparison.Ordinal));

        await Js.Run(page, "() => { document.getElementById('g').setAttribute('data-gantt-edit', ''); document.querySelector('[data-gantt-task=b]').setAttribute('data-gantt-locked', ''); }");
        await page.WaitForSelectorAsync(".gantt-bar[aria-label^='Count']:not([data-gantt-fixed])");
        await page.Keyboard.PressAsync("ArrowRight");
        await Drag(page, Bar(page, "Move"), 3);
        Assert.DoesNotContain(await Log(page), l => l.StartsWith("change", StringComparison.Ordinal));
    }

    [BrowserFact]
    public async Task A_finger_chooses_a_bar_before_it_moves_one()
    {
        var page = await OpenPlan();
        const string Touch = """
            ([name, dx]) => { const bar = [...document.querySelectorAll('.gantt-bar')].find(b => b.getAttribute('aria-label').startsWith(name)), r = bar.getBoundingClientRect();
              const at = (type, x) => bar.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, clientX: x, clientY: r.top + 5 }));
              at('pointerdown', r.left + 20); at('pointermove', r.left + 20 + dx / 2); at('pointermove', r.left + 20 + dx); at('pointerup', r.left + 20 + dx); }
            """;
        await Js.Run(page, Touch, new object[] { "Move", 48 });
        Assert.Empty(await Log(page));
        Assert.NotEqual("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector(\".gantt-bar[aria-label^='Move']\")).touchAction"));

        await Bar(page, "Move").FocusAsync();
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.activeElement).touchAction"));
        await Js.Run(page, Touch, new object[] { "Move", 48 });
        Assert.Equal([Change("b", "2026-03-12", "2026-03-15", 0)], await Log(page));
    }

    [BrowserTheory]
    [InlineData("day", "February 2026,March 2026")]
    [InlineData("week", "February 2026,March 2026")]
    [InlineData("month", "2026")]
    public async Task The_scale_says_what_the_head_counts(string scale, string above)
    {
        var page = await OpenPlan($"data-gantt-scale='{scale}'");
        Assert.Equal(above, await page.EvaluateAsync<string>("() => [...document.querySelectorAll('.gantt-spans .gantt-unit')].slice(0, 2).map(u => u.textContent).join()"));
        Assert.Equal(scale == "month", await page.Locator(".gantt-off").CountAsync() == 0);

        // Another scale keeps the bars' names and the chart's place in time.
        await Js.Run(page, "() => document.getElementById('g').setAttribute('data-gantt-scale', 'day')");
        await page.WaitForFunctionAsync("() => document.querySelector('.gantt-units .gantt-unit').getBoundingClientRect().width === 36");
        Assert.Equal(5, await page.Locator(".gantt-bar").CountAsync());
    }

    [BrowserFact]
    public async Task Tasks_come_and_go_with_their_rows_and_a_hidden_row_has_no_bar()
    {
        var page = await OpenPlan();
        await Bar(page, "Move").FocusAsync();
        await Js.Run(page, """
            () => { document.querySelector('[data-gantt-task=a]').hidden = true; document.querySelector('[data-gantt-task=c]').remove();
              document.querySelector('[data-gantt-task=all]').insertAdjacentHTML('afterend', '<tr data-gantt-task="n" data-gantt-start="2026-03-03"><th scope="row">New</th></tr><tr data-gantt-task="x" data-gantt-start="2026-02-31"><th scope="row">None</th></tr>'); }
            """);
        await page.WaitForFunctionAsync("() => document.querySelector(\".gantt-bar[aria-label^='New']\")");
        Assert.Equal(["All", "New", "Move", "Open"], await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('.gantt-bar')].map(b => b.getAttribute('aria-label').split(',')[0])"));
        Assert.StartsWith("Move", await page.EvaluateAsync<string>("() => document.activeElement.getAttribute('aria-label')"), StringComparison.Ordinal);

        await Js.Run(page, "() => document.querySelector('#g tbody').replaceChildren()");
        await page.WaitForSelectorAsync("#g[data-gantt-state=empty]");
        Assert.False(await page.Locator(".gantt-chart").IsVisibleAsync());
    }

    [BrowserFact]
    public async Task In_a_narrow_place_the_first_column_stays_and_a_focused_bar_is_not_behind_it()
    {
        var page = await OpenPlan("data-gantt-edit data-gantt-scale='day'", width: 390);
        Assert.False(await page.Locator("tbody td").First.IsVisibleAsync());
        foreach (var name in new[] { "Open", "Count", "Move" })
        {
            await Bar(page, name).FocusAsync();
            // WebKit scrolls to what took the focus up to a frame after focus() has returned. A bar left behind the table times out here.
            await page.WaitForFunctionAsync("""
                name => document.activeElement.getAttribute('aria-label').startsWith(name)
                    && document.activeElement.getBoundingClientRect().left >= document.querySelector('#g table').getBoundingClientRect().right - 1
                """, name);
        }
        await page.ClickAsync("[data-gantt-action=today]");
        Assert.True(await page.EvaluateAsync<bool>("""
            () => { const t = document.querySelector('.gantt-today').getBoundingClientRect(); return t.left > document.querySelector('#g table').getBoundingClientRect().right && t.right < document.getElementById('g').getBoundingClientRect().right; }
            """));
    }

    [BrowserFact]
    public async Task A_drag_at_the_edge_scrolls_the_plan_along()
    {
        var page = await OpenPlan("data-gantt-edit data-gantt-scale='day' data-gantt-to='2026-06-30'", width: 700);
        await page.ClickAsync("[data-gantt-action=today]");
        var box = (await Bar(page, "Move").BoundingBoxAsync())!;
        var edge = (await page.Locator("#g").BoundingBoxAsync())!;
        var before = await page.EvaluateAsync<double>("() => document.getElementById('g').scrollLeft");
        await page.Mouse.MoveAsync(box.X + 30, box.Y + 5);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(edge.X + edge.Width - 5, box.Y + 5, new() { Steps = 3 });
        await page.WaitForFunctionAsync("before => document.getElementById('g').scrollLeft > before + 200", before);
        await page.Mouse.UpAsync();
        var change = Assert.Single(await Log(page));
        Assert.True(string.CompareOrdinal(change, Change("b", "2026-03-15", "2026-03-18", 0)) > 0, change);
    }

    [BrowserFact]
    public async Task Without_a_table_it_says_so_and_a_removed_chart_leaves_nothing_behind()
    {
        var page = await OpenPlan();
        await Js.Run(page, "() => { window.g = document.getElementById('g'); g.remove(); }");
        await page.WaitForFunctionAsync("() => !g.querySelector('.gantt-chart') && !g.hasAttribute('data-gantt-state')");
        await Js.Run(page, "() => document.querySelector('main').insertAdjacentHTML('beforeend', '<div class=\"gantt\" id=\"none\" data-gantt data-gantt-eager></div>')");
        await page.WaitForSelectorAsync("#none[data-gantt-state=error]", new() { State = WaitForSelectorState.Attached });
    }
}
