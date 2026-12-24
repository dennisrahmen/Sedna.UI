using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;

namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>
/// Reads HTML and Razor markup into elements. Forgiving, as a browser is: a fragment without its
/// page, a tag closed in the other branch of an <c>@if</c> and an attribute without quotes are all
/// read, and only an attribute that never closes is reported.
/// </summary>
internal static class MarkupReader
{
    private static readonly Regex CodeBlock = new(@"@(?:code|functions)\s*\{", RegexOptions.Compiled);
    private static readonly Regex TagName = new(@"\G[A-Za-z][\w.:-]*", RegexOptions.Compiled);

    private static readonly FrozenSet<string> Void = "area base br col embed hr img input link meta source track wbr"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // Elements whose end tag may be left out: the next one of the group ends the last.
    private static readonly Dictionary<string, string[]> EndsBefore = new(StringComparer.OrdinalIgnoreCase)
    {
        ["li"] = ["li"], ["option"] = ["option"], ["dt"] = ["dt", "dd"], ["dd"] = ["dt", "dd"],
        ["tr"] = ["tr", "td", "th"], ["td"] = ["td", "th"], ["th"] = ["td", "th"],
    };

    // What an end tag left out never reaches past.
    private static readonly FrozenSet<string> Holds = "ul ol menu dl select optgroup datalist table thead tbody tfoot"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static MarkupDocument Read(string source)
    {
        var text = Blank(source);
        var elements = new List<MarkupElement>();
        var styles = new List<(string, int)>();
        var faults = new List<MarkupFault>();
        var open = new List<MarkupElement>();
        var line = 1;
        var counted = 0;

        int LineAt(int at)
        {
            for (; counted < at; counted++)
                if (text[counted] == '\n') line++;
            return line;
        }

        void Say()
        {
            for (var k = open.Count - 1; k >= 0 && !open[k].HasContent; k--) open[k].HasContent = true;
        }

        for (var i = 0; i < text.Length;)
        {
            if (text[i] == '@')
            {
                var end = RazorText.AfterExpression(text, i);
                // @if (…) and @foreach (…) say nothing themselves; @name does.
                if (!IsStatement(text, i, end)) Say();
                else if (end < text.Length && text[end] == ' ' && NextIs(text, end, '(', out var bracket))
                    end = Math.Max(end, RazorText.AfterBracket(text, bracket, 4096));
                i = Math.Max(end, i + 1);
                continue;
            }

            if (text[i] != '<')
            {
                if (char.IsLetterOrDigit(text[i])) Say();
                i++;
                continue;
            }

            if (i + 1 < text.Length && text[i + 1] == '/')
            {
                var closing = TagName.Match(text, i + 2);
                if (closing.Success)
                {
                    var at = open.FindLastIndex(e => string.Equals(e.Name, closing.Value, StringComparison.OrdinalIgnoreCase));
                    if (at >= 0) open.RemoveRange(at, open.Count - at);
                }

                var gt = text.IndexOf('>', i);
                i = gt < 0 ? text.Length : gt + 1;
                continue;
            }

            var tag = TagName.Match(text, i + 1);
            // List<Row> in C# is a type, not an element.
            var generic = i > 0 && char.IsUpper(text[Math.Min(i + 1, text.Length - 1)]) && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_');
            if (!tag.Success || generic || !EndsName(text, tag.Index + tag.Length))
            {
                i++;
                continue;
            }

            if (EndsBefore.TryGetValue(tag.Value, out var ends))
            {
                var last = open.FindLastIndex(e => Array.Exists(ends, n => n.Equals(e.Name, StringComparison.OrdinalIgnoreCase)) || Holds.Contains(e.Name));
                while (last >= 0 && !Holds.Contains(open[last].Name))
                {
                    open.RemoveRange(last, open.Count - last);
                    last = open.FindLastIndex(e => Array.Exists(ends, n => n.Equals(e.Name, StringComparison.OrdinalIgnoreCase)) || Holds.Contains(e.Name));
                }
            }

            var element = new MarkupElement(tag.Value, LineAt(i), open.Count > 0 ? open[^1] : null);
            elements.Add(element);
            i = Attributes(text, tag.Index + tag.Length, element, faults, LineAt, out var selfClosed);
            if (element.Attributes.TryGetValue("class", out var classes)) Words(classes, element);
            if (element["alt"] is { Length: > 0 } || (element["aria-label"] is { Length: > 0 } && open.Count > 0)) Say();
            // What a component draws is not in the markup, and neither is what a select shows of its choice.
            if (element.IsComponent || element.Name.Equals("selectedcontent", StringComparison.OrdinalIgnoreCase)) Say();

            if (Void.Contains(element.Name) || selfClosed) continue;

            if (element.Name.Equals("style", StringComparison.OrdinalIgnoreCase) || element.Name.Equals("script", StringComparison.OrdinalIgnoreCase))
            {
                var end = text.IndexOf("</" + element.Name, i, StringComparison.OrdinalIgnoreCase);
                if (end < 0) end = text.Length;
                if (element.Name.Equals("style", StringComparison.OrdinalIgnoreCase)) styles.Add((text[i..end], element.Line));
                i = end;
                continue;
            }

            open.Add(element);
        }

        return new MarkupDocument(elements, styles, faults);
    }

    private static readonly FrozenSet<string> Statements =
        "if else for foreach while switch using lock try catch finally do section page inject layout inherits implements attribute namespace rendermode typeparam model preservewhitespace"
        .Split(' ').ToFrozenSet(StringComparer.Ordinal);

    private static bool IsStatement(string text, int at, int end)
    {
        var word = at + 1;
        while (word < end && char.IsLetter(text[word])) word++;
        return word == at + 1 ? at + 1 < text.Length && text[at + 1] == '{' : Statements.Contains(text[(at + 1)..word]);
    }

