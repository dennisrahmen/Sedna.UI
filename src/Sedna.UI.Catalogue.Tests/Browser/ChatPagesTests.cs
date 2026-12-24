using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The chat demos through a real Blazor circuit: Enter sends through the app's own handler, the thread stays at
/// its end while the answer streams in by renders, and a reader who scrolled up is left there and counted for.
/// </summary>
[Collection(CatalogueAppCollection.Name)]
public class ChatPagesTests(CatalogueAppFixture app)
{
    private const string AtEnd = "() => { const t = document.getElementById('cs-thread'); return t.scrollTop > 0 && t.scrollHeight - t.clientHeight - t.scrollTop <= 4; }";

    [Fact]
    public async Task A_streamed_answer_keeps_the_thread_at_its_end_until_the_reader_scrolls_up()
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync("/chat");
        var pane = page.Locator(".chat-pane", new() { Has = page.Locator("#cs-thread") });
        var field = pane.Locator("textarea");
        await field.ScrollIntoViewIfNeededAsync();

        // The answer is written in a few seconds, so the page itself catches it half way: at its end while it grew past
        // the thread's height, then scrolled up by the reader.
        await Js.Run(page, """
            () => {
                const thread = document.getElementById('cs-thread'), jump = thread.parentElement.querySelector('.chat-jump');
                const step = () => {
                    const bubble = thread.querySelector('.chat-bubble--streaming'), length = bubble ? bubble.textContent.trim().length : 0;
                    const left = thread.scrollHeight - thread.clientHeight - thread.scrollTop;
                    if (!length || thread.scrollTop < 20 || left > 4) { requestAnimationFrame(step); return; }
                    window.half = { length, jump: getComputedStyle(jump).display };
                    thread.scrollTop = 0;
                };
                step();
            }
            """);
        await field.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => window.half");
        Assert.Equal("", await field.InputValueAsync());
        Assert.Equal("none", await page.EvaluateAsync<string>("() => half.jump"));

        await pane.Locator(".chat-jump").WaitForAsync();
        await pane.Locator(".chat-bubble--streaming").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('#cs-thread .chat-message:last-child').textContent.trim().length > half.length"),
            "Nothing was written after the reader scrolled up.");
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('cs-thread').scrollTop"));

        await field.FillAsync("And tonight?");
        // The app puts Send back and enables it a render later; until then Enter has nothing to press.
        await pane.Locator("button[type=submit]:enabled").WaitForAsync();
        await field.PressAsync("Enter");
        await pane.Locator(".chat-jump:has-text('2 new messages')").WaitForAsync();
        await pane.Locator(".chat-jump").ClickAsync();
        await page.WaitForFunctionAsync(AtEnd);
        await pane.Locator(".chat-jump").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.CloseAsync();
    }

    [Theory]
    [InlineData("/chat", "#composer")]
    [InlineData("/agent-chat", "#prompt-field")]
    public async Task Enter_in_a_composer_demo_does_not_load_the_page_again(string route, string heading)
    {
        if (app.NoBrowser) return;
        var page = await app.OpenInteractiveAsync(route);
        await Js.Run(page, "() => { window.stayed = true; window.sent = 0; document.addEventListener('submit', () => window.sent++); }");
        var field = page.Locator($".cat-ex:has({heading}) textarea").First;
        await field.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => window.sent === 1");
        // A page on its way out still answers for a moment.
        await Js.Frames(page, 10);
        Assert.True(await page.EvaluateAsync<bool>("() => window.stayed === true"));
        Assert.Equal("", await page.EvaluateAsync<string>("() => location.search"));
        await page.CloseAsync();
    }
}
