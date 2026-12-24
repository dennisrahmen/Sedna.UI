using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>
/// How the catalogue's own examples write each class: inside what, on which element, with which
/// role and whether it is named. What every example does alike is a rule; what they do in two ways
/// is a choice, and no rule.
/// </summary>
/// <remarks>
/// Nothing here names a class. A family that gets a part, or a part that moves, changes the
/// examples, and the rules with them. So the examples pass by construction, and a test holds them
/// to the rules that do not come from them.
/// </remarks>
internal sealed class MarkupRules
{
    // How often the examples have to write a class before what they have in common is a rule.
    private const int Seen = 3;
    private const int SeenOften = 5;

    // How often before another place in its own family is a mistake rather than one more use.
    private const int SeenAlways = 12;

    // A picture of a button, in a demo of something else, does not make a span one.
    private const double AlmostAlways = 0.95;

    /// <summary>What the examples do with one class.</summary>
    private sealed class Usage
    {
        public int Count;
        public int Bare;
        public int Speaking;
        public readonly HashSet<string> Inside = new(StringComparer.Ordinal);
        public readonly HashSet<string> Elements = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Roles = new(StringComparer.Ordinal);
        public int Named;
        public int Empty;
    }

    private readonly Dictionary<string, Usage> _classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Usage> _roles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _valued = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _blocks = new(StringComparer.Ordinal);
    private readonly CatalogueIndex _index;

    private static readonly Regex CustomProperty = new(@"--[a-zA-Z][\w-]*", RegexOptions.Compiled);
    private static readonly Regex StateValue = new(@"^\[(data-[a-z-]+)=[""']?([^""'\]]+)[""']?\]$", RegexOptions.Compiled);

