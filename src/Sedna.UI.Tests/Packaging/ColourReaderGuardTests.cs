using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;
using Sedna.UI.Tests.Browser;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// No test reads a computed colour on its own: every one asks <c>sednaColour</c>, the reader in
/// <c>TestSupport/ColourReader.cs</c>.
/// </summary>
/// <remarks>
/// <para>
/// An engine serialises a colour worked out from a main colour as <c>rgb()</c>, <c>color(srgb …)</c>,
/// <c>color(srgb-linear …)</c>, <c>oklab()</c> or <c>oklch()</c>, and Linux's browsers choose differently
/// from the Mac's. A test that matches the text, splits it, paints it on a canvas of its own or compares it
/// with a colour written out as text reads one notation and fails on the next platform.
/// </para>
/// <para>
/// The guard fails on a line of a test, outside the files that read no computed colour, that (1) takes a colour's
/// text apart — a pattern for <c>rgb(</c>, <c>color(</c>, <c>oklab(</c> or <c>oklch(</c>, a match for digits, a split
/// of a colour on its commas to its alpha, <c>startsWith('rgb</c> or <c>fillStyle</c>; or (2) compares anything with a
/// colour written out as text — <c>rgb(…)</c>, <c>rgba(…)</c>, <c>color(…)</c>, <c>transparent</c> — in an assertion,
/// an equality or a <c>StartsWith</c>/<c>Contains</c>, without the line naming <c>sednaColour</c>, <c>ColourReader</c> or
/// <c>PaintedRgb</c>. "Nothing is painted" is the alpha of the colour through the reader being 0, not the text
/// <c>rgba(0, 0, 0, 0)</c>. A colour that is not a computed one — a component's own value text, an HTML string an editor
/// wrote — says so on its line with <c>colour-literal:</c> and why.
/// </para>
/// <para>
/// Two computed values compared with each other are not read: the same engine writes both the same way.
/// </para>
/// </remarks>
public class ColourReaderGuardTests
{
    /// <summary>A pattern written to take a colour's text apart, or a canvas used to turn a colour into pixels.</summary>
    private static readonly Regex TakesApart = new(
        @"rgba\?|rgb\\+\(|\bcolor\\+\(|ok(?:lab|lch)\\+\(|/ok(?:lab|lch)|/color\\*\(srgb|\.match\(/\\?\[?\\?d|/\[\\d\.\]\+/|split\(['""], ?['""]\)\s*\[3\]|[sS]tarts[wW]ith\(['""]rgb|\bfillStyle\b|[eE]nds[wW]ith\(['""], 1\)",
        RegexOptions.Compiled);

    private static readonly Regex ColourLiteral = new(
        @"['""](?:rgba?\(|color\(|oklch\(|oklab\(|hsla?\(|transparent['""])", RegexOptions.Compiled);

    private static readonly Regex Compares = new(
        @"Assert\.|===|!==|\bis\b|\bor\b ?""|[sS]tarts[wW]ith\(|[eE]nds[wW]ith\(|\.Contains\(|\.contains\(|\.includes\(|\s==\s",
        RegexOptions.Compiled);

    private static readonly string[] ThroughTheReader = ["sednaColour", "ColourReader", "PaintedRgb"];

    /// <summary>A comparison made on a colour's text, which a reader's name on the line does not make right.</summary>
    private static readonly Regex TextCompare = new(
        @"[sS]tarts[wW]ith\(|[eE]nds[wW]ith\(|(?<!Assert)\.Contains\(|\.contains\(|\.includes\(|===|!==|\s==\s|\bis\s+""|\bor\s+""",
        RegexOptions.Compiled);

    private const string Reference = "colour-reference:";

    /// <summary>The files whose lines may read the engine's own canvas, each line saying so with the marker.</summary>
    private static readonly string[] ReferenceFiles = ["Browser/ColourReaderTests.cs"];

