using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>data-follow</c> on a <c>.workflow</c>: the step at work is kept in the middle of the
/// diagram while the run moves on, until the reader scrolls it out of view.
/// </summary>
public class WorkflowFollowTests : ScriptTestBase
{
    private static string Diagram(int running, string attributes = "data-follow", string after = "") => $"""
        <div style="width: 600px">
            <ol class="workflow" id="wf" {attributes}>
                {string.Concat(Enumerable.Range(0, 10).Select(i => $"""
                    <li class="workflow-step" id="s{i}"{(i < running ? " data-state=\"done\"" : i == running ? " data-state=\"running\"" : "")}>
                        <article class="workflow-node" id="n{i}">
                            <header class="workflow-node-head">
                                <span class="workflow-node-icon"><i class="ri-checkbox-blank-circle-line"></i></span>
                                <span class="workflow-node-title">Step {i}</span>
                                <span class="workflow-node-meta" id="m{i}">meta</span>
                            </header>
                        </article>
                    </li>
                    """))}
            </ol>
        </div>
        {after}
        """;

    /// <summary>How far the step's node is from the middle of the diagram, in pixels.</summary>
    private static string OffCentre(int step) => $$"""
        () => {
            const w = document.getElementById('wf').getBoundingClientRect();
            const n = document.getElementById('n{{step}}').getBoundingClientRect();
            return Math.abs((n.left + n.width / 2) - (w.left + w.width / 2));
        }
        """;

    private static string Centred(int step) => $"() => ({OffCentre(step)})() < 2";

    private const string Paused = "() => document.getElementById('wf').hasAttribute('data-follow-paused')";

    private static string Move(int from, int to) => $$"""
        () => {
            document.getElementById('s{{from}}').dataset.state = 'done';
            document.getElementById('s{{to}}').dataset.state = 'running';
        }
        """;

    private async Task<IPage> OpenDiagram(string html, ReducedMotion motion = ReducedMotion.Reduce)
    {
        var page = await Open(html, head: StylesheetTag, reducedMotion: motion);
        await page.SetViewportSizeAsync(1200, 800);
        return page;
    }

    /// <summary>Scrolls the diagram the way a reader does: a wheel over it.</summary>
    private static async Task Wheel(IPage page, double deltaX)
    {
        var box = await page.Locator("#wf").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
        var from = await Js.ScrollPosition(page, "#wf");
        await page.Mouse.WheelAsync((float)deltaX, 0);
        await Js.ScrollAtRest(page, "#wf", from);
    }