    public MarkupRules(CatalogueIndex index)
    {
        _index = index;
        Properties = CustomProperty.Matches(index.RawStylesheet).Select(m => m.Value).ToFrozenSet(StringComparer.Ordinal);

        foreach (var css in index.Classes)
        {
            var name = css.Name;
            // The declared names this one is a part of, the longest first: .modal for .modal-footer.
            _blocks[name] = Enumerable.Range(1, Math.Max(0, name.Length - 2))
                .Where(i => name[i] == '-' && name[i - 1] != '-').Reverse()
                .Select(i => name[..i]).Where(index.Declares).ToArray();
            foreach (var attribute in css.States.Attributes)
                if (StateValue.Match(attribute) is { Success: true } value)
                    ValuesOf(name, value.Groups[1].Value).Add(value.Groups[2].Value);
        }

        foreach (var example in index.Examples.Where(e => e.Live || e.Language == "html"))
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var document = MarkupReader.Read(example.Markup);
            foreach (var element in document.Elements)
                if (element["for"] is { Length: > 0 } label) ids.Add(label);

            foreach (var element in document.Elements)
            {
                foreach (var word in element.Words.Where(w => !w.Dynamic && index.Declares(w.Text)))
                {
                    if (!_classes.TryGetValue(word.Text, out var usage)) _classes[word.Text] = usage = new Usage();
                    Count(usage, element, ids);
                    if (BaseOf(word.Text) is { } block && !element.Classes.Contains(block)) usage.Bare++;
                    usage.Inside.Add(NearestOfFamily(word.Text, element) ?? string.Empty);
                }

                if (element["role"] is { Length: > 0 } role && !role.Contains('@', StringComparison.Ordinal))
                {
                    if (!_roles.TryGetValue(role, out var usage)) _roles[role] = usage = new Usage();
                    Count(usage, element, ids);
                }

                foreach (var (name, value) in element.Attributes)
                    if (name.StartsWith("data-", StringComparison.Ordinal) && value.Length > 0 && !value.Contains('@', StringComparison.Ordinal))
                        foreach (var css in element.Classes)
                            if (_values.TryGetValue(css + " " + name, out var values)) values.Add(value);
            }
        }
    }

    private static void Count(Usage usage, MarkupElement element, HashSet<string> labelled)
    {
        usage.Count++;
        usage.Elements.Add(element.Name);
        if (Meaningful.Contains(element.Name)) usage.Speaking++;
        usage.Roles.Add(element["role"] ?? string.Empty);
        if (IsNamed(element, labelled)) usage.Named++;
        if (!element.HasContent) usage.Empty++;
    }

    private HashSet<string> ValuesOf(string css, string attribute)
    {
        var key = css + " " + attribute;
        _valued.Add(attribute);
        if (!_values.TryGetValue(key, out var values)) _values[key] = values = new HashSet<string>(StringComparer.Ordinal);
        return values;
    }

    /// <summary>Every custom property the stylesheet declares or reads.</summary>
    public FrozenSet<string> Properties { get; }

    /// <summary>The block a modifier is written beside: badge for <c>badge--go</c>.</summary>
    private string? BaseOf(string name)
    {
        var at = name.IndexOf("--", 1, StringComparison.Ordinal);
        return at > 0 && _index.Declares(name[..at]) ? name[..at] : null;
    }

    /// <summary>The block that is missing beside a modifier, or null. Some modifiers stand alone, and
    /// the examples show which.</summary>
    public string? MissingBase(string name, MarkupElement element) =>
        BaseOf(name) is { } block && !element.Classes.Contains(block) && !element.Words.Any(w => w.Text == block)
        && _classes.TryGetValue(name, out var usage) && usage.Bare == 0
            ? block
            : null;

    private string? NearestOfFamily(string name, MarkupElement element)
    {
        if (!_blocks.TryGetValue(name, out var blocks) || blocks.Length == 0) return null;
        var family = blocks[^1];
        // Kept on each element passed: the ones beside this one ask the same.
        string? found = null;
        var passed = new List<MarkupElement>();
        for (var around = element.Parent; around is not null; around = around.Parent)
        {
            if (around.Nearest.TryGetValue(family, out found)) break;
            passed.Add(around);
            found = NameOf(family, around);
            if (found is not null) break;
        }

        foreach (var around in passed) around.Nearest[family] = found;
        return found;
    }

    /// <summary>The name of a family an element has: the shorter of two.</summary>
    private static string? NameOf(string family, MarkupElement element)
    {
        string? nearest = null;
        foreach (var word in element.Words)
        {
            if (word.Dynamic) continue;
            var css = word.Text;
            var isFamily = css == family || (css.Length > family.Length && css[family.Length] == '-'
                && css.StartsWith(family, StringComparison.Ordinal) && !css.Contains("--", StringComparison.Ordinal));
            if (isFamily && (nearest is null || css.Length < nearest.Length)) nearest = css;
        }

        return nearest;
    }

    /// <summary>
    /// What a part has to stand in, when it does not: every place the examples have it in, and where it
    /// is now, null when none of its family is around it. <c>Sure</c> is false where it may be a use the
    /// examples do not show.
    /// </summary>
    public (IReadOnlyList<string> Expected, string? Actual, bool Sure)? WrongPlace(string name, MarkupElement element)
    {
        if (!_classes.TryGetValue(name, out var usage) || usage.Count < Seen || usage.Inside.Contains(string.Empty)) return null;
        var actual = NearestOfFamily(name, element);
        if (actual is not null && (usage.Inside.Contains(actual) || usage.Count < SeenOften)) return null;
        return (usage.Inside.Order(StringComparer.Ordinal).ToList(), actual, actual is null || usage.Count >= SeenAlways);
    }

    // Elements that say what they are. A div or a span does not.
    private static readonly FrozenSet<string> Meaningful =
        "a button input select textarea dialog details summary label table thead tbody tfoot tr td th ul ol li dl dt dd form fieldset legend nav progress meter output img video audio time kbd"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> Meaningless = "div span i b p section article"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The elements a class belongs on, when it is on one that means nothing instead.</summary>
    public IReadOnlyList<string>? WrongElement(string name, MarkupElement element) =>
        _classes.TryGetValue(name, out var usage) && usage.Count >= Seen
        && Meaningless.Contains(element.Name) && element["role"] is null && !usage.Elements.Contains(element.Name)
        && usage.Speaking >= AlmostAlways * usage.Count
            ? usage.Elements.Where(Meaningful.Contains).Order(StringComparer.Ordinal).ToList()
            : null;

    /// <summary>The role every example gives a class, when the element has none.</summary>
    public string? MissingRole(string name, MarkupElement element) =>
        _classes.TryGetValue(name, out var usage) && usage.Count >= SeenOften && usage.Roles.Count == 1
        && usage.Roles.First() is { Length: > 0 } role && !role.Contains('@', StringComparison.Ordinal)
        && element["role"] is null && !Meaningful.Contains(element.Name)
            ? role
            : null;

    /// <summary>
    /// What makes an element need a name it does not have: a class or a role whose every example is
    /// named and none by its own text.
    /// </summary>
    public string? NeedsName(MarkupElement element, HashSet<string> labelled)
    {
        if (element.HasContent || element.Open || IsNamed(element, labelled)) return null;
        foreach (var css in element.Classes)
            if (_classes.TryGetValue(css, out var usage) && usage.Count >= SeenOften && usage.Named == usage.Count && usage.Empty > 0
                && usage.Elements.Contains(element.Name)) return "." + css;
        return null;
    }

    /// <summary>A role that is named in every example, on an element that has it and no name.</summary>
    public string? RoleNeedsName(MarkupElement element, HashSet<string> labelled) =>
        element["role"] is { Length: > 0 } role && !element.Open && _roles.TryGetValue(role, out var usage)
        && usage.Count >= SeenOften && usage.Named == usage.Count && !IsNamed(element, labelled)
            ? role
            : null;

    public static bool IsNamed(MarkupElement element, HashSet<string> labelled) =>
        element.Attributes.ContainsKey("aria-label") || element.Attributes.ContainsKey("aria-labelledby")
        || element.Attributes.ContainsKey("title") || element.Attributes.ContainsKey("alt")
        || (element["id"] is { Length: > 0 } id && labelled.Contains(id))
        || element.InLabel;

    /// <summary>
    /// The values an attribute takes on an element, when it has another: the ones the stylesheet
    /// answers to on the element's classes, and any an example writes there.
    /// </summary>
    public IReadOnlyList<string>? UnknownValue(MarkupElement element, string attribute, string value)
    {
        if (!_valued.Contains(attribute)) return null;
        var known = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var css in element.Classes)
            if (_values.TryGetValue(css + " " + attribute, out var values)) known.UnionWith(values);
        return known.Count == 0 || known.Contains(value) ? null : known.ToList();
    }

    /// <summary>Whether a name begins like one of the library's: <c>badge-</c>, <c>btn-</c>.</summary>
    public bool LooksLikeLibrary(string name)
    {
        if (name.StartsWith("ri-", StringComparison.Ordinal)) return true;
        var dash = name.IndexOf('-', StringComparison.Ordinal);
        return dash > 0 && _index.Declares(name[..dash]);
    }
}
