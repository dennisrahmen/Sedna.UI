using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The list page that stays searchable, on <c>/page-recipes</c>: once its page has scrolled,
/// the toolbar is at the top of the page and the table's head directly under it, in the app's
/// frame as the recipe draws it, on a desktop and on a phone, where the toolbar wraps.
/// </summary>
/// <remarks>
/// The library's suite pins the parts one by one (<c>StickyToolbarTests</c>); this is the
/// recipe as copied, inside <c>.page</c>, where the page's padding, the card and the measured
/// height all have to agree for the head to land under the toolbar.
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
public class StickyListRecipeTests(CatalogueAppFixture app)
{
    private sealed record Reading(
        double PageTop, double PageBottom, double HeadingBottom, double ToolbarTop, double ToolbarBottom,
        double ToolbarHeight, double Pad, double TheadTop, double TheadBottom, double Measured, double Control, double ScrollTop, string Overflow);

    private async Task<IPage> OpenAt(int width, int height)
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.Url("/page-recipes"), new() { WaitUntil = WaitUntilState.Load });
        await page.WaitForSelectorAsync("[data-interactive='true']");
        return page;
    }

    private static async Task<Reading> Scrolled(IPage page, int by)
    {
        await Js.Run(page, """
            y => {
              const bar = document.querySelector('.toolbar--sticky');
              bar.scrollIntoView({ block: 'center' });
              bar.closest('.page').scrollTop = y;
            }
            """, by);
        await Js.Frames(page, 3);
        // The height is written a frame after the toolbar takes its size.
        await page.WaitForFunctionAsync("""
            () => {
              const bar = document.querySelector('.toolbar--sticky');
              const written = parseFloat(bar.parentElement.style.getPropertyValue('--toolbar-sticky-measured'));
              return Math.abs(written - bar.getBoundingClientRect().height) < 0.02;
            }
            """);
        return System.Text.Json.JsonSerializer.Deserialize<Reading>(await page.EvaluateAsync<string>("""
            () => {
              const bar = document.querySelector('.toolbar--sticky');
              const scroller = bar.closest('.page');
              const thead = scroller.querySelector('.table--sticky thead');
              const r = e => e.getBoundingClientRect();
              const control = r(bar.querySelector('input')).height;
              return JSON.stringify({
                pageTop: r(scroller).top, pageBottom: r(scroller).bottom,
                headingBottom: r(scroller.querySelector('h1')).bottom,
                toolbarTop: r(bar).top, toolbarBottom: r(bar).bottom, toolbarHeight: r(bar).height,
                pad: parseFloat(getComputedStyle(bar).getPropertyValue('--toolbar-sticky-pad')),
                theadTop: r(thead).top, theadBottom: r(thead).bottom,
                measured: parseFloat(bar.parentElement.style.getPropertyValue('--toolbar-sticky-measured')),
                control, scrollTop: scroller.scrollTop, overflow: getComputedStyle(scroller).overflowY + ' ' + scroller.scrollHeight + '/' + scroller.clientHeight,
              });
            }
            """), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
    }

    [BrowserTheory]
    [InlineData(1280, 900, false)]
    [InlineData(375, 812, true)]
    public async Task After_scrolling_the_toolbar_is_in_view_and_the_head_of_a_table_that_fits_right_under_it(
        int width, int height, bool wraps)
    {
        var page = await OpenAt(width, height);

        var r = await Scrolled(page, 500);

        Assert.True(r.HeadingBottom <= r.PageTop, $"The page head was still in view at {r.HeadingBottom} under a page starting at {r.PageTop}, scrolled {r.ScrollTop} ({r.Overflow}).");
        Assert.True(r.Pad > 0, "The toolbar has no band.");
        // The band reaches the page's edge, and the head starts where the band ends.
        Assert.Equal(r.PageTop, r.ToolbarTop - r.Pad, 1);
        Assert.Equal(r.ToolbarHeight, r.Measured, 1);

        // On a phone the table is wider than its card, and the card scrolls it sideways: the head goes with its rows.
        var wide = await page.EvaluateAsync<bool>("() => document.querySelector('.toolbar--sticky').closest('.page').querySelector('.table--sticky').closest('.card').hasAttribute('data-table-wide')");
        Assert.Equal(wraps, wide);
        if (!wide)
        {
            Assert.Equal(r.ToolbarBottom + r.Pad, r.TheadTop, 1);
            Assert.True(r.TheadBottom <= r.PageBottom, "The head was below the page's visible edge.");
        }

        if (wraps)
            Assert.True(r.ToolbarHeight > r.Control * 1.5,
                $"The toolbar did not wrap at {width}px ({r.ToolbarHeight}px against a {r.Control}px control), so the case is not tested.");

        // Further down the list the two stay together.
        var further = await Scrolled(page, 800);
        Assert.Equal(further.PageTop, further.ToolbarTop - further.Pad, 1);
        if (!wide) Assert.Equal(further.ToolbarBottom + further.Pad, further.TheadTop, 1);

        await page.Context.CloseAsync();
    }

    [BrowserTheory]
    [InlineData(1280, 700)]
    [InlineData(390, 700)]
    public async Task The_keyboard_leaves_every_row_wholly_clear_of_the_toolbar_and_the_head(int width, int height)
    {
        var page = await OpenAt(width, height);
        await page.EvaluateAsync<string>("() => { document.querySelector('.toolbar--sticky input').scrollIntoView({ block: 'center' }); return ''; }");
        await page.FocusAsync(".toolbar--sticky input");
        var problems = new List<string>();
        foreach (var key in new[] { Keys.Tab, Keys.ShiftTab })
            for (var i = 0; i < 24; i++)
            {
                await page.Keyboard.PressAsync(key);
                await Js.Frames(page, 2);
                var c = await page.EvaluateAsync<string>(Sedna.UI.Tests.TestSupport.FocusReach.Covered);
                if (c.Length > 0) problems.Add($"{key} {i}: {c}");
            }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }
}
