using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// An arrow, Home or End with Alt, Ctrl or Meta is the browser's and the system's — Back and
/// Forward, a tab switch, a jump of the caret — so a part that moves on those keys does not
/// move, and does not cancel the key, when one is held. <c>InputGuardScanTests</c> reads every
/// handler; this presses the keys in each family of roving parts.
/// </summary>
public class ModifierKeysTests : ScriptTestBase
{
    private const string Toolbar = """
        <div role="toolbar" aria-label="Actions" id="focus-me">
          <button type="button" id="a">A</button><button type="button" id="b">B</button><button type="button" id="c">C</button>
        </div>
        """;

    private const string Menu = """
        <div class="menu" id="focus-me-menu">
          <a class="menu-item" href="#one" id="focus-me">One</a><a class="menu-item" href="#two">Two</a><a class="menu-item" href="#three">Three</a>
        </div>
        """;

    private const string Listbox = """
        <div class="listbox" role="listbox" id="focus-me" aria-label="Groups" tabindex="0">
          <div role="option" aria-selected="false" data-value="a">A</div><div role="option" aria-selected="false" data-value="b">B</div>
        </div>
        """;

    private const string Drag = """
        <ul class="drag-list" data-drag-zone="q" aria-label="Queue">
          <li class="drag-item" data-drag-item="1"><button class="drag-handle" type="button" data-drag-handle id="focus-me" aria-label="Move 1">1</button>One</li>
          <li class="drag-item" data-drag-item="2"><button class="drag-handle" type="button" data-drag-handle aria-label="Move 2">2</button>Two</li>
        </ul>
        """;

    private const string Tree = """
        <ul class="tree" role="tree" aria-label="Files">
          <li role="treeitem" id="focus-me" tabindex="0" aria-selected="false"><span class="tree-row">One</span></li>
          <li role="treeitem" tabindex="-1" aria-selected="false"><span class="tree-row">Two</span></li>
        </ul>
        """;

    public static TheoryData<string, string> Families() => new()
    {
        { "toolbar", Toolbar }, { "menu", Menu }, { "listbox", Listbox }, { "drag handle (picked up)", Drag }, { "tree", Tree },
    };

    [Theory]
    [MemberData(nameof(Families))]
    public async Task A_chord_with_Alt_Ctrl_or_Meta_moves_nothing_and_is_not_cancelled(string family, string markup)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(markup);
        var target = family.StartsWith("toolbar", StringComparison.Ordinal) ? "#a" : "#focus-me";
        await page.FocusAsync(target);
        if (family.StartsWith("drag", StringComparison.Ordinal))
        {
            await page.Keyboard.PressAsync("Space");
        }

        var state = "() => document.activeElement.id + '|' + document.querySelectorAll('[data-dragging]').length";
        var before = await page.EvaluateAsync<string>(state);

