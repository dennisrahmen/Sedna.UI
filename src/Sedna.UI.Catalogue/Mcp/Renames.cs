using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Tooling;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// What each release renamed, removed or changed, read from <c>docs/renames/&lt;version&gt;.json</c> as
/// embedded in this app: classes, tokens, attributes, ids, C# members and script members.
/// </summary>
/// <remarks>
/// An agent upgrading an app asks about the names the app already uses. A name a release
/// renamed is not in the library any more, and "no such class" sends it to search for a
/// replacement it may guess wrong — <c>.btn-go</c> becomes two classes, not one. So the
/// server answers an old name with what replaced it, followed through every later release.
/// The maps are read by the code the class check in an app's build runs, so both say the same.
/// </remarks>
internal static partial class Renames
{
    /// <summary>One old name as a tool answers it.</summary>
    /// <param name="Name">The old name, written as the app writes it.</param>
    /// <param name="Use">What to write now, all of it together. Null for a name with no replacement of its own.</param>
    /// <param name="On">The classes beside which the name is the library's, where it is not everywhere.</param>
    /// <param name="Since">The release that changed it, or "unreleased".</param>
    /// <param name="Note">What a rename alone does not say: what to use instead, or what else to change.</param>
    /// <param name="Line">Where markup uses it first, when it was found in some.</param>
    public sealed record Answer(string Name, IReadOnlyList<string>? Use, IReadOnlyList<string>? On, string Since, string? Note, int? Line = null);

    /// <summary>A place in markup that a person has to look at.</summary>
    public sealed record Place(string Written, int Line, string Note);

    /// <summary>The old names one piece of markup uses.</summary>
    /// <param name="Renamed">Old in the version asked for, and what to write.</param>
    /// <param name="Later">Right in the version asked for, and old after it.</param>
    /// <param name="Check">A class completed at run time, or a string that may be a class.</param>
    /// <param name="Classes">Every class found old, which is therefore no unknown class.</param>
    public sealed record InUse(IReadOnlyList<Answer> Renamed, IReadOnlyList<Answer> Later, IReadOnlyList<Place> Check, IReadOnlySet<string> Classes);

