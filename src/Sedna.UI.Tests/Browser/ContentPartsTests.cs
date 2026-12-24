using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Parts of a page's content that stand in a measured relation to each other: a heatmap's labels on its
/// cells, Markdown and prose in one voice, and a long list that keeps every row in reach.
/// </summary>
public class ContentPartsTests : ScriptTestBase
{
    [Theory]
    [InlineData("heatmap", "")]
    [InlineData("heatmap heatmap--sm", "")]
    [InlineData("heatmap heatmap--lg", "")]
    [InlineData("heatmap", "--heatmap-cell: 20px")]
    public async Task A_heatmaps_labels_stand_on_its_columns_and_rows(string heatmap, string plot)
    {
        if (NoBrowser) return;
        var cells = string.Concat(Enumerable.Range(0, 28).Select(i => $"<span class=\"heatmap-cell\" id=\"c{i}\"></span>"));
        var rows = string.Concat(Enumerable.Range(0, 7).Select(i => $"<span id=\"r{i}\">{(i % 2 == 0 ? "Mon" : "")}</span>"));
        var (page, errors) = await OpenStyled($"""
            <div class="heatmap-plot" style="{plot}">
              <div class="heatmap-cols" aria-hidden="true"><span id="m1" style="grid-column: 1">Jun</span><span id="m2" style="grid-column: 3">Jul</span></div>
              <div class="heatmap-rows" aria-hidden="true">{rows}</div>
              <div class="{heatmap}" role="img" aria-label="Deployments">{cells}</div>
            </div>
            """);
        var off = await page.EvaluateAsync<double[]>("""
            () => {
              const r = id => document.getElementById(id).getBoundingClientRect(), mid = b => (b.top + b.bottom) / 2;
              return [r('m1').left - r('c0').left, r('m2').left - r('c14').left, mid(r('r0')) - mid(r('c0')), mid(r('r6')) - mid(r('c6'))];
            }
            """);
        Assert.All(off, d => Assert.InRange(d, -0.6, 0.6));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Markdown_and_prose_differ_in_size_and_spacing_only()
    {
        if (NoBrowser) return;
        const string Text = """<h1>One</h1><h2>Two</h2><h3>Three</h3><h4>Four</h4><p>A <a href="#">link</a> and <code>code</code>.</p><ul><li>Item</li></ul><blockquote><p>Quote</p></blockquote>""";
        var (page, errors) = await OpenStyled($"""<div class="prose" id="a">{Text}</div><div class="markdown-body" id="b">{Text}</div>""");
        var differ = await page.EvaluateAsync<string[]>("""
            () => {
              const props = ['color', 'fontWeight', 'fontFamily', 'fontStyle', 'textDecorationLine', 'borderInlineStart', 'backgroundColor', 'textWrapStyle'];
              const em = ['paddingInlineStart'];
              const list = id => [document.getElementById(id), ...document.getElementById(id).querySelectorAll('*')];
              const b = list('b'), out = [];
              list('a').forEach((el, i) => {
                const x = getComputedStyle(el), y = getComputedStyle(b[i]);
                for (const p of props) if (x[p] !== y[p]) out.push(`${el.tagName} ${p}: ${x[p]} / ${y[p]}`);
                for (const p of em) { const u = parseFloat(x[p]) / parseFloat(x.fontSize), v = parseFloat(y[p]) / parseFloat(y.fontSize); if (Math.abs(u - v) > 0.05) out.push(`${el.tagName} ${p}: ${u}em / ${v}em`); }
              });
              return out;
            }
            """);
        Assert.Empty(differ);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_row_far_down_a_long_list_is_left_out_until_the_keyboard_reaches_it()
    {
        if (NoBrowser) return;
        var rows = string.Concat(Enumerable.Range(0, 300).Select(i => $"<li><a class=\"list-row\" id=\"a{i}\" href=\"#\"><span class=\"list-main\"><span class=\"list-title\">ORD-{i}</span></span></a></li>"));
        var (page, errors) = await OpenStyled($"""<div class="sedna-scroll" style="max-height:300px"><ul class="list list--long" id="list">{rows}</ul></div>""");
        await Js.Frames(page, 3);
        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('#list > li')).contentVisibility"));
        await Js.Run(page, "() => document.getElementById('a250').focus()");
        await Js.Frames(page, 3);
        var seen = await page.EvaluateAsync<bool>("""
            () => { const a = document.getElementById('a250').getBoundingClientRect(), s = document.querySelector('.sedna-scroll').getBoundingClientRect(); return a.height > 10 && a.top >= s.top - 1 && a.bottom <= s.bottom + 1; }
            """);
        Assert.True(seen);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Small_text_on_a_filled_surface_and_the_head_of_a_busy_table_keep_their_contrast()
    {
        if (NoBrowser) return;
        const string Bubble = """<span class="file-item"><span class="file-item-name">label.pdf</span> <span class="file-item-size" data-ink>84 KB</span></span><a class="link-preview" href="#"><strong>Dock schedule</strong><small data-ink>ops.example.com</small></a>""";
        var (page, errors) = await OpenStyled($"""
            <div class="card"><table class="table" aria-busy="true"><thead><tr><th scope="col" data-ink>Order</th></tr></thead><tbody><tr><td>ORD-4209</td></tr></tbody></table></div>
            <div class="chat"><div class="chat-message"><div class="chat-bubble">{Bubble}</div></div><div class="chat-message chat-message--mine"><div class="chat-bubble">{Bubble}</div></div></div>
            <ul class="output"><li class="output-line output-line--error"><a class="output-frame-loc" href="#" data-ink>OrderPricer.cs:112</a></li></ul>
            """);
        var low = await page.EvaluateAsync<string[]>("""
            () => {
              const root = document.documentElement, out = [];
              document.getAnimations().forEach(a => a.cancel());
              const over = (a, b, k) => b.map((v, i) => a[i] * k + v * (1 - k));
              for (const variant of ['dark', 'light']) for (const contrast of [null, 'more']) {
                root.dataset.variant = variant;
                if (contrast) root.dataset.contrast = contrast; else delete root.dataset.contrast;
                document.getAnimations().forEach(a => a.finish?.());
                for (const el of document.querySelectorAll('[data-ink]')) {
                  const chain = [], dimmed = [];
                  for (let e = el; e; e = e.parentElement) chain.unshift(e);
                  let fill = [255, 255, 255];
                  for (const e of chain) {
                    const s = getComputedStyle(e);
                    if (Number(s.opacity) < 1) dimmed.unshift([Number(s.opacity), fill]);
                    fill = over(sednaColour.rgb(s.backgroundColor), fill, sednaColour.rgba(s.backgroundColor)[3]);
                  }
                  let ink = sednaColour.rgb(getComputedStyle(el).color);
                  for (const [k, behind] of dimmed) { ink = over(ink, behind, k); fill = over(fill, behind, k); }
                  const ratio = sednaColour.ratio(`rgb(${ink.map(Math.round)})`, `rgb(${fill.map(Math.round)})`);
                  if (ratio < 4.5) out.push(`${variant} ${contrast ?? ''} ${el.className || el.tagName}: ${ratio.toFixed(2)}`);
                }
              }
              return out;
            }
            """);
        Assert.Empty(low);
        Assert.Empty(errors);
    }
}