    private static bool NextIs(string text, int at, char what, out int found)
    {
        for (found = at; found < text.Length && char.IsWhiteSpace(text[found]); found++) { }
        return found < text.Length && text[found] == what;
    }

    private static bool EndsName(string text, int at) => at < text.Length && (char.IsWhiteSpace(text[at]) || text[at] is '>' or '/');

    /// <summary>The same text with its comments and its <c>@code</c> replaced by spaces, so nothing in
    /// them is read and every line keeps its number.</summary>
    private static string Blank(string source)
    {
        var text = new StringBuilder(source);

        void Out(int from, int to)
        {
            for (var i = from; i < to; i++)
                if (text[i] is not ('\n' or '\r')) text[i] = ' ';
        }

        void Between(string start, string end)
        {
            for (var at = source.IndexOf(start, StringComparison.Ordinal); at >= 0; at = source.IndexOf(start, at, StringComparison.Ordinal))
            {
                var close = source.IndexOf(end, at + start.Length, StringComparison.Ordinal);
                var after = close < 0 ? source.Length : close + end.Length;
                Out(at, after);
                at = after;
                if (at >= source.Length) return;
            }
        }

        Between("<!--", "-->");
        Between("@*", "*@");

        var blanked = text.ToString();
        foreach (var block in CodeBlock.Matches(blanked).Cast<Match>())
        {
            var end = RazorText.AfterBracket(blanked, block.Index + block.Length - 1, blanked.Length);
            Out(block.Index, end < 0 ? source.Length : end);
        }

        return text.ToString();
    }

    private static int Attributes(
        string text, int i, MarkupElement element, List<MarkupFault> faults, Func<int, int> lineAt, out bool selfClosed)
    {
        selfClosed = false;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            if (text[i] == '>') return i + 1;
            if (text[i] == '/')
            {
                selfClosed = i + 1 < text.Length && text[i + 1] == '>';
                i++;
                continue;
            }

            // A tag that starts inside this one: the last was never closed.
            if (text[i] == '<') return i;

            var start = i;
            // @(condition ? "disabled" : null) writes an attribute of its own.
            if (text[i] == '@' && i + 1 < text.Length && text[i + 1] is '(' or '{')
            {
                i = Math.Max(i + 1, RazorText.AfterExpression(text, i));
                element.Attributes["@attributes"] = string.Empty;
                continue;
            }

            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('=' or '>' or '/' or '<')) i++;
            if (i == start)
            {
                i++;
                continue;
            }

            var name = text[start..i];
            var next = i;
            while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
            if (next >= text.Length || text[next] != '=')
            {
                element.Attributes.TryAdd(name, string.Empty);
                continue;
            }

            i = next + 1;
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            if (i >= text.Length) break;

            var from = i;
            string value;
            if (text[i] is '"' or '\'')
            {
                var quote = text[i];
                var isClass = name.Equals("class", StringComparison.OrdinalIgnoreCase);
                from = ++i;
                while (i < text.Length && text[i] != quote && !(isClass && text[i] is '<' or '>'))
                    i = text[i] == '@' ? Math.Max(i + 1, RazorText.AfterExpression(text, i)) : i + 1;
                i = Math.Min(i, text.Length);
                value = text[from..i];
                if (i >= text.Length || text[i] != quote)
                    faults.Add(new MarkupFault("unclosed-attribute", lineAt(start), $"The {name} attribute of <{element.Name}> has no closing quote."));
                else
                    i++;
            }
            else
            {
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '>')
                    i = text[i] == '@' ? Math.Max(i + 1, RazorText.AfterExpression(text, i)) : i + 1;
                i = Math.Min(i, text.Length);
                value = text[from..i];
            }

            element.Attributes.TryAdd(name, value);
        }

        return i;
    }

    /// <summary>The words of a class list: names, expressions, and the names inside an expression.</summary>
    private static void Words(string value, MarkupElement element)
    {
        var start = 0;
        for (var i = 0; i <= value.Length;)
        {
            if (i < value.Length && !char.IsWhiteSpace(value[i]))
            {
                i = value[i] == '@' ? Math.Min(value.Length, Math.Max(i + 1, RazorText.AfterExpression(value, i))) : i + 1;
                continue;
            }

            if (i > start)
            {
                var word = value[start..i];
                var isExpression = word.AsSpan().ContainsAny('@', '{', '(');
                element.Words.Add(new ClassWord(word, isExpression, false));
                if (!isExpression)
                    element.Classes.Add(word);
                else if (word[0] == '@')
                    foreach (var name in Names(word)) element.Words.Add(name);
            }

            start = ++i;
        }
    }

    /// <summary>The class names an expression may write: its string literals, but not one it only compares.</summary>
    private static IEnumerable<ClassWord> Names(string expression)
    {
        foreach (var (before, value, after) in RazorText.Literals(expression))
        {
            var lead = before.TrimEnd();
            if (lead.EndsWith("==", StringComparison.Ordinal) || lead.EndsWith("!=", StringComparison.Ordinal)
                || lead.EndsWith('[') || lead.EndsWith(" is", StringComparison.Ordinal) || lead.EndsWith(" or", StringComparison.Ordinal)
                || after.TrimStart() is var tail && (tail.StartsWith("==", StringComparison.Ordinal)
                    || tail.StartsWith("!=", StringComparison.Ordinal) || tail.StartsWith("=>", StringComparison.Ordinal)))
                continue;
            foreach (var name in value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                yield return new ClassWord(name, name.Contains('{', StringComparison.Ordinal), true);
        }
    }
}
