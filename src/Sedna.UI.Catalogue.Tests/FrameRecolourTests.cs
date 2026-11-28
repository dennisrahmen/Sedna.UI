using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// An example that gives a frame region a colour of its own sets every colour drawn on it.
/// </summary>
/// <remarks>
/// A region's tokens default to the page's roles, so an example that moves the surface and not
/// the rest leaves the rest on the page's colours: the "Quiet text" header set its surface,
/// text, quiet text and hover to the brand and drew its dividers in the page's border, a dark
/// line across an orange bar. Readers copy examples, so one that sets four of five teaches the
/// four. Every declaration block in an example — a <c>style</c> attribute or a CSS rule — that
/// sets a region's surface sets the whole family.
/// </remarks>
public class FrameRecolourTests
{
    private static readonly (string Surface, string[] Family)[] Regions =
    [
        ("--topbar-bg", ["--topbar-fg", "--topbar-muted", "--topbar-hover", "--topbar-border"]),
        ("--sidebar-bg", ["--sidebar-fg", "--sidebar-muted", "--sidebar-hover", "--sidebar-border"]),
        ("--bottombar-surface", ["--bottombar-fg", "--bottombar-muted", "--bottombar-hover"]),
    ];

    private static readonly Regex StyleAttribute = new(@"style\s*=\s*""(?<body>[^""]*)""", RegexOptions.Compiled);
    private static readonly Regex CssRule = new(@"\{(?<body>[^{}]*)\}", RegexOptions.Compiled);

    [Fact]
    public void Every_family_token_is_one_the_stylesheet_reads()
    {
        var css = File.ReadAllText(Path.Combine(CatalogueAssets.AppDir, "..", "Sedna.UI", "wwwroot", "css", "Sedna.UI.css"));
        var missing = Regions.SelectMany(r => r.Family.Prepend(r.Surface))
            .Where(token => !css.Contains($"var({token})", StringComparison.Ordinal))
            .ToList();
        Assert.True(missing.Count == 0,
            $"The stylesheet no longer reads these, so the family list is stale:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    [Fact]
    public void An_example_that_recolours_a_region_sets_its_whole_family()
    {
        var failures = new List<string>();
        foreach (var file in Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".razor", StringComparison.Ordinal)
                              || f.EndsWith(".html", StringComparison.Ordinal)
                              || f.EndsWith(".css", StringComparison.Ordinal)))
        {
            var text = File.ReadAllText(file);
            var blocks = StyleAttribute.Matches(text).Select(m => m.Groups["body"].Value)
                .Concat(CssRule.Matches(text).Select(m => m.Groups["body"].Value));
            foreach (var block in blocks)
            {
                foreach (var (surface, family) in Regions)
                {
                    if (!Sets(block, surface)) continue;
                    var unset = family.Where(t => !Sets(block, t)).ToList();
                    if (unset.Count > 0)
                        failures.Add($"{Path.GetRelativePath(CatalogueAssets.ExamplesDir, file)}: sets {surface} but not {string.Join(", ", unset)}");
                }
            }
        }

        Assert.True(failures.Count == 0,
            "A region given a colour of its own keeps the page's colour for every token left unset, " +
            $"so set the whole family beside the surface:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    private static bool Sets(string block, string token) =>
        Regex.IsMatch(block, $@"(^|[;\s]){Regex.Escape(token)}\s*:");
}
