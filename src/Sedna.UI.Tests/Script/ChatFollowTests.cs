using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>data-follow</c> on a chat's thread: the output pane's mechanism (27-output.js) on a <c>.chat</c>, for text
/// that streams into the last message as well as for messages that arrive, with <c>.chat-jump</c> as the way back.
/// </summary>
public class ChatFollowTests : ScriptTestBase
{
    private static string Message(string text, string id = "") =>
        $"""<div class="chat-message chat-message--agent"><div class="chat-body"><div class="chat-bubble"><p{(id.Length > 0 ? $" id=\"{id}\"" : "")}>{text}</p></div></div></div>""";

    private static string Pane(string wrapper = "chat-pane", string follow = "data-follow", string jump = "data-follow-resume", string wrap = "") => $"""
        <div class="{wrapper}" id="pane" {wrap} style="height: 320px; width: 420px">
          <div class="chat" id="t" role="log" aria-label="Conversation" tabindex="0" {follow}>
            {string.Concat(Enumerable.Range(1, 12).Select(i => Message($"Order ORD-{4200 + i} is released.")))}
            {Message("The sync", "live")}
          </div>
          <button class="chat-jump" type="button" id="jump" {jump}>Jump to latest</button>
          <form class="chat-composer"><div class="chat-composer-row"><textarea class="form-input" rows="1" id="field" aria-label="Message"></textarea></div></form>
        </div>
        """;

    private const string AtEnd = "() => { const t = document.getElementById('t'); return t.scrollTop > 0 && t.scrollHeight - t.clientHeight - t.scrollTop <= 4; }";
    private const string Paused = "() => document.getElementById('t').hasAttribute('data-follow-paused')";
    private const string Stream = "() => { document.getElementById('live').firstChild.appendData(' stopped at 02:14 waiting for a lock on the orders table.'.repeat(6)); }";

    private static Task<bool> JumpShown(IPage page) =>
        page.EvaluateAsync<bool>("() => document.getElementById('jump').getClientRects().length > 0");

    [Theory]
    [InlineData("chat-pane", "")]
    [InlineData("chat-flyover", "popover=\"manual\"")]
    public async Task It_stays_at_the_end_while_a_message_grows_and_while_messages_arrive(string wrapper, string wrap)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Pane(wrapper, wrap: wrap));
        if (wrap.Length > 0) await Js.Run(page, "() => { document.getElementById('pane').showPopover(); }");
        await page.WaitForFunctionAsync(AtEnd);
        Assert.False(await JumpShown(page));

        for (var i = 0; i < 3; i++)
        {
            await Js.Run(page, Stream);
            await page.WaitForFunctionAsync(AtEnd);
        }
        await Js.Run(page, "() => { const m = document.getElementById('live').closest('.chat-message'); m.after(m.cloneNode(true)); }");
        await page.WaitForFunctionAsync(AtEnd);
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Text_that_streams_every_frame_does_not_read_as_the_reader_scrolling()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Pane());
        await page.WaitForFunctionAsync(AtEnd);
        // The height also grows with no change of the content, as it does while a picture or a font loads.
        await Js.Run(page, """
            async () => {
                window.follows = [];
                document.addEventListener('sedna-follow', e => window.follows.push(e.detail.following));
                const live = document.getElementById('live');
                for (let i = 0; i < 30; i++) {
                    live.firstChild.appendData(' waiting for a lock on the orders table');
                    await new Promise(r => queueMicrotask(r));
                    live.style.paddingBottom = (i * 6 + 6) + 'px';
                    await new Promise(r => requestAnimationFrame(r));
                }
            }
            """);
        Assert.Empty(await page.EvaluateAsync<bool[]>("() => window.follows"));
        await Js.Run(page, Stream);
        await page.WaitForFunctionAsync(AtEnd);
    }

    [Fact]
    public async Task A_reader_who_scrolled_up_is_left_there_and_the_jump_leads_back()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Pane());
        await page.WaitForFunctionAsync(AtEnd);
        await Js.Run(page, "() => { window.follows = []; document.addEventListener('sedna-follow', e => window.follows.push(e.detail.following)); document.getElementById('t').scrollTop = 40; }");
        await page.WaitForFunctionAsync(Paused);
        Assert.True(await JumpShown(page));

        await Js.Run(page, Stream);
        await Js.Frames(page, 4);
        Assert.Equal(40, await page.EvaluateAsync<double>("() => document.getElementById('t').scrollTop"));

        await page.FocusAsync("#jump");
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync(AtEnd);
        Assert.False(await JumpShown(page));
        // The button is gone, so the focus goes where it led rather than to the top of the page.
        Assert.Equal("t", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await Js.Run(page, Stream);
        await page.WaitForFunctionAsync(AtEnd);
        var follows = await page.EvaluateAsync<bool[]>("() => window.follows");
        Assert.Equal([false, true], follows);
    }

    [Fact]
    public async Task A_composer_that_grows_does_not_cover_the_end()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Pane());
        await page.WaitForFunctionAsync(AtEnd);
        await Js.Run(page, "() => { document.getElementById('field').style.height = '120px'; }");
        await Js.Frames(page, 3);
        await page.WaitForFunctionAsync(AtEnd);
        Assert.False(await page.EvaluateAsync<bool>(Paused));
    }

    [Fact]
    public async Task Without_the_attributes_the_thread_and_the_button_are_the_app_s()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Pane(follow: "", jump: ""));
        await Js.Frames(page);
        await Js.Run(page, Stream);
        await Js.Frames(page);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('t').scrollTop"));
        Assert.True(await JumpShown(page));
    }

    [Fact]
    public async Task The_jump_stands_over_the_foot_of_a_flyover_s_thread()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Pane("chat-flyover", wrap: "popover=\"manual\""));
        await Js.Run(page, "() => { document.getElementById('pane').showPopover(); }");
        await page.WaitForFunctionAsync(AtEnd);
        await Js.Run(page, "() => { document.getElementById('t').scrollTop = 40; }");
        await page.WaitForFunctionAsync(Paused);
        var inside = await page.EvaluateAsync<bool>("""
            () => { const j = document.getElementById('jump').getBoundingClientRect(), t = document.getElementById('t').getBoundingClientRect();
                    return j.bottom <= t.bottom && j.bottom > t.bottom - 40 && Math.abs(j.left + j.width / 2 - t.left - t.width / 2) < 2; }
            """);
        Assert.True(inside);
    }
}
