using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>Every test class that touches the clipboard is in the one collection that runs them one at a time.</summary>
public class ClipboardCollectionTests
{
    private static readonly Regex TouchesIt = new(@"clipboard|data-copy|AssertClipboard\(|ClipboardText\(", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] NotTests = ["TestSupport/", "Packaging/"];

    [Fact]
    public void Every_class_that_touches_the_clipboard_is_in_the_clipboard_collection()
    {
        var root = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Tests");
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/bin/", StringComparison.Ordinal) && !f.Contains("/obj/", StringComparison.Ordinal))
            .Select(f => (File: f, Name: Path.GetRelativePath(root, f).Replace('\\', '/')))
            .Where(f => !NotTests.Any(n => f.Name.StartsWith(n, StringComparison.Ordinal)))
            .Where(f => TouchesIt.IsMatch(File.ReadAllText(f.File)) && !File.ReadAllText(f.File).Contains("[Collection(ClipboardCollection.Name)]", StringComparison.Ordinal))
            .Select(f => f.Name)
            .ToList();
        Assert.True(offenders.Count == 0, "Put these in [Collection(ClipboardCollection.Name)]:\n" + string.Join('\n', offenders));
    }
}
