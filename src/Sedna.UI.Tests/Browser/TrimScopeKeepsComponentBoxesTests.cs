using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Narrowing where the generic capital trim is given moved the boxes of components that had relied on it. Each component
/// here sets text in a box of its own, and the box is its lines and no more: the trim of its own is given back whole, so the
/// box is not a pixel above its lines when the generic trim is not there to add one.
/// </summary>
public class TrimScopeKeepsComponentBoxesTests : ScriptTestBase
{
    // name, markup, selector of the box, how many lines of text it holds.
    public static TheoryData<string, string, string, int> Components() => new()
    {
        { "link-preview-body > span", """<div style="width:420px"><a class="link-preview" href="#"><span class="link-preview-body"><strong>Dock schedule</strong><span id="t">Inbound and outbound slots for all four docks, with the Thursday cut-off marked and the weekend rota set out below it.</span><small>ops.example.com</small></span></a></div>""", "#t", 2 },
        { "nav-link > span", """<nav class="nav" style="width:240px"><div class="nav-scroll"><a class="nav-link" href="#"><i class="ri-home-line"></i><span id="t">Orders</span></a></div></nav>""", "#t", 1 },
        { "topbar-section--wrap > span", """<header class="topbar"><div class="topbar-section topbar-section--wrap" style="width:320px"><span id="t">Orders are read from the depot feed and may be a few minutes behind the warehouse system</span></div></header>""", "#t", 2 },
        { "output-frame", """<ol role="list" class="output-frames" style="width:90rem"><li class="output-frame" id="t"><span>Orders.Pricing.PriceListResolver.Resolve(String currency)</span> <a class="output-frame-loc" href="#">PriceListResolver.cs:58</a></li></ol>""", "#t", 1 },
        { "file-batch-main", """<div class="file-batch" style="width:520px"><span class="file-batch-main" id="t"><span class="file-batch-title">Uploading 3 of 5</span><span class="file-meta"><span>45%</span><span>2.1 MB/s</span><span>12 s left</span></span></span></div>""", "#t", 1 },
        { "card-head-right", """<div class="card" style="width:420px"><div class="card-head"><strong>Order</strong><span class="card-head-right text-muted text-sm text-nums" id="t">11 tests in 1.97 s</span></div></div>""", "#t", 1 },
    };

    [Theory]
    [MemberData(nameof(Components))]
    public async Task A_component_box_is_its_lines_and_no_more(string name, string markup, string selector, int lines)
    {
        if (NoBrowser) return;
        foreach (var root in new[] { 16, 32 })
        {
            var (page, errors) = await OpenStyled($"<style>html {{ font-size: {root}px }}</style>{markup}");
            await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
            await Js.Settle(page);
            var m = await page.EvaluateAsync<double[]>("""
                s => { const el = document.querySelector(s); const cs = getComputedStyle(el); const r = el.getBoundingClientRect();
                       const pad = parseFloat(cs.paddingTop) + parseFloat(cs.paddingBottom) + parseFloat(cs.borderTopWidth) + parseFloat(cs.borderBottomWidth);
                       return [r.height, parseFloat(cs.lineHeight), pad]; }
                """, selector);
            Assert.True(Math.Abs(m[0] - lines * m[1]) < 0.05,
                $"{name} at a {root}px root is {m[0]:0.00}px high; {lines} line(s) of {m[1]:0.00}px are {lines * m[1]:0.00}px (its own padding and border: {m[2]:0.00}px).");
            Assert.Empty(errors);
        }
    }

    // The collapsed rail hides a link's label as a 1px box; the generic trim once gave that span padding, so it was
    // not the box the rail draws. The link is its icon and its own padding, and the label takes no room.
    [Fact]
    public async Task A_collapsed_rails_hidden_label_is_a_pixel_and_the_link_is_its_icon()
    {
        if (NoBrowser) return;
        foreach (var root in new[] { 16, 32 })
        {
            var (page, errors) = await OpenStyled($"<style>html {{ font-size: {root}px }}</style><aside class=\"sidebar collapsed\"><nav class=\"nav\"><div class=\"nav-scroll\"><a class=\"nav-link\" id=\"l\" href=\"#\"><i class=\"ri-home-line\" id=\"i\"></i><span id=\"t\">Orders</span></a></div></nav></aside>");
            await page.EvaluateAsync<bool>("() => document.fonts.ready.then(() => true)");
            await Js.Settle(page);
            var m = await page.EvaluateAsync<double[]>("""
                () => { const r = s => document.querySelector(s).getBoundingClientRect(); const cs = getComputedStyle(document.querySelector('#l'));
                        return [r('#t').width, r('#t').height, r('#l').height, r('#i').height, parseFloat(cs.paddingTop) + parseFloat(cs.paddingBottom)]; }
                """);
            Assert.True(Math.Abs(m[0] - 1) < 0.01 && Math.Abs(m[1] - 1) < 0.01, $"the hidden label at a {root}px root is {m[0]:0.00} by {m[1]:0.00}px, not 1 by 1.");
            Assert.True(Math.Abs(m[2] - (m[3] + m[4])) < 0.05, $"the rail link at a {root}px root is {m[2]:0.00}px high; its icon and padding are {m[3] + m[4]:0.00}px.");
            Assert.Empty(errors);
        }
    }
}
