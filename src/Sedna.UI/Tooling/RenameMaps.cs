#pragma warning disable CA1307 // netstandard2.0, which the class check is built for, has no overload that takes a StringComparison.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Sedna.UI.Tooling;

/// <summary>One line of a rename map: an old name and what became of it.</summary>
internal sealed class RenameChange
{
    public string Release { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Old { get; set; } = "";
    public IReadOnlyList<string> New { get; set; } = [];
    public string? Attribute { get; set; }
    public string? Removed { get; set; }
    public string? Changed { get; set; }
    public string? Note { get; set; }

    /// <summary>The classes the same element has to carry for the name to be the library's.</summary>
    public IReadOnlyList<string> On { get; set; } = [];

    /// <summary>For an extension method: the type it was called on.</summary>
    public string? Extends { get; set; }

    /// <summary>A rename of a bare attribute, applied to one written with a value.</summary>
    public RenameChange Valued(string attribute)
    {
        var value = RenamedName.Split(attribute).Value;
        return value is null || New.Count == 0
            ? this
            : new RenameChange
            {
                Release = Release, Kind = Kind, Old = Old, Attribute = Attribute, Removed = Removed, Changed = Changed, Note = Note, On = On, Extends = Extends,
                New = [.. New.Select(n => n.Contains("=") ? n : n + "=" + value)],
            };
    }
}

/// <summary>One release's map, <c>docs/renames/&lt;version&gt;.json</c>.</summary>
internal sealed class RenameMap
{
    public string Release { get; set; } = "";
    public string From { get; set; } = "";
    public string About { get; set; } = "";
    public IReadOnlyList<RenameChange> Changes { get; set; } = [];

    public static RenameMap Read(Stream json)
    {
        var root = Json.Read(json);
        var release = Json.Text(root, "release") ?? "";
        return new RenameMap
        {
            Release = release,
            From = Json.Text(root, "from") ?? "",
            About = Json.Text(root, "about") ?? "",
            Changes = [.. Json.Items(root, "changes").Select(c => new RenameChange
            {
                Release = release,
                Kind = Json.Text(c, "kind") ?? "",
                Old = Json.Text(c, "old") ?? "",
                New = [.. Json.Items(c, "new").Select(n => n.Value)],
                Attribute = Json.Text(c, "attribute"),
                Removed = Json.Text(c, "removed"),
                Changed = Json.Text(c, "changed"),
                Note = Json.Text(c, "note"),
                On = [.. Json.Items(c, "on").Select(n => n.Value)],
                Extends = Json.Text(c, "extends"),
            })],
        };
    }
}

/// <summary>What the tools read of <c>class-history.json</c>: the names there are, and the names that went.</summary>
internal sealed class NameHistory
{
    public IReadOnlyList<string> Classes { get; set; } = [];

    /// <summary>Kind, old name and the release that removed it: null for one removed since the last release.</summary>
    public IReadOnlyList<(string Kind, string Old, string? Release)> Removed { get; set; } = [];

    public static NameHistory Read(Stream json)
    {
        var root = Json.Read(json);
        var removed = Json.Child(root, "removed");
        return new NameHistory
        {
            Classes = [.. Json.Keys(root, "classes").Select(e => e.Key)],
            Removed = [.. new[] { ("classes", "class"), ("tokens", "token"), ("csharp", "csharp") }.SelectMany(s =>
                Json.Keys(removed, s.Item1).Select(e => (s.Item2, e.Key, Json.Text(e.Value, "removed"))))],
        };
    }
}

/// <summary>One old name and what it is after every release in the range.</summary>
internal sealed class RenamedName(string kind, string old, string release, IEnumerable<string> on)
{
    public string Kind { get; } = kind;
    public string Old { get; } = old;
    public string Release { get; } = release;
    public HashSet<string> On { get; } = new(on, StringComparer.Ordinal);
    public List<string> New { get; } = [];
    public List<string> Attributes { get; } = [];
    public List<string> Advice { get; } = [];
    public bool Removed { get; set; }
    public bool Changed { get; set; }

    /// <summary>For an extension method: the type it was called on.</summary>
    public string? Extends { get; set; }

