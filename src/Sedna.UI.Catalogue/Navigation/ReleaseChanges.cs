using System.Text.Json;
using Sedna.UI.Catalogue.Mcp;

namespace Sedna.UI.Catalogue.Navigation;

/// <summary>An old name and what an app writes instead: the new names, or a sentence where nothing is alike.</summary>
internal sealed record ChangedName(string Kind, string Old, IReadOnlyList<string> New, string? Note);

/// <summary>A name of one kind, as an app writes it.</summary>
internal sealed record NamedChange(string Kind, string Name);

/// <summary>What one release changed. <see cref="Version"/> is null for what is merged and in no release yet.</summary>
internal sealed record ReleaseChange(
    string? Version,
    IReadOnlyList<ChangedName> Renamed,
    IReadOnlyList<ChangedName> Removed,
    IReadOnlyList<NamedChange> Added)
{
    public bool IsEmpty => Renamed.Count + Removed.Count + Added.Count == 0;
}

/// <summary>
/// What each release added, renamed and removed: the What changed page, and the mark on an
/// example that uses something in no release yet.
/// </summary>
/// <remarks>
/// The names come from the class history, which the MCP server's <c>get_changes</c> reads as
/// well, and from the rename maps in <c>docs/renames/</c>. Nothing here is written by hand.
/// </remarks>
internal sealed class ReleaseChanges
{
    /// <summary>The value of <c>to</c> that includes what is merged and in no release yet.</summary>
    public const string Main = "main";

    public const string Classes = "classes";
    public const string Tokens = "tokens";
    public const string Csharp = "csharp";

    private static readonly string[] Kinds = [Classes, Tokens, Csharp];

    private readonly VersionEnvelope _versions;
    private readonly CatalogueIndex _index;

    public ReleaseChanges(VersionEnvelope versions, CatalogueIndex index)
    {
        _versions = versions;
        _index = index;
    }

    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<ChangedName>>> Maps = new(LoadMaps);

    public string Latest => _versions.LatestRelease;

    /// <summary>Every release the history knows, newest first.</summary>
    public IReadOnlyList<string> Releases =>
        Kinds.SelectMany(k => _versions.Current(k).Select(n => n.Since)
                .Concat(_versions.Gone(k).SelectMany(g => new[] { g.Since, g.Removed })))
            .Concat(Maps.Value.Keys)
            .Append(Latest)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .OrderDescending(Comparer<string>.Create(VersionEnvelope.Compare))
            .ToList();

    /// <summary>
    /// The releases after <paramref name="from"/> up to <paramref name="to"/>, newest first, each
    /// with what it changed.
    /// </summary>
    public IReadOnlyList<ReleaseChange> Between(string from, string to)
    {
        var target = to == Main ? Latest : to;
        var versions = Releases
            .Where(v => VersionEnvelope.Compare(v, from) > 0 && VersionEnvelope.Compare(v, target) <= 0)
            .Select(v => (string?)v)
            .ToList();
        if (to == Main) versions.Insert(0, null);

        var added = Kinds.SelectMany(k => _versions.Current(k).Select(n => (n.Since, Change: new NamedChange(k, n.Name))))
            .ToLookup(n => n.Since, n => n.Change);
        var gone = Kinds.SelectMany(k => _versions.Gone(k).Select(n => (n.Removed, Change: new NamedChange(k, n.Name))))
            .ToLookup(n => n.Removed, n => n.Change);

        return versions.Select(version =>
        {
            var mapped = version is null ? [] : Maps.Value.GetValueOrDefault(version) ?? [];
            // A map says more than the history: what to write instead.
            var known = mapped.Select(m => (m.Kind, m.Old)).ToHashSet();
            return new ReleaseChange(version,
                mapped.Where(m => m.New.Count > 0).ToList(),
                [
                    .. mapped.Where(m => m.New.Count == 0),
                    .. gone[version].Where(n => !known.Contains((n.Kind, n.Name)))
                        .OrderBy(n => n.Name, StringComparer.Ordinal)
                        .Select(n => new ChangedName(n.Kind, n.Name, [], null)),
                ],
                added[version].OrderBy(n => n.Name, StringComparer.Ordinal).ToList());
        }).ToList();
    }

    /// <summary>
    /// The classes and C# members an example uses that no release has, as an app writes them.
    /// The example's id is its path under <c>Examples/</c> without the extension.
    /// </summary>
    public IReadOnlyList<string> UnreleasedIn(string exampleId)
    {
        if (_index.Example(exampleId) is not { } example) return [];
        var classes = _versions.Current(Classes).Where(n => n.Since is null).Select(n => n.Name).ToHashSet(StringComparer.Ordinal);
        return example.Classes.Select(c => c.TrimStart('.')).Where(classes.Contains).Select(c => "." + c)
            .Concat(example.Members.Where(m => _versions.KnowsMember(m) && _versions.SinceMember(m) is null))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    // docs/renames/<version>.json, embedded. A file lists either "renames", which are classes, or
    // "changes", each with its kind, its old name and its new names or a sentence.
    private static Dictionary<string, IReadOnlyList<ChangedName>> LoadMaps()
    {
        var assembly = typeof(ReleaseChanges).Assembly;
        var maps = new Dictionary<string, IReadOnlyList<ChangedName>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames()
                     .Where(n => n.Contains(".Renames.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var document = JsonDocument.Parse(stream);
            if (ReadMap(document.RootElement) is { } map) maps[map.Release] = map.Names;
        }
        return maps;
    }

    internal static (string Release, IReadOnlyList<ChangedName> Names)? ReadMap(JsonElement root)
    {
        if (!root.TryGetProperty("release", out var release)) return null;
        if (!root.TryGetProperty("changes", out var changes) && !root.TryGetProperty("renames", out changes)) return null;

        return (release.GetString()!, changes.EnumerateArray().Select(change =>
        {
            string? Text(string name) =>
                change.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

            var now = change.TryGetProperty("new", out var names) && names.ValueKind == JsonValueKind.Array
                ? names.EnumerateArray().Select(n => n.GetString()!).ToList()
                : [];
            if (Text("attribute") is { } attribute) now.Add(attribute);
            return new ChangedName(
                Text("kind") switch { null or "class" => Classes, "token" => Tokens, { } other => other },
                Text("old")!,
                now,
                Text("removed") ?? Text("changed") ?? Text("note"));
        }).ToList());
    }
}
