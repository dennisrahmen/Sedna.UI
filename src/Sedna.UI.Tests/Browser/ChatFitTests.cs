using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A message's actions never lie on its words, a bubble uses the width of a phone, and what stands in a
/// message or a card — a status, a composer, a block of code — keeps to its place there.
/// </summary>
public class ChatFitTests : ScriptTestBase
{
    private const string Actions = """<div class="chat-actions"><button class="btn btn--ghost btn--icon btn--sm" type="button" aria-label="Reply"><i class="ri-reply-line"></i></button></div>""";

    private static string Thread(string modifier) => $"""
        <div class="chat {modifier}" style="width: 380px">
          <div class="chat-message"><span class="avatar">AF</span><div class="chat-body"><div class="chat-meta"><span class="chat-author">Alex Fischer</span></div><div class="chat-bubble">Can you reroute ORD-4209?</div></div>{Actions}</div>
          <div class="chat-message chat-message--continued"><span class="avatar">AF</span><div class="chat-body"><div class="chat-meta"><span class="chat-author">Alex Fischer</span></div><div class="chat-bubble">It leaves at noon.</div></div>{Actions}</div>
          <div class="chat-message chat-message--mine"><div class="chat-body"><div class="chat-bubble">Done, it goes by EU-West.</div></div>{Actions}</div>
          <div class="chat-message chat-message--mine chat-message--continued"><div class="chat-body"><div class="chat-bubble">Tracking follows.</div></div>{Actions}</div>
        </div>
        """;

    [Fact]
    public async Task The_actions_of_a_message_stand_clear_of_its_words()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Thread(""));
        var overlaps = await page.EvaluateAsync<double[]>("""
            () => [...document.querySelectorAll('.chat-message')].map(m => {
              const g = document.createRange(); g.selectNodeContents(m.querySelector('.chat-bubble'));
              return m.querySelector('.chat-actions').getBoundingClientRect().bottom - g.getBoundingClientRect().top;
            })
            """);
        Assert.All(overlaps, o => Assert.True(o <= 0, $"The strip lies {o:0.#}px over the first line."));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task In_a_flat_thread_every_messages_actions_stand_at_the_end_of_its_row()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Thread("chat--flat"));
        var at = await page.EvaluateAsync<double[][]>("""
            () => [...document.querySelectorAll('.chat-message')].map(m => { const a = m.querySelector('.chat-actions').getBoundingClientRect(), r = m.getBoundingClientRect(); return [a.top - r.top, r.right - a.right, a.height]; })
            """);
        Assert.All(at, a => { Assert.Equal(at[0][0], a[0], 0.5); Assert.Equal(at[0][1], a[1], 0.5); Assert.Equal(at[0][2], a[2], 0.5); });
    }

    [Theory]
    [InlineData(220, 200)]
    [InlineData(1200, 600)]
    public async Task A_long_message_takes_a_narrow_threads_width_and_stops_at_its_measure_in_a_wide_one(int thread, int atLeast)
    {
        if (NoBrowser) return;
        var words = string.Join(' ', Enumerable.Repeat("carrier", 60));
        var (page, _) = await OpenStyled($"""<div class="chat" style="width: {thread}px"><div class="chat-message chat-message--mine" id="m"><div class="chat-body"><div class="chat-bubble">{words}</div></div></div></div>""");
        var width = await page.EvaluateAsync<double>("() => document.getElementById('m').getBoundingClientRect().width");
        Assert.InRange(width, atLeast, Math.Min(thread, 641));
    }

    [Theory]
    [InlineData("""<span class="agent-status" id="pill"><span class="agent-status-label">Reading the runbook</span></span>""")]
    public async Task A_status_in_a_message_is_as_long_as_its_words(string pill)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""<div class="chat" style="width: 700px"><div class="chat-message"><div class="chat-body" style="width: 500px">{pill}<div class="chat-bubble">Reading.</div></div></div></div>""");
        Assert.InRange(await page.EvaluateAsync<double>("() => document.getElementById('pill').getBoundingClientRect().width"), 50, 300);
    }

    [Theory]
    [InlineData("card-foot", "0px")]
    [InlineData("card-body", "0px")]
    [InlineData("chat-pane", "1px")]
    public async Task A_composer_draws_no_second_line_where_the_card_has_drawn_one(string place, string border)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""<div class="card"><div class="{place}"><form class="chat-composer" id="c"><div class="chat-composer-row"><textarea class="form-input" rows="1" aria-label="Message"></textarea></div></form></div></div>""");
        Assert.Equal(border, await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('c')).borderTopWidth"));
    }

    [Theory]
    [InlineData("""<pre class="code-block" id="pre"><code id="code">docker ps</code></pre>""")]
    [InlineData("""<div class="code-block"><pre id="pre"><code id="code">docker ps</code></pre></div>""")]
    [InlineData("""<div class="chat-bubble"><pre id="pre"><code id="code">docker ps</code></pre></div>""")]
    public async Task Code_in_a_block_has_the_blocks_room_and_no_tint_of_its_own(string block)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(block);
        var s = await page.EvaluateAsync<string[]>("() => { const p = getComputedStyle(document.getElementById('pre')), c = getComputedStyle(document.getElementById('code')); return [p.paddingLeft, String(sednaColour.rgba(c.backgroundColor)[3]), c.paddingLeft]; }");
        Assert.NotEqual("0px", s[0]);
        Assert.Equal("0", s[1]);
        Assert.Equal("0px", s[2]);
    }
}