    /// <summary>What to tell the reader: the same sentence in a build, in the script and over MCP.</summary>
    public string Describe()
    {
        var what = Kind switch
        {
            "class" => "the class",
            "token" => "the token",
            "attribute" => "the attribute",
            "id" => "the id",
            "csharp" => "the C# member",
            _ => "the script member",
        };
        var who = Release.Length == 0 ? "Sedna.UI" : "Sedna.UI " + Release;
        var shown = what + " '" + Old + "'";
        string text;
        if (Changed)
        {
            text = who + " changed " + shown;
        }
        else if (Removed)
        {
            text = who + " removed " + shown;
            if (Advice.Count == 0) return text + ". The release notes say what to use instead.";
        }
        else if (New.Count > 0)
        {
            text = who + " renamed " + shown + " to '" + string.Join(" ", New) + "'";
            if (Attributes.Count > 0) text += " and the attribute '" + string.Join(" ", Attributes) + "'";
        }
        else
        {
            text = who + " replaced " + shown + " with the attribute '" + string.Join(" ", Attributes) + "'";
        }
        return string.Join(". ", new[] { text }.Concat(Advice.Select(a => a.TrimEnd('.')))) + ".";
    }

    /// <summary>What became of the names a name completed at run time can be.</summary>
    public static string DescribeMany(IReadOnlyList<RenamedName> names)
    {
        const int Shown = 6;
        var first = names[0];
        var prefix = first.Kind == "id" && first.New.Count > 0 ? first.New[0].Substring(0, first.New[0].Length - first.Old.Length) : "";
        if (prefix.Length > 0 && names.All(n => n.New.Count == 1 && n.New[0] == prefix + n.Old))
        {
            return "The id of every state illustration begins with '" + prefix + "' now. Write that in the page, as in href=\"#" + prefix
                + "@Name\", and the rest of the id in the code: a place written so is not listed again.";
        }
        if (names.Count == 1) return first.Describe() + " Check by hand what it can become.";
        var shown = names.Take(Shown).Select(n =>
        {
            var now = new List<string>();
            if (n.New.Count > 0) now.Add("'" + string.Join(" ", n.New) + "'");
            if (n.Attributes.Count > 0) now.Add("the attribute '" + string.Join(" ", n.Attributes) + "'");
            return "'" + n.Old + "' is " + (now.Count > 0 ? "now " + string.Join(" and ", now) : "gone");
        });
        return "Old names begin so: " + string.Join(", ", shown) + (names.Count > Shown ? ", and " + (names.Count - Shown) + " more" : "")
            + ". Check by hand what it can become.";
    }

    /// <summary>"name=value" in its two parts.</summary>
    public static (string Name, string? Value) Split(string attribute)
    {
        var equals = attribute.IndexOf('=');
        return equals < 0 ? (attribute, null) : (attribute.Substring(0, equals), attribute.Substring(equals + 1));
    }
}

/// <summary>Every old name in a range of releases, by kind, and the classes the library has or had.</summary>
/// <remarks><c>build/rename-classes.py</c> is the same in Python: <c>Name</c> and <c>Names</c>.</remarks>
internal sealed class RenamedNames
{
    public static readonly string[] Kinds = ["class", "token", "attribute", "id", "csharp", "script"];

    private readonly Dictionary<string, Dictionary<string, RenamedName>> _byKind =
        Kinds.ToDictionary(k => k, _ => new Dictionary<string, RenamedName>(StringComparer.Ordinal), StringComparer.Ordinal);
    private readonly Dictionary<(string Kind, string Old), List<RenamedName>> _beside = [];
    private readonly string[] _oldClasses;
    private readonly string[] _newClasses;
    private readonly Dictionary<(string Kind, string Old), List<(int Map, RenameChange Change)>> _entries = [];
    private readonly Func<string, bool> _inside;
    private readonly HashSet<string> _words;
    private readonly List<string[]> _paths;

