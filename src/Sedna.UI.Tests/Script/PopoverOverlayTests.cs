using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// What a <c>data-popover</c> trigger says about its panel, the platform anchoring it, and a
/// trigger nested inside another trigger of the same card.
/// </summary>
public partial class PopoverOverlayTests : ScriptTestBase
{
    private const string Body = """
        <div style="padding:200px 300px">
          <button type="button" id="hover" data-popover="card" data-popover-hover="only">Costs</button>
          <table><tbody><tr id="row" data-popover="card" data-popover-hover><td>ORD-1</td></tr></tbody></table>
          <button type="button" id="plain" data-popover="card" aria-expanded="false">More</button>
        </div>
        <div class="popover" id="card" popover><p>Summary</p></div>
        """;

    // The page's clock is paused where a test waits for a hover delay or for a card to stay: the test runs the time.
    private static readonly DateTime Epoch = new(2030, 1, 1);

    [Fact]
    public async Task Only_a_control_that_opens_its_panel_says_so_and_a_hover_only_trigger_does_not()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Body, clockPausedAt: Epoch);
        await page.FocusAsync("#hover");
        await page.Clock.RunForAsync(700);
        Assert.Null(await page.GetAttributeAsync("#hover", "aria-expanded"));
        Assert.Null(await page.GetAttributeAsync("#hover", "aria-controls"));

        await page.Keyboard.PressAsync("Escape");
        await page.ClickAsync("#plain");
        await Assertions.Expect(page.Locator("#plain")).ToHaveAttributeAsync("aria-expanded", "true");
        Assert.Equal("card", await page.GetAttributeAsync("#plain", "aria-controls"));
        await page.ClickAsync("#plain");
        await Assertions.Expect(page.Locator("#plain")).ToHaveAttributeAsync("aria-expanded", "false");

        await page.HoverAsync("#row");
        await page.Clock.RunForAsync(700);   // the hover delay
        await Assertions.Expect(page.Locator("#card")).ToBeVisibleAsync();
        Assert.Null(await page.GetAttributeAsync("#row", "aria-expanded"));
        Assert.Null(await page.GetAttributeAsync("#row", "aria-controls"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_panel_is_anchored_by_the_platform_with_no_anchor_bookkeeping()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled(Body);
        await page.ClickAsync("#plain");
        var r = await page.EvaluateAsync<double[]>("""
            () => { const t = document.getElementById('plain').getBoundingClientRect(), p = document.getElementById('card').getBoundingClientRect();
                    return [p.top - t.bottom, p.left - t.left]; }
            """);
        Assert.InRange(r[0], 0, 14);
        Assert.InRange(r[1], -1, 1);
        Assert.Equal("", await page.EvaluateAsync<string>("() => document.getElementById('plain').style.getPropertyValue('anchor-name')"));
        Assert.Equal("", await page.EvaluateAsync<string>("() => document.getElementById('card').style.getPropertyValue('position-anchor')"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_trigger_nested_in_the_one_the_card_is_open_at_does_not_move_the_card()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <div style="padding:200px 100px">
              <div id="pill" data-popover="card" data-popover-hover="only" style="display:inline-flex;gap:80px;padding:4px">
                <a href="#x" id="title">Standup</a>
                <button type="button" id="inner" data-popover="card" data-popover-hover>People</button>
              </div>
            </div>
            <div class="popover" id="card" popover style="--hover-delay: 50ms"><p>Summary</p></div>
            """, clockPausedAt: Epoch);
        await page.HoverAsync("#title");
        await page.Clock.RunForAsync(700);
        await Assertions.Expect(page.Locator("#card")).ToBeVisibleAsync();
        var before = await page.EvaluateAsync<double>("() => document.getElementById('card').getBoundingClientRect().left");

        await page.HoverAsync("#inner");
        await page.Clock.RunForAsync(800);
        var after = await page.EvaluateAsync<double>("() => document.getElementById('card').getBoundingClientRect().left");
        Assert.True(Math.Abs(before - after) < 1, $"The card moved from {before} to {after}.");
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('card').matches(':popover-open')"));
        Assert.Empty(errors);
    }

    // Every trigger the examples write that is a control says whether its panel is open
    // before it is first opened; a row or a hover-only trigger is not allowed to.
    [GeneratedRegex(@"<(button|a|span)\b[^>]*\bdata-popover=""[^>]*>", RegexOptions.Singleline)]
    private static partial Regex Trigger();

    [Fact]
    public void Every_control_trigger_in_the_examples_writes_aria_expanded()
    {
        var examples = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "Examples");
        var bad = new List<string>();
        foreach (var file in Directory.EnumerateFiles(examples, "*.*", SearchOption.AllDirectories))
        {
            foreach (Match m in Trigger().Matches(File.ReadAllText(file)))
            {
                var tag = m.Value;
                var control = tag.StartsWith("<button", StringComparison.Ordinal) || tag.Contains("role=\"button\"", StringComparison.Ordinal);
                var hoverOnly = tag.Contains("data-popover-hover=\"only\"", StringComparison.Ordinal);
                if (control && !hoverOnly && !tag.Contains("aria-expanded", StringComparison.Ordinal)) bad.Add($"{Path.GetFileName(file)}: {tag[..Math.Min(80, tag.Length)]}");
                if (hoverOnly && tag.Contains("aria-expanded", StringComparison.Ordinal)) bad.Add($"{Path.GetFileName(file)}: hover-only with aria-expanded");
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
