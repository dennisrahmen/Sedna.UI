using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// The element a catalogue page scrolls in. The frame scrolls inside <c>.page</c> and the window does not at all, so a scan
/// that sizes and scrolls by the window stops after the first screen. <c>window.sednaPage</c> answers, for whatever the page
/// is now: the scroller (the document when it scrolls, otherwise the one tall scroller that holds the page), where it is
/// scrolled to, how far it can go, and a way to scroll it.
/// </summary>
internal static class PageScroll
{
    private const string Script = """
        () => {
          if (window.sednaPage) return;
          const scrolls = e => e.scrollHeight - e.clientHeight > 1;
          const el = () => [document.scrollingElement, ...document.querySelectorAll('body *')]
            .filter(e => (e === document.scrollingElement || /(auto|scroll|overlay)/.test(getComputedStyle(e).overflowY)) && scrolls(e) && e.clientHeight >= innerHeight * 0.5)
            .sort((a, b) => (b.scrollHeight - b.clientHeight) - (a.scrollHeight - a.clientHeight))[0] || document.scrollingElement;
          window.sednaPage = {
            el,
            pos: () => el().scrollTop,
            max: () => { const s = el(); return s.scrollHeight - s.clientHeight; },
            to: y => { el().scrollTop = y; },
            reset: () => { window.scrollTo(0, 0); for (const e of document.querySelectorAll('*')) if (e.scrollTop) e.scrollTop = 0; },
          };
        }
        """;

    /// <summary>Defines <c>window.sednaPage</c> on the page, once per document.</summary>
    public static Task Install(IPage page) => Js.Run(page, Script);

    /// <summary>How far the page scrolls, in the scroller's own pixels.</summary>
    public static async Task<double> Max(IPage page)
    {
        await Install(page);
        return await page.EvaluateAsync<double>("() => window.sednaPage.max()");
    }

    /// <summary>Scrolls the page's scroller to <paramref name="y"/>.</summary>
    public static async Task To(IPage page, double y)
    {
        await Install(page);
        await Js.Run(page, "y => window.sednaPage.to(y)", y);
    }
}
