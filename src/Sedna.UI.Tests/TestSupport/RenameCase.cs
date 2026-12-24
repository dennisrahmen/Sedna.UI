namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// One case of <c>Packaging/RenameFixture/cases.txt</c>: what an app has, what the rename script makes
/// of it, and what the script, the class check and <c>check_markup</c> say about it. The three have
/// one idea of what a name means, so each is held to the same file.
/// </summary>
internal sealed record RenameCase(
    string Name, string File, string Before, string After, IReadOnlyList<string> ByHand, IReadOnlyList<(char Code, string Written)> Check)
{
    public static IReadOnlyList<RenameCase> All { get; } = Read();

    public static RenameCase Of(string name) => All.Single(c => c.Name == name);

    private static List<RenameCase> Read()
    {
        var text = System.IO.File.ReadAllText(Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Tests", "Packaging", "RenameFixture", "cases.txt"));
        return text.ReplaceLineEndings("\n").Split("\n==== ").Skip(1).Select(block =>
        {
            var parts = block.Split("\n--- ");
            var head = parts[0].Split('\n');
            var sections = parts.Skip(1).Select(p => p.Split('\n', 2)).ToDictionary(p => p[0], p => p[1].TrimEnd('\n') + "\n", StringComparer.Ordinal);
            string[] Lines(string section) => sections.TryGetValue(section, out var s) ? s.Split('\n', StringSplitOptions.RemoveEmptyEntries) : [];
            return new RenameCase(head[0], head[1]["file: ".Length..], sections["before"], sections.GetValueOrDefault("after", sections["before"]),
                Lines("by hand"), [.. Lines("check").Select(l => (l[0], l[2..]))]);
        }).ToList();
    }
}

/// <summary>Text that asks a reader for more than its length: things that never close, and things inside one another.</summary>
internal static class Tangles
{
    public static TheoryData<string, string> All() => new()
    {
        { "", "<div>" }, { "", "<b>" }, { "", "<svg " }, { "", "<use " }, { "", "<symbol " }, { "", "<a b=\"" }, { "", "</b>" }, { "", "<li>" },
        { "<style>", ".badge--ghost.badge" }, { "<style>", ".a:is(" }, { "<style>", ".nav-link{&.active{" }, { "<style>", "a " }, { "<style>", "--a" },
        { "<style>", "'\\" }, { "<style>", "/*" }, { "<style>", ".a[b" },
        { "", "@{<b>" }, { "", "@(" }, { "", "@a(" }, { "", "@code{" }, { "", "@if(a){" }, { "", "@*" }, { "", "<!--" },
        { "@code{", "$\"{" }, { "@code{", "\"\"," }, { "@code{", "'\\" }, { "@code{", "f(\"active\"," }, { "@code{", "x.RevealAsync ISednaUi " },
        { "<script>", "(/[" }, { "<script>", "`${" }, { "<script>", "\"--shadow-flyout " }, { "<script>", "classList.add('active')" },
        { "<a class=\"", "badge-@x " }, { "<a class=\"", "@(\"a\")" }, { "<a class=\"nav-link ", "@x " }, { "<a class=\"nav-link ", "@(\"active\") " },
        { "<svg class=\"state-art\">", "<use href=\"#nothing-yet\">" }, { "<svg class=\"state-art\">", "<use href=\"#@x\">" },
        { "<a aria-controls=\"", "a b c " }, { "<p>", "<p id=\"a\">" },
    };

    /// <summary>As much of it as fits into a length.</summary>
    public static string Of(string start, string repeated, int length) =>
        start + string.Concat(Enumerable.Repeat(repeated, (length - start.Length) / repeated.Length));
}
