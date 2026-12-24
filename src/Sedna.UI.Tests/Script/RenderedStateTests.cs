using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// State written from code, as a render writes it: a property set or an element replaced with no
/// event from the reader. What the script keeps beside it follows.
/// </summary>
public class RenderedStateTests : ScriptTestBase
{
    [Theory]
    [InlineData("form-check")]
    [InlineData("switch")]
    public async Task A_dependent_block_follows_an_option_ticked_from_code(string control)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($"""
            <label class="{control}"><input type="checkbox" id="on"> <span>E-mail me</span></label>
            <div class="choice-dependent choice-dependent--dim" id="block"><input class="form-input" id="to" aria-label="To"></div>
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('block').inert");

        await Js.Run(page, "() => { document.getElementById('on').checked = true; }");
        await page.WaitForFunctionAsync("() => !document.getElementById('block').inert");

        await Js.Run(page, "() => { document.getElementById('on').checked = false; }");
        await page.WaitForFunctionAsync("() => document.getElementById('block').inert");
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Select_all_and_its_count_follow_items_ticked_from_code_under_reduced_motion_too()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <fieldset>
              <label class="form-check"><input type="checkbox" id="all" data-check-all="o"> <span>All</span></label>
              <label class="form-check"><input type="checkbox" name="o" id="a"> <span>A</span></label>
              <label class="form-check"><input type="checkbox" name="o" id="b"> <span>B</span></label>
              <span id="n" data-check-count="o" data-check-format="{n} of {m}"></span>
            </fieldset>
            """, head: StylesheetTag, reducedMotion: Microsoft.Playwright.ReducedMotion.Reduce);

        await Js.Run(page, "() => { a.checked = true; }");
        await page.WaitForFunctionAsync("() => all.indeterminate && n.textContent === '1 of 2'");
        await Js.Run(page, "() => { b.checked = true; }");
        await page.WaitForFunctionAsync("() => all.checked && n.textContent === '2 of 2'");
    }

    [Fact]
    public async Task A_range_set_from_code_is_drawn_after_a_refresh()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <input class="form-range" id="r" type="range" min="0" max="100" value="10" aria-label="Share">
            <output class="form-range-value" for="r"><span id="v" data-range-value>10</span>%</output>
            """, head: StylesheetTag);

        Assert.Equal("70", await page.EvaluateAsync<string>("() => { r.value = 70; sednaUi.range.refresh(); return v.textContent; }"));
    }

    private const string Picker = """
        <div class="color-picker" data-color-picker>
          <div class="color-area" id="area" data-color-area role="slider" tabindex="0" aria-label="Shade" style="width:200px;height:100px"></div>
          <input id="hue" data-color-hue type="range" min="0" max="360" aria-label="Hue">
          <input id="field" data-color-value value="#3aa8e2" aria-label="Colour">
          <input id="red" data-color-channel="r" type="number" min="0" max="255" aria-label="Red">
        </div>
        """;

    [Theory]
    [InlineData("area")]
    [InlineData("hue")]
    [InlineData("red")]
    public async Task The_colour_picker_goes_on_from_a_colour_written_from_code(string part)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Picker);
        await page.FocusAsync("#area");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Js.Run(page, "() => { field.value = '#00ff00'; }");

        await page.FocusAsync("#" + part);
        await page.Keyboard.PressAsync(part == "red" ? "ArrowUp" : "ArrowLeft");

        // One step from green, and never one from the blue it began with.
        Assert.Matches("^#(0|1)[0-9a-f]f[a-f]0[0-9a-f]$", await page.InputValueAsync("#field"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_menu_button_says_closed_once_a_render_replaces_its_open_panel()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="menu-anchor">
              <button class="btn" id="more" type="button" data-menu-toggle aria-expanded="false" aria-haspopup="menu">More</button>
              <div class="menu" id="panel" role="menu" hidden><button class="menu-item" role="menuitem" type="button">Rename</button></div>
            </div>
            """);
        await page.ClickAsync("#more");
        Assert.Equal("true", await page.GetAttributeAsync("#more", "aria-expanded"));

        await Js.Run(page, "() => { const next = panel.cloneNode(true); next.hidden = true; next.removeAttribute('popover'); panel.replaceWith(next); }");
        await page.WaitForFunctionAsync("() => more.getAttribute('aria-expanded') === 'false'");

        await page.ClickAsync("#more");
        Assert.True(await page.IsVisibleAsync("#panel"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_mention_list_a_render_removes_gives_its_keys_back()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div class="mention-field">
              <textarea class="form-input" id="t" data-mention="who" aria-label="Note"></textarea>
              <div class="menu" id="who" role="listbox" hidden>
                <button class="menu-item" role="option" type="button" data-mention-value="ada">Ada</button>
              </div>
            </div>
            """);
        await page.FocusAsync("#t");
        await page.Keyboard.TypeAsync("@");
        await page.WaitForSelectorAsync("#who");
        await Js.Run(page, "() => who.remove()");
        await page.Keyboard.PressAsync("Enter");

        Assert.Equal("@\n", await page.InputValueAsync("#t"));
        Assert.Empty(errors);
    }

    private const string Nav = """
        <aside class="sidebar"><nav class="nav" id="nav" aria-label="Main">
          <input class="nav-filter-input" id="f" type="search" data-nav-filter aria-label="Filter">
          <div class="nav-scroll" id="links">
          <a class="nav-link" href="#a"><span>Alpha</span></a>
          <a class="nav-link" href="#b"><span>Beta</span></a></div>
        </nav></aside>
        """;

    [Fact]
    public async Task Clearing_the_nav_filter_with_Escape_is_heard_by_a_binding()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Nav);
        await Js.Run(page, "() => { window.heard = []; f.addEventListener('input', () => heard.push(f.value)); }");
        await page.FocusAsync("#f");
        await page.Keyboard.TypeAsync("al");
        await page.Keyboard.PressAsync("Escape");

        Assert.Equal(["a", "al", ""], await page.EvaluateAsync<string[]>("() => heard"));
        Assert.Equal(0, await page.Locator("[data-nav-miss]").CountAsync());
    }

    [Fact]
    public async Task A_link_rendered_under_a_filtered_nav_is_filtered_too()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Nav);
        await page.FocusAsync("#f");
        await page.Keyboard.TypeAsync("al");
        await Js.Run(page, "() => links.insertAdjacentHTML('beforeend', '<a class=\"nav-link\" id=\"late\" href=\"#g\"><span>Gamma</span></a>')");
        await page.WaitForFunctionAsync("() => late.hasAttribute('data-nav-miss')");
    }
}
