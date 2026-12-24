using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>data-enter-submit</c> on a <c>.chat-composer</c> (23-composer.js): Enter presses the submit button,
/// Shift+Enter starts a line, and an Enter that belongs to an input method or an open list does neither.
/// </summary>
public class ComposerEnterTests : ScriptTestBase
{
    private const string Send = """<button class="btn btn--icon" type="submit" id="send" aria-label="Send">S</button>""";

    private static string Composer(string attributes = "data-enter-submit", string send = Send, string tag = "form") => $"""
        <{tag} class="chat-composer" id="composer" {attributes}><div class="chat-composer-row">
          <button class="btn btn--icon" type="button" aria-label="Attach a file" onclick="window.attached = true">A</button>
          <textarea class="form-input" rows="1" id="field" aria-label="Message"></textarea>
          {send}</div></{tag}>
        """;

    private async Task<IPage> OpenComposer(string body)
    {
        var (page, errors) = await OpenStyled(body);
        Assert.Empty(errors);
        await Js.Run(page, """
            () => {
                window.heard = [];
                document.addEventListener('change', e => window.heard.push('change ' + e.target.value));
                document.addEventListener('click', e => { const b = e.target.closest('#send'); if (b) window.heard.push('click'); });
                document.addEventListener('submit', e => { e.preventDefault(); window.heard.push('submit'); });
            }
            """);
        await page.FocusAsync("#field");
        return page;
    }

    private static Task<string[]> Heard(IPage page) => page.EvaluateAsync<string[]>("() => window.heard");

    [Fact]
    public async Task Enter_sends_what_was_typed_and_shift_enter_starts_a_line()
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer());

        await page.Keyboard.TypeAsync("Held");
        await page.Keyboard.PressAsync("Shift+Enter");
        await page.Keyboard.TypeAsync("until Friday");
        Assert.Empty(await Heard(page));
        await page.Keyboard.PressAsync("Enter");

        Assert.Equal(["change Held\nuntil Friday", "click", "submit"], await Heard(page));
        Assert.Equal("Held\nuntil Friday", await page.InputValueAsync("#field"));
        Assert.Null(await page.EvaluateAsync<bool?>("() => window.attached ?? null"));
    }

    [Fact]
    public async Task A_composer_without_a_form_hears_the_click()
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer(tag: "div"));
        await page.Keyboard.TypeAsync("Held");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal(["change Held", "click"], await Heard(page));
    }

    [Fact]
    public async Task Without_the_attribute_enter_starts_a_line()
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer(attributes: ""));
        await page.Keyboard.TypeAsync("Held");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("Held\n", await page.InputValueAsync("#field"));
        Assert.Empty(await Heard(page));
    }

    [Theory]
    [InlineData("data-enter-submit", """<button type="submit" id="send" disabled>S</button>""")]
    [InlineData("data-enter-submit", """<button type="submit" id="send" aria-disabled="true">S</button>""")]
    [InlineData("data-enter-submit", """<button type="submit" id="send" aria-busy="true">S</button>""")]
    [InlineData("""data-enter-submit aria-busy="true" """, """<button type="submit" id="send">S</button>""")]
    [InlineData("data-enter-submit", """<button type="button" id="send" aria-label="Stop">S</button>""")]
    [InlineData("data-enter-submit", """<span class="chat-composer-send" data-state="streaming"><button type="submit" id="send" aria-label="Stop">S</button></span>""")]
    [InlineData("data-enter-submit", """<span class="chat-composer-send" data-state="submitted"><button type="submit" id="send" aria-label="Stop">S</button></span>""")]
    public async Task A_send_that_cannot_be_pressed_is_not_and_no_line_is_started(string attributes, string send)
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer(attributes, send));
        await page.Keyboard.TypeAsync("Held");
        await page.Keyboard.PressAsync("Enter");
        Assert.Empty(await Heard(page));
        Assert.Equal("Held", await page.InputValueAsync("#field"));
    }

    [Fact]
    public async Task A_held_key_sends_once()
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer());
        await page.Keyboard.TypeAsync("Held");
        await page.Keyboard.DownAsync("Enter");
        await page.Keyboard.DownAsync("Enter");
        await page.Keyboard.UpAsync("Enter");
        Assert.Single(await Heard(page), "click");
        Assert.Equal("Held", await page.InputValueAsync("#field"));
    }

    [Theory]
    [InlineData("isComposing: true")]
    [InlineData("keyCode: 229")]
    [InlineData("ctrlKey: true")]
    public async Task An_enter_that_ends_a_word_or_carries_a_modifier_is_left_alone(string shape)
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer());
        await page.Keyboard.TypeAsync("Held");
        Assert.False(await page.EvaluateAsync<bool>($$"""
            () => { const e = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, {{shape}} });
                    document.getElementById('field').dispatchEvent(e); return e.defaultPrevented; }
            """));
        Assert.Empty(await Heard(page));
    }

    [Fact]
    public async Task An_open_mention_list_keeps_its_enter_and_the_next_one_sends()
    {
        if (NoBrowser) return;
        var page = await OpenComposer("""
            <form class="chat-composer" id="composer" data-enter-submit style="margin-top: 300px"><div class="chat-composer-row">
              <div class="mention-field"><textarea class="form-input" rows="1" id="field" data-mention="people" aria-label="Message"></textarea>
                <div class="menu" id="people" hidden aria-label="People">
                  <button class="menu-item" type="button" tabindex="-1" data-mention-value="alex.fischer" data-label="Alex Fischer">Alex Fischer</button></div></div>
              <button class="btn btn--icon" type="submit" id="send" aria-label="Send">S</button></div></form>
            """);
        await page.Keyboard.TypeAsync("@al");
        await page.WaitForSelectorAsync("#people .menu-item[data-active]");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("@alex.fischer ", await page.InputValueAsync("#field"));
        Assert.Empty(await Heard(page));
        await page.Keyboard.PressAsync("Enter");
        Assert.Contains("click", await Heard(page));
    }

    [Theory]
    [InlineData("""aria-expanded="true" """)]
    [InlineData("""aria-activedescendant="command-1" """)]
    public async Task An_open_list_of_the_app_s_own_keeps_its_enter(string open)
    {
        if (NoBrowser) return;
        var page = await OpenComposer(Composer().Replace("id=\"field\"", "id=\"field\" " + open, StringComparison.Ordinal));
        await page.Keyboard.TypeAsync("/res");
        await page.Keyboard.PressAsync("Enter");
        Assert.Empty(await Heard(page));
    }
}
