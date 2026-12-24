using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Sedna.UI.Catalogue.Navigation;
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
internal sealed class ReferenceTools(CatalogueIndex index, VersionEnvelope versions, ApiReference api)
{
    private const int MaxApiNames = 10;
    private const int MaxListed = 400;

    private static readonly string[] Kinds = ["classes", "tokens", "csharp"];

    // ── get_changes ─────────────────────────────────────────────────────────

    [McpServerTool(Name = "get_changes", Title = "Changes between versions", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        What changed between two releases — the upgrade diff: every class, token and public C#
        member added and removed, every class renamed (old name to the classes that look the
        same), and the releases in between with a link to each one's notes, where the breaking
        changes are listed first. Call before upgrading an app from one version to another.
        """)]
    public object GetChanges(
        [Description("The version the app has now, e.g. \"0.22.0\".")]
        [MaxLength(McpLimits.Short)] string from,
        [Description("The version to upgrade to, e.g. \"0.30.0\". Omit for the latest release; "
                     + "\"main\" includes what is merged and in no release yet.")]
        [MaxLength(McpLimits.Short)] string? to = null,
        [Description("Restrict to one of: classes, tokens, csharp. Omit for all three.")]
        [MaxLength(McpLimits.Short)] string? kind = null)
    {
        if (string.IsNullOrWhiteSpace(from))
            throw new McpException("from is required: the version the app has now, e.g. \"0.22.0\".");
        if (kind is not null && !Kinds.Contains(kind, StringComparer.OrdinalIgnoreCase))
            throw new McpException($"Unknown kind \"{kind}\". Use one of: {string.Join(", ", Kinds)} — or omit it for all three.");

        // For the version check only: an unparseable version is rejected there.
        versions.For(from);
        var main = string.Equals(to, "main", StringComparison.OrdinalIgnoreCase);
        var target = main || to is null ? versions.LatestRelease : to;
        versions.For(target);

        if (VersionEnvelope.Compare(from, target) > 0)
            throw new McpException($"from ({from}) is newer than to ({target}). Pass the older version as from.");

        bool InRange(string? version) =>
            version is null ? main : VersionEnvelope.Compare(version, from) > 0 && VersionEnvelope.Compare(version, target) <= 0;

        string[] kinds = kind is null ? Kinds : [kind.ToLowerInvariant()];
        var added = new Dictionary<string, object>(StringComparer.Ordinal);
        var removed = new Dictionary<string, object>(StringComparer.Ordinal);

        foreach (var k in kinds)
        {
            var prefix = k == "classes" ? "." : "";
            var newNames = versions.Current(k).Where(n => InRange(n.Since))
                .OrderBy(n => n.Name, StringComparer.Ordinal)
                .Select(n => new { name = prefix + n.Name, since = n.Since ?? "unreleased" })
                .ToList();
            // Gone by the target, and there in the version the app has.
            var goneNames = versions.Gone(k)
                .Where(n => VersionEnvelope.Compare(n.Since, from) <= 0 && InRange(n.Removed))
                .OrderBy(n => n.Name, StringComparer.Ordinal)
                .Select(n => new { name = prefix + n.Name, removed = n.Removed ?? "unreleased" })
                .ToList();

            added[k] = new { count = newNames.Count, names = newNames.Take(MaxListed), truncated = newNames.Count > MaxListed };
            removed[k] = new { count = goneNames.Count, names = goneNames.Take(MaxListed), truncated = goneNames.Count > MaxListed };
        }

        List<object> renames = kinds.Contains("classes")
            ? Renames.All.Where(m => InRange(m.Release)).SelectMany(m => m.Renames)
                .Select(r => (object)new { name = "." + r.Old, use = r.New.Select(n => "." + n), since = r.Release })
                .ToList()
            : [];

        var releases = Released()
            .Where(v => VersionEnvelope.Compare(v, from) > 0 && VersionEnvelope.Compare(v, target) <= 0)
            .Select(v => new { version = v, notes = $"{CatalogueLinks.Releases}/tag/v{v}" })
            .ToList();

        return new
        {
            meta = versions.For(null),
            from,
            to = main ? "main" : target,
            releases,
            added,
            removed,
            renamed = renames,
            note = "A removed class is the breaking part of an upgrade: grep the app for each one. A renamed "
                   + "class becomes every class it lists. Each release's notes list its other breaking changes "
                   + "first — a rule whose values moved — and only the notes say those.",
        };
    }

    /// <summary>Every release the history knows of, oldest first.</summary>
    private IEnumerable<string> Released() =>
        Kinds.SelectMany(k => versions.Current(k).Select(n => n.Since)
                .Concat(versions.Gone(k).SelectMany(g => new[] { g.Since, g.Removed })))
            .Append(versions.LatestRelease)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(Comparer<string>.Create(VersionEnvelope.Compare));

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
                missing.Add(new
                {
                    name,
                    nearest = SearchText.Nearest(name, api.AllNames()),
                    note = isScript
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
}
