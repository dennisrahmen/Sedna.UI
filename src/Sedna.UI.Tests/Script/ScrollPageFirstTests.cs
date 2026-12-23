using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>data-scroll-page-first</c>: a wheel over an overflowing frame scrolls the page until the frame is docked under
/// what sticks above it, then the frame, and the same on the way back.
/// </summary>
public class ScrollPageFirstTests : ScriptTestBase
{
    private async Task<IPage> OpenFrame(string attribute, bool toolbar = true)
    {
        var rows = string.Concat(Enumerable.Range(0, 60).Select(i => $"<tr><td>ORD-{i}</td><td>Waiting on stock</td></tr>"));
        var (page, _) = await OpenStyled($"""
            <div class="layout" style="height:500px; width:700px"><div class="content"><main class="page" id="page">
              <div style="height:300px">Above</div>
              <section>{(toolbar ? "<div class=\"toolbar toolbar--sticky\" id=\"bar\"><button class=\"btn\" type=\"button\">New</button></div>" : "")}
              <div class="sedna-scroll-fit" {attribute} id="frame" tabindex="0" role="group" aria-label="Orders" style="--scroll-fit-max: 300px">
                <table class="table table--sticky" style="min-inline-size: 1200px"><thead><tr><th>Order</th><th>Reason</th></tr></thead><tbody>{rows}</tbody></table>
              </div><div style="height:900px">Below</div></section></main></div></div>
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('frame').hasAttribute('data-scroll-fit')");
        return page;
    }

    /// <summary>One wheel step over the frame, as the page's own listener sees it: whether it was taken, and where both scrollers are.</summary>
    private static Task<double[]> Wheel(IPage page, double y, double x = 0) => page.EvaluateAsync<double[]>("""
        ([x, y]) => {
          const f = document.getElementById('frame'), p = document.getElementById('page');
          const e = new WheelEvent('wheel', { deltaX: x, deltaY: y, bubbles: true, cancelable: true });
          f.querySelector('td').dispatchEvent(e);
          return [e.defaultPrevented ? 1 : 0, p.scrollTop, f.scrollTop];
        }
        """, new[] { x, y });

    private static Task<double> Gap(IPage page) => page.EvaluateAsync<double>("""
        () => {
          const f = document.getElementById('frame').getBoundingClientRect(), b = document.getElementById('bar');
          return f.top - b.getBoundingClientRect().bottom;
        }
        """);

    [Fact]
    public async Task The_page_takes_the_wheel_until_the_frame_is_docked_and_the_frame_after_that()
    {
        if (NoBrowser) return;
        var page = await OpenFrame("data-scroll-page-first");
        double[] taken = [1, 100, 0], left = await Wheel(page, 100);
        Assert.Equal(taken, left);

        // Never past the dock, however far the wheel turned.
        await Wheel(page, 5000);
        await Js.Frames(page, 3);
        Assert.InRange(await Gap(page), 0, 9);
        Assert.Equal(0, (await Wheel(page, 100))[0]);

        // Scrolled past, the way back is the page's until the frame is docked again.
        await Js.Run(page, "() => { document.getElementById('page').scrollTop += 200; }");
        Assert.Equal(0, (await Wheel(page, 100))[0]);
        Assert.Equal(1, (await Wheel(page, -5000))[0]);
        await Js.Frames(page, 3);
        Assert.InRange(await Gap(page), 0, 9);
        Assert.Equal(0, (await Wheel(page, -100))[0]);
    }

    [Fact]
    public async Task A_sideways_wheel_and_a_frame_that_did_not_ask_are_the_browsers()
    {
        if (NoBrowser) return;
        var asked = await OpenFrame("data-scroll-page-first");
        Assert.Equal(0, (await Wheel(asked, 10, 100))[0]);
        var plain = await OpenFrame("");
        Assert.All(await Wheel(plain, 100), v => Assert.Equal(0, v));
    }

    [Fact]
    public async Task The_frame_takes_the_wheel_where_the_page_cannot_scroll()
    {
        if (NoBrowser) return;
        var page = await OpenFrame("data-scroll-page-first", toolbar: false);
        await Js.Run(page, "() => { document.getElementById('page').style.overflow = 'hidden auto'; document.querySelector('section > :last-child').remove(); const p = document.getElementById('page'); p.scrollTop = p.scrollHeight; }");
        Assert.Equal(0, (await Wheel(page, 100))[0]);
    }

    /// <summary>The browser's own wheel, not a dispatched one: the listener can hold it.</summary>
    [Fact]
    public async Task A_real_wheel_over_the_frame_scrolls_the_page_and_not_the_frame()
    {
        if (NoBrowser) return;
        var page = await OpenFrame("data-scroll-page-first");
        await page.Mouse.MoveAsync(200, 440);
        await page.Mouse.WheelAsync(0, 120);
        await page.WaitForFunctionAsync("() => document.getElementById('page').scrollTop > 0");
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('frame').scrollTop"));
    }

    [Fact]
    public async Task A_wheel_the_browser_no_longer_lets_go_of_is_left_to_it()
    {
        if (NoBrowser) return;
        var page = await OpenFrame("data-scroll-page-first");
        const string Wheel = """
            cancelable => {
                document.getElementById('frame').dispatchEvent(new WheelEvent('wheel', { deltaY: 60, bubbles: true, cancelable }));
                return document.getElementById('page').scrollTop;
            }
            """;
        Assert.Equal(0, await page.EvaluateAsync<double>(Wheel, false));
        await page.EvaluateAsync(Wheel, true);
        await page.WaitForFunctionAsync("() => document.getElementById('page').scrollTop > 0");
    }
}
