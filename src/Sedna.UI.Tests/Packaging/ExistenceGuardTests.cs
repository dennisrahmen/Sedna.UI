using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// The browser floor is the current Chromium and Safari, which have <c>WeakMap</c>, <c>MutationObserver</c> and the other observers. A guard
/// for their absence is a second code path nobody runs, so a part does not write one; a feature only one engine has is guarded, with a comment
/// naming the engine.
/// </summary>
public class ExistenceGuardTests
{
    private static readonly Regex Guard = new(
        @"typeof\s+(?:WeakMap|WeakSet|Map|Set|Promise|MutationObserver|IntersectionObserver|ResizeObserver|queueMicrotask|requestAnimationFrame|matchMedia|CSS)\b\s*[!=]==?\s*'(?:function|object|undefined)'"
        + @"|window\.matchMedia\s*\?"
        + @"|'(?:MutationObserver|IntersectionObserver|ResizeObserver|WeakMap|Promise)'\s+in\s+window",
        RegexOptions.Compiled);

    [Fact]
    public void No_part_guards_against_an_engine_that_lacks_a_feature_every_supported_one_has()
    {
        var offenders = new List<string>();
        foreach (var dir in Directory.EnumerateDirectories(Assets.ProjectDir, "*-parts"))
            foreach (var file in Directory.EnumerateFiles(dir, "*.js"))
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var t = lines[i].TrimStart();
                    if (t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith('*')) continue;
                    if (Guard.IsMatch(lines[i])) offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {t}");
                }
            }

        Assert.True(offenders.Count == 0, "A guard for a feature every supported engine has:\n" + string.Join("\n", offenders));
    }
}
