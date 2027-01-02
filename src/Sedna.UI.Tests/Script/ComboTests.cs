using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// The combo field's script turns key presses into the clicks and changes an app's own markup
/// handles, and never edits that markup unless the field is managed.
/// </summary>
/// <remarks>
/// The contract that matters is the one Blazor depends on: an app renders the chips and the
/// options, and a node the script inserted or removed would break its next render. So most of
/// these fixtures are unmanaged, and assert that the script <i>clicked</i> something rather than
/// that anything changed.
/// </remarks>
[Collection(ClipboardCollection.Name)]
public class ComboTests : ScriptTestBase
{
    private static string Options(bool multi, params string[] names) => Options(multi, false, names);

    private static string Options(bool multi, bool more, params string[] names) =>
        $"""
        <div class="form-combo-panel">
            <div class="form-combo-list" id="list" role="listbox" {(multi ? "aria-multiselectable=\"true\"" : "")}>
                {string.Concat(names.Select((n, i) =>
                    $"<div class=\"form-combo-option\" role=\"option\" id=\"o{i}\" data-value=\"{n.ToLowerInvariant()}\" aria-selected=\"false\">{n}</div>"))}
            </div>
            {(more ? "<button class=\"form-combo-more\" type=\"button\">Load more</button>" : "")}
            <div class="form-combo-empty">Nothing matches.</div>
        </div>
        """;

    private static string Field(
        string mode, string chips = "", string attributes = "", string panel = "", string id = "q") =>
        $"""
        <div class="form-combo" data-combo="{mode}" {attributes} style="width:320px">
            <div class="form-combo-box">
                {chips}
                <input class="form-combo-input" id="{id}" type="text" role="combobox" placeholder="Pick…"
                       aria-expanded="false" aria-controls="list" autocomplete="off">
            </div>
            {panel}
        </div>
        <button id="elsewhere" type="button">Elsewhere</button>
        """;

    private const string Chip = """
        <span class="chip" data-value="chai"><span class="chip-label">Chai</span><button class="chip-dismiss" type="button" aria-label="Remove Chai">x</button></span>
        <span class="chip" data-value="chang"><span class="chip-label">Chang</span><button class="chip-dismiss" type="button" aria-label="Remove Chang">x</button></span>
        """;

    private const string Template = """
        <template data-combo-chip>
            <span class="chip"><span class="chip-label"></span><button class="chip-dismiss" type="button" aria-label="Remove {label}">x</button><input type="hidden" name="products"></span>
        </template>
        """;

    private static readonly string[] Products = ["Chai", "Chang", "Konbu", "Tofu"];

