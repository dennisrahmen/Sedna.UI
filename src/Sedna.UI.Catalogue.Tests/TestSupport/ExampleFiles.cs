using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>The example files as the rules over them read them, and an example as a page shows it.</summary>
internal static class ExampleFiles
{
    /// <summary>Every example file with one of the extensions: its path under <c>Examples/</c> and its text.</summary>
    public static IEnumerable<(string Path, string Source)> With(params string[] extensions) =>
        Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*", SearchOption.AllDirectories)
            .Where(p => extensions.Any(e => p.EndsWith(e, StringComparison.Ordinal)))
            .Select(p => (Path.GetRelativePath(CatalogueAssets.ExamplesDir, p), File.ReadAllText(p)));

    /// <summary>Every example that is markup.</summary>
    public static IEnumerable<(string Path, string Source)> Markup() => With(".razor", ".html");

    /// <summary>Fails with the rule and every problem under it.</summary>
    public static void AssertNone(IEnumerable<string> problems, string rule)
    {
        var list = problems.ToList();
        Assert.True(list.Count == 0, $"{rule}\n\n{string.Join("\n", list)}");
    }

    /// <summary>A tag on one line, cut to what a message has room for.</summary>
    public static string Short(string tag) =>
        Regex.Replace(tag, @"\s+", " ").Trim() is { Length: > 110 } s ? s[..110] + "…" : Regex.Replace(tag, @"\s+", " ").Trim();

    /// <summary>The live part of the example with this title on a page.</summary>
    public static ILocator Demo(IPage page, string title) =>
        page.Locator("section[data-example]")
            .Filter(new() { Has = page.Locator("h2, h3", new() { HasTextString = title }) })
            .Locator(".ex-demo");
}
