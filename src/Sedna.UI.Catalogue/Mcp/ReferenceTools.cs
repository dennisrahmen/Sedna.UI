using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Tooling;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// The three tools an agent reaches for around the write-a-page loop: checking what it
/// wrote, finding out what changed between two releases, and reading the C# and script
/// API member by member.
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

    // ── check_markup ────────────────────────────────────────────────────────

    [McpServerTool(Name = "check_markup", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        Check markup you wrote against the library: every class it uses that the stylesheet does
        not declare (with the nearest library class, in case it is a typo), every class, token,
        attribute, id or member a release renamed or removed (with what to write now), every class
        newer than your installed version, and a state illustration that does not exist. Call
        before you hand over a page. It does not judge structure.
        """)]
    public object CheckMarkup(
        [Description("The HTML or Razor markup to check, up to 64 KB.")]
        [MaxLength(McpLimits.Markup)] string markup,
        [Description("The Sedna.UI version your app has installed, e.g. \"0.30.0\". "
                     + "Supplying it also reports classes that version does not have.")]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (string.IsNullOrWhiteSpace(markup))
            throw new McpException("markup is required: the HTML or Razor markup to check.");
        if (markup.Length > McpLimits.Markup)
            throw new McpException(
                $"markup is {markup.Length / 1024} KB; the limit is {McpLimits.Markup / 1024} KB. Check one page or one component at a time.");

        var used = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var dynamic = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var token in ClassTokens.In(markup))
        {
            // Razor that builds a class at render time cannot be checked from the source.
            if (token.AsSpan().ContainsAny('@', '{', '('))
            {
                dynamic.Add(token);
                continue;
            }
            used[token] = used.GetValueOrDefault(token) + 1;
            if (used.Count > McpLimits.MarkupClasses)
                throw new McpException(
                    $"markup uses more than {McpLimits.MarkupClasses} distinct classes, which is more than one page or component holds. "
                    + "Check one component at a time.");
        }

        // Validated before anything is compared against it.
        versions.For(installedVersion);
        var old = Renames.In(markup, installedVersion, versions);

        var unknown = new List<object>();
        var suggested = 0;
        var icons = new List<string>();
        var known = new List<(string Name, string? Since)>();

        foreach (var (name, count) in used)
        {
            if (name.StartsWith("ri-", StringComparison.Ordinal))
            {
                if (!index.Icons.Contains(name)) icons.Add(name);
                continue;
            }

            if (index.Declares(name))
            {
                known.Add(("." + name, versions.SinceClass(name)));
                continue;
            }

            if (old.Classes.Contains(name)) continue;

            unknown.Add(new
            {
                name = "." + name,
                count,
                // A nearest name costs a comparison against every class, so only the first
                // few unknown ones get one; the rest are listed as they are.
                nearest = suggested++ < McpLimits.MarkupSuggestions
                    ? Nearest(name.TrimStart('.').ToLowerInvariant(), index.Classes.Select(c => c.Name)).Select(n => "." + n)
                    : Enumerable.Empty<string>(),
            });
        }

        List<object> tooNew = installedVersion is null
            ? []
            : known.Where(k => k.Since is null || VersionEnvelope.Compare(k.Since, installedVersion) > 0)
                .Select(k => (object)new { name = k.Name, since = k.Since ?? "unreleased" }).ToList();

        var drawings = Renames.MissingStateArt(markup);

        return new
        {
            meta = versions.For(installedVersion, known),
            checkedClasses = used.Count,
            libraryClasses = known.Count,
            unknown,
            old.Renamed,
            notInInstalledVersion = tooNew,
            changesOnUpgrade = old.Later,
            toCheck = old.Check,
            unknownStateArt = drawings.Count == 0 ? null : new
            {
                ids = drawings.Select(id => new { name = "#" + id, nearest = NearestDrawing(id) }),
                shipped = SednaStateArt.Ids.Select(id => "#" + id),
                note = "A <use> of an id that is not on the page draws nothing. One of your app's own drawings is right "
                       + "when the page holds its <symbol>; it is not in the markup passed here.",
            },
            unknownIcons = icons,
            dynamicClasses = dynamic,
            ok = unknown.Count == 0 && old.Renamed.Count == 0 && drawings.Count == 0 && tooNew.Count == 0 && icons.Count == 0,
            note = "An unknown class is either a typo of a library class or your app's own — an app's own "
                   + "class is prefixed with the app's name, and the library never declares it. Replace a "
                   + "renamed name with everything under use, never by its prefix; one without use was removed, and "
                   + "its note says what to write. changesOnUpgrade is right for your installed version and changes "
                   + "in the release it names. toCheck is for you to look at.",
        };
    }

    /// <summary>The shipped drawing an id most likely means: the one it is part of, or else the nearest by letters.</summary>
    private static string? NearestDrawing(string id)
    {
        const string Prefix = "sedna-state-";
        var word = id.StartsWith(Prefix, StringComparison.Ordinal) ? id[Prefix.Length..] : id;
        var near = SednaStateArt.Ids.FirstOrDefault(s => s[Prefix.Length..].Split('-').Intersect(word.Split('-')).Any())
                   ?? Nearest(word, SednaStateArt.Ids.Select(s => s[Prefix.Length..])).Select(n => Prefix + n).FirstOrDefault();
        return near is null ? null : "#" + near;
    }

    /// <summary>The three library names closest to an unknown one, or none worth suggesting.</summary>
    private static IEnumerable<string> Nearest(string name, IEnumerable<string> candidates)
    {
        var limit = Math.Max(2, name.Length / 4);
        return candidates
            .Select(c => (Name: c, Distance: Distance(name, c)))
            .Where(c => c.Distance <= limit)
            .OrderBy(c => c.Distance).ThenBy(c => c.Name, StringComparer.Ordinal)
            .Take(3)
            .Select(c => c.Name);
    }

    private static int Distance(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 8) return int.MaxValue;
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    // ── get_changes ─────────────────────────────────────────────────────────

    [McpServerTool(Name = "get_changes", ReadOnly = true, Destructive = false, Idempotent = true,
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

    [McpServerTool(Name = "describe_api", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        The C# and JavaScript API, member by member: a type's members, a member's signatures,
        its documentation, the release it first shipped in and the examples that use it. Takes
        C# names — ISednaUi, ISednaUi.ShowModalAsync, or a bare ShowModalAsync — and members of
        the sednaUi script global — sednaUi.toast or toast.show.
        """)]
    public object DescribeApi(
        [Description("API names, at most 10, e.g. [\"ISednaOverlays.ShowAsync\", \"sednaUi.modal\"].")]
        [MaxLength(MaxApiNames)] string[] names,
        [Description("The Sedna.UI version your app has installed.")]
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

            if (isScript && api.ScriptRow(name) is { } row)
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
                var gone = OldMember(name, isScript);
                missing.Add(new
                {
                    name,
                    nearest = gone is null ? Nearest(name, api.AllNames()) : [],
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

    /// <summary>What became of a member no longer there, by its full name or by its own.</summary>
    private static RenamedName? OldMember(string name, bool isScript) =>
        isScript
            ? Renames.Of("script", name.StartsWith("sednaUi.", StringComparison.Ordinal) ? name : "sednaUi." + name)
            : Renames.Of("csharp", name) ?? Renames.Between(_ => true).Members.GetValueOrDefault(name)?.Select(m => m.Name).FirstOrDefault(n => !n.Changed);
}
