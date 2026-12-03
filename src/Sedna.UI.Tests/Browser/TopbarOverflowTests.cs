using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// However much an app puts in its header, the user widget and the leading button stay whole and
/// inside the viewport: the middle of the bar gives way instead (13-frame-topbar.css).
/// </summary>
/// <remarks>
/// A consuming app's <c>.topbar--responsive</c> with several app buttons pushed <c>.user-trigger</c>
/// 44px past the right edge of a 375px screen, and the page scrolled sideways to reach it.
/// </remarks>
public class TopbarOverflowTests : ScriptTestBase
{
    private const string Topbar =
        """
        <header class="topbar {0}" id="topbar">
          <button class="topbar-btn topbar-btn--start" id="start" type="button" aria-label="Open navigation"><i class="ri-menu-line"></i></button>
          <div class="topbar-section"><span class="text-sm">Orders console, north depot dispatch</span></div>
          <div class="search"><i class="ri-search-line search-icon" aria-hidden="true"></i>
            <input class="search-input" type="search" aria-label="Search orders" placeholder="Search orders…" /></div>
          <div class="topbar-spacer"></div>
          <span class="health-badge health-badge--live"><span class="health-dot"></span> <span>Live</span></span>
          <span class="topbar-version">v4.12.0</span>
          <button class="topbar-btn" type="button" aria-label="Scan"><i class="ri-qr-scan-2-line"></i></button>
          <button class="topbar-btn" type="button" aria-label="New order"><i class="ri-add-line"></i></button>
          <button class="topbar-btn" type="button" aria-label="Print"><i class="ri-printer-line"></i></button>
          <button class="topbar-btn" type="button" aria-label="Notifications"><i class="ri-notification-3-line"></i></button>
          <button class="topbar-btn" type="button" aria-label="Theme"><i class="ri-sun-line"></i></button>
          <button class="topbar-btn" type="button" aria-label="Help"><i class="ri-question-line"></i></button>
          <div class="user-widget" id="widget">
            <button class="user-trigger" id="trigger" type="button">
              <span class="user-avatar">AF</span>
              <span class="user-info"><span class="user-name">Alex Fischer</span><span class="user-email">alex.fischer@example.com</span></span>
            </button>
          </div>
        </header>
        """;

    /// <summary>A header on its own and one inside a responsive shell, in both directions.</summary>
    public static TheoryData<string, string> Shells() => new()
    {
        { "bare", "ltr" }, { "bare", "rtl" }, { "responsive", "ltr" }, { "responsive", "rtl" },
    };

    private static string Shell(string shell, string dir)
    {
        var header = shell == "bare" ? string.Format(Topbar, "topbar--responsive") : string.Format(Topbar, "");
        var body = shell == "bare"
            ? $"""<div class="bare-layout">{header}<main class="page"><p>Orders</p></main></div>"""
            : $"""
              <div class="layout {(shell == "responsive" ? "layout--responsive" : "")}">
                <aside class="sidebar"><nav class="nav"><a class="nav-link" href="#"><i class="ri-home-line"></i><span>Overview</span></a></nav></aside>
                <div class="content">{header}<main class="page"><p>Orders</p></main></div>
              </div>
              """;
        return $"""<div dir="{dir}">{body}</div>""";
    }

    private sealed class Box
    {
        public double Left { get; set; }
        public double Right { get; set; }
        public double Width { get; set; }
        public double Natural { get; set; }
    }

    private static Task<Box> BoxOf(IPage page, string id) =>
        page.EvaluateAsync<Box>($$"""
            () => { const el = document.getElementById('{{id}}'); const r = el.getBoundingClientRect();
                    return { left: r.left, right: r.right, width: r.width, natural: el.scrollWidth }; }
            """);

    [Theory]
    [MemberData(nameof(Shells))]
    public async Task The_user_trigger_stays_whole_inside_a_phone_screen_under_an_overfull_header(string shell, string dir)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Shell(shell, dir));
        await page.SetViewportSizeAsync(375, 700);
        await Js.Settle(page);

        var viewport = await page.EvaluateAsync<double>("() => document.documentElement.clientWidth");
        foreach (var id in new[] { "trigger", "start" })
        {
            var box = await BoxOf(page, id);
            Assert.True(box.Left >= -0.5 && box.Right <= viewport + 0.5,
                $"{shell} {dir}: #{id} spans {box.Left}–{box.Right} in a {viewport}px viewport.");
            Assert.True(box.Width + 0.5 >= box.Natural,
                $"{shell} {dir}: #{id} was squeezed to {box.Width}px, under its own {box.Natural}px.");
        }

        var header = await BoxOf(page, "topbar");
        Assert.True(header.Right <= viewport + 0.5 && header.Left >= -0.5,
            $"{shell} {dir}: the header spans {header.Left}–{header.Right} in a {viewport}px viewport.");
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"),
            $"{shell} {dir}: the page scrolls sideways.");
        Assert.Empty(errors);
        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task A_header_with_room_keeps_every_button_at_its_full_width()
    {
        if (NoBrowser) return;
        // The floor only acts when the bar is overfull: at desktop width nothing is shrunk.
        var (page, errors) = await OpenStyled(Shell("bare", "ltr"));
        await page.SetViewportSizeAsync(1280, 700);
        await Js.Settle(page);

        var widths = await page.EvaluateAsync<double[]>(
            "() => [...document.querySelectorAll('.topbar-btn')].map(b => b.getBoundingClientRect().width)");
        var height = await page.EvaluateAsync<double>("() => { const bar = document.getElementById('topbar'), probe = document.createElement('span'); probe.style.cssText = 'position:absolute;block-size:var(--topbar-height)'; bar.appendChild(probe); const h = probe.getBoundingClientRect().height; probe.remove(); return h; }");
        Assert.All(widths, w => Assert.True(Math.Abs(w - height) < 0.5, $"A topbar button is {w}px wide where --topbar-height is {height}px."));
        Assert.Empty(errors);
        await page.Context.CloseAsync();
    }
}
