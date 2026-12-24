using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;
using Sedna.UI.Tooling;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// A release's rename map (docs/renames/&lt;version&gt;.json) is what an app converts by, so it has
/// to be right: every old name is gone, every name it leads to exists, and no name went without a
/// line that says what to use.
/// </summary>
public class RenameMapTests
{
    private static string Folder => Path.Combine(Assets.RepoRoot, "docs", "renames");

    private static readonly Lazy<IReadOnlyList<RenameMap>> Maps = new(() => Directory.GetFiles(Folder, "*.json").Select(path =>
    {
        using var stream = File.OpenRead(path);
        return RenameMap.Read(stream);
    }).OrderBy(m => RenamedNames.VersionOf(m.Release)).ToList());

    private static readonly Lazy<NameHistory> History = new(() =>
    {
        using var stream = File.OpenRead(Path.Combine(Assets.ProjectDir, "Contract", "class-history.json"));
        return NameHistory.Read(stream);
    });

    public static TheoryData<string> Files() => [.. Directory.GetFiles(Folder, "*.json").Select(f => Path.GetFileName(f))];

    /// <summary>The format docs/renames/README.md describes: a key the tools do not read is a mistake nobody would see.</summary>
    [Theory]
    [MemberData(nameof(Files))]
    public void A_map_is_written_in_the_format_its_readme_describes(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, file)));
        var root = doc.RootElement;
        Assert.Equal(["release", "from", "about", "changes"], root.EnumerateObject().Select(p => p.Name));
        Assert.Equal(Path.GetFileNameWithoutExtension(file), root.GetProperty("release").GetString());

        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var change in root.GetProperty("changes").EnumerateArray())
        {
            var text = change.GetRawText();
            var keys = change.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var kind = change.TryGetProperty("kind", out var k) ? k.GetString()! : "";
            var old = change.TryGetProperty("old", out var o) ? o.GetString()! : "";
            var becomes = change.TryGetProperty("new", out var n) ? n.EnumerateArray().Select(e => e.GetString()!).ToList() : [];

            if (keys.Except(["kind", "old", "new", "attribute", "removed", "changed", "note", "on", "extends"]).Any()) problems.Add("a key no tool reads: " + text);
            if (!RenamedNames.Kinds.Contains(kind)) problems.Add("an unknown kind: " + text);
            else if (becomes.Append(old).Any(name => !Shapes[kind].IsMatch(name))) problems.Add($"a name that is no {kind}: " + text);
            if (!seen.Add(kind + " " + old + " " + string.Join(' ', change.TryGetProperty("on", out var on) ? on.EnumerateArray().Select(e => e.GetString()) : [])))
                problems.Add("an old name twice: " + text);
            var answers = new[] { keys.Contains("new") || keys.Contains("attribute"), keys.Contains("removed"), keys.Contains("changed") };
            if (answers.Count(a => a) != 1) problems.Add("one of new (or attribute), removed and changed: " + text);
            if (keys.Contains("new") && (becomes.Count == 0 || (kind != "class" && becomes.Count > 1))) problems.Add("only a class becomes several names: " + text);
            if (keys.Contains("extends") && kind != "csharp") problems.Add("only a C# member extends a type: " + text);
            if (keys.Contains("attribute") && kind != "class") problems.Add("only a class becomes an attribute: " + text);
            foreach (var sentence in new[] { "removed", "changed", "note" }.Where(keys.Contains).Select(s => change.GetProperty(s).GetString()!))
                if (!sentence.EndsWith('.') || sentence.Contains('\n', StringComparison.Ordinal)) problems.Add("advice is a sentence with its full stop: " + text);
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// The script changes a file once for every release in the range, so a name that is old and new
    /// in one map would be changed twice by a second run.
    /// </summary>
    [Fact]
    public void No_name_is_old_and_new_in_one_map()
    {
        Assert.All(Maps.Value, map => Assert.Empty(
            map.Changes.Where(c => c.Changed is null).Select(c => c.Kind + " " + c.Old)
                .Intersect(map.Changes.SelectMany(c => c.New.Select(n => c.Kind + " " + n)))));
    }

    [Fact]
    public void Every_old_name_is_gone_and_every_name_it_leads_to_exists()
    {
        var problems = new List<string>();
        foreach (var name in new RenamedNames(Maps.Value, History.Value).All.Where(n => !n.Changed))
        {
            // Where a value went, its attribute stays.
            var stays = name.Kind == "attribute" && name.New.Any(n => RenamedName.Split(n).Name == RenamedName.Split(name.Old).Name);
            if (name.On.Count == 0 && !stays && Exists(name.Kind, name.Old)) problems.Add($"the {name.Kind} {name.Old} is still there");
            foreach (var next in name.New.Where(n => !Exists(name.Kind, n))) problems.Add($"the {name.Kind} {name.Old} leads to {next}, which does not exist");
            foreach (var next in name.Attributes.Where(a => !Exists("attribute", a))) problems.Add($"{name.Old} leads to the attribute {next}, which nothing reads");
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// In a selector the script writes the component beside the attribute that replaced its modifier,
    /// which is the part of the old name before the dashes.
    /// </summary>
    [Fact]
    public void Every_modifier_that_became_an_attribute_names_a_component_that_exists()
    {
        var problems = Maps.Value.SelectMany(m => m.Changes)
            .Where(c => c.Kind == "class" && c.Attribute is not null && c.On.Count == 0 && c.New.Count == 0)
            .Where(c => !c.Old.Contains("--", StringComparison.Ordinal) || !Classes.Value.Contains(c.Old[..c.Old.IndexOf("--", StringComparison.Ordinal)]))
            .Select(c => c.Old).ToList();
        Assert.Empty(problems);
    }

    [Fact]
    public void Every_name_that_went_has_a_line_that_says_what_to_use()
    {
        var written = Maps.Value.SelectMany(m => m.Changes).Select(c => (c.Kind, c.Old)).ToHashSet();
        // A member of a type that went is said once, with the type.
        var types = History.Value.Removed.Where(r => r.Kind == "csharp").Select(r => r.Old).ToHashSet(StringComparer.Ordinal);
        var silent = History.Value.Removed
            .Where(r => !written.Contains((r.Kind, r.Old)) && !(r.Kind == "csharp" && r.Old.Contains('.', StringComparison.Ordinal) && types.Contains(r.Old.Split('.')[0]))).Select(r => $"{r.Kind} {r.Old}, removed in {r.Release ?? "the coming release"}").ToList();
        Assert.True(silent.Count == 0, "Add a line to docs/renames/<version>.json for each:" + Environment.NewLine + string.Join(Environment.NewLine, silent));
    }

    [Fact]
    public void A_renamed_name_is_followed_through_every_later_map()
    {
        RenameMap Map(string release, params RenameChange[] changes)
        {
            foreach (var change in changes) change.Release = release;
            return new RenameMap { Release = release, Changes = changes };
        }
        var names = new RenamedNames(
        [
            Map("0.3.0", new RenameChange { Kind = "class", Old = "chip-on", Attribute = "aria-pressed=true" }, new RenameChange { Kind = "class", Old = "box", Removed = "Use .card." }),
            Map("0.10.0", new RenameChange { Kind = "attribute", Old = "aria-pressed", New = ["data-pressed"] }),
            Map("0.2.0", new RenameChange { Kind = "class", Old = "tag-on", New = ["chip", "chip-on"] }, new RenameChange { Kind = "class", Old = "frame", New = ["box"] }),
        ], new NameHistory());

        Assert.Equal("Sedna.UI 0.2.0 renamed the class 'tag-on' to 'chip' and the attribute 'data-pressed=true'.", names.Of("class", "tag-on")!.Describe());
        Assert.Equal("Sedna.UI 0.3.0 replaced the class 'chip-on' with the attribute 'data-pressed=true'.", names.Of("class", "chip-on")!.Describe());
        Assert.Equal("Sedna.UI 0.2.0 removed the class 'frame'. Use .card.", names.Of("class", "frame")!.Describe());
    }

    /// <summary>
    /// The release notes call the attached map renames-&lt;version&gt;.json. An asset is
    /// named after its file, and the file in the repository is named after the version
    /// alone, so the release has to carry it under the other name. Releases are immutable,
    /// so it goes in with the release and nothing is uploaded to one afterwards.
    /// </summary>
    [Fact]
    public void The_release_attaches_the_map_under_the_name_the_notes_give_it()
    {
        var yaml = File.ReadAllText(Path.Combine(Assets.RepoRoot, ".github", "workflows", "release.yml"));
        Assert.Matches(@"ASSETS\+=\(""renames-\$VERSION\.json""\)", yaml);
        Assert.Matches(@"gh release create [^\n]*\\\n(?:[^\n]*\\\n)*\s*""\$\{ASSETS\[@\]\}""", yaml);
        Assert.DoesNotContain("gh release upload", yaml, StringComparison.Ordinal);
    }

    // ── What exists ──────────────────────────────────────────────────────────────────

    private static readonly Dictionary<string, Regex> Shapes = new(StringComparer.Ordinal)
    {
        ["class"] = new(@"^-?[A-Za-z_][\w-]*\z"),
        ["token"] = new(@"^--[a-z][a-z0-9-]*\z"),
        ["attribute"] = new(@"^[a-z][a-z-]*(=([\w-]+|#?\*))?\z"),
        ["id"] = new(@"^[a-z][a-z0-9-]*\z"),
        ["csharp"] = new(@"^[A-Z]\w*(\.\w+)?\z"),
        ["script"] = new(@"^sednaUi(\.\w+)+\z"),
    };

    private static readonly Lazy<HashSet<string>> Classes = new(() => [.. Assets.ClassSelectors(Assets.StripComments(Assets.Css))]);
    private static readonly Lazy<HashSet<string>> TokenNames = new(() => [.. Assets.DeclaredCustomProperties(Assets.StripComments(Assets.Css))]);
    private static readonly Lazy<string> States = new(() => File.ReadAllText(Path.Combine(Assets.ProjectDir, "StateArt", "Sedna.UI.states.svg")));

    /// <summary>The stylesheet and the scripts, which is where an attribute is read.</summary>
    private static readonly Lazy<string> Readers = new(() => Assets.StripComments(Assets.Css) + string.Concat(
        Directory.GetDirectories(Assets.ProjectDir, "*-parts").SelectMany(d => Directory.GetFiles(d, "*.js")).Select(File.ReadAllText)));

    private static bool Exists(string kind, string name) => kind switch
    {
        "class" => Classes.Value.Contains(name),
        "token" => TokenNames.Value.Contains(name),
        "id" => States.Value.Contains($"id=\"{name}\"", StringComparison.Ordinal),
        "attribute" => Regex.IsMatch(Readers.Value, $@"(?<![\w-]){Regex.Escape(RenamedName.Split(name).Name)}(?![\w-])"),
        "csharp" => MemberExists(name),
        _ => ScriptMemberExists(name.Split('.')[1..]),
    };

    /// <summary>
    /// A member set on the global (<c>ui.toast.show = …</c>), or a key of the object that is
    /// (<c>ui.graph = { get: … }</c>). Its last word alone says nothing: "reveal" is also a button of a password field.
    /// </summary>
    private static bool ScriptMemberExists(string[] path)
    {
        if (Regex.IsMatch(Readers.Value, $@"\bui\.{string.Join(@"\.", path)}\s*=(?!=)")) return true;
        if (path.Length < 2) return false;
        var members = Regex.Match(Readers.Value, $@"\bui\.{string.Join(@"\.", path[..^1])}\s*=\s*\{{(?<members>.*?)\}};", RegexOptions.Singleline);
        return members.Success && Regex.IsMatch(members.Groups["members"].Value, $@"(?<=[\s{{,]){path[^1]}\s*:");
    }

    private static bool MemberExists(string name)
    {
        var parts = name.Split('.');
        var type = typeof(ISednaUi).Assembly.GetExportedTypes().FirstOrDefault(t => t.Name == parts[0]);
        return type is not null && (parts.Length == 1
            || type.GetMember(parts[1], BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).Length > 0);
    }
}
