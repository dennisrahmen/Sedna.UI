using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// No trace of the pre-Sedna brand survives in anything that ships.
/// </summary>
/// <remarks>
/// The rename moved a class name, a keyframes name, a DOM id, a cascade layer and a
/// storage prefix. Every one of those fails SILENTLY when only one side of a pair
/// moves: an unmatched keyframes name disables an animation, a stale utility class
/// renders unstyled, a stale storage prefix loses a stored setting. This is the cheap
/// check that stops one returning through a copy-pasted part.
///
/// Deliberately not repository-wide: docs/migrating-to-sedna-ui.md's body names the
/// old brand throughout, in order to describe it, and <c>docs/</c> is out of scope
/// for exactly that reason.
///
/// The two test projects — <c>Sedna.UI.Tests</c> and <c>Sedna.UI.Catalogue.Tests</c> —
/// are themselves outside both guards' scope, and that is deliberate too: this very
/// file's own doc comments and its <see cref="OldBrand"/> regex literal have to name
/// the old brand to describe and detect it, so scanning the test projects would make
/// the guard trip on its own documentation.
/// </remarks>
public class BrandNamingTests
{
    /// <summary>
    /// The old brand's markers. <c>dr-</c> carries a word boundary so
    /// <c>--dialog-backdrop</c> and friends are not false positives.
    /// </summary>
    /// <remarks>
    /// <c>DR\\?\.Simple_UI</c> tolerates an optional literal backslash before the dot,
    /// so it catches both <c>DR.Simple_UI</c> and the escaped spelling
    /// (<c>DR\.Simple_UI</c>) that a grep, <c>perl -pi</c> or C# regex literal writes
    /// when it needs the dot to be literal — exactly the shape of a real leftover
    /// this rebrand hit once already (an escaped verification pattern that survived a
    /// sweep). Without this, that spelling reappearing in a catalogue example or a
    /// shipped comment would pass silently.
    /// </remarks>
    internal static readonly Regex OldBrand = new(
        @"\bdr-|DR\\?\.Simple_UI|DrSimpleUi|drSimpleUi|drui\.|@layer\s+dr\.|\bdr\.(tokens|base|frame|paint|utilities|overrides)\b",
        RegexOptions.Compiled);

    /// <summary>
    /// Every text file the package ships from <c>wwwroot/</c> and <c>readable/</c>, but the
    /// vendored libraries: their text is other people's.
    /// </summary>
    private static List<string> ShippedAssets()
    {
        var library = Path.Combine(Assets.WwwrootDir, "lib") + Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(Assets.WwwrootDir, "*", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(library, StringComparison.Ordinal))
            .Concat(Directory.EnumerateFiles(Path.GetDirectoryName(Assets.Readable("Sedna.UI.js"))!, "*", SearchOption.AllDirectories))
            .Where(f => Path.GetExtension(f) is ".css" or ".js" or ".json" or ".svg" or ".txt" or ".md" or ".html" or ".webmanifest")
            .ToList();
        Assert.Contains(Assets.CssPath, files);
        Assert.Contains(Assets.BootJsPath, files);
        Assert.Contains(Assets.TokensPath, files);
        Assert.Contains(Assets.Readable("Sedna.UI.orb.js"), files);
        return files;
    }

    [Fact]
    public void No_shipped_asset_carries_the_old_brand() => AssertAllClean(ShippedAssets());

    /// <summary>
    /// Every <c>.cs</c> file in the library project, build output excluded.
    /// </summary>
    /// <remarks>
    /// <see cref="ShippedAssets"/> only covers the static files, but
    /// this source compiles into the shipped <c>Sedna.UI.dll</c>, and
    /// <c>GenerateDocumentationFile</c> packs its XML doc comments into
    /// <c>Sedna.UI.xml</c> inside the .nupkg. A stale <c>&lt;see cref="DrSimpleUiOptions"/&gt;</c>
    /// would ship in both without either static-asset check ever seeing it.
    /// <c>bin/</c> and <c>obj/</c> are excluded: they hold MSBuild-generated
    /// intermediates (<c>*.AssemblyInfo.cs</c>, <c>*.GlobalUsings.g.cs</c>), not
    /// source, and scanning them would make this test's outcome depend on which
    /// configurations happen to have been built.
    /// </remarks>
    private static IEnumerable<string> LibrarySourceFiles() =>
        Directory.EnumerateFiles(Assets.ProjectDir, "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path));

    [Fact]
    public void No_library_source_file_carries_the_old_brand() => AssertAllClean(LibrarySourceFiles());

    /// <summary>
    /// Every build script.
    /// </summary>
    /// <remarks>
    /// This is where the motivating near-miss for the escaped-dot widening on
    /// <see cref="OldBrand"/> actually happened: an escaped
    /// <c>'DR\.Simple_UI\.Catalogue'</c> pattern in <c>build/verify-package.sh</c>
    /// once left a package-leak guard printing "ok" while missing what it was meant
    /// to catch. The widened regex only helps if something actually reads these
    /// files with it.
    /// </remarks>
    private static IEnumerable<string> BuildScripts() =>
        Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "build"))
            .Where(path => Path.GetExtension(path) is ".sh" or ".py");

    [Fact]
    public void No_build_script_carries_the_old_brand() => AssertAllClean(BuildScripts());

    /// <summary>A generated file is corrected in its parts, never by hand.</summary>
    private static string Hint(string path) =>
        Bundles.All.FirstOrDefault(b => b.Name == Path.GetFileName(path)) is { } b ? $" Fix the source in {b.Parts}/, then rerun {b.Generator}." : "";

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => segment is "bin" or "obj");

    private static void AssertAllClean(IEnumerable<string> paths)
    {
        var files = paths.ToList();
        // A scan over no files passes everything.
        Assert.NotEmpty(files);

        var problems = new List<string>();
        foreach (var path in files)
        {
            var found = OldBrand.Matches(File.ReadAllText(path))
                .Select(m => m.Value)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (found.Count == 0) continue;

            problems.Add($"{Path.GetRelativePath(Assets.RepoRoot, path)} still carries: {string.Join(", ", found)}.{Hint(path)}");
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
