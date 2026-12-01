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
            () => { const g = document.querySelectorAll('#md [aria-hidden] > span'); const em = parseFloat(getComputedStyle(g[0]).fontSize);
                    return [g[1].getBoundingClientRect().left - g[0].getBoundingClientRect().right, em]; }
            """);
        Assert.True(gap[0] >= gap[1] * 0.4, $"The groups are {gap[0]}px apart at {gap[1]}px type.");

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
}
