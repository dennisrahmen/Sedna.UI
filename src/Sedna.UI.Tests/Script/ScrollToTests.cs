using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>sednaUi.scrollTo</c> stands an element in the upper third of what scrolls round it (40-scroll-to.js):
/// the nearest scroller alone, unless the page is asked for, and never the focus.
/// </summary>
public class ScrollToTests : ScriptTestBase
{
    /// <summary>A panel of 300px that scrolls, on a page that scrolls, with a passage far down in both.</summary>
    private static string Panel(string wrap = "", string panel = "", string before = "") => $$"""
        <div style="{{wrap}}"><button id="cite" type="button">1</button>
          <div style="height: 900px"></div>
          <div class="sedna-scroll" id="panel" tabindex="0" style="height: 300px; overflow-y: auto; {{panel}}">{{before}}
            <p style="height: 700px">Orders are checked at the bench.</p>
            <p><mark id="passage">Refunds are paid within five working days.</mark></p>
            <p style="height: 900px">Returns go back to the shelf.</p>
          </div>
          <div style="height: 2000px"></div></div>
        """;

    /// <summary>Where the element stands: its top and foot as shares of the scroller's free height, and both scroll offsets.</summary>
    private static Task<double[]> Read(IPage page, string id = "passage", double covered = 0) =>
        page.EvaluateAsync<double[]>("""
            ([id, covered]) => {
                const panel = document.getElementById('panel'), z = sednaUi._.zoomOf(panel);
                const p = panel.getBoundingClientRect(), e = document.getElementById(id).getBoundingClientRect();
                const top = p.top + covered, free = p.height - covered;
                return [(e.top - top) / free, (e.bottom - top) / free, panel.scrollTop, document.scrollingElement.scrollTop, e.top, innerHeight];
            }
            """, new object[] { id, covered });

    private async Task<IPage> OpenStill(string body)
    {
        var (page, errors) = await OpenStyled(body);
        Assert.Empty(errors);
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        return page;
    }

    private static Task<bool> Reveal(IPage page, string args = "'passage'") =>
        page.EvaluateAsync<bool>($"() => sednaUi.scrollTo({args})");

