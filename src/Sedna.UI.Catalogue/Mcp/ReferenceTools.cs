using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Tooling;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// The two tools an agent reaches for beside the write-a-page loop: finding out what changed
/// between two releases, and reading the C# and script API member by member.
/// </summary>
/// <remarks>
/// Read-only like the rest, for the same reason: the endpoint is public and
/// unauthenticated, and a client honouring the read-only hint calls these without
/// prompting. <b>There must never be a tool that writes.</b>
/// </remarks>
[McpServerToolType]
internal sealed partial class ReferenceTools(CatalogueIndex index, VersionEnvelope versions, ApiReference api)
{
    private const int MaxApiNames = 10;

    /// <summary>The kinds <c>get_changes</c> takes, and what the rename maps call each.</summary>
    private static readonly Dictionary<string, string> ChangeKinds = new(StringComparer.Ordinal)
    {
        ["classes"] = "class", ["tokens"] = "token", ["attributes"] = "attribute", ["ids"] = "id", ["csharp"] = "csharp", ["script"] = "script",
    };

    /// <summary>The kinds the class history knows every name of, and so what was added.</summary>
    private static readonly string[] TrackedKinds = ["classes", "tokens", "csharp"];

    // ── get_changes ─────────────────────────────────────────────────────────

    [McpServerTool(Name = "get_changes", Title = "Changes between versions", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        What an upgrade from one release to another asks of an app: the releases in between, with
        the ones whose notes list a breaking change marked, every class, token, attribute, id, C# or
        script member renamed (with what to write now, through every release in the range), every one
        removed (with what to use instead), and how much was added. Call before upgrading an app.
        """)]
    public object GetChanges(
        [Description("The version the app has now, e.g. \"0.22.0\".")]
        [MaxLength(McpLimits.Short)] string from,
        [Description("The version to upgrade to, e.g. \"0.30.0\". Omit for the latest release; "
                     + "\"main\" includes what is merged and in no release yet.")]
        [MaxLength(McpLimits.Short)] string? to = null,
        [Description("Restrict to one of: classes, tokens, attributes, ids, csharp, script. For classes, tokens and "
                     + "csharp the answer then names everything added, by release.")]
        [MaxLength(McpLimits.Short)] string? kind = null,
        [Description("Your app's own class and token names, separated by spaces, or the text of its stylesheet, up to "
                     + "64 KB. The answer then names each addition your app already uses the name of.")]
        [MaxLength(McpLimits.Markup)] string? usedNames = null)
    {
        if (string.IsNullOrWhiteSpace(from))
            throw new McpException("from is required: the version the app has now, e.g. \"0.22.0\".");
        if (kind is not null && !ChangeKinds.ContainsKey(kind.ToLowerInvariant()))
            throw new McpException($"Unknown kind \"{kind}\". Use one of: {string.Join(", ", ChangeKinds.Keys)} — or omit it for all.");
        if (usedNames?.Length > McpLimits.Markup)
            throw new McpException($"usedNames is {usedNames.Length / 1024} KB; the limit is {McpLimits.Markup / 1024} KB. Pass one stylesheet at a time.");

        // For the version check only: an unparseable version is rejected there.
        versions.For(from);
        var main = string.Equals(to, "main", StringComparison.OrdinalIgnoreCase);
        var target = main || to is null ? versions.LatestRelease : to;
        versions.For(target);

        if (VersionEnvelope.Compare(target, versions.LatestRelease) > 0)
            throw new McpException(
                $"{target} is no release: the latest is {versions.LatestRelease}. Omit to for that one, or pass \"main\" for what is merged and in no release yet.");
        if (VersionEnvelope.Compare(from, target) > 0)
            throw new McpException($"from ({from}) is newer than to ({target}). Pass the older version as from.");

        // A map can be written before its release is tagged: until then it is main's.
        bool InRange(string? version) => string.IsNullOrEmpty(version) || VersionEnvelope.Compare(version, versions.LatestRelease) > 0
            ? main
            : VersionEnvelope.Compare(version, from) > 0 && VersionEnvelope.Compare(version, target) <= 0;

        string[] kinds = kind is null ? [.. ChangeKinds.Keys] : [kind.ToLowerInvariant()];
        var tracked = kinds.Intersect(TrackedKinds, StringComparer.Ordinal).ToList();

        // A name that came and went inside the range was never in the app.
        var tooNew = tracked.SelectMany(k => versions.Gone(k).Where(n => VersionEnvelope.Compare(n.Since, from) > 0)
            .Select(n => (Kind: ChangeKinds[k], n.Name))).ToHashSet();
        var changes = Renames.Between(InRange).All
            .Where(n => kinds.Any(k => ChangeKinds[k] == n.Kind) && !tooNew.Contains((n.Kind, n.Old)))
            .OrderBy(n => Array.IndexOf(RenamedNames.Kinds, n.Kind)).ThenBy(n => n.Old, StringComparer.Ordinal)
            .ToLookup(n => n.Changed ? "changed" : n.Removed ? "removed" : "renamed", n => Renames.Describe(n, versions));

        var additions = tracked.ToDictionary(k => k, k => versions.Current(k).Where(n => InRange(n.Since)).ToList(), StringComparer.Ordinal);
        var used = usedNames is null ? null : Used(usedNames);

        return new
        {
            meta = versions.For(null),
            from,
            to = main ? "main" : target,
            releases = versions.Releases
                .Where(r => VersionEnvelope.Compare(r.Version, from) > 0 && VersionEnvelope.Compare(r.Version, target) <= 0)
                .Select(r => new { r.Version, r.Date, r.Breaking, notes = $"{CatalogueLinks.Releases}/tag/v{r.Version}" })
                .ToList(),
            renamed = changes["renamed"],
            removed = changes["removed"],
            changed = changes["changed"],
            added = additions.ToDictionary(a => a.Key, a => new
            {
                count = a.Value.Count,
                names = kind is null ? null : a.Value
                    .GroupBy(n => n.Since ?? "unreleased", StringComparer.Ordinal)
                    .OrderBy(g => g.Key == "unreleased" ? 1 : 0).ThenBy(g => g.Key, Comparer<string>.Create(VersionEnvelope.Compare))
                    .ToDictionary(g => g.Key, g => g.Select(n => Dotted(a.Key, n.Name)).Order(StringComparer.Ordinal), StringComparer.Ordinal),
            }, StringComparer.Ordinal),
            collisions = used is null ? null : additions.SelectMany(a => a.Value
                .Where(n => a.Key != "csharp" && used.Contains(n.Name))
                .Select(n => new { name = Dotted(a.Key, n.Name), since = n.Since ?? "unreleased" })).ToList(),
            note = "Read the notes of each release marked breaking: a rule whose values moved is named there only. A renamed "
                   + "name becomes everything under use. tooling/rename-classes.py in the package converts an app's files, "
                   + "and get_integration_guide with section \"upgrade\" has the steps. Pass kind for the names added, and "
                   + "usedNames for those your app already styles.",
        };
    }

    private static string Dotted(string kind, string name) => kind == "classes" ? "." + name : name;

    /// <summary>The class and token names in a list or a stylesheet, without the dot.</summary>
    private static HashSet<string> Used(string text) => new(
        (text.Contains('{', StringComparison.Ordinal) ? StyledNames().Matches(text) : ListedNames().Matches(text)).Select(m => m.Value.TrimStart('.')),
        StringComparer.Ordinal);

    [GeneratedRegex(@"\.-?[A-Za-z_][\w-]*|--[\w-]+")]
    private static partial Regex StyledNames();

    [GeneratedRegex(@"[\w-]+")]
    private static partial Regex ListedNames();

    // ── describe_api ────────────────────────────────────────────────────────

    [McpServerTool(Name = "describe_api", Title = "Describe the C# and script API", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        Signatures, documentation and examples of the C# API (ISednaUi, ISednaOverlays.ShowAsync,
        SednaPager) and the sednaUi script (sednaUi.toast). Takes a type, a Type.Member or a member
        name.
        """)]
    public object DescribeApi(
        [Description("API names, at most 10, e.g. [\"ISednaOverlays.ShowAsync\", \"sednaUi.modal\"].")]
        [MaxLength(MaxApiNames)] string[] names,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (names is null || names.Length == 0)
            throw new McpException("names is required: one or more API names, e.g. [\"ISednaUi.ShowModalAsync\"].");
        if (names.Length > MaxApiNames)
            throw new McpException($"At most {MaxApiNames} names per call; {names.Length} were requested. Split them across calls.");

        var csharp = new List<object>();
        var script = new List<object>();
        var missing = new List<object>();
        var reported = new List<(string, string?)>();

        foreach (var raw in names)
        {
            var name = raw.Trim();
            var isScript = name.StartsWith("sednaUi.", StringComparison.Ordinal) || (name.Length > 0 && char.IsLower(name[0]));

            // A function of a member that stays may be gone: its row says nothing about it.
            if (isScript && Renames.Member(name) is null && api.ScriptRow(name) is { } row)
            {
                script.Add(new
                {
                    name = "sednaUi." + string.Join(", sednaUi.", row.Names),
                    asked = name,
                    purpose = row.Purpose,
                    usedByExamples = index.Examples
                        .Where(e => row.Names.Any(n => e.Markup.Contains("sednaUi." + n, StringComparison.Ordinal)))
                        .Select(e => e.Id).ToList(),
                });
                continue;
            }

            IReadOnlyList<ApiMember> members = isScript ? [] : api.Csharp(name);
            if (members.Count == 0)
            {
                var gone = Renames.Member(name);
                missing.Add(new
                {
                    name,
                    nearest = gone is null ? NearNames(name) : [],
                    note = gone is not null ? gone.Describe() : isScript
                        ? "No member of the sednaUi global by that name. docs/architecture.md lists them all."
                        : "The library exports no type or member by that name.",
                });
                continue;
            }

            foreach (var member in members)
            {
                var since = versions.SinceMember(member.Name);
                reported.Add((member.Name, since));
                var bare = member.Name.Contains('.', StringComparison.Ordinal) ? member.Name[(member.Name.IndexOf('.', StringComparison.Ordinal) + 1)..] : member.Name;
                csharp.Add(new
                {
                    name = member.Name,
                    kind = member.Kind,
                    signatures = member.Signatures,
                    summary = member.Summary,
                    parameters = member.Parameters,
                    returns = member.Returns,
                    since = since ?? "unreleased",
                    changed = Renames.ChangedSince("csharp", member.Name, installedVersion, versions),
                    usedByExamples = index.Examples
                        .Where(e => e.Members.Contains(member.Name, StringComparer.Ordinal)
                                    || e.Members.Contains(bare, StringComparer.Ordinal))
                        .Select(e => e.Id).ToList(),
                });
            }
        }

        return new
        {
            meta = versions.For(installedVersion, reported),
            csharp,
            script,
            notFound = missing,
        };
    }

    /// <summary>The names a wrong one may have meant: the nearest whole, and the members whose own name is near.</summary>
    private List<string> NearNames(string name)
    {
        static string Own(string full) => full[(full.LastIndexOf('.') + 1)..];
        var all = api.AllNames().ToList();
        var members = SearchText.Nearest(Own(name), all.Select(Own).Distinct(StringComparer.Ordinal)).ToHashSet(StringComparer.Ordinal);
        return SearchText.Nearest(name, all).Concat(all.Where(n => members.Contains(Own(n)))).Distinct(StringComparer.Ordinal).Take(5).ToList();
    }
}