    /// <summary>Reads the maps against what the installed version has.</summary>
    /// <param name="maps">Every map there is, in any order.</param>
    /// <param name="history">The history of the version the app has or moves to.</param>
    /// <param name="inside">Whether a release is in the range, "" for what no release has yet; every one is when left out.</param>
    public RenamedNames(IEnumerable<RenameMap> maps, NameHistory history, Func<string, bool>? inside = null)
    {
        _inside = inside ?? (_ => true);
        Known = new HashSet<string>(history.Classes, StringComparer.Ordinal);
        var ordered = maps.OrderBy(m => VersionOf(m.Release)).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            foreach (var change in ordered[i].Changes)
            {
                if (!_entries.TryGetValue((change.Kind, change.Old), out var list)) _entries[(change.Kind, change.Old)] = list = [];
                list.Add((i, change));
            }
        }
        for (var i = 0; i < ordered.Count; i++)
        {
            foreach (var change in ordered[i].Changes)
            {
                if (change.Kind == "class")
                {
                    Known.Add(change.Old);
                    Known.UnionWith(change.New);
                }
                if (!_inside(change.Release) || !_byKind.TryGetValue(change.Kind, out var names)) continue;
                var name = new RenamedName(change.Kind, change.Old, change.Release, change.On) { Extends = change.Extends };
                Follow(name, i, change);
                if (name.On.Count > 0)
                {
                    if (!_beside.TryGetValue((name.Kind, name.Old), out var list)) _beside[(name.Kind, name.Old)] = list = [];
                    list.Add(name);
                }
                else if (!names.ContainsKey(name.Old))
                {
                    names.Add(name.Old, name);
                }
            }
        }
        var gone = new HashSet<string>(history.Removed.Where(r => r.Kind == "csharp").Select(r => r.Old), StringComparer.Ordinal);
        foreach (var (kind, old, release) in history.Removed)
        {
            // A member of a type that went is said once, with the type.
            if (kind == "csharp" && old.Contains(".") && gone.Contains(old.Substring(0, old.IndexOf('.')))) continue;
            if (kind == "class") Known.Add(old);
            if (_entries.ContainsKey((kind, old)) || !_inside(release ?? "")) continue;
            _byKind[kind][old] = new RenamedName(kind, old, release ?? "", []) { Removed = true };
        }
        foreach (var name in _beside.Where(b => b.Key.Kind == "attribute").SelectMany(b => b.Value).Concat(_byKind["attribute"].Values))
        {
            var (attribute, value) = RenamedName.Split(name.Old);
            if (!Attributes.TryGetValue(attribute, out var list)) Attributes[attribute] = list = [];
            list.Add((value, name));
        }
        foreach (var name in _byKind["csharp"].Values)
        {
            var dot = name.Old.LastIndexOf('.');
            var member = name.Old.Substring(dot + 1);
            if (!Members.TryGetValue(member, out var list)) Members[member] = list = [];
            list.Add((dot < 0 ? null : name.Old.Substring(0, dot), name));
        }
        foreach (var changes in Attributes.Values)
        {
            // A line for one value says more than the bare one.
            var valued = changes.Where(c => c.Value is not null).Concat(changes.Where(c => c.Value is null)).ToList();
            changes.Clear();
            changes.AddRange(valued);
        }
        Paired = _beside.Where(b => b.Key.Kind == "class").ToDictionary(b => b.Key.Old, b => b.Value, StringComparer.Ordinal);
        Telling = new HashSet<string>(_beside.Values.SelectMany(b => b).SelectMany(n => n.On), StringComparer.Ordinal);
        _oldClasses = Sorted(_byKind["class"].Values.Where(n => !n.Changed).Select(n => n.Old));
        _newClasses = Sorted(history.Classes);
        _words = new HashSet<string>(new[] { "class", "token", "id" }.SelectMany(k => _byKind[k].Keys)
            .Concat(Paired.SelectMany(p => p.Value.SelectMany(n => n.On).Concat([p.Key])))
            .Concat(_byKind["id"].Count > 0 ? ["state-art"] : [])
            .Concat(Attributes.Keys.SelectMany(a => new[] { a, Camel(a) })).Concat(Members.Keys), StringComparer.Ordinal);
        _paths = [.. _byKind["script"].Keys.Select(p => p.Split('.'))];
    }

