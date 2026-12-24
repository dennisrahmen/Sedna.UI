using System.Text;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A <c>.page-toc</c> longer than the room beside the page: it scrolls on its own and keeps
/// the section being read in view without moving the page; stacked, it is as long as its
/// list; <c>--collapse</c> shows only the current section's sub-sections; <c>--rail</c> is a
/// column of marks that opens on focus.
/// </summary>
/// <remarks>
/// The page scrolls in a <c>.sedna-scroll</c> box 400px tall holding a sticky split, and the
/// nav is held to <c>--page-toc-max: 368px</c> — the box less the aside's inset above and
/// below. Twelve sections of three sub-sections each make a list far longer than that.
/// </remarks>
public class LongContentsTests : ScriptTestBase
{
    private const int Sections = 12;
    private const int Subs = 3;

    private static string Fixture(int width = 900, string modifier = "", bool spy = true)
    {
        var body = new StringBuilder();
        var list = new StringBuilder();
        for (var s = 0; s < Sections; s++)
        {
            body.Append($"<h2 id=\"s{s}\">Section {s}</h2><div style=\"height:200px\"></div>");
            list.Append($"<li><a class=\"page-toc-link\" id=\"l{s}\" href=\"#s{s}\">Section {s}</a><ol class=\"page-toc-list\" id=\"sub{s}\">");
            for (var t = 0; t < Subs; t++)
            {
                body.Append($"<h3 id=\"s{s}-{t}\">Section {s}.{t}</h3><div style=\"height:200px\"></div>");
                list.Append($"<li><a class=\"page-toc-link\" id=\"l{s}-{t}\" href=\"#s{s}-{t}\">Section {s}.{t}</a></li>");
            }
            list.Append("</ol></li>");
        }
        return $"""
            <div class="sedna-scroll" id="box" style="max-height:400px; width:{width}px">
              <div class="sedna-split sedna-split--sm sedna-split--stack-sm sedna-split--sticky">
                <article>{body}</article>
                <aside class="sedna-split-aside" id="aside">
                  <nav class="page-toc {modifier}" id="toc" style="--page-toc-max: 368px" aria-label="On this page"{(spy ? " data-spy" : "")}>
                    <p class="page-toc-title">On this page</p>
                    <ol class="page-toc-list">{list}</ol>
                  </nav>
                </aside>
              </div>
            </div>
            """;
    }

    private static Task WaitFor(IPage page, string linkId) =>
        page.WaitForFunctionAsync(
            "id => document.getElementById(id).getAttribute('aria-current') === 'location'", linkId);

    private static async Task ScrollTo(IPage page, string targetId)
    {
        await Js.Run(page, "id => { const box = document.getElementById('box'); box.scrollTop = document.getElementById(id).offsetTop - box.offsetTop; }", targetId);
        await Js.ScrollAtRest(page, "#box");
    }

    // The link lies wholly inside what the nav shows.
    private static Task WaitInView(IPage page, string linkId) =>
        page.WaitForFunctionAsync("""
            id => {
              const n = document.getElementById('toc').getBoundingClientRect();
              const l = document.getElementById(id).getBoundingClientRect();
              return l.top >= n.top && l.bottom <= n.bottom;
            }
            """, linkId);

    private static Task<double> Number(IPage page, string expression) =>
        page.EvaluateAsync<double>(expression);

