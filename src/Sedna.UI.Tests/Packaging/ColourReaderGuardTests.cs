using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// No test reads a computed colour on its own: every one asks <c>sednaColour</c>, the reader in
/// <c>TestSupport/ColourReader.cs</c>.
/// </summary>
/// <remarks>
/// An engine serialises a colour worked out from a main colour as <c>rgb()</c>, <c>color(srgb …)</c>,
/// <c>color(srgb-linear …)</c>, <c>oklab()</c> or <c>oklch()</c>, and Linux's browsers choose differently
/// from the Mac's. A test that matches the text, splits it on commas or paints it on its own canvas reads
/// one notation and fails on the next platform, so the one reader understands all of them.
/// </remarks>
public class ColourReaderGuardTests
{
    /// <summary>A pattern written to take a colour's text apart, or a canvas used to turn a colour into pixels.</summary>
    private static readonly Regex OwnReader = new(
        @"rgba?\\+\(|\bcolor\\+\(|ok\(lab|ok\(lch|\.startsWith\('rgb|\bfillStyle\b", RegexOptions.Compiled);

    /// <summary>
    /// What reads colours without being a test of a computed one, and why. A file joins this list
    /// only when what it reads is not a computed colour.
    /// </summary>
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.Ordinal)
    {
        ["TestSupport/ColourReader.cs"] = "the reader itself",
        ["TestSupport/Tokens.cs"] = "reads the declared value of a token in the stylesheet's text, not a computed one",
        ["Browser/ColourFormulaTests.cs"] = "lays colours over one another on a canvas to compare compositing with the formula's own arithmetic",
        ["Catalogue.Tests/CatalogueCssTests.cs"] = "a source scan of the catalogue's stylesheet",
        ["Catalogue.Tests/Browser/TokenValuesTests.cs"] = "reads declared token text",
    };

    /// <summary>Folders whose tests scan the text of the stylesheet or an asset, never a computed value.</summary>
    private static readonly string[] SourceScans = ["Css/", "Branding/", "Packaging/"];

    [Fact]
    public void No_test_reads_a_computed_colour_except_through_the_one_reader()
    {
        var src = Path.Combine(Assets.RepoRoot, "src");
        var offenders = new[] { "Sedna.UI.Tests", "Sedna.UI.Catalogue.Tests" }
            .Select(p => Path.Combine(src, p))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Select(f => (File: f, Name: Path.GetRelativePath(src, f).Replace('\\', '/').Replace("Sedna.UI.", "", StringComparison.Ordinal)))
            .Where(f => !f.Name.Contains("/bin/", StringComparison.Ordinal) && !f.Name.Contains("/obj/", StringComparison.Ordinal))
            .Where(f => !Allowed.Keys.Any(a => f.Name.EndsWith(a, StringComparison.Ordinal))
                        && !SourceScans.Any(s => f.Name.Contains("/" + s, StringComparison.Ordinal)))
            .SelectMany(f => File.ReadAllLines(f.File)
                .Select((line, i) => (line, i))
                .Where(x => OwnReader.IsMatch(x.line) && !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .Select(x => $"{Path.GetRelativePath(Assets.RepoRoot, f.File)}:{x.i + 1}"))
            .ToList();

        Assert.True(offenders.Count == 0,
            "Read a computed colour with sednaColour (rgba, rgb, luminance, ratio, find, strip) instead of matching its text or painting it:\n"
            + string.Join('\n', offenders));
    }

    [Fact]
    public void The_allowed_files_exist()
    {
        var src = Path.Combine(Assets.RepoRoot, "src");
        foreach (var name in Allowed.Keys)
        {
            var project = name.StartsWith("Catalogue.Tests/", StringComparison.Ordinal) ? "Sedna.UI.Catalogue.Tests" : "Sedna.UI.Tests";
            var path = Path.Combine(src, project, name.Replace("Catalogue.Tests/", "", StringComparison.Ordinal));
            Assert.True(File.Exists(path), $"{name} is on the list but is not there; take it off.");
        }
    }
}
