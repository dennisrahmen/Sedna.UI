using System.Text;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// What <c>get_integration_guide</c> answers: a document of the repository, or the sections of one
/// that answer the question, with the names of the others.
/// </summary>
internal static class IntegrationGuide
{
    /// <summary>What one answer carries of a document, in characters. A section is never cut; the ones
    /// that do not fit are named.</summary>
    internal const int Budget = 16 * 1024;

    /// <param name="Document">The file in <c>docs/</c>.</param>
    /// <param name="Headings">The <c>##</c> sections to answer with, or null for the document from its start.</param>
    /// <param name="Whole">Whether the document is answered whole, however long it is.</param>
    private sealed record Source(string Document, string[]? Headings = null, bool Whole = false);

    private static readonly Dictionary<string, Source> Sources = new(StringComparer.Ordinal)
    {
        ["host-page"] = new("getting-started.md", ["Install", "Host page", "Content Security Policy"]),
        ["branding"] = new("getting-started.md", ["Branding", "Text size"]),
        ["javascript"] = new("architecture.md"),
        // Every rule binds on every page, so none is left for a second call.
        ["rules"] = new("CLAUDE.consuming-app.md", Whole: true),
        ["accessibility"] = new("accessibility.md"),
        ["graph"] = new("graph.md"),
        ["editor"] = new("editor.md"),
        ["charts"] = new("charts.md"),
        ["orb"] = new("orb.md"),
        ["qr"] = new("qr.md"),
        ["signature"] = new("signature.md"),
        ["upgrade"] = new(string.Empty),
    };

    public static IReadOnlyCollection<string> Sections => Sources.Keys;

    /// <summary>A heading of a document and the text up to the next one of its level or above.</summary>
    internal sealed record Part(int Level, string Title, string Text);

    internal sealed record Answer(string Markdown, IReadOnlyList<string> Headings);

    /// <summary>A section's text, and the headings of its document the answer does not hold.</summary>
    /// <returns>Null when the document has no such heading.</returns>
    public static Answer? Read(string section, string? heading, ApiReference api)
    {
        var source = Sources[section];
        var markdown = section == "upgrade" ? Upgrade() : Docs.Read(source.Document);
        var parts = Parts(markdown);

        if (heading is not null)
        {
            var found = parts.Find(p => string.Equals(Plain(p.Title), Plain(heading), StringComparison.OrdinalIgnoreCase));
            return found is null ? null : new Answer(found.Text.TrimEnd(), []);
        }

        if (section == "javascript") return new Answer(Script(api), Titles(parts));
        if (source.Whole) return new Answer(markdown, []);

        // The sections of the document's own level, which is ## or, below a single one, ###.
        var tops = parts.Where(p => p.Level == 2).ToList();
        if (tops.Count == 1) tops = parts.Where(p => p.Level == 3).ToList();

        if (source.Headings is { } wanted)
        {
            var chosen = tops.Where(p => wanted.Contains(p.Title, StringComparer.Ordinal)).ToList();
            return new Answer(string.Join("\n", chosen.Select(p => p.Text)).TrimEnd(),
                tops.Except(chosen).Select(p => Plain(p.Title)).ToList());
        }

        if (markdown.Length <= Budget || tops.Count == 0) return new Answer(markdown, []);

        var text = new StringBuilder(markdown[..markdown.IndexOf(tops[0].Text, StringComparison.Ordinal)]);
        var left = new List<string>();
        foreach (var part in tops)
        {
            if (left.Count == 0 && text.Length + part.Text.Length <= Budget) text.Append(part.Text);
            else left.Add(Plain(part.Title));
        }

        return new Answer(text.ToString().TrimEnd(), left);
    }

    /// <summary>Every heading a section's document has, for the answer to a wrong one.</summary>
    public static List<string> HeadingsOf(string section) =>
        Titles(Parts(section == "upgrade" ? Upgrade() : Docs.Read(Sources[section].Document)));

    private static List<string> Titles(List<Part> parts) => parts.Select(p => Plain(p.Title)).ToList();

    private static string Plain(string title) => title.Replace("`", string.Empty, StringComparison.Ordinal).Trim();

    /// <summary>The headings of a document, from <c>##</c> to <c>###</c>, each with its text. A # in a
    /// code block is no heading.</summary>
    internal static List<Part> Parts(string markdown)
    {
        var starts = new List<(int At, int Level, string Title)>();
        var fenced = false;
        for (var at = 0; at < markdown.Length;)
        {
            var end = markdown.IndexOf('\n', at);
            if (end < 0) end = markdown.Length;
            var line = markdown.AsSpan(at, end - at).TrimEnd('\r');
            if (line.TrimStart().StartsWith("```")) fenced = !fenced;
            else if (!fenced && line.StartsWith("## ")) starts.Add((at, 2, line[3..].Trim().ToString()));
            else if (!fenced && line.StartsWith("### ")) starts.Add((at, 3, line[4..].Trim().ToString()));
            at = end + 1;
        }

        return starts.Select((s, i) =>
        {
            var next = starts.FindIndex(i + 1, n => n.Level <= s.Level);
            return new Part(s.Level, s.Title, markdown[s.At..(next < 0 ? markdown.Length : starts[next].At)]);
        }).ToList();
    }

    /// <summary>The script's members, one line each. describe_api has the rest of what the table says.</summary>
    private static string Script(ApiReference api)
    {
        var md = new StringBuilder("""
            # The sednaUi script and its C# side

            An app calls the script from C#: inject `ISednaUi` for a toast, a dialog, a setting or a surface, and
            `ISednaOverlays` for a dialog that is a component of its own. `describe_api` with a name below, or with
            `ISednaUi`, has the signatures, the whole documentation and the examples.


            """);
        foreach (var row in api.Script)
            md.Append("- `sednaUi.").AppendJoin("`, `sednaUi.", row.Names).Append("`: ").AppendLine(FirstSentence(row.Purpose));
        return md.ToString();
    }

    /// <summary>A text up to its first full stop that ends a sentence, or its first 200 characters.</summary>
    internal static string FirstSentence(string text)
    {
        for (var i = 0; i + 1 < text.Length && i < 200; i++)
            if (text[i] == '.' && char.IsWhiteSpace(text[i + 1]) && !text.AsSpan(0, i + 1).EndsWith("e.g.")) return text[..(i + 1)];
        if (text.Length <= 200) return text;
        var cut = text.LastIndexOf(' ', 200);
        return text[..(cut > 0 ? cut : 200)] + "…";
    }

    /// <summary>
    /// The upgrade section: where each release's breaking changes are, and every class each
    /// release renamed, as markdown an agent can follow without another call.
    /// </summary>
    private static string Upgrade()
    {
        var md = new StringBuilder();
        md.AppendLine("# Upgrading Sedna.UI");
        md.AppendLine();
        md.AppendLine("Each release's breaking changes are listed first in its notes on the GitHub releases page. "
            + "Before 1.0 a breaking change ships in a minor version. Class renames are below, and attached "
            + "to each release as renames-<version>.json. `describe_class` answers an old name with what replaced it.");
        foreach (var map in Renames.All)
        {
            md.AppendLine();
            md.AppendLine($"## {map.From} → {map.Release}");
            md.AppendLine();
            md.AppendLine(map.About);
            md.AppendLine();
            md.AppendLine("| Old | Use |");
            md.AppendLine("|---|---|");
            foreach (var r in map.Renames)
                md.AppendLine($"| `.{r.Old}` | {string.Join(" ", r.New.Select(n => $"`.{n}`"))} |");
        }
        return md.ToString();
    }
}
