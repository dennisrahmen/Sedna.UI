using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// A test that cannot run is reported as skipped, never as passed.
/// </summary>
/// <remarks>
/// A test that drives a browser is marked <c>[BrowserFact]</c> or <c>[BrowserTheory]</c>, which skips it
/// with a reason. One that forgets the mark fails in the run without a browser, because the browser
/// it asks for is not there; one that returns early instead is what this reads the sources for.
/// </remarks>
public class BrowserMarkTests
{
    private static readonly Regex EarlyReturn = new(
        @"\bif \([^;]*\b(?:NoBrowser|OptedOut|BrowserEngine\.\w+)\b[^;]*\)\s*(?:\{\s*)?return\b", RegexOptions.Compiled);

    [Fact]
    public void No_test_returns_early_where_it_cannot_run()
    {
        var offenders = TestSources.All()
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}TestSupport{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && Path.GetFileName(f) != nameof(BrowserMarkTests) + ".cs")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (line, at: $"{Path.GetRelativePath(Assets.RepoRoot, f)}:{i + 1}")))
            .Where(l => EarlyReturn.IsMatch(l.line))
            .Select(l => $"{l.at}: {l.line.Trim()}")
            .ToList();

        Assert.True(offenders.Count == 0,
            "These tests would pass where they measure nothing. Mark the test [BrowserFact] or [BrowserTheory], with Needs = Capability.… for "
            + "what the engine must be able to do; where only some of a theory's rows apply, give it only those rows.\n" + string.Join('\n', offenders));
    }

    [Fact]
    public void The_scan_sees_the_shapes_it_forbids()
    {
        Assert.Matches(EarlyReturn, "        if (NoBrowser) return;");
        Assert.Matches(EarlyReturn, "        if (app.NoBrowser || !BrowserEngine.HasRawTouch) return;");
        Assert.Matches(EarlyReturn, "        if (!BrowserEngine.EmulatesForcedColors) return;");
        Assert.DoesNotMatch(EarlyReturn, "        if (route.Length == 0) return;");
        Assert.DoesNotMatch(EarlyReturn, "        if (dir == \"rtl\" && !BrowserEngine.CentresRightToLeftDigits) dx = 0;");
    }

    [Fact]
    public void Every_capability_is_answered_and_a_missing_one_is_named_in_the_reason()
    {
        foreach (var capability in Enum.GetValues<Capability>())
        {
            var reason = BrowserSkip.Reason(capability);
            if (BrowserSkip.OptedOut) Assert.Equal("SEDNA_UI_BROWSER_TESTS=0", reason);
            else if (BrowserSkip.Has(capability)) Assert.Null(reason);
            else Assert.Equal($"{BrowserEngine.Name} cannot: {capability}", reason);
        }
    }

    [Fact]
    public void A_mark_carries_the_reason_and_the_trait()
    {
        Assert.Equal(BrowserSkip.Reason(Capability.RawTouch), new BrowserFactAttribute { Needs = Capability.RawTouch }.Skip);
        Assert.Equal(BrowserSkip.Reason(Capability.ForcedColors), new BrowserTheoryAttribute { Needs = Capability.ForcedColors }.Skip);
        Assert.Equal(BrowserTraitDiscoverer.TypeName, typeof(BrowserTraitDiscoverer).FullName);
        Assert.Equal(TestAssembly.Name, typeof(BrowserMarkTests).Assembly.GetName().Name);
    }

    /// <summary>
    /// CI selects the library's slices by namespace, so the folder a class sits in has to be its namespace.
    /// </summary>
    [Fact]
    public void Every_library_test_is_in_the_namespace_of_its_folder()
    {
        var root = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Tests");
        var fixture = Path.Combine(root, "Packaging", "RenameFixture") + Path.DirectorySeparatorChar;
        var offenders = TestSources.In("Sedna.UI.Tests")
            // The files of an app, which the rename tool is run on.
            .Where(f => !f.StartsWith(fixture, StringComparison.Ordinal))
            .Select(f => (file: Path.GetRelativePath(root, f), space: Regex.Match(File.ReadAllText(f), @"^namespace (?<n>[\w.]+)", RegexOptions.Multiline).Groups["n"].Value))
            .Where(f => f.space.Length > 0 && Path.GetDirectoryName(f.file) is { Length: > 0 })
            .Select(f => (f.file, f.space, want: "Sedna.UI.Tests." + f.file.Split(Path.DirectorySeparatorChar)[0]))
            .Where(f => f.space != f.want)
            .Select(f => $"{f.file}: {f.space}, not {f.want}")
            .ToList();

        Assert.True(offenders.Count == 0, string.Join('\n', offenders));
    }
}