    /// <summary>Every class the library has or had.</summary>
    public HashSet<string> Known { get; }

    /// <summary>An attribute can be old with one value only: its name, that value or null, and what became of it.</summary>
    public Dictionary<string, List<(string? Value, RenamedName Name)>> Attributes { get; } = new(StringComparer.Ordinal);

    /// <summary>A C# member by its own name, with the type a file has to name for it to be the library's.</summary>
    public Dictionary<string, List<(string? Holder, RenamedName Name)>> Members { get; } = new(StringComparer.Ordinal);

    public IEnumerable<RenamedName> All => Kinds.SelectMany(k => _byKind[k].Values).Concat(_beside.Values.SelectMany(b => b));

    /// <summary>What became of a class that stands beside others, or null.</summary>
    public RenamedName? OldClass(string old, HashSet<string> others) =>
        (_beside.TryGetValue(("class", old), out var names) ? names.FirstOrDefault(n => n.On.Overlaps(others)) : null) ?? Of("class", old);

    /// <summary>The classes that are the library's beside certain others only, each with what became of it there.</summary>
    public Dictionary<string, List<RenamedName>> Paired { get; }

    /// <summary>The classes that say whether a name beside them is the library's.</summary>
    public HashSet<string> Telling { get; }

    /// <summary>What became of a class that is the library's beside certain others, when one of them is there.</summary>
    public RenamedName? BesideOneOf(string old, HashSet<string> others) =>
        Paired.TryGetValue(old, out var names) ? names.FirstOrDefault(n => n.On.Overlaps(others)) : null;

    /// <summary>Whether an attribute's value is the old one: any for null, and one that begins with # for "#*".</summary>
    public static bool Takes(string? old, string? value) =>
        old is null || old == value
        || (old.EndsWith("*", StringComparison.Ordinal) && value is not null && value.Length >= old.Length
            && string.CompareOrdinal(value, 0, old, 0, old.Length - 1) == 0);

    /// <summary>Every name of one kind that is the library's wherever it stands.</summary>
    public IEnumerable<RenamedName> AllOf(string kind) => _byKind[kind].Values;

    /// <summary>What became of a name that is the library's wherever it stands, or null.</summary>
    public RenamedName? Of(string kind, string old) => _byKind[kind].TryGetValue(old, out var name) ? name : null;

    /// <summary>Whether the library has a class today.</summary>
    public bool IsCurrent(string name) => Array.BinarySearch(_newClasses, name, StringComparer.Ordinal) >= 0;

    /// <summary>
    /// Whether a value may be one the attribute reads differently now. One whose map has "#*" took a selector and
    /// takes an id: an id, and no value, are right as they are. An expression is asked about by <paramref name="selectors"/>.
    /// </summary>
    public bool Differs(string attribute, RenamedName name, string? value, char hole, Func<bool> selectors)
    {
        if (!name.Changed || !Attributes[attribute].Any(a => a.Value == "#*")) return true;
        if (string.IsNullOrEmpty(value) || value!.All(c => char.IsLetterOrDigit(c) || c is '_' or '-')) return false;
        return value!.Trim(hole).Length > 0 || selectors();
    }

    /// <summary>
    /// The old classes a class completed at run time can be, and whether most of them are old. A scale such as
    /// --sev-1 to --sev-5 counts as one name.
    /// </summary>
    public (IReadOnlyList<string> Old, bool Most) Starting(string prefix)
    {
        if (prefix.Length < 2 || !prefix.EndsWith("-", StringComparison.Ordinal)) return ([], false);
        bool Can(string n) => n.Length > prefix.Length && n.StartsWith(prefix, StringComparison.Ordinal)
            && (prefix.EndsWith("--", StringComparison.Ordinal) || n[prefix.Length] != '-');
        var old = Beginning(_oldClasses, prefix).Where(Can).ToList();
        return (old, old.Count > Beginning(_newClasses, prefix).Where(Can).Select(n => Scale.Replace(n, "")).Distinct(StringComparer.Ordinal).Count());
    }

    private static readonly Regex Scale = new(@"-?\d+$");