    [Fact]
    public async Task Beside_the_page_a_long_contents_scrolls_on_its_own()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture());
        await WaitFor(page, "l0");

        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('toc')).overflowY"));
        Assert.True(await Number(page, "() => document.getElementById('toc').getBoundingClientRect().height") <= 368.5);
        Assert.True(await Number(page, "() => { const n = document.getElementById('toc'); return n.scrollHeight - n.clientHeight; }") > 400);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_section_being_read_is_kept_in_view_inside_the_contents_and_the_page_stays_put()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture());
        await WaitFor(page, "l0");

        await ScrollTo(page, "s9-1");
        await WaitFor(page, "l9-1");
        await WaitInView(page, "l9-1");
        var expected = await Number(page, "() => document.getElementById('s9-1').offsetTop - document.getElementById('box').offsetTop");
        Assert.Equal(expected, await Number(page, "() => document.getElementById('box').scrollTop"), 1);

        // And back to the top: the first link comes back with it.
        await ScrollTo(page, "s0");
        await WaitFor(page, "l0");
        await WaitInView(page, "l0");
    }

    /// <summary>
    /// Focus on a link moves the page a little as well, as it does for anything that sticks, and the list
    /// used to follow the page back to the section being read, with the focused link out of view.
    /// </summary>
    [Fact]
    public async Task A_focused_link_stays_in_view_while_the_page_moves()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture());
        await ScrollTo(page, "s9-1");
        await WaitFor(page, "l9-1");
        await WaitInView(page, "l9-1");
        await Js.ScrollAtRest(page, "#toc");

        await page.Locator("#l0").FocusAsync();
        await ScrollTo(page, "s11-1");
        await WaitFor(page, "l11-1");
        await Js.ScrollAtRest(page, "#toc");
        await WaitInView(page, "l0");
    }

    [Fact]
    public async Task Stacked_above_the_page_the_contents_is_as_long_as_its_list()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(width: 480));
        await WaitFor(page, "l0");

        Assert.Equal("visible", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('toc')).overflowY"));
        Assert.Equal(0, await Number(page, "() => { const n = document.getElementById('toc'); return n.scrollHeight - n.clientHeight; }"));
    }

    private static Task<string> Shown(IPage page) =>
        page.EvaluateAsync<string>(
            "() => [...document.querySelectorAll('#toc ol ol')].filter(o => o.offsetHeight > 0).map(o => o.id).join(',')");

    [Fact]
    public async Task Collapse_shows_the_sub_sections_of_the_section_being_read_and_of_the_one_with_focus()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(modifier: "page-toc--collapse"));
        await WaitFor(page, "l0");
        Assert.Equal("sub0", await Shown(page));

        await ScrollTo(page, "s4-2");
        await WaitFor(page, "l4-2");
        Assert.Equal("sub4", await Shown(page));

        // A keyboard reader in another section sees its sub-sections while focus is there.
        await page.Locator("#l7").FocusAsync();
        Assert.Equal("sub4,sub7", await Shown(page));
        await page.Locator("#l7-0").FocusAsync();
        Assert.Equal("sub4,sub7", await Shown(page));
    }

    [Fact]
    public async Task Collapse_with_nothing_marked_shows_every_level()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture(modifier: "page-toc--collapse", spy: false));
        await Js.Frames(page);

        Assert.Equal(string.Join(",", Enumerable.Range(0, Sections).Select(s => $"sub{s}")), await Shown(page));
    }

    [Fact]
    public async Task The_rail_is_a_mark_per_link_and_opens_to_its_words_on_focus()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture(modifier: "page-toc--rail"));
        await WaitFor(page, "l0");
        await ScrollTo(page, "s8");
        await WaitFor(page, "l8");

        // At rest: the aside narrows to the rail, a link is a short mark, the current one
        // longer, and every link keeps its words for a screen reader.
        Assert.True(await Number(page, "() => document.getElementById('aside').getBoundingClientRect().width") <= 40);
        Assert.True(await Number(page, "() => document.getElementById('l3').getBoundingClientRect().height") <= 10);
        Assert.True(await Number(page, "() => document.getElementById('l8').getBoundingClientRect().width")
            > await Number(page, "() => document.getElementById('l3').getBoundingClientRect().width"));
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Section 3", Exact = true }).CountAsync());

        // Opened by focus: a panel over the content, the links at full size, the current one in view.
        await page.Locator("#l0").FocusAsync();
        Assert.Equal("absolute", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('toc')).position"));
        Assert.True(await Number(page, "() => document.getElementById('toc').getBoundingClientRect().width") >= 200);
        Assert.True(await Number(page, "() => document.getElementById('l3').getBoundingClientRect().height") >= 20);
        await WaitInView(page, "l8");
        Assert.Empty(errors);
    }
}
