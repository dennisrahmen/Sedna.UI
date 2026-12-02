using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A managed free-entry combo says what changed in the app's words: a chip added, removed, cleared, an entry refused
/// (with the message the input names) and a filter that matches nothing.
/// </summary>
public class ComboSaysTests : ScriptTestBase
{
    private const string Fixture = """
        <div style="padding:24px; width:520px">
          <label for="in">Send to</label>
          <div class="form-combo" id="host" data-combo="free" data-combo-managed data-combo-validate="email">
            <div class="form-combo-box">
              <input class="form-combo-input" id="in" type="text" autocomplete="off" aria-describedby="err">
              <span class="form-combo-actions"><button class="form-combo-btn form-combo-clear" type="button" aria-label="Clear"></button></span>
            </div>
            <template data-combo-chip>
              <span class="chip"><span class="chip-label"></span><button class="chip-dismiss" type="button" aria-label="Remove {label}"></button><input type="hidden" name="to"></span>
            </template>
            <p class="form-error" id="err" data-combo-error hidden></p>
            <p class="visually-hidden" aria-live="polite" id="live" data-combo-live
               data-combo-added="{label} added." data-combo-removed="{label} removed." data-combo-cleared="All removed."
               data-combo-invalid="{labels} is not an address."></p>
          </div>
          <div class="form-combo" id="pick" data-combo="single">
            <div class="form-combo-box"><input class="form-combo-input" id="q" type="text" role="combobox" autocomplete="off"></div>
            <div class="form-combo-panel"><div class="form-combo-list" role="listbox">
              <div class="form-combo-option" role="option" data-value="a">Alpha</div><div class="form-combo-option" role="option" data-value="b">Bravo</div></div>
              <p class="form-combo-empty">No match</p></div>
            <p class="visually-hidden" aria-live="polite" id="live2" data-combo-live data-combo-empty="Nothing matches {query}."></p>
          </div>
        </div>
        """;

    private static Task<string> Said(IPage page, string id = "live") => page.EvaluateAsync<string>("id => document.getElementById(id).textContent.trim()", id);

    [Fact]
    public async Task Chips_added_removed_cleared_and_refused_are_said_and_the_refusal_is_explained_where_the_input_points()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await page.FocusAsync("#in");
        await page.Keyboard.TypeAsync("alex.fischer@example.com");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("alex.fischer@example.com added.", await Said(page));
        Assert.True(await page.Locator("#err").IsHiddenAsync());

        await page.Keyboard.TypeAsync("ops@example");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("ops@example is not an address.", await Said(page));
        Assert.Equal("ops@example is not an address.", (await page.TextContentAsync("#err"))!.Trim());
        Assert.True(await page.Locator("#err").IsVisibleAsync());
        Assert.Equal("true", await page.GetAttributeAsync("#in", "aria-invalid"));
        Assert.Contains("err", (await page.GetAttributeAsync("#in", "aria-describedby"))!, StringComparison.Ordinal);
        Assert.Equal("underline", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.chip--invalid .chip-label')).textDecorationLine"));

        await page.Locator("[aria-label='Remove ops@example']").ClickAsync();
        Assert.Equal("ops@example removed.", await Said(page));
        Assert.True(await page.Locator("#err").IsHiddenAsync());

        await page.Locator(".form-combo-clear").ClickAsync();
        Assert.Equal("All removed.", await Said(page));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_filter_that_matches_nothing_is_said_once()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);
        await page.FocusAsync("#q");
        await page.Keyboard.TypeAsync("zzz");
        // Said when the filter first leaves nothing, with the query as it was then.
        Assert.Equal("Nothing matches z.", await Said(page, "live2"));
        await Js.Run(page, "() => { document.getElementById('live2').textContent = ''; }");
        await page.Keyboard.TypeAsync("z");   // still nothing: not said again
        Assert.Equal("", await Said(page, "live2"));
    }

    [Fact]
    public async Task A_rejected_chips_wave_is_drawn_in_forced_colours_in_a_colour_that_differs_from_the_ground()
    {
        if (NoBrowser || !BrowserEngine.EmulatesForcedColors) return;
        var page = await Open("""
            <div style="padding:24px"><span class="chip chip--invalid" id="c"><span class="chip-label" id="l">ops@example</span></span></div>
            """, head: StylesheetTag, forcedColors: ForcedColors.Active);
        var look = await page.EvaluateAsync<string[]>("""
            () => { const l = getComputedStyle(document.getElementById('l')), c = getComputedStyle(document.getElementById('c'));
                    return [l.textDecorationLine, l.textDecorationStyle, l.textDecorationColor, c.backgroundColor]; }
            """);
        Assert.Equal("underline", look[0]);
        Assert.Equal("wavy", look[1]);
        // Forced colours gives the text, and with it the decoration, the system text colour, against the system ground.
        Assert.NotEqual(look[3], look[2]);
    }

    [Fact]
    public async Task A_refused_entry_with_dollar_signs_in_it_is_said_as_typed()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);
        await page.FocusAsync("#in");
        await page.Keyboard.TypeAsync("a$&b");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("a$&b is not an address.", await Said(page));
        Assert.Equal("a$&b is not an address.", (await page.TextContentAsync("#err"))!.Trim());
        Assert.Empty(errors);
    }
}