    [Fact]
    public async Task A_diagram_opens_on_the_step_at_work()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 6));
        await page.WaitForFunctionAsync(Centred(6));
        Assert.False(await page.EvaluateAsync<bool>(Paused));
    }

    [Fact]
    public async Task A_new_step_at_work_is_brought_to_the_middle()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 3));
        await page.WaitForFunctionAsync(Centred(3));

        await Js.Run(page, Move(3, 7));
        await page.WaitForFunctionAsync(Centred(7));
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(3)]
    public async Task Under_a_css_zoom_the_step_still_lands_in_the_middle(double zoom)
    {
        if (NoBrowser) return;
        // A wall screen is scaled with CSS `zoom` on a frame above the diagram. The rects
        // are in the viewport's pixels and the scroll offset in the diagram's own, so a
        // distance not divided back by the zoom overshoots by its factor.
        var z = zoom.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var page = await OpenDiagram($"""<div style="zoom:{z}">{Diagram(running: 3)}</div>""");
        await page.WaitForFunctionAsync($"() => ({OffCentre(3)})() < 2 * {z}");

        await Js.Run(page, Move(3, 7));
        await page.WaitForFunctionAsync($"() => ({OffCentre(7)})() < 2 * {z}");
    }

    [Fact]
    public async Task A_smooth_burst_of_changes_lands_on_the_last_rather_than_past_it()
    {
        if (NoBrowser) return;
        // Smooth scrolling, and five changes inside the time one smooth scroll takes. A
        // scroll BY an amount adds onto one still under way and overshoots by the sum.
        var page = await OpenDiagram(Diagram(running: 1), ReducedMotion.NoPreference);
        await page.WaitForFunctionAsync(Centred(1));

        await Js.Run(page, """
            async () => {
                for (let i = 1; i < 6; i++) {
                    document.getElementById('s' + i).dataset.state = 'done';
                    document.getElementById('s' + (i + 1)).dataset.state = 'running';
                    await new Promise(r => setTimeout(r, 60)); // page-timer: the app's changes arriving inside one smooth scroll
                }
            }
            """);
        await page.WaitForFunctionAsync(Centred(6));
    }

    [Fact]
    public async Task The_reader_scrolling_away_releases_it_and_scrolling_back_takes_it_up_again()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 6));
        await page.WaitForFunctionAsync(Centred(6));
        await Js.Run(page, "() => { window.follows = []; document.addEventListener('sedna-follow', e => window.follows.push(e.detail.following)); }");

        await Wheel(page, -2000);
        await page.WaitForFunctionAsync(Paused);
        Assert.Equal(new[] { false }, await page.EvaluateAsync<bool[]>("() => window.follows"));

        // Released: the run moves on and the diagram stays where the reader left it.
        var left = await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft");
        await Js.Run(page, Move(6, 7));
        await Js.Frames(page, 6);
        Assert.Equal(left, await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft"));

        // Back into view: following again.
        await Wheel(page, 2000);
        await page.WaitForFunctionAsync("() => !document.getElementById('wf').hasAttribute('data-follow-paused')");
        Assert.Equal(new[] { false, true }, await page.EvaluateAsync<bool[]>("() => window.follows"));
    }

    [Fact]
    public async Task A_scroll_the_browser_delivers_late_is_still_the_readers()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 6));
        await page.WaitForFunctionAsync(Centred(6));
        await page.Clock.InstallAsync();

        // The wheel reaches the diagram, and the scroll it causes reaches the page long after: a slow device, a loaded
        // machine. What makes it the reader's is the wheel before it, not how long ago the wheel was.
        await Js.Run(page, "() => document.getElementById('wf').dispatchEvent(new WheelEvent('wheel', { deltaX: -2000, bubbles: true }))");
        await page.Clock.FastForwardAsync(5000);
        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft = 0; }");

        await page.WaitForFunctionAsync(Paused);
    }

    [Fact]
    public async Task A_scroll_the_browser_delivers_before_the_wheel_is_still_the_readers()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 6));
        await page.WaitForFunctionAsync(Centred(6));

        // A browser that scrolls off the main thread has moved the diagram, and says so, before it delivers the wheel that
        // moved it, so the scroll has been seen, and left alone, when the wheel arrives. The wheel owns the scroll it caused, for as long as the scrolling has not ended.
        await Js.Run(page, """
            () => new Promise(resolve => {
              const w = document.getElementById('wf');
              w.addEventListener('scroll', () => {
                w.dispatchEvent(new WheelEvent('wheel', { deltaX: -2000, bubbles: true }));
                resolve();
              }, { once: true });
              w.scrollLeft = 0;
            })
            """);

        await page.WaitForFunctionAsync(Paused);
    }

    [Fact]
    public async Task A_scroll_the_reader_did_not_make_never_releases_it()
    {
        if (NoBrowser) return;
        // A render that changes the diagram's width, and the scrolls the script makes itself — neither is
        // the reader looking away.
        var page = await OpenDiagram(Diagram(running: 6));
        await page.WaitForFunctionAsync(Centred(6));

        await Js.Run(page, "() => { for (let i = 0; i < 10; i++) document.getElementById('m' + i).textContent = 'a much longer meta line than before'; }");
        await Js.Frames(page, 6);
        Assert.False(await page.EvaluateAsync<bool>(Paused));

        await Js.Run(page, Move(6, 8));
        await page.WaitForFunctionAsync(Centred(8));
    }

    [Fact]
    public async Task A_follow_button_brings_the_step_back_and_follows_again()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 6, after:
            """<button class="btn btn--sm" id="back" type="button" data-workflow-follow aria-controls="wf">Back to the step at work</button>"""));
        await page.WaitForFunctionAsync(Centred(6));

        await Wheel(page, -2000);
        await page.WaitForFunctionAsync(Paused);

        await page.Locator("#back").ClickAsync();
        await page.WaitForFunctionAsync(Centred(6));
        Assert.False(await page.EvaluateAsync<bool>(Paused));
    }

    [Fact]
    public async Task Without_data_follow_the_diagram_stays_where_it_is()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: 6, attributes: ""));
        await Js.Frames(page, 6);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft"));

        await Js.Run(page, Move(6, 8));
        await Js.Frames(page, 6);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft"));

        // Switched on later, it goes to the step at work.
        await Js.Run(page, "() => document.getElementById('wf').setAttribute('data-follow', '')");
        await page.WaitForFunctionAsync(Centred(8));
    }

    [Fact]
    public async Task A_diagram_run_down_in_a_box_of_fixed_height_follows_down()
    {
        if (NoBrowser) return;
        var html = Diagram(running: 3, attributes: "data-follow style=\"max-height: 300px; overflow-y: auto\"")
            .Replace("class=\"workflow\"", "class=\"workflow workflow--down\"", StringComparison.Ordinal);
        var page = await OpenDiagram(html, ReducedMotion.NoPreference);
        await page.WaitForFunctionAsync(CentredDown(3));
        await Js.ScrollAtRest(page, "#wf");
        await Js.Run(page, "() => { window.follows = []; document.addEventListener('sedna-follow', e => window.follows.push(e.detail.following)); }");

        await Js.Run(page, Move(3, 6));
        await page.WaitForFunctionAsync(CentredDown(6));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    private static string CentredDown(int step) => $$"""
        () => {
            const w = document.getElementById('wf').getBoundingClientRect();
            const n = document.getElementById('n{{step}}').getBoundingClientRect();
            return Math.abs((n.top + n.height / 2) - (w.top + w.height / 2)) < 2;
        }
        """;

    [Fact]
    public async Task The_step_at_work_is_the_last_running_then_waiting_then_the_next()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Diagram(running: -1));

        await Js.Run(page, "() => document.getElementById('s7').dataset.state = 'next'");
        await page.WaitForFunctionAsync(Centred(7));
        await Js.Run(page, "() => document.getElementById('s2').dataset.state = 'waiting'");
        await page.WaitForFunctionAsync(Centred(2));
        await Js.Run(page, "() => { document.getElementById('s5').dataset.state = 'running'; document.getElementById('s8').dataset.state = 'running'; }");
        await page.WaitForFunctionAsync(Centred(8));
    }

    private const string Follows = "() => window.follows";

    private async Task<IPage> Smooth(int running = 6, string after = "", bool rtl = false)
    {
        var page = await OpenDiagram(rtl ? Rtl(Diagram(running, after: after)) : Diagram(running, after: after), ReducedMotion.NoPreference);
        await page.WaitForFunctionAsync(Centred(running));
        await Js.ScrollAtRest(page, "#wf");
        await Js.Run(page, "() => { window.follows = []; document.addEventListener('sedna-follow', e => window.follows.push(e.detail.following)); }");
        return page;
    }

    /// <summary>The run moves on and the diagram scrolls to the new step; resolves once it is moving.</summary>
    private static async Task MoveAndStart(IPage page, int from, int to)
    {
        // Two scroll events: the part has judged the first and the one after it, so the scroll is under way for it, not only for the engine.
        await Js.Run(page, "() => { window.moving = 0; document.getElementById('wf').addEventListener('scroll', () => window.moving++); }");
        await Js.Run(page, Move(from, to));
        await page.WaitForFunctionAsync("() => window.moving >= 2");
    }

    private async Task AssertFollowedWithoutLettingGo(IPage page, int step)
    {
        await page.WaitForFunctionAsync(Centred(step));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    [Fact]
    public async Task A_press_inside_released_outside_leaves_nothing_behind()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        var box = await page.Locator("#wf").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + 5, box.Y + 5);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + 5, box.Y + box.Height + 200);
        await page.Mouse.UpAsync();

        await MoveAndStart(page, 6, 8);
        await AssertFollowedWithoutLettingGo(page, 8);
    }

    [Fact]
    public async Task A_key_that_does_not_scroll_leaves_nothing_behind()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        // Tab out of the diagram.
        await Js.Run(page, "() => document.getElementById('wf').dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true }))");

        await MoveAndStart(page, 6, 8);
        await AssertFollowedWithoutLettingGo(page, 8);
    }

    [Fact]
    public async Task A_wheel_the_app_cancels_leaves_nothing_behind()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await Js.Run(page, "() => document.getElementById('wf').addEventListener('wheel', e => e.preventDefault())");
        var box = await page.Locator("#wf").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.WheelAsync(300, 0);
        await Js.Frames(page, 3);

        await MoveAndStart(page, 6, 8);
        await AssertFollowedWithoutLettingGo(page, 8);
    }

    [Fact]
    public async Task A_click_on_the_diagram_during_the_scroll_it_made_does_not_take_the_scroll()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await MoveAndStart(page, 6, 8);
        var box = await page.Locator("#wf").BoundingBoxAsync();
        await page.Mouse.ClickAsync(box!.X + 5, box.Y + 5);

        await AssertFollowedWithoutLettingGo(page, 8);
    }

    [Fact]
    public async Task A_wheel_the_app_cancels_during_the_scroll_it_made_does_not_take_the_scroll()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await Js.Run(page, "() => document.getElementById('wf').addEventListener('wheel', e => e.preventDefault())");
        await MoveAndStart(page, 6, 8);
        var box = await page.Locator("#wf").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.WheelAsync(300, 0);

        await AssertFollowedWithoutLettingGo(page, 8);
    }

    /// <summary>
    /// What the reader does that does not move the diagram away from where the library is taking it — a finger dragging the page, a
    /// key that scrolls something else, a key on a node in it — is not a reason to let go: the run moves on again while
    /// it is happening, and the diagram follows that too.
    /// </summary>
    public static TheoryData<string, string> NotMovingAway() => new()
    {
        { "a touch drag", "w.dispatchEvent(new Event('touchmove', { bubbles: true }));" },
        { "space on a node's button", "document.getElementById('n0').dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));" },
        { "arrow down in a horizontal diagram", "document.getElementById('n0').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));" },
        { "arrow down on the diagram", "w.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));" },
        { "page down on the diagram", "w.dispatchEvent(new KeyboardEvent('keydown', { key: 'PageDown', bubbles: true }));" },
    };

    [Theory]
    [MemberData(nameof(NotMovingAway))]
    public async Task Input_that_does_not_move_the_diagram_away_does_not_take_the_scroll_from_the_library(string name, string input)
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        // On the first scroll the reader does it; on the third the run moves on to another step.
        await Js.Run(page, "(input) => { const w = document.getElementById('wf'); let n = 0; w.addEventListener('scroll', () => { n++; if (n === 1) new Function('w', input)(w); if (n === 3) { document.getElementById('s9').dataset.state = 'done'; document.getElementById('s5').dataset.state = 'running'; } }); }", input);
        await Js.Run(page, Move(2, 9));
        await page.WaitForFunctionAsync(Centred(5));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused), name);
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>
    /// The run moves on while the diagram is still going to the last step: the new place is behind the way it was going, or ahead of
    /// it. The step the first scroll still delivers goes the old way, and is the library's.
    /// </summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(5, true)]
    public async Task A_diagram_sent_somewhere_else_while_it_scrolls_is_followed_to_the_new_place_without_letting_go(int to, bool rtl)
    {
        if (NoBrowser) return;
        var page = await Smooth(2, "", rtl);
        await Js.Run(page, "(to) => { const w = document.getElementById('wf'); let n = 0; w.addEventListener('scroll', () => { n++; if (n === 6) { document.getElementById('s9').dataset.state = 'done'; document.getElementById('s' + to).dataset.state = 'running'; } }); }", to);
        await Js.Run(page, Move(2, 9));
        // The first step cannot be brought to the middle: the diagram goes as far as it can, which is the end where it begins.
        await page.WaitForFunctionAsync(to == 0 ? "() => Math.abs(document.getElementById('wf').scrollLeft) < 2" : Centred(to));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>
    /// The run moves on from a timer, a moment into the scroll, to a step behind the way the diagram was going: the scroll it was making
    /// goes on the old way for some events before the new one is under way, and every one of them is the library's.
    /// </summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(5, 1)]
    [InlineData(9, 0)]
    [InlineData(2, 2)]
    [InlineData(7, 1)]
    public async Task A_diagram_sent_back_from_a_timer_while_it_scrolls_is_followed_to_the_new_place_without_letting_go(int after, int frames)
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        // The change is made from a timer that is started on an event and a number of frames later, not from inside a scroll handler.
        await Js.Run(page, "([after, frames]) => { const w = document.getElementById('wf'); let n = 0; const change = () => { document.getElementById('s9').dataset.state = 'done'; document.getElementById('s0').dataset.state = 'running'; }; const wait = k => k ? requestAnimationFrame(() => wait(k - 1)) : setTimeout(change, 0); w.addEventListener('scroll', () => { if (++n === after) wait(frames); }); }", new[] { after, frames });
        await Js.Run(page, Move(2, 9));
        await page.WaitForFunctionAsync("() => document.getElementById('s0').dataset.state === 'running'");
        // The first step cannot be brought to the middle: the diagram goes as far as it can, which is the end where it begins.
        await page.WaitForFunctionAsync("() => Math.abs(document.getElementById('wf').scrollLeft) < 2");
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>
    /// A retarget behind the way the diagram was going: the scroll it was making delivers several more events the old way before
    /// the one to the new step moves, as the engines differ in how many. Each is the library's, and the first one nearer is the end of that. The end of the scroll that was interrupted arrives in the middle of it.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public async Task A_retarget_behind_the_way_the_diagram_was_going_delivers_every_step_that_way_as_the_librarys(int old)
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        // The scroll to the new step starts after the diagram has gone on the old way for `old` frames: it is sent to where it was going, and then to the new place.
        await Js.Run(page, """
            (old) => {
                const w = document.getElementById('wf'), scrollTo = w.scrollTo;
                let last = null;
                window.armed = false;
                const frame = () => new Promise(r => requestAnimationFrame(() => r()));
                w.scrollTo = function (o) {
                    if (!o || o.behavior !== 'smooth') return scrollTo.call(this, o);
                    if (!window.armed) { last = o; return scrollTo.call(this, o); }
                    window.armed = false;
                    scrollTo.call(this, last);
                    (async () => { for (let i = 0; i < old; i++) await frame(); w.dispatchEvent(new Event('scrollend')); scrollTo.call(w, o); window.sent = true; })();
                };
            }
            """, old);
        await MoveAndStart(page, 2, 9);
        await Js.Run(page, "() => { window.armed = true; document.getElementById('s9').dataset.state = 'done'; document.getElementById('s0').dataset.state = 'running'; }");
        await page.WaitForFunctionAsync("() => window.sent === true");
        await page.WaitForFunctionAsync("() => Math.abs(document.getElementById('wf').scrollLeft) < 2");
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>
    /// What each scroll event and each end of a scroll right after a retarget is judged to be, one at a time: the steps are made on the
    /// diagram and handed to the part in the same task, so nothing else is going on between them, and the diagram is paused or not at once.
    /// </summary>
    [Theory]
    // Behind the way it was going: the old way is the library's until the first step nearer the new place, and the one after that is the reader's.
    [InlineData(true, "+40,+20,+60", "F,F,T")]
    // An event with the diagram where it was sent from is not a step either way: the old way goes on after it.
    [InlineData(true, "+0,+40,+20", "F,F,F")]
    [InlineData(true, "+0,E", "F,F")]
    // The end of a scroll that was interrupted is skipped through the old way, and counts once a step has been made toward the place.
    [InlineData(true, "+40,E", "F,F")]
    [InlineData(true, "+40,+20,E", "F,F,T")]
    // Ahead of the way it was going, a step back is against both the old way and the new place: the reader's at once.
    [InlineData(false, "-200", "T")]
    public async Task A_retarget_is_judged_event_by_event(bool behind, string steps, string expected)
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        await Js.Run(page, """
            (steps) => {
                const w = document.getElementById('wf'), scrollTo = w.scrollTo;
                window.armed = false; window.probe = null;
                w.scrollTo = function (o) {
                    const r = scrollTo.call(this, o);
                    if (!window.armed || !o || o.behavior !== 'smooth') return r;
                    window.armed = false;
                    const at = w.scrollLeft, seen = [];
                    for (const step of steps.split(',')) {
                        if (step === 'E') w.dispatchEvent(new Event('scrollend'));
                        else { w.scrollLeft = at + Number(step); w.dispatchEvent(new Event('scroll')); }
                        seen.push(w.hasAttribute('data-follow-paused') ? 'T' : 'F');
                    }
                    window.probe = seen.join(',');
                    return r;
                };
            }
            """, steps);
        await MoveAndStart(page, 2, behind ? 9 : 6);
        await Js.Run(page, behind
            ? "() => { window.armed = true; document.getElementById('s9').dataset.state = 'done'; document.getElementById('s0').dataset.state = 'running'; }"
            : "() => { window.armed = true; document.getElementById('s6').dataset.state = 'done'; document.getElementById('s9').dataset.state = 'running'; }");
        await page.WaitForFunctionAsync("() => window.probe !== null");
        var seen = await page.EvaluateAsync<string>("() => window.probe");
        Assert.Equal(expected, seen);
    }

    /// <summary>The reader takes the diagram away before the scroll the library sent has made a step: the landing that waits for that scroll is the reader's to cancel.</summary>
    [Fact]
    public async Task A_reader_who_takes_the_diagram_away_before_the_scroll_made_a_step_is_not_pulled_back_by_the_landing()
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        await Js.Run(page, """
            () => {
                const w = document.getElementById('wf'), scrollTo = w.scrollTo;
                window.away = null;
                w.scrollTo = function (o) {
                    const r = scrollTo.call(this, o);
                    if (!o || o.behavior !== 'smooth') return r;
                    w.scrollLeft = w.scrollLeft - 300;
                    window.away = w.scrollLeft;
                    w.dispatchEvent(new Event('scroll'));
                    return r;
                };
            }
            """);
        await HoldLandings(page);
        await Js.Run(page, Move(2, 6));
        await page.WaitForFunctionAsync("() => window.away !== null");
        Assert.True(await page.EvaluateAsync<bool>(Paused));
        await FireLandings(page);
        await Js.ScrollAtRest(page, "#wf");
        Assert.True(Math.Abs(await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft - window.away")) < 2);
        Assert.True(await page.EvaluateAsync<bool>(Paused));
    }

    /// <summary>A smooth scroll that is moving when the landing's time is up is not landed: it is left to come to rest.</summary>
    [Fact]
    public async Task A_smooth_scroll_that_is_still_moving_when_the_landing_is_due_is_not_cut_short()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await Js.Run(page, "() => { const w = document.getElementById('wf'), scrollTo = w.scrollTo; window.scrolls = 0; w.scrollTo = function (o) { window.scrolls++; return scrollTo.call(this, o); }; }");
        await HoldLandings(page);
        await MoveAndStart(page, 6, 0);
        await FireLandings(page);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.scrolls"));
        await page.WaitForFunctionAsync("() => Math.abs(document.getElementById('wf').scrollLeft) < 2");
        await Js.ScrollAtRest(page, "#wf");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.scrolls"));
        Assert.False(await page.EvaluateAsync<bool>(Paused));
    }

    /// <summary>The way the diagram was going is only the library's for the one step it still delivers: a reader going on that way after it is the reader's.</summary>
    [Fact]
    public async Task A_scroll_the_way_the_diagram_was_going_before_it_was_sent_back_is_the_readers_once_it_has_landed()
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        await Js.Run(page, "() => { const w = document.getElementById('wf'); let n = 0; w.addEventListener('scroll', () => { n++; if (n === 6) { document.getElementById('s9').dataset.state = 'done'; document.getElementById('s5').dataset.state = 'running'; } }); }");
        await Js.Run(page, Move(2, 9));
        await page.WaitForFunctionAsync(Centred(5));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));

        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft += 900; }");
        await page.WaitForFunctionAsync(Paused);
    }

    /// <summary>Holds the landing's timer instead of running it, so a test fires it when the scenario says and no time is waited for.</summary>
    private static Task HoldLandings(IPage page) => Js.Run(page, "() => { const set = window.setTimeout; window.held = []; window.setTimeout = function (f, ms, ...a) { return ms >= 1000 ? window.held.push(f) : set.call(window, f, ms, ...a); }; }");

    /// <summary>Runs the landings held so far, as the time they wait for passing would.</summary>
    private static Task FireLandings(IPage page) => Js.Run(page, "() => { const h = window.held.splice(0); h.forEach(f => f()); }");

    /// <summary>The reader takes the diagram back where the library's scroll started: the landing that was waiting for it has nothing to land.</summary>
    [Fact]
    public async Task A_reader_who_scrolls_back_to_where_the_library_started_is_not_pulled_away_by_the_landing()
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        var start = await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft");
        await HoldLandings(page);
        await MoveAndStart(page, 2, 8);
        await Js.Run(page, $"() => {{ document.getElementById('wf').scrollTo({{ left: {start.ToString(System.Globalization.CultureInfo.InvariantCulture)}, behavior: 'instant' }}); }}");
        await page.WaitForFunctionAsync(Paused);

        // Where the reader's scroll rests: on a busy machine the engine still applies a step of the smooth scroll it was
        // making after the jump, so that is not always where the jump went.
        await Js.ScrollAtRest(page, "#wf");
        var rests = await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft");

        // The time a landing waits for passes.
        Assert.True(await page.EvaluateAsync<int>("() => window.held.length") > 0);
        await FireLandings(page);
        await Js.ScrollAtRest(page, "#wf");
        Assert.True(await page.EvaluateAsync<bool>(Paused));
        Assert.Equal(rests, await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft"), 1.0);
        Assert.Contains(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>The reader nudges the diagram the way the library is taking it and it comes to rest short, the step out of view.</summary>
    [Fact]
    public async Task A_nudge_the_way_the_library_is_going_that_rests_short_of_the_step_is_the_readers()
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        // Nudged by the page itself on the first event of the scroll that moved, after the part has judged it: asked for from here, a busy
        // machine lets the scroll run on until the step is in view, and then there is nothing to let go of.
        await Js.Run(page, """
            () => {
              const w = document.getElementById('wf'), from = w.scrollLeft;
              w.addEventListener('scroll', function nudge() {
                if (w.scrollLeft - from < 1) return;
                w.removeEventListener('scroll', nudge);
                w.scrollBy({ left: 300, behavior: 'instant' });
                window.nudged = true;
              });
            }
            """);
        await Js.Run(page, Move(2, 8));
        await page.WaitForFunctionAsync("() => window.nudged");
        await Js.ScrollAtRest(page, "#wf");

        Assert.False(await page.EvaluateAsync<bool>(Centred(8)));
        await page.WaitForFunctionAsync(Paused);
        Assert.Contains(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>The end of an earlier scroll arrives after the step at work has changed and before the scroll to it: it says nothing about that step.</summary>
    [Fact]
    public async Task The_end_of_an_earlier_scroll_arriving_after_the_run_moved_on_does_not_pause_following()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await Js.Run(page, "async () => { document.getElementById('s6').dataset.state = 'done'; document.getElementById('s2').dataset.state = 'running'; await Promise.resolve(); document.getElementById('wf').dispatchEvent(new Event('scrollend')); }");
        Assert.False(await page.EvaluateAsync<bool>(Paused));

        await page.WaitForFunctionAsync(Centred(2));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>The end of the scroll a retarget interrupted arrives once the scroll to the new step has been sent and before it has moved: it says nothing about the new step.</summary>
    [Fact]
    public async Task The_end_of_an_interrupted_scroll_arriving_after_the_new_scroll_was_sent_does_not_pause_following()
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        await Js.Run(page, "() => { const w = document.getElementById('wf'), scrollTo = w.scrollTo; window.stale = false; w.scrollTo = function (o) { const r = scrollTo.call(this, o); if (window.stale && o && o.behavior === 'smooth') { window.stale = false; this.dispatchEvent(new Event('scrollend')); } return r; }; }");
        await MoveAndStart(page, 2, 9);
        await Js.Run(page, "() => { window.stale = true; document.getElementById('s9').dataset.state = 'done'; document.getElementById('s5').dataset.state = 'running'; }");
        await page.WaitForFunctionAsync("() => !window.stale");
        Assert.False(await page.EvaluateAsync<bool>(Paused));

        await page.WaitForFunctionAsync(Centred(5));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    /// <summary>A smooth scroll that has come to rest leaves nothing for the landing that waited for it to start.</summary>
    [Fact]
    public async Task A_smooth_scroll_that_came_to_rest_is_not_landed_again()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await Js.Run(page, "() => { const w = document.getElementById('wf'), scrollTo = w.scrollTo; window.scrolls = 0; w.scrollTo = function (o) { window.scrolls++; return scrollTo.call(this, o); }; }");
        await HoldLandings(page);
        await MoveAndStart(page, 6, 8);
        await page.WaitForFunctionAsync(Centred(8));
        await Js.ScrollAtRest(page, "#wf");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.scrolls"));

        // The time a landing waits for passes.
        await FireLandings(page);
        await Js.ScrollAtRest(page, "#wf");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.scrolls"));
    }

    /// <summary>A smooth scroll that never starts — a tab that is not being painted gets no animation frames — is landed at once.</summary>
    [Fact]
    public async Task A_smooth_scroll_that_never_starts_is_landed_at_once()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await Js.Run(page, "() => { const w = document.getElementById('wf'), scrollTo = w.scrollTo; w.scrollTo = function (o) { if (o && o.behavior === 'smooth') return; return scrollTo.call(this, o); }; }");
        await Js.Run(page, Move(6, 8));
        await page.WaitForFunctionAsync(Centred(8));
        Assert.False(await page.EvaluateAsync<bool>(Paused));
    }

    /// <summary>The same, sent a second time inside the window the first one left: nothing is skipped.</summary>
    [Fact]
    public async Task A_third_change_inside_the_window_of_the_second_is_followed_too()
    {
        if (NoBrowser) return;
        var page = await Smooth(2);
        await Js.Run(page, "() => { const w = document.getElementById('wf'); let n = 0; w.addEventListener('scroll', () => { n++; if (n === 6) { document.getElementById('s9').dataset.state = 'done'; document.getElementById('s3').dataset.state = 'running'; } if (n === 8) { document.getElementById('s3').dataset.state = 'done'; document.getElementById('s7').dataset.state = 'running'; } }); }");
        await Js.Run(page, Move(2, 9));
        await page.WaitForFunctionAsync(Centred(7));
        await Js.ScrollAtRest(page, "#wf");
        Assert.False(await page.EvaluateAsync<bool>(Paused));
        Assert.DoesNotContain(false, await page.EvaluateAsync<bool[]>(Follows));
    }

    [Fact]
    public async Task A_scroll_after_the_scrolling_the_library_made_ended_is_the_readers()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await MoveAndStart(page, 6, 8);
        await page.WaitForFunctionAsync(Centred(8));
        await Js.ScrollAtRest(page, "#wf");
        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft = 0; }");

        await page.WaitForFunctionAsync(Paused);
    }

    [Fact]
    public async Task A_scroll_that_went_nowhere_does_not_mark_the_next_one_as_the_librarys()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        // The step at work is where it was: the diagram is centred already, so nothing is scrolled and no scrollend follows.
        await Js.Run(page, "() => { const s = document.getElementById('s6'); s.dataset.state = 'done'; s.dataset.state = 'running'; }");
        await Js.Frames(page, 6);
        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft = 0; }");

        await page.WaitForFunctionAsync(Paused);
    }

    private static string Rtl(string html) => html.Replace("<div style=\"width: 600px\">", "<div dir=\"rtl\" style=\"width: 600px\">", StringComparison.Ordinal);

    [Fact]
    public async Task A_diagram_in_a_right_to_left_page_follows_the_step_at_work()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Rtl(Diagram(running: 6)));
        await page.WaitForFunctionAsync(Centred(6));

        await Js.Run(page, Move(6, 8));
        await page.WaitForFunctionAsync(Centred(8));
        await Js.Run(page, Move(8, 3));
        await page.WaitForFunctionAsync(Centred(3));
        Assert.False(await page.EvaluateAsync<bool>(Paused));
    }

    [Fact]
    public async Task In_a_right_to_left_page_the_reader_scrolling_away_releases_it_and_back_takes_it_up_again()
    {
        if (NoBrowser) return;
        var page = await OpenDiagram(Rtl(Diagram(running: 6)));
        await page.WaitForFunctionAsync(Centred(6));
        await Js.ScrollAtRest(page, "#wf");
        var at = await page.EvaluateAsync<double>("() => document.getElementById('wf').scrollLeft");

        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft = 0; }");
        await page.WaitForFunctionAsync(Paused);
        await Js.ScrollAtRest(page, "#wf");
        await Js.Run(page, $"() => {{ document.getElementById('wf').scrollLeft = {at.ToString(System.Globalization.CultureInfo.InvariantCulture)}; }}");
        await page.WaitForFunctionAsync("() => !document.getElementById('wf').hasAttribute('data-follow-paused')");
    }

    [Fact]
    public async Task A_wheel_that_cannot_move_the_diagram_does_not_take_the_scroll_from_the_library()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await MoveAndStart(page, 6, 8);
        // Turning down a diagram that only goes across moves nothing.
        var box = await page.Locator("#wf").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.WheelAsync(0, 300);

        await AssertFollowedWithoutLettingGo(page, 8);
    }

    [Fact]
    public async Task A_scroll_that_moves_away_from_where_the_library_is_going_is_the_readers_whatever_made_it()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await MoveAndStart(page, 6, 8);
        // A focus that scrolls the diagram back: no wheel, touch, key or press in it.
        await Js.Run(page, "() => { const n = document.getElementById('n0'); n.tabIndex = 0; n.focus(); }");

        await page.WaitForFunctionAsync(Paused);
    }

    [Fact]
    public async Task A_diagram_hidden_in_the_middle_of_a_scroll_leaves_no_mark_behind()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await MoveAndStart(page, 6, 8);
        await Js.Run(page, "() => { document.getElementById('wf').parentElement.style.display = 'none'; }");
        await Js.Frames(page, 4);
        await Js.Run(page, "() => { document.getElementById('wf').parentElement.style.display = ''; }");
        await Js.Frames(page, 4);
        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft = 0; }");

        await page.WaitForFunctionAsync(Paused);
    }

    [Fact]
    public async Task A_focus_that_scrolls_the_diagram_after_it_was_hidden_in_the_middle_of_a_scroll_is_the_readers()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        await MoveAndStart(page, 6, 8);
        await Js.Run(page, "() => { document.getElementById('wf').parentElement.style.display = 'none'; }");
        await Js.Frames(page, 4);
        await Js.Run(page, "() => { document.getElementById('wf').parentElement.style.display = ''; }");
        await Js.Frames(page, 4);
        await Js.Run(page, "() => { const n = document.getElementById('n0'); n.tabIndex = 0; n.focus(); }");

        await page.WaitForFunctionAsync(Paused);
    }

    [Fact]
    public async Task A_target_within_a_pixel_is_not_scrolled_to_and_leaves_no_mark_behind()
    {
        if (NoBrowser) return;
        var page = await Smooth();
        // Nudged a little from the middle, then the run touches the step again: the way to the middle is under a pixel.
        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft += 0.6; }");
        await Js.ScrollAtRest(page, "#wf");
        await Js.Run(page, "() => { const s = document.getElementById('s6'); s.dataset.state = 'done'; s.dataset.state = 'running'; }");
        await Js.Frames(page, 6);
        await Js.Run(page, "() => { document.getElementById('wf').scrollLeft = 0; }");

        await page.WaitForFunctionAsync(Paused);
    }
}