    /// <summary>The lines this guard flags, by the rules above.</summary>
    internal static bool Offends(string line)
    {
        var code = line.TrimStart();
        if (code.StartsWith("//", StringComparison.Ordinal)) return false;
        if (line.Contains("colour-literal:", StringComparison.Ordinal) || line.Contains(Reference, StringComparison.Ordinal)) return false;
        // A reader named on the line covers what is read through it. It does not cover a colour's text compared on
        // the same line: the reader's name beside a StartsWith("rgba(0, 0, 0, 0") is a test that matches text.
        if (ThroughTheReader.Any(t => line.Contains(t, StringComparison.Ordinal)))
            return ColourLiteral.IsMatch(line) && TextCompare.IsMatch(line);
        return TakesApart.IsMatch(line) || (ColourLiteral.IsMatch(line) && Compares.IsMatch(line));
    }

    /// <summary>The same for a line of the named file: a line that reads the canvas on purpose says so, in the one file that does.</summary>
    internal static bool Flagged(string file, string line) =>
        line.Contains(Reference, StringComparison.Ordinal)
            ? !ReferenceFiles.Any(f => file.EndsWith(f, StringComparison.Ordinal))
            : Offends(line);

    /// <summary>
    /// What reads colours without being a test of a computed one, and why. A file joins this list
    /// only when what it reads is not a computed colour.
    /// </summary>
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.Ordinal)
    {
        ["TestSupport/ColourReader.cs"] = "the reader itself",
        ["Packaging/ColourReaderGuardTests.cs"] = "this guard, whose planted lines are what it catches",
        ["TestSupport/Tokens.cs"] = "reads the declared value of a token in the stylesheet's text, not a computed one",
        ["Browser/ColourFormulaTests.cs"] = "lays colours over one another on a canvas to compare compositing with the formula's own arithmetic",
        ["Catalogue.Tests/CatalogueCssTests.cs"] = "a source scan of the catalogue's stylesheet",
        ["Catalogue.Tests/Browser/TokenValuesTests.cs"] = "reads declared token text",
        ["Catalogue.Tests/ThemeBuilderTests.cs"] = "the theme builder's own C# colour code, with no browser",
    };

    /// <summary>
    /// Folders whose tests scan the text of the stylesheet or an asset, never a computed value. A file in one that
    /// opens a page is no source scan, and is read like any other.
    /// </summary>
    private static readonly string[] SourceScans = ["Css/", "Branding/", "Packaging/"];

    /// <summary>A class that runs in a browser: it derives from the browser test base, or opens a page.</summary>
    private static readonly Regex OpensAPage = new(@":\s*\w*TestBase\b|\bOpenStyled\(", RegexOptions.Compiled);

    /// <summary>Whether the named file, with this text, only scans sources.</summary>
    internal static bool ScansSources(string file, string text) =>
        SourceScans.Any(s => file.Contains("/" + s, StringComparison.Ordinal)) && !OpensAPage.IsMatch(text);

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
                        && !ScansSources(f.Name, File.ReadAllText(f.File)))
            .SelectMany(f => File.ReadAllLines(f.File)
                .Select((line, i) => (line, i))
                .Where(x => Flagged(f.Name, x.line))
                .Select(x => $"{Path.GetRelativePath(Assets.RepoRoot, f.File)}:{x.i + 1}"))
            .ToList();

        Assert.True(offenders.Count == 0,
            "Read a computed colour with sednaColour (rgba, rgb, luminance, ratio, find, strip) or ColourReader (Alpha, Rgb, Colours) instead of matching, splitting, painting or comparing its text:\n"
            + string.Join('\n', offenders));
    }

    /// <summary>Every way of reading a computed colour by hand that a test has been seen to use.</summary>
    [Theory]
    [InlineData("const m = c.match(/rgba?\\(([^)]+)\\)/);")]
    [InlineData("var rx = new Regex(@\"rgba?\\(\\s*([\\d.]+)\");")]
    [InlineData("const ok = /oklch\\(([^)]*)\\)/.exec(c);")]
    [InlineData("const k = /oklab\\(/.test(c);")]
    [InlineData("const m = /color\\(srgb ([\\d.]+)/.exec(c);")]
    [InlineData("const parts = c.match(/[\\d.]+/g);")]
    [InlineData("const parts = c.match(/\\d+/g).map(Number);")]
    [InlineData("if (c.startsWith('rgb')) return 1;")]
    [InlineData("if (colour.StartsWith(\"rgba(\", StringComparison.Ordinal)) return 1;")]
    [InlineData("var a = bg.split(',')[3];")]
    [InlineData("x.fillStyle = css; x.fillRect(0, 0, 1, 1);")]
    [InlineData("Assert.Equal(\"rgba(0, 0, 0, 0)\", term);")]
    [InlineData("Assert.NotEqual(\"rgb(255, 240, 246)\", bg);")]
    [InlineData("if (getComputedStyle(b).backgroundColor === 'rgba(0, 0, 0, 0)') n++;")]
    [InlineData("Assert.Equal(\"transparent\", value);")]
    [InlineData("Assert.True(bg is \"rgba(0, 0, 0, 0)\" or \"transparent\");")]
    [InlineData("Assert.Contains(\"rgb(1, 2, 3)\", shadow, StringComparison.Ordinal);")]
    [InlineData("Assert.False(c.EndsWith(\", 1)\", StringComparison.Ordinal));")]
    [InlineData("(await ColourReader.Colours(page, shadow)).All(c => c.StartsWith(\"rgba(0, 0, 0, 0\", StringComparison.Ordinal));")]
    [InlineData("const gone = sednaColour.rgba(c)[3] === 0 || c === 'rgba(0, 0, 0, 0)';")]
    [InlineData("Assert.True((await ColourReader.Rgb(page, c)).Contains(\"rgb(0, 0, 0\", StringComparison.Ordinal));")]
    public void The_guard_catches_a_colour_read_by_hand(string planted) =>
        Assert.True(Offends(planted), planted);

    [Theory]
    [InlineData("Assert.Equal(0, await ColourReader.Alpha(page, term));")]
    [InlineData("const a = sednaColour.rgba(c)[3];")]
    [InlineData("Assert.Equal(\"rgb(1, 2, 3)\", await PaintedRgb(page, expr));")]
    [InlineData("Assert.Equal(\"rgb(58 168 226)\", await Value(page, \"rgb\")); // colour-literal: the picker's own value text")]
    [InlineData("// Assert.Equal(\"rgba(0, 0, 0, 0)\", x);")]
    [InlineData("Assert.Equal(s[0], s[2]);")]
    public void The_guard_leaves_a_colour_read_through_the_reader_alone(string line) =>
        Assert.False(Offends(line), line);

    [Fact]
    public void A_line_that_reads_the_canvas_on_purpose_is_allowed_in_the_reader_s_test_only()
    {
        const string line = "x.fillStyle = css; // colour-reference: the engine's own canvas";
        Assert.False(Flagged("Sedna.UI.Tests/Browser/ColourReaderTests.cs", line));
        Assert.True(Flagged("Sedna.UI.Tests/Browser/MochiTests.cs", line));
        Assert.True(Flagged("Sedna.UI.Tests/Browser/ColourReaderTests.cs", "x.fillStyle = css;"));
    }

    [Fact]
    public void A_browser_test_in_a_folder_of_source_scans_is_read_like_any_other()
    {
        const string scan = "public class TokenTests { }", browser = "public class FrameTests : ScriptTestBase { }";
        Assert.True(ScansSources("Tests/Css/TokenTests.cs", scan));
        Assert.False(ScansSources("Tests/Css/FrameTests.cs", browser));
        Assert.False(ScansSources("Tests/Browser/TokenTests.cs", scan));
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
