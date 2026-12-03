using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The scrollbar's colour and width are tokens read by the scrollers themselves, and its
/// thumb is a graphic a reader can see.
/// </summary>
public class ScrollbarTests : ScriptTestBase
{
    [Theory]
    [InlineData("--bg")]
    [InlineData("--card-bg")]
    [InlineData("--bg-elevated")]
    public void The_thumb_holds_three_to_one_against_every_surface_in_every_palette(string surface)
    {
        var failures = Tokens.Palettes
            .Select(p => (Palette: p, Ratio: Tokens.Contrast(Tokens.Resolved(p), "--scrollbar", surface)))
            .Where(m => m.Ratio < 3.0)
            .Select(m => $"{m.Palette}: {m.Ratio:0.00}:1")
            .ToList();

        Assert.True(failures.Count == 0,
            $"--scrollbar against {surface} is under 3:1 in " + string.Join(", ", failures));
    }

    [Fact]
    public void No_rule_styles_the_webkit_scrollbar_and_no_token_is_left_for_its_hover()
    {
        // Both engines read the standard properties, and with those set the pseudo-elements are
        // never drawn, so a rule on one is dead code that reads as if it did something.
        var css = Assets.StripComments(Assets.Css);
        Assert.DoesNotContain("::-webkit-scrollbar", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--scrollbar-hover", css, StringComparison.Ordinal);
        Assert.Empty(Regex.Matches(css, @"scrollbar-width\s*:\s*thin"));
    }

    [Fact]
    public async Task A_nested_scroller_reads_the_width_token_and_the_colour_tokens()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled("""
            <div id="outer" style="height:80px;overflow:auto"><div style="height:400px">tall</div></div>
            <div class="tabs" id="strip"><button class="tab" type="button">One</button></div>
            """);

        string Width(string id) => page.EvaluateAsync<string>($"() => getComputedStyle(document.getElementById('{id}')).scrollbarWidth").GetAwaiter().GetResult();

        // The platform's own width, on a scroller that is not <html>.
        Assert.Equal("auto", Width("outer"));
        // A component that hides its own still does.
        Assert.Equal("none", Width("strip"));

        await page.EvaluateAsync<object?>("() => document.documentElement.style.setProperty('--scrollbar-width', 'thin')");
        Assert.Equal("thin", Width("outer"));
        Assert.Equal("none", Width("strip"));

        await page.EvaluateAsync<object?>("() => document.documentElement.style.setProperty('--scrollbar', 'rgb(1, 2, 3)')");
        var colour = await page.EvaluateAsync<string>("() => getComputedStyle(document.getElementById('outer')).scrollbarColor");
        Assert.Contains("rgb(1, 2, 3)", await ColourReader.Colours(page, colour));
    }
}