    [Theory]
    [InlineData("")]
    [InlineData("zoom: 1.5")]
    [InlineData("zoom: 0.8")]
    public async Task The_nearest_scroller_stands_the_element_in_its_upper_third_and_nothing_else_moves(string wrap)
    {
        if (NoBrowser) return;
        var page = await OpenStill(Panel(wrap));
        await page.FocusAsync("#cite");

        Assert.True(await Reveal(page));

        var at = await Read(page);
        Assert.InRange(at[0], 0, 1 / 3.0);
        Assert.InRange(at[1], 0, 1 / 3.0 + 0.01);
        // In the middle of the third, not merely inside it.
        Assert.Equal(1 / 6.0, (at[0] + at[1]) / 2, 0.01);
        Assert.Equal(0, at[3]);
        Assert.Equal("cite", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        Assert.Null(await page.GetAttributeAsync("#passage", "style"));
    }

    /// <summary>Panes that stand under each other are scrolled by their layout, which is the page there and moves only when asked.</summary>
    [Fact]
    public async Task The_layout_of_stacked_panes_is_the_page()
    {
        if (NoBrowser) return;
        var page = await OpenStill("""
            <div style="height: 400px; width: 340px; display: flex; flex-direction: column"><div class="full-layout full-layout--panes" id="layout"><div class="layout-panes">
              <section class="card card--fill"><div class="card-body"><p style="height: 900px">Orders are checked at the bench.</p></div></section>
              <section class="card card--fill"><div class="card-body"><p><mark id="passage">Refunds are paid within five working days.</mark></p><p style="height: 900px"></p></div></section>
            </div></div></div>
            """);
        Assert.True(await Reveal(page));
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.getElementById('layout').scrollTop"));
        Assert.True(await Reveal(page, "'passage', true"));
        Assert.InRange(await page.EvaluateAsync<double>("() => document.getElementById('layout').scrollTop"), 700, 1000);
    }

    [Fact]
    public async Task An_element_goes_by_reference_as_well_and_the_page_follows_when_asked()
    {
        if (NoBrowser) return;
        var page = await OpenStill(Panel());

        Assert.True(await Reveal(page, "document.getElementById('passage'), true"));

        var at = await Read(page);
        Assert.Equal(1 / 6.0, (at[0] + at[1]) / 2, 0.01);
        Assert.True(at[3] > 0, "The page did not scroll.");
        Assert.InRange(at[4], 0, at[5] / 3);
    }

    [Fact]
    public async Task The_page_alone_scrolls_only_when_asked()
    {
        if (NoBrowser) return;
        var page = await OpenStill("""<div style="height: 1500px"></div><p id="passage">Refunds are paid.</p><div style="height: 2000px"></div>""");
        Assert.True(await Reveal(page));
        Assert.Equal(0, await page.EvaluateAsync<double>("() => document.scrollingElement.scrollTop"));
        Assert.True(await Reveal(page, "'passage', true"));
        var top = await page.EvaluateAsync<double>("() => document.getElementById('passage').getBoundingClientRect().top / innerHeight");
        Assert.InRange(top, 0, 1 / 3.0);
    }

    [Theory]
    [InlineData("zoom: 1.25")]
    [InlineData("zoom: 0.8")]
    public async Task The_page_is_scrolled_right_under_a_zoom_of_its_own(string zoom)
    {
        if (NoBrowser) return;
        var page = await OpenStill($"""<style>html {"{"} {zoom} {"}"}</style><div style="height: 1500px"></div><p id="passage">Refunds are paid.</p><div style="height: 2000px"></div>""");
        Assert.True(await Reveal(page, "'passage', true"));
        var middle = await page.EvaluateAsync<double>("() => { const r = document.getElementById('passage').getBoundingClientRect(); return (r.top + r.bottom) / 2 / innerHeight; }");
        Assert.Equal(1 / 6.0, middle, 0.02);
    }

    [Fact]
    public async Task An_element_in_the_upper_third_stays_and_one_further_down_in_view_moves_up()
    {
        if (NoBrowser) return;
        var page = await OpenStill(Panel());

        await Js.Run(page, "() => { const p = document.getElementById('panel'); p.scrollTop = Math.round(document.getElementById('passage').getBoundingClientRect().top - p.getBoundingClientRect().top) - 6; }");
        var before = await Read(page);
        // Near the top edge, not in the middle where a reveal would put it anyway.
        Assert.InRange(before[0], 0, 0.05);
        Assert.True(await Reveal(page));
        Assert.Equal(before[2], (await Read(page))[2]);

        await Js.Run(page, "() => { document.getElementById('panel').scrollTop = 500; }");
        Assert.InRange((await Read(page))[1], 0.5, 1);
        Assert.True(await Reveal(page));
        Assert.Equal(1 / 6.0, (await Read(page))[0], 0.1);
    }

    [Fact]
    public async Task One_taller_than_the_third_starts_at_the_top()
    {
        if (NoBrowser) return;
        var page = await OpenStill(Panel(before: """<p style="height: 400px"></p><div id="long" style="height: 220px">A long passage</div>"""));
        Assert.True(await Reveal(page, "'long'"));
        Assert.Equal(0, (await Read(page, "long"))[0], 0.01);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("zoom: 1.5", 1.5)]
    public async Task Scroll_padding_and_the_element_s_own_margin_are_kept_clear(string wrap, double zoom)
    {
        if (NoBrowser) return;
        var page = await OpenStill(Panel(wrap, "scroll-padding-top: 20%", """<p style="height: 400px"></p><div id="long" style="height: 220px; scroll-margin-top: 10px">A long passage</div>"""));
        Assert.True(await Reveal(page, "'long'"));
        // A fifth of the 300px, and the ten.
        Assert.Equal(0, (await Read(page, "long", 70 * zoom))[0], 0.01);
        Assert.Equal("height: 220px; scroll-margin-top: 10px;", (await page.GetAttributeAsync("#long", "style"))!.TrimEnd(';') + ";");
    }

    [Theory]
    [InlineData("")]
    [InlineData("zoom: 1.5")]
    public async Task A_sticky_head_is_kept_clear_for_a_passage_the_keyboard_never_reaches(string wrap)
    {
        if (NoBrowser) return;
        var rows = string.Concat(Enumerable.Range(0, 60).Select(i => $"<tr><td>{(i == 40 ? "<mark class='hit'>ORD-4182</mark>" : $"ORD-{4100 + i}")}</td></tr>"));
        var page = await OpenStill($"""
            <div style="{wrap}"><div class="sedna-scroll" id="panel" tabindex="0" style="height: 300px; overflow-y: auto">
              <table class="table table--sticky"><thead id="head"><tr><th>Order</th></tr></thead><tbody>{rows}</tbody></table></div></div>
            """);
        await page.WaitForFunctionAsync("() => document.querySelector('table').style.getPropertyValue('--table-head-measured')");
        Assert.True(await Reveal(page, "document.querySelector('.hit')"));
        var read = await page.EvaluateAsync<double[]>("""
            () => { const h = document.getElementById('head').getBoundingClientRect(), p = document.getElementById('panel').getBoundingClientRect(), e = document.querySelector('.hit').getBoundingClientRect();
                    return [(e.top + e.bottom) / 2, h.bottom, p.bottom, p.top, h.top]; }
            """);
        Assert.True(read[1] > read[3] + 10, "The head did not stick, so the fixture tests nothing.");
        Assert.Equal(1 / 6.0, (read[0] - read[1]) / (read[2] - read[1]), 0.02);
    }

    [Fact]
    public async Task What_is_round_a_dialog_does_not_move_for_what_is_in_it()
    {
        if (NoBrowser) return;
        var page = await OpenStill("""
            <div style="height: 3000px"></div>
            <dialog class="modal" id="d" aria-label="Policy"><div class="modal-body" id="panel" tabindex="0" style="height: 200px">
              <p style="height: 600px">Orders</p><p id="passage">Refunds are paid.</p><p style="height: 600px"></p></div></dialog>
            """);
        await Js.Run(page, "() => { document.getElementById('d').showModal(); }");
        Assert.True(await Reveal(page, "'passage', true"));
        var at = await Read(page);
        Assert.InRange(at[0], 0, 1 / 3.0);
        Assert.Equal(0, at[3]);
    }

    [Fact]
    public async Task It_glides_unless_the_reader_asked_for_less_motion()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Panel());
        await Js.Run(page, """
            () => {
                window.asked = [];
                const own = Element.prototype.scrollTo;
                Element.prototype.scrollTo = function (o) { window.asked.push(o.behavior); return own.call(this, o); };
            }
            """);
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
        await Reveal(page);
        await Js.ScrollAtRest(page, "#panel", "0,0");
        Assert.Equal(1 / 6.0, (await Read(page))[0], 0.1);
        await Js.Run(page, "() => { document.getElementById('panel').scrollTo({ top: 0, behavior: 'instant' }); }");
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await Reveal(page);
        Assert.Equal(["smooth", "instant", "instant"], await page.EvaluateAsync<string[]>("() => window.asked"));
    }

    [Fact]
    public async Task Nothing_to_show_answers_false()
    {
        if (NoBrowser) return;
        var page = await OpenStill("""<p id="hidden" hidden>Refunds</p><p id="shown">Orders</p>""");
        var answers = await page.EvaluateAsync<bool[]>(
            "() => ['none', 'hidden', null, document.createElement('p'), 'shown'].map(t => sednaUi.scrollTo(t))");
        Assert.Equal([false, false, false, false, true], answers);
    }
}
