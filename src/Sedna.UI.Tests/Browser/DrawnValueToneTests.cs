using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Every drawn value takes its colour from the same <c>.series-*</c> classes: each part that
/// fills to a value changes its fill with each of them, and no part has tone modifiers of its own.
/// </summary>
public class DrawnValueToneTests : ScriptTestBase
{
    /// <summary>The parts that draw a value, and what paints it.</summary>
    private static readonly Dictionary<string, string?> Parts = new(StringComparer.Ordinal)
    {
        ["bar-list-fill"] = null,
        ["stack-bar-segment"] = null,
        ["stack-bar-swatch"] = null,
        ["meter-fill"] = null,
        ["tracker-block"] = null,
        ["gauge"] = "::before",
        ["progress-bar"] = null,
        ["progress-ring"] = "::before",
        ["progress-ring progress-ring--round"] = "::after",
        ["context-ring"] = null,
    };

    private static List<string> Series() =>
        [.. Regex.Matches(Assets.StripComments(Assets.Css), @"\.(?<n>series-[a-z0-9]+)\s*\{").Select(m => m.Groups["n"].Value).Distinct(StringComparer.Ordinal)];

    [Fact]
    public void The_series_hold_every_semantic_tone()
    {
        foreach (var tone in new[] { "brand", "go", "warn", "danger", "info", "secret", "muted" })
            Assert.Contains($"series-{tone}", Series());
    }

    [Fact]
    public void A_part_that_draws_a_value_has_no_tone_modifier_of_its_own()
    {
        var css = Assets.StripComments(Assets.Css);
        var own = Parts.Keys.Select(p => p.Split(' ')[0]).Distinct(StringComparer.Ordinal)
            .SelectMany(p => Regex.Matches(css, $@"\.{p}--(brand|go|warn|danger|info|secret|muted)(?![\w-])").Select(m => m.Value))
            .Distinct(StringComparer.Ordinal);
        Assert.Empty(own);
    }

    [Fact]
    public async Task Every_drawn_value_changes_its_fill_with_every_series_class()
    {
        if (NoBrowser) return;
        var series = Series();
        var parts = Parts.Keys.ToList();
        var markup = string.Concat(parts.Select((p, i) =>
            string.Concat(series.Select(s => $"""<span class="{p} {s}" id="p{i}-{s}" style="--value: {(p == "context-ring" ? "40" : "40%")}; --progress: 40%">4</span>"""))));
        var (page, errors) = await OpenStyled(markup);

        var fills = await page.EvaluateAsync<Dictionary<string, string>>("""
            pseudo => Object.fromEntries([...document.querySelectorAll('[id^=p]')].map(el => {
              const s = getComputedStyle(el, pseudo[parseInt(el.id.slice(1))]);
              return [el.id, s.backgroundColor + ' ' + s.backgroundImage];
            }))
            """, Parts.Values.ToArray());
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            // The numbered run and the tones that mean something are two palettes, and they share hues.
            foreach (var palette in series.GroupBy(s => char.IsAsciiDigit(s[^1])))
            {
                var same = palette.GroupBy(s => fills[$"p{i}-{s}"]).Where(g => g.Count() > 1).ToList();
                Assert.True(same.Count == 0, $".{part} paints the same for {string.Join("; ", same.Select(g => string.Join(", ", g)))}.");
            }
        }
        Assert.Empty(errors);
    }

    [Fact]
    public async Task A_ring_keeps_its_figure_readable_and_takes_no_colour_from_around_it()
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled("""
            <span class="progress-ring" id="plain" style="--progress: 40%">40%</span>
            <span class="progress-ring series-danger" id="toned" style="--progress: 40%">40%</span>
            <div class="series-danger"><span class="progress-ring" id="inside" style="--progress: 40%">40%</span></div>
            """);
        var at = await page.EvaluateAsync<string[]>("""
            () => ['plain', 'toned', 'inside'].flatMap(id => { const el = document.getElementById(id); return [getComputedStyle(el).color, getComputedStyle(el, '::before').backgroundImage]; })
            """);
        Assert.Equal(at[0], at[2]);
        Assert.NotEqual(at[1], at[3]);
        Assert.Equal(at[1], at[5]);
        Assert.Empty(errors);
    }
}
