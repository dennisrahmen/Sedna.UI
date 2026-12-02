using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Every library class an example puts on a link is either in the stylesheet's list of link-like families, which stay
/// plain, or is a modifier or a utility, which leaves the link underlined as running text. A new family that is an
/// anchor and is in neither would be underlined by accident.
/// </summary>
public class LinkUnderlineExamplesTests
{
    private static readonly Regex Anchor = new(@"<(?:a|NavLink)\b[^>]*?\bclass=""(?<c>[^""@]*)""", RegexOptions.Compiled);

    /// <summary>Not families of their own: a state, a modifier of one, a utility, or the catalogue's own.</summary>
    private static bool IsNotAFamily(string c) =>
        c is "active" or "visually-hidden" or "visually-hidden--focusable" or "brand" or "sedna-push"
        || c.StartsWith("text-", StringComparison.Ordinal) || c.StartsWith("sedna-", StringComparison.Ordinal)
        || c.StartsWith("cat-", StringComparison.Ordinal) || c.Contains("--", StringComparison.Ordinal)
        || c.Contains(':', StringComparison.Ordinal);

    [Fact]
    public void Every_family_an_example_puts_on_a_link_is_in_the_list_of_link_like_families_or_is_not_one()
    {
        var css = Assets.StripComments(Assets.Css);
        var rule = Regex.Match(css, @"(?<list>a(?:\s*:not\(\.[a-z0-9-]+\))+)\s*\{");
        Assert.True(rule.Success, "The running-text link rule is gone.");
        var listed = Regex.Matches(rule.Groups["list"].Value, @"\.([a-z][a-z0-9-]*)").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".html", StringComparison.Ordinal)))
            foreach (Match m in Anchor.Matches(File.ReadAllText(file)))
            {
                var classes = m.Groups["c"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (classes.Any(listed.Contains)) continue;
                foreach (var c in classes.Where(c => !IsNotAFamily(c))) missing.Add(c);
            }

        Assert.True(missing.Count == 0,
            "These classes sit on links in examples and are in neither the link-like list of 06-base-elements.css nor a modifier: "
            + string.Join(", ", missing));
    }
}