    private static string[] Sorted(IEnumerable<string> names) => [.. names.OrderBy(n => n, StringComparer.Ordinal)];

    /// <summary>The names of a sorted list that begin so, found without reading the others.</summary>
    private static IEnumerable<string> Beginning(string[] sorted, string prefix)
    {
        var at = Array.BinarySearch(sorted, prefix, StringComparer.Ordinal);
        for (at = at < 0 ? ~at : at; at < sorted.Length && sorted[at].StartsWith(prefix, StringComparison.Ordinal); at++) yield return sorted[at];
    }

    /// <summary>Whether a file holds a name, or the beginning of one, at all: most files hold none.</summary>
    public bool Wanted(string text)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < text.Length; i++)
        {
            var start = i;
            while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '-')) i++;
            if (i > start) words.Add(text.Substring(start, i - start));
        }
        return _words.Overlaps(words) || _paths.Any(p => p.All(words.Contains))
            || words.Any(w => w[w.Length - 1] == '-' && Starting(w).Old.Count > 0);
    }

    /// <summary>"data-follow-resume" as a script reads it from dataset: followResume.</summary>
    private static string Camel(string attribute)
    {
        var parts = (attribute.StartsWith("data-", StringComparison.Ordinal) ? attribute.Substring(5) : attribute).Split('-');
        return parts[0] + string.Concat(parts.Skip(1).Where(p => p.Length > 0).Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
    }

    public static Version VersionOf(string release) => Version.TryParse(release, out var version) ? version : new Version(0, 0);

    private void Follow(RenamedName name, int map, RenameChange change)
    {
        if (change.Removed is not null)
        {
            name.Removed = true;
            name.Advice.Add(change.Removed);
            return;
        }
        if (change.Changed is not null)
        {
            name.Changed = true;
            name.Advice.Add(change.Changed);
            return;
        }
        if (!string.IsNullOrEmpty(change.Note)) name.Advice.Add(change.Note!);

        var steps = change.New.Select(n => (change.Kind, New: n)).ToList();
        if (change.Attribute is not null) steps.Add(("attribute", change.Attribute));
        foreach (var (kind, becomes) in steps)
        {
            var next = Later(kind, becomes).FirstOrDefault(e => e.Map > map && _inside(e.Change.Release) && e.Change.Changed is null
                && (e.Change.On.Count == 0 || e.Change.On.Intersect(change.New).Any()));
            if (next.Change is not null)
                Follow(name, next.Map, kind == "attribute" && !next.Change.Old.Contains("=") ? next.Change.Valued(becomes) : next.Change);
            else if (kind == "attribute" && name.Kind != "attribute")
                name.Attributes.Add(becomes);
            else if (!name.New.Contains(becomes))
                name.New.Add(becomes);
        }
    }

    private IEnumerable<(int Map, RenameChange Change)> Later(string kind, string name)
    {
        IEnumerable<(int Map, RenameChange Change)> found = _entries.TryGetValue((kind, name), out var list) ? list : [];
        if (kind == "attribute" && name.Contains("=") && _entries.TryGetValue((kind, RenamedName.Split(name).Name), out var bare)) found = found.Concat(bare);
        return found.OrderBy(e => e.Map);
    }
}

/// <summary>A JSON object read as XML, which needs no package in an app's build.</summary>
internal static class Json
{
    public static XElement Read(Stream json)
    {
        using var reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max);
        return XElement.Load(reader);
    }

    /// <summary>A key that is no XML name is an element with the key in its "item" attribute.</summary>
    private static string Key(XElement e) => (string?)e.Attribute("item") ?? e.Name.LocalName;

    public static XElement? Child(XElement? e, string key) => e?.Elements().FirstOrDefault(c => Key(c) == key);

    public static string? Text(XElement? e, string key) =>
        Child(e, key) is { } child && (string?)child.Attribute("type") != "null" ? child.Value : null;

    public static IEnumerable<XElement> Items(XElement? e, string key) => Child(e, key)?.Elements() ?? [];

    public static IEnumerable<(string Key, XElement Value)> Keys(XElement? e, string key) => Items(e, key).Select(c => (Key(c), c));
}