        // Synthetic keys, not typed ones: Alt or Meta with an arrow is history navigation in a
        // real browser, which would take the page away from under the test.
        var cancelled = await page.EvaluateAsync<string[]>("""
            () => {
              const out = [];
              for (const mod of ['altKey', 'ctrlKey', 'metaKey'])
                for (const key of ['ArrowDown', 'ArrowRight', 'ArrowUp', 'ArrowLeft', 'Home', 'End']) {
                  const e = new KeyboardEvent('keydown', { key, [mod]: true, bubbles: true, cancelable: true });
                  if (!document.activeElement.dispatchEvent(e)) out.push(mod + '+' + key);
                }
              return out;
            }
            """);
        Assert.Empty(cancelled);
        Assert.Equal(before, await page.EvaluateAsync<string>(state));
    }

    [Fact]
    public async Task A_toolbar_is_one_tab_stop_and_the_arrows_move_between_its_controls()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <button id="before" type="button">Before</button>
            <div role="toolbar" aria-label="Actions">
              <button type="button" id="a">A</button><button type="button" id="b" disabled>B</button>
              <button type="button" id="c" aria-disabled="true">C</button><button type="button" id="d">D</button>
              <div class="menu-anchor"><button type="button" id="m" aria-haspopup="true">More</button><div class="menu" hidden><a class="menu-item" href="#x" id="x">X</a></div></div>
            </div>
            <button id="after" type="button">After</button>
            """);

        // One tab stop: the first control; the rest are reached with the arrows.
        Assert.Equal(["a"], await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('[role=toolbar] button')].filter(b => !b.disabled && b.tabIndex === 0).map(b => b.id)"));
        await page.FocusAsync("#before");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("a", await Active(page));
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("after", await Active(page));

        await page.FocusAsync("#a");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("c", await Active(page));      // the disabled one is passed over, the aria-disabled one is not
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("d", await Active(page));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("m", await Active(page));      // not the menu's own item
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("a", await Active(page));      // wraps
        await page.Keyboard.PressAsync("End");
        Assert.Equal("m", await Active(page));
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("a", await Active(page));

        // The last control used is where Tab comes back to.
        await page.FocusAsync("#d");
        await page.FocusAsync("#after");
        await page.Keyboard.PressAsync(Keys.ShiftTab);
        Assert.Equal("d", await Active(page));
    }

    [Fact]
    public async Task A_toolbar_mirrors_right_to_left_and_turns_with_its_orientation()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div dir="rtl"><div role="toolbar" aria-label="Actions"><button type="button" id="a">A</button><button type="button" id="b">B</button></div></div>
            <div role="toolbar" aria-orientation="vertical" aria-label="Side"><button type="button" id="v1">1</button><button type="button" id="v2">2</button></div>
            """);
        await page.FocusAsync("#a");
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("b", await Active(page));

        await page.FocusAsync("#v1");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("v1", await Active(page));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal("v2", await Active(page));
    }

    [Fact]
    public async Task A_field_in_a_toolbar_keeps_its_arrows_and_a_control_added_later_joins_the_row()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div role="toolbar" aria-label="Find" id="bar"><button type="button" id="a">A</button><input id="f" aria-label="Find" value="abc"></div>
            """);
        await page.FocusAsync("#f");
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("f", await Active(page));

        await Js.Run(page, "() => { const b = document.createElement('button'); b.id = 'late'; b.type = 'button'; b.textContent = 'Late'; document.getElementById('bar').append(b); }");
        await page.WaitForFunctionAsync("() => document.getElementById('late').tabIndex === -1");
        // The field was the stop last used, and the new control is not another.
        Assert.Equal("0", await page.GetAttributeAsync("#f", "tabindex"));
        Assert.Equal("-1", await page.GetAttributeAsync("#a", "tabindex"));
    }

    private const string Undo = """
        <button id="before" type="button">Before</button>
        <div role="toolbar" aria-label="History" id="bar">
          <button type="button" id="undo">Undo</button><button type="button" id="redo">Redo</button><button type="button" id="save">Save</button>
        </div>
        <style>.gone { display: none; }</style>
        """;

    /// <summary>The controls Tab can land on in the toolbar: enabled, shown, and not at -1.</summary>
    private const string Stops = """
        () => [...document.querySelectorAll('#bar button')]
            .filter(b => !b.disabled && b.getClientRects().length && getComputedStyle(b).visibility !== 'hidden' && !b.closest('[aria-hidden="true"]') && b.tabIndex >= 0)
            .map(b => b.id)
        """;

    [Theory]
    [InlineData("disabled")]
    [InlineData("hidden")]
    [InlineData("aria-hidden")]
    [InlineData("class")]
    [InlineData("visibility")]
    [InlineData("removed")]
    public async Task When_the_control_holding_the_tab_stop_goes_away_another_takes_it(string how)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Undo);
        Assert.Equal(["undo"], await page.EvaluateAsync<string[]>(Stops));

        // "removed" is a render that takes the node out; the others change it where it stands.
        await Js.Run(page, $$"""
            () => {
              const u = document.getElementById('undo');
              const how = '{{how}}';
              if (how === 'disabled') u.disabled = true;
              else if (how === 'hidden') u.hidden = true;
              else if (how === 'aria-hidden') u.setAttribute('aria-hidden', 'true');
              else if (how === 'class') u.className = 'gone';
              else if (how === 'visibility') u.style.visibility = 'hidden';
              else u.remove();
            }
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('redo').tabIndex === 0");
        Assert.Equal(["redo"], await page.EvaluateAsync<string[]>(Stops));

        // Tab from outside reaches the toolbar.
        await page.FocusAsync("#before");
        await page.Keyboard.PressAsync(Keys.Tab);
        Assert.Equal("redo", await Active(page));
    }

    [Fact]
    public async Task A_control_enabled_later_does_not_make_a_second_stop()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Undo.Replace("id=\"undo\"", "id=\"undo\" disabled", StringComparison.Ordinal));
        Assert.Equal(["redo"], await page.EvaluateAsync<string[]>(Stops));

        await Js.Run(page, "() => { document.getElementById('undo').disabled = false; }");
        await page.WaitForFunctionAsync("() => document.getElementById('undo').tabIndex === -1 || document.getElementById('redo').tabIndex === -1");
        Assert.Single(await page.EvaluateAsync<string[]>(Stops));

        // And a toolbar whose every control was off has its stop when the first comes back.
        await Js.Run(page, "() => document.querySelectorAll('#bar button').forEach(b => { b.disabled = true; })");
        await Js.Frames(page);
        await Js.Run(page, "() => { document.getElementById('save').disabled = false; }");
        await page.WaitForFunctionAsync("() => document.getElementById('save').tabIndex === 0");
        Assert.Equal(["save"], await page.EvaluateAsync<string[]>(Stops));
    }

    [Fact]
    public async Task A_toolbar_whose_controls_are_all_hidden_for_now_still_has_one_stop()
    {
        if (NoBrowser) return;
        // Message actions that show on hover are visibility: hidden until then.
        var (page, _) = await OpenStyled("""
            <div role="toolbar" aria-label="Message actions" id="bar" style="visibility:hidden">
              <button type="button" id="a">A</button><button type="button" id="b">B</button><button type="button" id="c">C</button>
            </div>
            """);
        Assert.Equal(["a"], await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('#bar button')].filter(b => b.tabIndex === 0).map(b => b.id)"));
    }

    [Fact]
    public async Task An_editors_toolbar_is_left_to_the_editor()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div data-editor><div role="toolbar" aria-label="Formatting"><button type="button" id="a">A</button><button type="button" id="b">B</button></div></div>
            """);
        Assert.Null(await page.GetAttributeAsync("#b", "tabindex"));
    }

    private static Task<string> Active(Microsoft.Playwright.IPage page) =>
        page.EvaluateAsync<string>("() => document.activeElement.id");
}
