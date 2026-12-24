using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// The workflows run only code that was chosen: each action is a commit, which cannot be moved as
/// a tag can, and a checkout leaves no token behind for what runs after it.
/// </summary>
public class WorkflowPinTests
{
    private static List<(string File, int Line, string Text, string[] Lines)> Uses() =>
        Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, ".github", "workflows"), "*.yml")
            .Order(StringComparer.Ordinal)
            .Select(f => (File: Path.GetFileName(f), Lines: File.ReadAllLines(f)))
            .SelectMany(f => f.Lines.Select((text, i) => (f.File, Line: i + 1, Text: text, f.Lines)))
            .Where(l => Regex.IsMatch(l.Text, @"^\s*(?:- )?uses:"))
            .ToList();

    [Fact]
    public void Every_action_is_pinned_to_a_commit_with_its_version_beside_it()
    {
        var actions = Uses().Where(u => !u.Text.Contains("uses: ./", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(actions);
        var loose = actions
            .Where(u => !Regex.IsMatch(u.Text, @"uses: [\w./-]+@[0-9a-f]{40} # v\d+\.\d+\.\d+$"))
            .Select(u => $"{u.File}:{u.Line}: {u.Text.Trim()}").ToList();
        Assert.True(loose.Count == 0, "Write the action as owner/name@<commit> # vX.Y.Z:\n" + string.Join('\n', loose));

        var split = actions
            .Select(u => Regex.Match(u.Text, @"uses: (?<repo>[\w.-]+/[\w.-]+)[\w./-]*@(?<pin>.+)$"))
            .GroupBy(m => m.Groups["repo"].Value, m => m.Groups["pin"].Value, StringComparer.Ordinal)
            .Where(g => g.Distinct(StringComparer.Ordinal).Count() > 1).Select(g => g.Key).ToList();
        Assert.True(split.Count == 0, "Pinned to different versions in different places: " + string.Join(", ", split));
    }

    [Fact]
    public void No_checkout_leaves_its_token_in_the_working_copy()
    {
        var checkouts = Uses().Where(u => u.Text.Contains("actions/checkout@", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(checkouts);
        var kept = checkouts
            .Where(u =>
            {
                var indent = u.Text.Replace("- ", "  ", StringComparison.Ordinal).TakeWhile(c => c == ' ').Count();
                return !u.Lines.Skip(u.Line)
                    .TakeWhile(l => l.TakeWhile(c => c == ' ').Count() >= indent && !l.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    .Any(l => l.Trim() == "persist-credentials: false");
            })
            .Select(u => $"{u.File}:{u.Line}").ToList();
        Assert.True(kept.Count == 0, "Add `persist-credentials: false` to: " + string.Join(", ", kept));
    }
}
