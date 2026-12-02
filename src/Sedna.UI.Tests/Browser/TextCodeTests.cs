using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>.text-code</c> is a code to read out: the groups are spaced by the stylesheet, a copy holds the digits
/// and nothing between them, a screen reader gets them one by one, and it runs left to right everywhere.
/// </summary>
public class TextCodeTests : ScriptTestBase
{
    private const string Fixture = """
        <div style="padding:24px" class="sedna-col sedna-gap-12">
          <span class="text-code" id="md"><span aria-hidden="true"><span>482</span><span>913</span></span><span class="visually-hidden">4 8 2 9 1 3</span></span>
          <span class="text-code text-code--sm" id="sm"><span aria-hidden="true"><span>482</span><span>913</span></span><span class="visually-hidden">4 8 2 9 1 3</span></span>
          <span class="text-code text-code--lg" id="lg"><span aria-hidden="true"><span>482</span><span>913</span></span><span class="visually-hidden">4 8 2 9 1 3</span></span>
          <div dir="rtl"><span class="text-code" id="rtl"><span aria-hidden="true"><span>482</span><span>913</span></span><span class="visually-hidden">4 8 2 9 1 3</span></span></div>
        </div>
        """;

    [Fact]
    public async Task The_gap_between_groups_is_the_stylesheets_and_a_copy_holds_the_digits_only()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Fixture);

        var gap = await page.EvaluateAsync<double[]>("""
            () => { const g = document.querySelectorAll('#md [aria-hidden] > span'); const cs = getComputedStyle(g[0]); const em = parseFloat(cs.fontSize);
                    // Between the last character and the next group's first: the boxes' distance, and the tracking the box ends with.
                    return [g[1].getBoundingClientRect().left - g[0].getBoundingClientRect().right + parseFloat(cs.letterSpacing), em]; }
            """);
        Assert.Equal(gap[1] * 0.6, gap[0], 0.75);

        // Selected as a reader selects it, which is what a copy takes.
        await page.Locator("#md").ClickAsync(new() { ClickCount = 3 });
        var copied = await page.EvaluateAsync<string>("() => getSelection().toString().trim()");
        Assert.Equal("482913", copied);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_screen_reader_gets_the_digits_one_by_one_and_not_the_run()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);
        var tree = await page.Locator("#md").AriaSnapshotAsync();
        Assert.Contains("4 8 2 9 1 3", tree, StringComparison.Ordinal);
        Assert.DoesNotContain("482", tree, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_sizes_follow_the_type_scale_and_a_code_runs_left_to_right_on_a_right_to_left_page()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Fixture);
        var sizes = await page.EvaluateAsync<double[]>("() => ['sm', 'md', 'lg'].map(id => parseFloat(getComputedStyle(document.getElementById(id)).fontSize))");
        Assert.True(sizes[0] < sizes[1] && sizes[1] < sizes[2], string.Join(", ", sizes));
        Assert.Equal("ltr", await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('rtl')).direction"));
        var order = await page.EvaluateAsync<bool>("""
            () => { const g = document.querySelectorAll('#rtl [aria-hidden] > span'); return g[0].getBoundingClientRect().left < g[1].getBoundingClientRect().left; }
            """);
        Assert.True(order);
    }

    private const string Frame = """
        <div id="box" style="width:400px; padding:12px 0; text-align:center; background:#fff; color:#000">
          <span class="text-code" id="c"><span aria-hidden="true"><span>888</span><span>888</span></span><span class="visually-hidden">8 8 8 8 8 8</span></span>
        </div>
        <div id="narrow" style="width:170px; text-align:center">
          <span class="text-code" id="w"><span aria-hidden="true"><span>8888</span><span>8888</span><span>8888</span></span><span class="visually-hidden">8 8 8 8 8 8 8 8 8 8 8 8</span></span>
        </div>
        """;

    [Fact]
    public async Task A_code_centres_exactly_because_no_tracking_follows_its_last_character()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame);
        var shot = await page.Locator("#box").ScreenshotAsync();
        var margins = await page.EvaluateAsync<double[]>("""
            async b64 => {
              const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob());
              const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
              const g = c.getContext('2d'); g.drawImage(img, 0, 0);
              const d = g.getImageData(0, 0, img.width, img.height).data;
              let left = img.width, right = -1;
              for (let y = 0; y < img.height; y++) for (let x = 0; x < img.width; x++)
                if (d[(y * img.width + x) * 4] < 128) { if (x < left) left = x; if (x > right) right = x; }
              return [left, img.width - 1 - right];
            }
            """, Convert.ToBase64String(shot));
        // '8' has equal side bearings, so the ink sits as far from one edge as from the other.
        Assert.True(Math.Abs(margins[0] - margins[1]) <= 1.5, $"Ink is {margins[0]}px from the left and {margins[1]}px from the right.");
    }

    [Fact]
    public async Task A_group_never_breaks_and_a_long_code_wraps_between_groups()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled(Frame);
        var r = await page.EvaluateAsync<double[]>("""
            () => { const g = [...document.querySelectorAll('#w [aria-hidden] > span')];
                    const tops = g.map(x => Math.round(x.getBoundingClientRect().top));
                    const lines = g.map(x => x.getClientRects().length);
                    return [new Set(tops).size, ...lines]; }
            """);
        Assert.True(r[0] >= 2, "A code wider than its box wraps.");
        Assert.All(r.Skip(1), n => Assert.Equal(1, n));   // each group is one box on one line
    }
}
