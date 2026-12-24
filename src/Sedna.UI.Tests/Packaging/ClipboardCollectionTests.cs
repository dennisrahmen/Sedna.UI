using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>Every test class that touches the clipboard, in either test project, is in the one collection that runs them one at a time.</summary>
public class ClipboardCollectionTests
{
    /// <summary>The library's own tests: any mention, since they copy through the page's own attributes.</summary>
    private static readonly Regex TouchesIt = new(@"clipboard|data-copy|AssertClipboard\(|ClipboardText\(", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The catalogue's tests: reading or writing it, not a page or a search that names it.</summary>
    private static readonly Regex ReadsOrWritesIt = new(@"AssertClipboard\(|ClipboardText\(|navigator\.clipboard|clipboard-(?:read|write)|ReadsClipboard", RegexOptions.Compiled);

    private static readonly string[] NotTests = ["TestSupport/", "Packaging/"];

    internal static bool Offends(Regex touches, string source) =>
        touches.IsMatch(source) && !source.Contains("[Collection(ClipboardCollection.Name)]", StringComparison.Ordinal);

    [Theory]
    [InlineData("Sedna.UI.Tests", false)]
    [InlineData("Sedna.UI.Catalogue.Tests", true)]
    public void Every_class_that_touches_the_clipboard_is_in_the_clipboard_collection(string project, bool strict)
    {
        var root = Path.Combine(Assets.RepoRoot, "src", project);
        var touches = strict ? ReadsOrWritesIt : TouchesIt;
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/bin/", StringComparison.Ordinal) && !f.Contains("/obj/", StringComparison.Ordinal))
            .Select(f => (File: f, Name: Path.GetRelativePath(root, f).Replace('\\', '/')))
            .Where(f => !NotTests.Any(n => f.Name.StartsWith(n, StringComparison.Ordinal)))
            .Where(f => Offends(touches, File.ReadAllText(f.File)))
            .Select(f => f.Name)
            .ToList();
        Assert.True(offenders.Count == 0, "Put these in [Collection(ClipboardCollection.Name)]:\n" + string.Join('\n', offenders));
    }

    [Fact]
    public void The_scan_sees_a_class_that_reads_the_clipboard_outside_the_collection()
    {
        Assert.True(Offends(ReadsOrWritesIt, "public class X { void T() { var t = ClipboardText(page); } }"));
        Assert.False(Offends(ReadsOrWritesIt, "[Collection(ClipboardCollection.Name)] public class X { void T() { var t = ClipboardText(page); } }"));
        Assert.False(Offends(ReadsOrWritesIt, "public class X { void T() { Assert.Contains(\"data-copy\", html); } }"));
    }
}