    [BrowserFact]
    public async Task Arrow_down_opens_the_list_and_marks_the_first_option_for_a_screen_reader()
    {
        var (page, errors) = await OpenStyled(Field("single", panel: Options(false, Products)));

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        var state = await page.EvaluateAsync<JsonElement>("""
            () => ({
                expanded: q.getAttribute('aria-expanded'),
                shown: getComputedStyle(document.querySelector('.form-combo-panel')).display,
                active: document.querySelector('[data-active]')?.id,
                descendant: q.getAttribute('aria-activedescendant'),
                panelWidth: document.querySelector('.form-combo-panel').getBoundingClientRect().width,
                boxWidth: document.querySelector('.form-combo-box').getBoundingClientRect().width
            })
            """);

        Assert.Equal("true", state.GetProperty("expanded").GetString());
        Assert.Equal("block", state.GetProperty("shown").GetString());
        Assert.Equal("o0", state.GetProperty("active").GetString());
        Assert.Equal("o0", state.GetProperty("descendant").GetString());
        // Anchored and as wide as the box it hangs from.
        Assert.Equal(state.GetProperty("boxWidth").GetDouble(), state.GetProperty("panelWidth").GetDouble(), 1);

        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("o1", await page.EvaluateAsync<string>("() => q.getAttribute('aria-activedescendant')"));

        // A filtered row has to leave the screen, not just carry the attribute: the option's own
        // `display` outranks the browser's `[hidden]` rule.
        await page.Keyboard.TypeAsync("ko");
        var shown = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.form-combo-option')]
                .filter(o => getComputedStyle(o).display !== 'none').map(o => o.textContent)
            """);
        Assert.Equal(["Konbu"], shown);
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Typing_hides_the_rows_that_do_not_match_but_a_server_list_is_the_apps_to_filter()
    {
        var page = await Open(
            Field("multi", panel: Options(true, Products)) +
            Field("multi", attributes: "data-combo-source=\"server\"", panel: Options(true, Products), id: "s"));

        const string Hidden = """
            (i) => [...document.querySelectorAll('.form-combo-list')[i].querySelectorAll('.form-combo-option')]
                .map(o => o.hidden)
            """;

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.TypeAsync("ch");
        bool[] typed = await page.EvaluateAsync<bool[]>(Hidden, 0);
        Assert.Equal([false, false, true, true], typed);

        // Leaving a field clears its query, so every row is back.
        await page.Locator("#s").FocusAsync();
        bool[] leftBehind = await page.EvaluateAsync<bool[]>(Hidden, 0);
        Assert.Equal([false, false, false, false], leftBehind);

        await page.Keyboard.TypeAsync("ch");
        bool[] server = await page.EvaluateAsync<bool[]>(Hidden, 1);
        Assert.Equal([false, false, false, false], server);
    }

    /// <summary>Letters scattered over a label are no match, and the keyboard starts on the best one: a wrong value would be picked without notice.</summary>
    [BrowserTheory]
    [InlineData("rome", "Europe/Rome", 1)]
    [InlineData("york new", "America/New_York", 1)]
    [InlineData("new york", "America/New_York", 1)]
    [InlineData("port", "Portland", 2)]
    [InlineData("euro", "Europe/Amsterdam", 3)]
    public async Task A_picker_keeps_the_rows_that_hold_every_word_and_Enter_picks_the_best(string typed, string picked, int kept)
    {
        var (page, errors) = await OpenStyled(Field("single", panel: Options(false, "Europe/Amsterdam", "Airport", "Europe/Rome", "America/New_York", "Portland", "Europe/Madrid")));
        await Js.Run(page, "() => { window.picks = []; list.addEventListener('click', e => picks.push(e.target.closest('[role=option]').textContent)); }");
        await page.Locator("#q").FocusAsync();
        await page.Keyboard.TypeAsync(typed);

        Assert.Equal(kept, await page.Locator("#list [role=option]:not([hidden])").CountAsync());
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal([picked], await page.EvaluateAsync<string[]>("() => picks"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Enter_clicks_the_active_option_and_a_multiselect_stays_open_with_its_query_cleared()
    {
        var page = await Open(Field("multi", panel: Options(true, Products)));
        await Js.Run(page, """
            () => { window.clicked = []; document.addEventListener('click', e => {
                const o = e.target.closest('.form-combo-option'); if (o) clicked.push(o.id); }); }
            """);

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.TypeAsync("to");
        await page.Keyboard.PressAsync("Enter");
        // The query empties once the pick has reached the app, a task later.
        await page.WaitForFunctionAsync("() => q.value === ''");

        var state = await page.EvaluateAsync<JsonElement>("""
            () => ({ clicked, expanded: q.getAttribute('aria-expanded'), query: q.value,
                     selected: document.querySelector('#o3').getAttribute('aria-selected') })
            """);

        Assert.Equal(["o3"], state.GetProperty("clicked").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("true", state.GetProperty("expanded").GetString());
        Assert.Equal("", state.GetProperty("query").GetString());
        // Unmanaged: the app decides what a click means, so nothing was selected for it.
        Assert.Equal("false", state.GetProperty("selected").GetString());
    }

    [BrowserFact]
    public async Task A_single_select_closes_after_a_pick_and_Escape_closes_and_clears_the_query()
    {
        var page = await Open(Field("single", panel: Options(false, Products)));

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("false", await page.EvaluateAsync<string>("() => q.getAttribute('aria-expanded')"));

        await page.Keyboard.TypeAsync("ko");
        Assert.Equal("true", await page.EvaluateAsync<string>("() => q.getAttribute('aria-expanded')"));
        await page.Keyboard.PressAsync("Escape");

        var state = await page.EvaluateAsync<string[]>(
            "() => [q.getAttribute('aria-expanded'), q.value, String(q.hasAttribute('aria-activedescendant'))]");
        Assert.Equal(["false", "", "false"], state);
    }

    [BrowserFact]
    public async Task Backspace_marks_the_last_chip_and_only_the_second_press_clicks_its_dismiss_button()
    {
        var page = await Open(Field("multi", chips: Chip, panel: Options(true, Products)));
        await Js.Run(page, """
            () => { window.dismissed = []; document.addEventListener('click', e => {
                const d = e.target.closest('.chip-dismiss'); if (d) dismissed.push(d.getAttribute('aria-label')); }); }
            """);

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("Backspace");
        var first = await page.EvaluateAsync<JsonElement>("""
            () => ({ dismissed, armed: [...document.querySelectorAll('.chip')].map(c => c.hasAttribute('data-armed')) })
            """);
        Assert.Empty(first.GetProperty("dismissed").EnumerateArray());
        Assert.Equal([false, true], first.GetProperty("armed").EnumerateArray().Select(e => e.GetBoolean()));

        await page.Keyboard.PressAsync("Backspace");
        var second = await page.EvaluateAsync<JsonElement>(
            "() => ({ dismissed, chips: document.querySelectorAll('.chip').length })");
        Assert.Equal(["Remove Chang"], second.GetProperty("dismissed").EnumerateArray().Select(e => e.GetString()));
        // Unmanaged: removing the chip is the app's render, not the script's.
        Assert.Equal(2, second.GetProperty("chips").GetInt32());
    }

    [BrowserFact]
    public async Task A_managed_multiselect_builds_each_chip_from_its_template_and_takes_it_away_again()
    {
        var page = await Open(Field("multi", attributes: "data-combo-managed",
            panel: Template + Options(true, Products)));

        await page.Locator("#q").ClickAsync();
        await page.Locator("#o2").ClickAsync();

        var added = await page.EvaluateAsync<JsonElement>("""
            () => {
                const chip = document.querySelector('.form-combo-box > .chip');
                return {
                    value: chip?.getAttribute('data-value'),
                    label: chip?.querySelector('.chip-label').textContent,
                    aria: chip?.querySelector('.chip-dismiss').getAttribute('aria-label'),
                    posted: chip?.querySelector('input[type=hidden]').value,
                    beforeInput: chip?.nextElementSibling === q,
                    selected: document.querySelector('#o2').getAttribute('aria-selected'),
                    open: q.getAttribute('aria-expanded')
                };
            }
            """);
        Assert.Equal("konbu", added.GetProperty("value").GetString());
        Assert.Equal("Konbu", added.GetProperty("label").GetString());
        Assert.Equal("Remove Konbu", added.GetProperty("aria").GetString());
        Assert.Equal("konbu", added.GetProperty("posted").GetString());
        Assert.True(added.GetProperty("beforeInput").GetBoolean());
        Assert.Equal("true", added.GetProperty("selected").GetString());
        Assert.Equal("true", added.GetProperty("open").GetString());

        await page.Locator(".chip-dismiss").ClickAsync();
        var removed = await page.EvaluateAsync<string[]>("""
            () => [String(document.querySelectorAll('.form-combo-box > .chip').length),
                   document.querySelector('#o2').getAttribute('aria-selected')]
            """);
        Assert.Equal(["0", "false"], removed);
    }

    [BrowserFact]
    public async Task A_free_entry_sends_one_change_per_entry_split_out_of_a_paste_with_duplicates_dropped()
    {
        var page = await Open(Field("free", chips: """
            <span class="chip" data-value="alex.fischer@example.com"><span class="chip-label">alex.fischer@example.com</span></span>
            """, attributes: "data-combo-validate=\"email\""));
        await Js.Run(page, """
            () => { window.changes = []; document.addEventListener('change', e => changes.push(e.target.value)); }
            """);

        await page.Locator("#q").FocusAsync();
        await Js.Run(page, """
            () => {
                const data = new DataTransfer();
                data.setData('text/plain', 'ops@example.org, Alex.Fischer@example.com; billing@example.net ops@example.org');
                q.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
            }
            """);
        await page.Keyboard.TypeAsync("desk@example.net");
        await page.Keyboard.PressAsync(",");
        // A name every plain object already has, which a set built on one reported as a duplicate.
        await page.Keyboard.TypeAsync("constructor");
        await page.Keyboard.PressAsync("Enter");

        var state = await page.EvaluateAsync<JsonElement>("() => ({ changes, value: q.value })");
        Assert.Equal(["ops@example.org", "billing@example.net", "desk@example.net", "constructor"],
            state.GetProperty("changes").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("", state.GetProperty("value").GetString());
    }

    [BrowserFact]
    public async Task Leaving_a_free_entry_commits_what_was_typed_exactly_once()
    {
        // The platform fires its own `change` on blur. Let through, the app would get the entry
        // from it and then again from the commit.
        var page = await Open(Field("free"));
        await Js.Run(page, """
            () => { window.changes = []; document.addEventListener('change', e => changes.push(e.target.value)); }
            """);

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.TypeAsync("Rotterdam");
        await page.Locator("#elsewhere").ClickAsync();

        Assert.Equal(["Rotterdam"], await page.EvaluateAsync<string[]>("() => changes"));
        Assert.Equal("", await page.EvaluateAsync<string>("() => q.value"));
    }

    [BrowserFact]
    public async Task A_managed_address_field_keeps_an_address_without_a_dotted_domain_as_an_invalid_chip()
    {
        var page = await Open(Field("free", attributes: "data-combo-managed data-combo-validate=\"email\"",
            panel: Template));

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.TypeAsync("ops@example");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("ops@example.org");
        await page.Keyboard.PressAsync("Enter");

        var state = await page.EvaluateAsync<JsonElement>("""
            () => ({
                invalid: [...document.querySelectorAll('.form-combo-box > .chip')].map(c => c.classList.contains('chip--invalid')),
                ariaInvalid: q.getAttribute('aria-invalid')
            })
            """);
        Assert.Equal([true, false], state.GetProperty("invalid").EnumerateArray().Select(e => e.GetBoolean()));
        Assert.Equal("true", state.GetProperty("ariaInvalid").GetString());
    }

    [BrowserFact]
    public async Task A_collapsed_field_opens_on_focus_and_counts_its_hidden_chips_beside_the_last_visible_one()
    {
        var chips = string.Concat(Products.Concat(["Pavlova", "Scones"]).Select(n =>
            $"<span class=\"chip\" data-value=\"{n.ToLowerInvariant()}\"><span class=\"chip-label\">{n}</span></span>"));
        var field = Field("multi", chips: chips, attributes: "", panel: Options(true, Products))
            .Replace("class=\"form-combo\"", "class=\"form-combo form-combo--collapse\"", StringComparison.Ordinal)
            .Replace("autocomplete=\"off\">", "autocomplete=\"off\"><span class=\"form-combo-actions\"><button class=\"form-combo-btn form-combo-toggle\" type=\"button\" tabindex=\"-1\">v</button></span>", StringComparison.Ordinal);
        var (page, errors) = await OpenStyled(field);

        // Tree order puts the count after every chip it counts; `order` puts it back beside the
        // third one, ahead of the input and the buttons.
        var resting = await page.EvaluateAsync<string[]>("""
            () => {
                const box = document.querySelector('.form-combo-box');
                return [getComputedStyle(box, '::after').order, getComputedStyle(q).order,
                        getComputedStyle(box.querySelector('.form-combo-actions')).order,
                        getComputedStyle(box.querySelectorAll('.chip')[3]).visibility];
            }
            """);
        Assert.Equal(["1", "2", "2", "hidden"], resting);

        // Pressing the chevron of a field that is not focused: the press focuses and opens it,
        // and the click that follows must not shut it again.
        await page.Locator(".form-combo-toggle").ClickAsync();
        Assert.Equal("true", await page.EvaluateAsync<string>("() => q.getAttribute('aria-expanded')"));
        Assert.Equal("visible", await page.EvaluateAsync<string>(
            "() => getComputedStyle(document.querySelectorAll('.chip')[3]).visibility"));

        await page.Keyboard.PressAsync("Escape");
        await page.Locator("#elsewhere").FocusAsync();
        await page.Locator("#q").FocusAsync();
        Assert.Equal("true", await page.EvaluateAsync<string>("() => q.getAttribute('aria-expanded')"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_next_page_is_asked_for_when_its_button_scrolls_into_view_and_not_while_busy()
    {
        var rows = Enumerable.Range(1, 30).Select(i => $"Product {i}").ToArray();
        var (page, _) = await OpenStyled(Field("multi", attributes: "data-combo-source=\"server\"",
            panel: Options(true, more: true, rows)));
        await Js.Run(page, """
            () => { window.more = 0; document.addEventListener('click', e => { if (e.target.closest('.form-combo-more')) more++; }); }
            """);

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => more"));

        // Each scroll is waited for by its own event, not by a fixed time.
        const string ScrollTo = "async top => { const done = new Promise(r => list.addEventListener('scroll', () => setTimeout(r, 0), { once: true })); list.scrollTop = top === 'end' ? list.scrollHeight : top; await done; }";
        await Js.Run(page, "() => list.setAttribute('aria-busy', 'true')");
        await Js.Run(page, ScrollTo, "end");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => more"));

        // Two separate scrolls: back to the top and down again in one task is no scroll at all.
        await Js.Run(page, "() => list.removeAttribute('aria-busy')");
        await Js.Run(page, ScrollTo, 0);
        await Js.Run(page, ScrollTo, "end");
        await page.WaitForFunctionAsync("() => more === 1");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => more"));
    }

    // ── A group heading's action ────────────────────────────────────────────

    private static string Action(string id) => $"""
        <button class="form-combo-group-action" type="button" tabindex="-1" id="{id}" data-combo-toggle-group><span class="form-combo-group-pick">Select all</span><span class="form-combo-group-unpick">Clear</span></button>
        """;

    /// <summary>
    /// Two groups of task templates: the first with a row already picked and one disabled, the
    /// second with nothing picked.
    /// </summary>
    private static readonly string Grouped = $"""
        <div class="form-combo-panel">
            <div class="form-combo-list" id="list" role="listbox" aria-multiselectable="true">
                <div class="form-combo-group" role="presentation" id="g1"><span>Onboarding</span>{Action("g1-all")}</div>
                <div class="form-combo-option" role="option" id="o0" data-value="welcome" aria-selected="false">Welcome letter</div>
                <div class="form-combo-option" role="option" id="o1" data-value="setup" aria-selected="true">Account setup checklist</div>
                <div class="form-combo-option" role="option" id="o2" data-value="intro" aria-selected="false" aria-disabled="true">Archived introduction</div>
                <div class="form-combo-group" role="presentation" id="g2"><span>Billing</span>{Action("g2-all")}</div>
                <div class="form-combo-option" role="option" id="o3" data-value="renewal" aria-selected="false">Contract renewal reminder</div>
                <div class="form-combo-option" role="option" id="o4" data-value="overdue" aria-selected="false">Overdue invoice notice</div>
            </div>
        </div>
        """;

    private const string CountClicks = """
        () => { window.clicked = []; document.addEventListener('click', e => {
            const o = e.target.closest('.form-combo-option, .form-combo-group-action'); if (o) clicked.push(o.id); }); }
        """;

    [BrowserFact]
    public async Task The_arrow_keys_stop_on_a_group_action_and_Enter_clicks_each_row_of_its_group_that_has_to_change()
    {
        var (page, errors) = await OpenStyled(Field("multi", panel: Grouped));
        await Js.Run(page, CountClicks);

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        // Opening lands on the picked row, never on an action, so Enter straight away cannot
        // tick a whole group.
        Assert.Equal("o1", await page.EvaluateAsync<string>("() => q.getAttribute('aria-activedescendant')"));

        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("ArrowUp");
        var onAction = await page.EvaluateAsync<string[]>("""
            () => [q.getAttribute('aria-activedescendant'), String(document.querySelector('#g1-all').hasAttribute('data-active'))]
            """);
        Assert.Equal(["g1-all", "true"], onAction);

        // Unpicked, enabled rows only: o1 is picked already and o2 is disabled.
        await page.Keyboard.PressAsync("Enter");
        var first = await page.EvaluateAsync<JsonElement>("""
            () => ({ clicked, open: q.getAttribute('aria-expanded'), active: q.getAttribute('aria-activedescendant'),
                     selected: document.querySelector('#o0').getAttribute('aria-selected'),
                     focused: document.activeElement === q })
            """);
        Assert.Equal(["o0", "g1-all"], first.GetProperty("clicked").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("true", first.GetProperty("open").GetString());
        Assert.Equal("g1-all", first.GetProperty("active").GetString());
        Assert.True(first.GetProperty("focused").GetBoolean());
        // Unmanaged: the app selects in its own click handler, so nothing changed here.
        Assert.Equal("false", first.GetProperty("selected").GetString());

        // The app renders its selection; the heading follows, and the action reads "Clear".
        await Js.Run(page, "() => { o0.setAttribute('aria-selected', 'true'); clicked.length = 0; }");
        await Js.Frames(page);
        var full = await page.EvaluateAsync<string[]>("""
            () => [String(g1.hasAttribute('data-all-selected')), String(g2.hasAttribute('data-all-selected')),
                   document.querySelector('#g1-all').innerText.trim()]
            """);
        Assert.Equal(["true", "false", "Clear"], full);

        // Pressed again with the whole group picked, it unticks every enabled row.
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal(["o0", "o1", "g1-all"], await page.EvaluateAsync<string[]>("() => clicked"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task The_arrow_keys_walk_rows_and_actions_in_order_past_a_disabled_row_and_a_hidden_group()
    {
        var page = await Open(Field("multi", panel: Grouped));

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        var walk = new List<string> { await page.EvaluateAsync<string>("() => q.getAttribute('aria-activedescendant')") };
        for (var i = 0; i < 3; i++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
            walk.Add(await page.EvaluateAsync<string>("() => q.getAttribute('aria-activedescendant')"));
        }
        // From the picked row, past the disabled one, onto the next heading's action.
        Assert.Equal(["o1", "g2-all", "o3", "o4"], walk);

        // A query that empties the first group hides its heading, and its action with it.
        await page.Keyboard.TypeAsync("overdue");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("ArrowUp");
        var state = await page.EvaluateAsync<string[]>("""
            () => [String(g1.hidden), q.getAttribute('aria-activedescendant')]
            """);
        Assert.Equal(["true", "g2-all"], state);
    }

    [BrowserFact]
    public async Task A_managed_group_action_picks_the_whole_group_with_a_pointer_and_takes_it_away_again()
    {
        var (page, errors) = await OpenStyled(Field("multi", attributes: "data-combo-managed",
            panel: Template + Grouped));

        await page.Locator("#q").ClickAsync();
        await page.Locator("#g2-all").ClickAsync();

        const string State = """
            () => ({
                chips: [...document.querySelectorAll('.form-combo-box > .chip')].map(c => c.getAttribute('data-value')),
                full: g2.hasAttribute('data-all-selected'),
                label: document.querySelector('#g2-all').innerText.trim(),
                open: q.getAttribute('aria-expanded'),
                focused: document.activeElement === q
            })
            """;
        var picked = await page.EvaluateAsync<JsonElement>(State);
        Assert.Equal(["renewal", "overdue"], picked.GetProperty("chips").EnumerateArray().Select(e => e.GetString()));
        Assert.True(picked.GetProperty("full").GetBoolean());
        Assert.Equal("Clear", picked.GetProperty("label").GetString());
        Assert.Equal("true", picked.GetProperty("open").GetString());
        Assert.True(picked.GetProperty("focused").GetBoolean());

        await page.Locator("#g2-all").ClickAsync();
        var cleared = await page.EvaluateAsync<JsonElement>(State);
        Assert.Empty(cleared.GetProperty("chips").EnumerateArray());
        Assert.False(cleared.GetProperty("full").GetBoolean());
        Assert.Equal("Select all", cleared.GetProperty("label").GetString());

        // An action without data-combo-toggle-group is the app's: the script clicks no row for it.
        await Js.Run(page, "() => document.querySelector('#g2-all').removeAttribute('data-combo-toggle-group')");
        await page.Locator("#g2-all").ClickAsync();
        Assert.Empty((await page.EvaluateAsync<JsonElement>(State)).GetProperty("chips").EnumerateArray());
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_group_action_is_set_in_the_panels_own_case_on_the_headings_row()
    {
        var (page, errors) = await OpenStyled(Field("multi", panel: Grouped));
        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        var m = await page.EvaluateAsync<JsonElement>("""
            () => {
                const heading = g2, action = document.querySelector('#g2-all');
                const h = heading.getBoundingClientRect(), a = action.getBoundingClientRect(), n = heading.firstElementChild.getBoundingClientRect();
                return {
                    transform: getComputedStyle(action).textTransform,
                    headingTransform: getComputedStyle(heading).textTransform,
                    rightGap: h.right - a.right, nameLeft: n.left - h.left,
                    sameRow: Math.abs((a.top + a.bottom) / 2 - (n.top + n.bottom) / 2) < 2
                };
            }
            """);
        Assert.Equal("none", m.GetProperty("transform").GetString());
        Assert.Equal("uppercase", m.GetProperty("headingTransform").GetString());
        Assert.True(m.GetProperty("sameRow").GetBoolean(), "The action is not on the heading's row.");
        // The name on the left, the action against the right edge.
        Assert.True(m.GetProperty("rightGap").GetDouble() < 20, $"The action ends {m.GetProperty("rightGap")}px short.");
        Assert.True(m.GetProperty("nameLeft").GetDouble() < 20);
        Assert.Empty(errors);
    }

    // ── Tree select ────────────────────────────────────────────────────────────

    private static string TreeItem(string value, string label, string attributes = "", string children = "") =>
        $"""
        <li role="treeitem" id="t-{value}" data-value="{value}" {attributes}>
            <span class="tree-row"><span class="tree-toggle"></span><span class="tree-label">{label}</span></span>
            {(children.Length > 0 ? $"<ul role=\"group\">{children}</ul>" : "")}
        </li>
        """;

    /// <summary>North (open) › Aisle 1, Aisle 2; South (closed) › Cold store; Returns.</summary>
    private static string TreePanel(string pick = "aria-selected=\"false\"", string treeAttributes = "") =>
        $"""
        <div class="form-combo-panel">
            <ul class="tree" id="list" role="tree" aria-label="Locations" {treeAttributes}>
                {TreeItem("north", "North hub", $"aria-expanded=\"true\" {pick}",
                    TreeItem("a1", "Aisle 1", pick) + TreeItem("a2", "Aisle 2", pick))}
                {TreeItem("south", "South hub", $"aria-expanded=\"false\" {pick}", TreeItem("cold", "Cold store", pick))}
                {TreeItem("returns", "Returns centre", pick)}
            </ul>
            <div class="form-combo-empty">Nothing matches.</div>
        </div>
        """;

    private const string Active = "() => q.getAttribute('aria-activedescendant')";

    private static Task<string> TreeAttr(Microsoft.Playwright.IPage page, string id, string name) =>
        page.EvaluateAsync<string>($"() => document.querySelector('#{id}').getAttribute('{name}')");

    [BrowserFact]
    public async Task A_tree_select_walks_opens_and_picks_from_the_input_and_shows_the_pick()
    {
        var (page, errors) = await OpenStyled(Field("single", chips: "<span class=\"form-combo-value\"></span>",
            attributes: "data-combo-managed", panel: "<input type=\"hidden\" data-combo-field>" + TreePanel()));
        await Js.Run(page, "() => { window.log = []; document.addEventListener('sedna-tree-select', e => log.push(e.detail.item)); }");

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("t-north", await page.EvaluateAsync<string>(Active));

        // The closed branch's child is skipped; the open one's are walked.
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("t-south", await page.EvaluateAsync<string>(Active));

        // → opens the branch while nothing is typed, then enters it; focus never leaves the input.
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("true", await TreeAttr(page, "t-south", "aria-expanded"));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("t-cold", await page.EvaluateAsync<string>(Active));
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === q"));

        await page.Keyboard.PressAsync("Enter");
        var state = await page.EvaluateAsync<JsonElement>("""
            () => ({
                open: q.getAttribute('aria-expanded'),
                shown: document.querySelector('.form-combo-value').textContent,
                field: document.querySelector('[data-combo-field]').value,
                picked: [...document.querySelectorAll('[aria-selected=true]')].map(i => i.id),
                log: window.log
            })
            """);
        Assert.Equal("false", state.GetProperty("open").GetString());
        Assert.Equal("Cold store", state.GetProperty("shown").GetString());
        Assert.Equal("cold", state.GetProperty("field").GetString());
        Assert.Equal(["t-cold"], state.GetProperty("picked").EnumerateArray().Select(e => e.GetString()!).ToArray());
        Assert.Equal(["cold"], state.GetProperty("log").EnumerateArray().Select(e => e.GetString()!).ToArray());

        // Reopened, the keyboard starts on the pick.
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("t-cold", await page.EvaluateAsync<string>(Active));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task Right_and_left_in_a_tree_select_are_mirrored_in_RTL_and_are_the_text_fields_once_something_is_typed()
    {
        var page = await Open($"<div dir=\"rtl\">{Field("single", panel: TreePanel())}</div>");
        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        for (var i = 0; i < 3; i++) await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("t-south", await page.EvaluateAsync<string>(Active));

        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("false", await TreeAttr(page, "t-south", "aria-expanded"));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("true", await TreeAttr(page, "t-south", "aria-expanded"));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("t-cold", await page.EvaluateAsync<string>(Active));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("t-south", await page.EvaluateAsync<string>(Active));

        // With a query the arrows move the caret in it, and the tree is left alone.
        await page.Keyboard.TypeAsync("so");
        await page.Keyboard.PressAsync("ArrowRight");
        // South is the first match, and → is the key that would close it in RTL.
        Assert.Equal("t-south", await page.EvaluateAsync<string>(Active));
        Assert.Equal("true", await TreeAttr(page, "t-south", "aria-expanded"));
    }

    [BrowserFact]
    public async Task Typing_in_a_tree_select_keeps_a_match_with_its_parents_and_opens_them()
    {
        var (page, errors) = await OpenStyled(Field("single", panel: TreePanel()));
        await page.Locator("#q").FocusAsync();
        await page.Keyboard.TypeAsync("cold");

        const string Shown = """
            () => [...document.querySelectorAll('[role=treeitem]')]
                .filter(i => i.getBoundingClientRect().height > 0).map(i => i.dataset.value)
            """;
        Assert.Equal(["south", "cold"], await page.EvaluateAsync<string[]>(Shown));
        Assert.Equal("t-cold", await page.EvaluateAsync<string>(Active));
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.form-combo-empty')).display"));

        // Nothing matches: the panel says so.
        await page.Keyboard.TypeAsync("zz");
        Assert.Equal("flex", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.form-combo-empty')).display"));

        // Cleared and opened again, every item is back.
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => document.querySelectorAll('[role=treeitem][hidden]').length"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_managed_tree_select_that_ticks_shows_a_whole_branch_as_one_chip_and_unticks_by_its_dismiss()
    {
        var (page, errors) = await OpenStyled(Field("multi", attributes: "data-combo-managed",
            panel: TreePanel("aria-checked=\"false\"", "aria-multiselectable=\"true\"") + Template));

        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        // Enter on North ticks it and both its aisles; the list stays open for more.
        await page.Keyboard.PressAsync("Enter");

        const string Chips = "() => [...document.querySelectorAll('.form-combo-box > .chip')].map(c => c.getAttribute('data-value'))";
        Assert.Equal(["north"], await page.EvaluateAsync<string[]>(Chips));
        Assert.Equal("true", await page.EvaluateAsync<string>("() => q.getAttribute('aria-expanded')"));
        Assert.Equal("true", await TreeAttr(page, "t-a2", "aria-checked"));

        // Unticking one aisle leaves the other as the pick.
        await page.Locator("#t-a1 > .tree-row").ClickAsync();
        Assert.Equal(["a2"], await page.EvaluateAsync<string[]>(Chips));
        Assert.Equal("mixed", await TreeAttr(page, "t-north", "aria-checked"));

        // A chip's dismiss unticks what it stands for.
        await page.Locator(".chip[data-value=a2] .chip-dismiss").ClickAsync();
        Assert.Empty(await page.EvaluateAsync<string[]>(Chips));
        Assert.Equal("false", await TreeAttr(page, "t-north", "aria-checked"));
        Assert.Empty(errors);
    }

    [BrowserFact]
    public async Task A_click_on_a_tree_select_caret_opens_the_branch_and_keeps_the_list_open()
    {
        var (page, _) = await OpenStyled(Field("single", panel: TreePanel()));
        await page.Locator("#q").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        await page.Locator("#t-south > .tree-row > .tree-toggle").ClickAsync();
        Assert.Equal("true", await TreeAttr(page, "t-south", "aria-expanded"));
        Assert.Equal("false", await TreeAttr(page, "t-south", "aria-selected"));
        Assert.Equal("true", await page.EvaluateAsync<string>("() => q.getAttribute('aria-expanded')"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === q"));
    }

    [BrowserFact]
    public async Task A_chip_is_made_from_a_template_a_renderer_filled()
    {
        var (page, errors) = await OpenStyled(Field("multi", attributes: "data-combo-managed", panel: Options(true, Products)));
        // A renderer appends into the template element, and `content` stays empty.
        await Js.Run(page, """
            () => {
                const t = document.createElement('template'), chip = document.createElement('span'), label = document.createElement('span');
                t.setAttribute('data-combo-chip', '');
                chip.className = 'chip'; label.className = 'chip-label';
                chip.append(label);
                t.append(chip);
                document.querySelector('.form-combo').append(t);
            }
            """);
        await page.FocusAsync("#q");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Microsoft.Playwright.Assertions.Expect(page.Locator(".form-combo-box .chip")).ToHaveTextAsync("Chai");
        Assert.Empty(errors);
    }
}
