using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The parts of a <c>.workflow</c> well out of view are not rendered, so a run of hundreds
/// of steps costs what a short one does while its light moves.
/// </summary>
public class WorkflowAwayTests : ScriptTestBase
{
    private static string Long(int steps) => $"""
        <ol class="workflow" id="wf" style="width: 600px" tabindex="0">
            {string.Concat(Enumerable.Range(0, steps).Select(i => $"""<li class="workflow-step" id="s{i}"{(i == 0 ? " data-state=\"running\"" : "")}><article class="workflow-node"><header class="workflow-node-head"><span class="workflow-node-icon"><i class="ri-checkbox-blank-circle-line"></i></span><span class="workflow-node-title">Step {i}</span><span class="workflow-node-meta">meta</span></header></article></li>"""))}
        </ol>
        """;

    private static string Away(int step) => $"() => document.getElementById('s{step}').hasAttribute('data-workflow-away')";

    private static string Visibility(int step) => $"() => getComputedStyle(document.getElementById('s{step}')).contentVisibility";

    private async Task<IPage> OpenLong(int steps)
    {
        var page = await Open(Long(steps), head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);
        await page.SetViewportSizeAsync(1200, 800);
        return page;
    }

    [Fact]
    public async Task A_part_far_out_of_view_is_not_rendered_and_one_in_view_is_never_contained()
    {
        if (NoBrowser) return;
        var page = await OpenLong(40);
        await page.WaitForFunctionAsync(Away(39));

        // In view: drawn as written, with no containment, so a menu opened from a node
        // is not clipped to it.
        Assert.False(await page.EvaluateAsync<bool>(Away(0)));
        Assert.Equal("visible", await page.EvaluateAsync<string>(Visibility(0)));
        // Far out: skipped by the browser, at the size it had, so nothing around it moves.
        Assert.Equal("auto", await page.EvaluateAsync<string>(Visibility(39)));
        Assert.Equal(
            await page.EvaluateAsync<double>("() => document.getElementById('s0').getBoundingClientRect().width"),
            await page.EvaluateAsync<double>("() => document.getElementById('s39').getBoundingClientRect().width"));
        // The edge is never away: what is drawn reaches half the view past it.
        Assert.False(await page.EvaluateAsync<bool>(Away(3)));
    }

    [Fact]
    public async Task Scrolling_the_diagram_brings_the_far_end_back_and_lets_the_start_go()
    {
        if (NoBrowser) return;
        var page = await OpenLong(40);
        await page.WaitForFunctionAsync(Away(39));

        await Js.Run(page, "() => { const wf = document.getElementById('wf'); wf.scrollLeft = wf.scrollWidth; }");
        await page.WaitForFunctionAsync($"() => !({Away(39)})() && ({Away(0)})()");
    }

    [Fact]
    public async Task A_part_added_out_of_view_is_marked_and_a_page_scrolled_away_lets_all_go()
    {
        if (NoBrowser) return;
        var page = await OpenLong(10);

        await Js.Run(page, """
            () => {
                const wf = document.getElementById('wf');
                for (let i = 10; i < 40; i++) {
                    const li = document.getElementById('s1').cloneNode(true);
                    li.id = 's' + i;
                    wf.append(li);
                }
            }
            """);
        await page.WaitForFunctionAsync(Away(39));

        // The page scrolled far past the diagram: every part goes, and comes back with it.
        await Js.Run(page, "() => { document.body.style.paddingBottom = '6000px'; window.scrollTo(0, 5000); }");
        await page.WaitForFunctionAsync(Away(0));
        await Js.Run(page, "() => window.scrollTo(0, 0)");
        await page.WaitForFunctionAsync($"() => !({Away(0)})()");
    }

    /// <summary>
    /// A part marked away before the browser has laid it out has no size of its own to keep and folds
    /// to nothing. Whether the page paints between the sweep's two frames is a race the engine decides,
    /// so here it is always lost: the frames asked for are held and run in the task that adds the parts.
    /// </summary>
    [Theory]
    [InlineData("a whole diagram")]
    [InlineData("parts of a diagram")]
    public async Task Parts_swept_before_they_are_ever_painted_keep_their_size(string added)
    {
        if (NoBrowser) return;
        var whole = added == "a whole diagram";
        var page = await Open($"""<div id="host">{(whole ? "" : Long(2))}</div><template id="more">{Long(40)}</template>""",
            head: StylesheetTag, reducedMotion: ReducedMotion.Reduce);

        var folded = await page.EvaluateAsync<string[]>("""
            async whole => {
                const painted = window.requestAnimationFrame.bind(window);
                const frames = async n => { for (let i = 0; i < n; i++) await new Promise(r => painted(r)); };
                await frames(6);

                let held = [];
                window.requestAnimationFrame = f => held.push(f);
                const more = document.getElementById('more').content.cloneNode(true);
                if (whole) document.getElementById('host').append(more);
                else document.getElementById('wf').append(...[...more.querySelectorAll('.workflow > li')].slice(2));
                // The observers have run once these are through, and nothing has been painted.
                for (let i = 0; i < 4; i++) await null;
                for (let i = 0; i < 2; i++) { const now = held; held = []; now.forEach(f => f(performance.now())); }
                window.requestAnimationFrame = painted;
                held.forEach(f => painted(f));
                await frames(10);

                // The second step is in view and never let go; the first has no wire before it.
                const size = el => { const r = el.getBoundingClientRect(); return Math.round(r.width) + 'x' + Math.round(r.height); };
                const steps = [...document.querySelectorAll('#wf > li')].slice(1);
                const out = steps.filter(s => size(s) !== size(steps[0])).map(s => s.id + ' ' + size(s));
                if (!steps[steps.length - 1].hasAttribute('data-workflow-away')) out.push('the last step was not let go');
                return out;
            }
            """, whole);

        Assert.True(folded.Length == 0, $"{added}: {string.Join(", ", folded)}");
    }

    [Fact]
    public async Task A_diagram_taken_off_the_page_is_let_go_of_without_a_scroll()
    {
        if (NoBrowser) return;
        var page = await OpenLong(40);
        await page.WaitForFunctionAsync(Away(39));

        // Straight after the removal is seen — before a frame, a scroll or the sweep that follows one —
        // the page-wide observer has let go of the diagram's observers.
        var gone = await page.EvaluateAsync<int[]>("""
            async () => {
                let same = 0, disconnected = 0;
                const un = ResizeObserver.prototype.unobserve, dis = MutationObserver.prototype.disconnect;
                ResizeObserver.prototype.unobserve = function (el) { if (el.id === 'wf') same++; return un.call(this, el); };
                MutationObserver.prototype.disconnect = function () { disconnected++; return dis.call(this); };
                document.getElementById('wf').remove();
                await new Promise(r => queueMicrotask(r));
                await new Promise(r => queueMicrotask(r));
                const result = [same, disconnected];
                ResizeObserver.prototype.unobserve = un;
                MutationObserver.prototype.disconnect = dis;
                return result;
            }
            """);
        Assert.Equal(1, gone[0]);
        Assert.True(gone[1] >= 1, "The diagram's own observer is disconnected.");
    }
}