    private static readonly Lazy<IReadOnlyList<RenameMap>> Loaded = new(() =>
        [.. Resources().Where(n => n.Contains(".Renames.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n => Read(n, RenameMap.Read))
            .OrderBy(m => RenamedNames.VersionOf(m.Release))]);

    private static readonly Lazy<NameHistory> History = new(() =>
        Read(Resources().First(n => n.EndsWith("class-history.json", StringComparison.Ordinal)), NameHistory.Read));

    private static readonly Lazy<RenamedNames> Every = new(() => new RenamedNames(Loaded.Value, History.Value));

    /// <summary>Every release's map, oldest first.</summary>
    public static IReadOnlyList<RenameMap> Maps => Loaded.Value;

    /// <summary>The old names of the releases <paramref name="inside"/> allows, "" being what no release has yet.</summary>
    public static RenamedNames Between(Func<string, bool> inside) => new(Loaded.Value, History.Value, inside);

    /// <summary>
    /// What became of a name written as an app writes it — <c>btn-go</c>, <c>.btn-go</c>,
    /// <c>--scrollbar-hover</c>, <c>#no-access</c>, <c>data-copy-live</c> — or null.
    /// </summary>
    public static RenamedName? Of(string name) => name switch
    {
        ['-', '-', ..] => Of("token", name),
        ['#', ..] => Of("id", name[1..]),
        _ when name.StartsWith("data-", StringComparison.Ordinal) || name.StartsWith("aria-", StringComparison.Ordinal) => Of("attribute", name),
        _ => Of("class", name.TrimStart('.')),
    };

    /// <summary>What became of a name of one kind, or null. A name that is old beside certain classes only has its <c>On</c>.</summary>
    public static RenamedName? Of(string kind, string name) =>
        Every.Value.Of(kind, name) ?? Every.Value.All.FirstOrDefault(n => n.Kind == kind && n.Old == name);

    /// <summary>One old name as a tool answers it.</summary>
    public static Answer Describe(RenamedName name, VersionEnvelope versions)
    {
        var use = name.New.Select(n => Written(name.Kind, n)).Concat(name.Attributes.Select(a => Written("attribute", a))).ToList();
        return new Answer(
            Written(name.Kind, name.Old),
            use.Count == 0 ? null : use,
            name.On.Count == 0 ? null : [.. name.On.Order(StringComparer.Ordinal).Select(o => "." + o)],
            Shipped(name, versions) ? name.Release : "unreleased",
            name.Advice.Count > 0 ? string.Join(' ', name.Advice.Select(a => a.TrimEnd('.') + "."))
                : name.Removed ? "Removed. The release's notes say what to use instead." : null);
    }

    private static bool Shipped(RenamedName name, VersionEnvelope versions) =>
        name.Release.Length > 0 && VersionEnvelope.Compare(name.Release, versions.LatestRelease) <= 0;

    /// <summary>A name as an app writes it: with its dot, its hash, or its value in quotes.</summary>
    private static string Written(string kind, string name)
    {
        if (kind == "class") return "." + name;
        if (kind == "id") return "#" + name;
        if (kind != "attribute") return name;
        var (attribute, value) = RenamedName.Split(name);
        return value is null ? attribute : $"{attribute}=\"{value}\"";
    }

    /// <summary>Every old name in markup, read as the class check of an app's build reads a <c>.razor</c> file.</summary>
    public static InUse In(string markup, string? installedVersion, VersionEnvelope versions)
    {
        var renamed = new List<Answer>();
        var later = new List<Answer>();
        var check = new List<Place>();
        var classes = new HashSet<string>(StringComparer.Ordinal);
        var said = new HashSet<(string, string)>();
        foreach (var finding in NameScanner.Scan(markup, "page.razor", Every.Value))
        {
            var name = finding.Name;
            if (name.Changed || finding.State == NameState.Text || (finding.State == NameState.Built && !finding.Most)) continue;
            if (finding.State != NameState.Use)
            {
                if (said.Add((finding.Kind, finding.Written)))
                    check.Add(new Place(finding.Written, markup.AsSpan(0, finding.Start).Count('\n') + 1, finding.Says));
                continue;
            }
            if (name.Kind == "class") classes.Add(name.Old);
            if (!said.Add((name.Kind, name.Old))) continue;
            var still = installedVersion is not null
                && (!Shipped(name, versions) || VersionEnvelope.Compare(installedVersion, name.Release) < 0);
            (still ? later : renamed).Add(Describe(name, versions) with { Line = markup.AsSpan(0, finding.Start).Count('\n') + 1 });
        }
        return new InUse(renamed, later, check, classes);
    }

    /// <summary>
    /// The drawings markup asks for that are not on the page: a <c>&lt;use href="#…"&gt;</c> inside a
    /// <c>.state-art</c> naming neither a shipped drawing nor a symbol of the markup's own. It draws
    /// nothing and no engine says so.
    /// </summary>
    public static IReadOnlyList<string> MissingStateArt(string markup) =>
        [.. StateArt().Matches(markup).SelectMany(art => Use().Matches(art.Value)).Select(use => use.Groups[1].Value)
            .Where(id => !SednaStateArt.Ids.Contains(id) && Of("id", id) is null
                && !Regex.IsMatch(markup, $"""\bid\s*=\s*["']{Regex.Escape(id)}["']"""))
            .Distinct(StringComparer.Ordinal)];

    [GeneratedRegex("""<svg\b[^>]*\bclass\s*=\s*["'][^"']*(?<![\w-])state-art(?![\w-])[^>]*>.*?</svg>""", RegexOptions.Singleline)]
    private static partial Regex StateArt();

    [GeneratedRegex("""<use\b[^>]*?\bhref\s*=\s*["']#([^"'@]+)["']""")]
    private static partial Regex Use();

    /// <summary>The upgrade section of the integration guide: the steps, then every map as a table.</summary>
    public static string Guide()
    {
        var md = new StringBuilder($"""
            # Upgrading Sedna.UI

            1. Call `get_changes` with the version the app has as `from`. Read the notes of each release it marks
               `breaking`, at {CatalogueLinks.Releases}: a rule whose values moved is named there only. Before 1.0 a
               breaking change ships in a minor version.
            2. Raise the package version and restore. Leave `CLAUDE.md` and the files the app copied from the package
               for the end.
            3. Convert the app's files, from its root:
               `python3 -I ~/.nuget/packages/sedna.ui/<new version>/tooling/rename-classes.py --from <old version> --dry-run .`
               prints the change. The same line without `--dry-run` writes it. It lists the places it leaves to you.
            4. Build. The class check warns `SEDNAUI001` for a renamed name, `SEDNAUI002` for a removed one, and
               `SEDNAUI003` for a place to look at. Work through all three. With `-warnaserror`, add
               `-warnnotaserror:SEDNAUI001;SEDNAUI002;SEDNAUI003` until they are gone.
            5. Pass each page's markup to `check_markup`, with the new version as `installedVersion`.
            6. Look at every page in the light and the dark variant.
            7. Copy the Stylelint config and the block for `CLAUDE.md`, or the skill, from the package again.

            The tables below, the newest release first, are what steps 3 to 5 work with. Those that do not fit are named under
            `headings`; ask for each release the app passes. `describe_class` and `describe_api` answer one old name
            with what to write today, through every later release.

            """);
        // The newest first: an answer has room for the start of the document, and an app moves to the newest.
        foreach (var map in Maps.Reverse())
        {
            md.Append($"\n## {map.From} → {map.Release}\n\n{map.About}\n\n| Old | Use |\n|---|---|\n");
            // Names with the same answer share a row.
            var rows = new List<(List<string> Old, string Answer)>();
            foreach (var c in map.Changes)
            {
                var use = string.Join(' ', c.New.Select(n => $"`{Written(c.Kind, n)}`").Concat(c.Attribute is null ? [] : [$"`{Written("attribute", c.Attribute)}`"]));
                var says = string.Join(' ', new[] { c.Removed ?? c.Changed, c.Note }.OfType<string>().Select(t => t.TrimEnd('.') + "."));
                var on = c.On.Count == 0 ? "" : " on " + string.Join(", ", c.On.Select(o => $"`.{o}`"));
                var answer = string.Join(" — ", new[] { use, says }.Where(t => t.Length > 0)).Replace("|", "\\|", StringComparison.Ordinal);
                var row = rows.FindIndex(r => r.Answer == answer);
                if (row < 0) rows.Add(([$"`{Written(c.Kind, c.Old)}`{on}"], answer));
                else rows[row].Old.Add($"`{Written(c.Kind, c.Old)}`{on}");
            }
            foreach (var (old, answer) in rows) md.Append($"| {string.Join(", ", old)} | {answer} |\n");
        }
        return md.ToString();
    }

    private static string[] Resources() => typeof(Renames).Assembly.GetManifestResourceNames();

    private static T Read<T>(string resource, Func<Stream, T> read)
    {
        using var stream = typeof(Renames).Assembly.GetManifestResourceStream(resource)!;
        return read(stream);
    }
}
