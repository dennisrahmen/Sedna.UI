namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>One word of a <c>class</c> attribute.</summary>
/// <param name="Text">The word: a class name, or a Razor expression whole.</param>
/// <param name="Dynamic">Whether it is only known when the page renders.</param>
/// <param name="InExpression">Whether it is a literal inside a Razor expression, and so not always there.</param>
internal readonly record struct ClassWord(string Text, bool Dynamic, bool InExpression);

/// <summary>An element of the markup, with the elements around it.</summary>
internal sealed class MarkupElement(string name, int line, MarkupElement? parent)
{
    public string Name { get; } = name;

    public int Line { get; } = line;

    public MarkupElement? Parent { get; } = parent;

    // What is around an element is asked of every one, so each hands it down instead of being walked up.

    /// <summary>Whether a <c>label</c> is around it.</summary>
    public bool InLabel { get; } = parent is not null && (parent.InLabel || parent.Is("label"));

    /// <summary>Whether a <c>template</c> is around it.</summary>
    public bool InTemplate { get; } = parent is not null && (parent.InTemplate || parent.Is("template"));

    /// <summary>Whether an illustration of the library is around it.</summary>
    public bool InStateArt { get; } = parent is not null && (parent.InStateArt || parent.Words.Contains(new ClassWord("state-art", false, false)));

    /// <summary>Whether around it is a component, an element with classes the markup does not show, or one that a branch writes as text.</summary>
    public bool BelowUnknown { get; } = parent is not null && (parent.BelowUnknown || parent.IsComponent || parent.HasDynamicClasses || parent.Loose);

    /// <summary>The Razor block it stands in, one number each: what is in two of them may never be on the page together.</summary>
    public int Block { get; init; }

    /// <summary>Whether it is written as text for Razor, after <c>@:</c> or in a C# string, and so needs no end tag beside it.</summary>
    public bool Loose { get; init; }

    /// <summary>The attributes as written, by their name in lower case. One without a value is empty.</summary>
    public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The words of its class list, each once.</summary>
    public HashSet<ClassWord> Words { get; } = [];

    /// <summary>The classes it always has.</summary>
    public HashSet<string> Classes { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether it says something a screen reader would read: text, a Razor expression, or a
    /// picture with an <c>alt</c> — its own or an element's inside it.</summary>
    public bool HasContent { get; set; }

    /// <summary>Whether attributes may arrive that the markup does not show.</summary>
    public bool Open => _open ??= Attributes.Keys.Any(a => a.StartsWith("@attributes", StringComparison.OrdinalIgnoreCase));

    private bool? _open;

    /// <summary>A component: its name starts with a capital, or holds a dot.</summary>
    public bool IsComponent => char.IsUpper(Name[0]) || Name.Contains('.', StringComparison.Ordinal);

    /// <summary>Whether its class list has words the markup does not show.</summary>
    public bool HasDynamicClasses { get; private set; }

    public void Add(ClassWord word)
    {
        Words.Add(word);
        if (word.Dynamic || word.InExpression) HasDynamicClasses = true;
        else Classes.Add(word.Text);
    }

    /// <summary>The nearest class of a family on it or around it, by family, as <see cref="MarkupRules"/> found it.</summary>
    public Dictionary<string, string?> Nearest { get; } = new(StringComparer.Ordinal);

    public bool Is(string name) => Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    public string? this[string attribute] => Attributes.GetValueOrDefault(attribute);

    public IEnumerable<MarkupElement> Ancestors()
    {
        for (var at = Parent; at is not null; at = at.Parent) yield return at;
    }

    /// <summary>The start tag, short enough to find it by.</summary>
    public string Describe() => _described ??= Described();

    private string? _described;

    private string Described()
    {
        const int Shown = 6;
        const int Longest = 120;
        var shown = Words.Where(w => !w.Dynamic && !w.InExpression).Select(w => w.Text).Take(Shown + 1).ToList();
        if (shown.Count == 0) return $"<{Short(Name)}>";
        return $"<{Short(Name)} class=\"{Short(string.Join(' ', shown.Take(Shown)))}{(shown.Count > Shown ? " …" : "")}\">";

        static string Short(string text) => text.Length > Longest ? text[..Longest] + "…" : text;
    }
}

/// <summary>Something the reader could not make sense of, at a line.</summary>
/// <param name="Certain">Whether it is wrong wherever the markup goes, and not only in a Razor file.</param>
internal sealed record MarkupFault(string Rule, int Line, string Message, bool Certain = true);

/// <summary>Markup taken apart.</summary>
/// <param name="Elements">Every element, in the order it starts.</param>
/// <param name="Styles">The text of every <c>style</c> element.</param>
internal sealed record MarkupDocument(
    IReadOnlyList<MarkupElement> Elements, IReadOnlyList<(string Css, int Line)> Styles, IReadOnlyList<MarkupFault> Faults);
