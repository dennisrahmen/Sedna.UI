using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// What the catalogue's dialogs, tour bubbles and menu buttons write, held across every
/// example: a dialog is named, a dialog opened inline uses <c>command</c>, and no panel claims a
/// menu role it does not have.
/// </summary>
public partial class OverlayExampleScanTests
{
    private static IEnumerable<(string Name, string Text)> Examples()
    {
        var root = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "Examples");
        foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            if (file.EndsWith(".razor", StringComparison.Ordinal) || file.EndsWith(".html", StringComparison.Ordinal) || file.EndsWith(".txt", StringComparison.Ordinal))
                yield return (Path.GetFileName(file), File.ReadAllText(file));
    }

    [GeneratedRegex(@"^[ \t]*<dialog\b[^>]*>", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex Dialog();

    [Fact]
    public void Every_dialog_in_the_examples_has_a_name()
    {
        var bad = new List<string>();
        foreach (var (name, text) in Examples())
            foreach (Match m in Dialog().Matches(text))
                if (!m.Value.Contains("aria-label", StringComparison.Ordinal)) bad.Add($"{name}: {m.Value[..Math.Min(70, m.Value.Length)]}");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void A_dialog_opened_inline_uses_command_not_a_handler()
    {
        // Only the swap between two lightboxes closes one and opens the next.
        var bad = Examples()
            .SelectMany(e => Regex.Matches(e.Text, @"onclick=""[^""]*showModal\(\)[^""]*""").Select(m => (e.Name, m.Value)))
            .Where(x => !x.Value.Contains(".close()", StringComparison.Ordinal))
            .Select(x => x.Name).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void No_example_claims_a_menu_role_its_panels_do_not_have()
    {
        var bad = Examples()
            .Where(e => Regex.IsMatch(e.Text, "aria-haspopup=\"(menu|true)\""))
            .Select(e => e.Name).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void Every_tour_bubble_is_a_named_dialog_with_a_heading()
    {
        var bad = new List<string>();
        foreach (var (name, text) in Examples())
            foreach (Match m in Regex.Matches(text, @"<div class=""spotlight-tip""[^>]*>"))
                if (!m.Value.Contains("role=\"dialog\"", StringComparison.Ordinal) || !m.Value.Contains("aria-labelledby", StringComparison.Ordinal)) bad.Add(name);
        foreach (var (name, text) in Examples())
            if (text.Contains("spotlight-tip-title", StringComparison.Ordinal) && Regex.IsMatch(text, @"<span class=""spotlight-tip-title"""))
                bad.Add(name + " (title is not a heading)");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [Fact]
    public void Every_dialog_in_the_examples_puts_the_first_focus_on_one_safe_or_main_control()
    {
        var bad = new List<string>();
        foreach (var (name, text) in Examples())
            foreach (Match m in Regex.Matches(text, @"^[ \t]*<dialog\b[^>]*>.*?^[ \t]*</dialog>", RegexOptions.Singleline | RegexOptions.Multiline))
                if (Regex.Matches(m.Value, @"\bautofocus\b").Count != 1) bad.Add($"{name}: {m.Value.Split('\n')[0].Trim()}");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
