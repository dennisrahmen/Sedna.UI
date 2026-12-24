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

    /// <summary>The attributes as written, by their name in lower case. One without a value is empty.</summary>
    public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<ClassWord> Words { get; } = [];

    /// <summary>The classes it always has.</summary>
    public HashSet<string> Classes { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether it says something a screen reader would read: text, a Razor expression, or a
    /// picture with an <c>alt</c> — its own or an element's inside it.</summary>
    public bool HasContent { get; set; }

    /// <summary>Whether attributes may arrive that the markup does not show.</summary>
    public bool Open => Attributes.Keys.Any(a => a.StartsWith("@attributes", StringComparison.OrdinalIgnoreCase));

    /// <summary>A component: its name starts with a capital, or holds a dot.</summary>
    public bool IsComponent => char.IsUpper(Name[0]) || Name.Contains('.', StringComparison.Ordinal);

    /// <summary>Whether its class list has words the markup does not show.</summary>
    public bool HasDynamicClasses => Words.Exists(w => w.Dynamic || w.InExpression);

    public string? this[string attribute] => Attributes.GetValueOrDefault(attribute);

    public IEnumerable<MarkupElement> Ancestors()
    {
        for (var at = Parent; at is not null; at = at.Parent) yield return at;
    }

    /// <summary>The start tag, short enough to find it by.</summary>
    public string Describe()
    {
        var shown = Words.Where(w => !w.Dynamic && !w.InExpression).Select(w => w.Text).ToList();
        return shown.Count == 0 ? $"<{Name}>" : $"<{Name} class=\"{string.Join(' ', shown.Take(6))}{(shown.Count > 6 ? " …" : "")}\">";
    }
}

/// <summary>Something the reader could not make sense of, at a line.</summary>
internal sealed record MarkupFault(string Rule, int Line, string Message);

/// <summary>Markup taken apart.</summary>
/// <param name="Elements">Every element, in the order it starts.</param>
/// <param name="Styles">The text of every <c>style</c> element.</param>
internal sealed record MarkupDocument(
    IReadOnlyList<MarkupElement> Elements, IReadOnlyList<(string Css, int Line)> Styles, IReadOnlyList<MarkupFault> Faults);
