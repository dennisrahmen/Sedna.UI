using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// An <c>aria-valuemin</c>, <c>aria-valuemax</c> or <c>aria-valuenow</c> is a number: ARIA gives it no
/// unit, and a screen reader that is handed <c>1.5rem</c> reads nothing. A length that follows the text
/// size goes in a custom property (<c>--resize-min</c>) or a data attribute (<c>data-resize-step</c>),
/// which take <c>rem</c>.
/// </summary>
public class AriaValueTests
{
    private static readonly Regex Attribute = new(@"aria-value(?:min|max|now)\s*=\s*""(?<value>[^""]*)""", RegexOptions.Compiled);
    // A Razor expression is the app's number: its text is not the value.
    private static readonly Regex Expression = new(@"@\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)|@\w+(?:\.\w+)*", RegexOptions.Compiled);

    [Fact]
    public void No_aria_value_in_an_example_a_page_or_a_document_holds_a_unit()
    {
        var files = Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(CatalogueAssets.PagesDir, "*.razor"))
            .Concat(Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "docs"), "*.md"))
            .ToList();
        Assert.NotEmpty(files);

        var offenders = new List<string>();
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Attribute.Matches(text))
            {
                var value = Expression.Replace(m.Groups["value"].Value, "0").Trim();
                if (value.Length > 0 && !Regex.IsMatch(value, @"^-?\d+(\.\d+)?$"))
                    offenders.Add($"{Path.GetRelativePath(Assets.RepoRoot, file)}: {m.Value}");
            }
        }

        Assert.True(offenders.Count == 0,
            $"An aria-value is a number. A length with a unit goes in --resize-min or a data attribute:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }
}
