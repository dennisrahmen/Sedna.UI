using System.Collections.Frozen;
using System.Text.RegularExpressions;
using ModelContextProtocol;

namespace Sedna.UI.Catalogue.Mcp.Markup;

/// <summary>
/// Reads HTML and Razor markup into elements. Forgiving, as a browser is: a fragment without its
/// page and an attribute without quotes are read. An attribute, an element or an end tag that has no
/// other half is reported.
/// </summary>
internal static class MarkupReader
{
    private static readonly Regex CodeBlock = new(@"@(?:code|functions)\s*\{", RegexOptions.Compiled);
    private static readonly Regex TagName = new(@"\G[A-Za-z][\w.:-]*", RegexOptions.Compiled);

    private static readonly FrozenSet<string> Void = "area base br col embed hr img input link meta source track wbr"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // How deep elements may stand in one another. A page holds a few dozen.
    private const int MaxDepth = 200;

    // HTML lets the end tag of these be left out. Razor does not.
    private static readonly FrozenSet<string> OptionalEnd =
        "li p option optgroup dt dd tr td th thead tbody tfoot colgroup caption rt rp html head body"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // C# types that stand in angle brackets with a small letter: List<string>.
    private static readonly FrozenSet<string> CsharpTypes =
        "string int bool long double decimal float byte char object short uint ulong ushort sbyte nint dynamic"
        .Split(' ').ToFrozenSet(StringComparer.Ordinal);

    // Elements whose end tag may be left out: the next one of the group ends the last.
    private static readonly Dictionary<string, string[]> EndsBefore = new(StringComparer.OrdinalIgnoreCase)
    {
        ["li"] = ["li"], ["option"] = ["option"], ["dt"] = ["dt", "dd"], ["dd"] = ["dt", "dd"],
        ["tr"] = ["tr", "td", "th"], ["td"] = ["td", "th"], ["th"] = ["td", "th"],
    };

    // What an end tag left out never reaches past.
    private static readonly FrozenSet<string> Holds = "ul ol menu dl select optgroup datalist table thead tbody tfoot"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static MarkupDocument Read(string source) => Read(source, new MarkupWork(source.Length));

    /// <summary>Reads markup and counts the work it takes. Markup that would take more than its length allows,
    /// or stands too deep in itself, is refused in words.</summary>
    public static MarkupDocument Read(string source, MarkupWork work)
    {
        var text = Blank(source, work);
        var elements = new List<MarkupElement>();
        var styles = new List<(string, int)>();
        var faults = new List<MarkupFault>();
        var open = new List<MarkupElement>();
        var line = 1;
        var counted = 0;
        // The line in hand: whether it is Razor's text line or a comment, and whether a string is open in it.
        var lineBegins = true;
        var asText = false;
        var quoted = false;
        // The Razor blocks around, each with a number of its own.
        var blocks = new Stack<int>([0]);
        var lastBlock = 0;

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

        void Leave(int from)
        {
            for (var k = from; k < open.Count; k++)
            {
                var left = open[k];
                if (left.Loose) continue;
                faults.Add(OptionalEnd.Contains(left.Name)
                    ? new MarkupFault("unclosed-element", left.Line, $"{left.Describe()} has no end tag. HTML allows it, and Razor does not compile it.", Certain: false)
                    : new MarkupFault("unclosed-element", left.Line, $"{left.Describe()} is never closed: write </{left.Name}>."));
            }
        }

        // The innermost open element an end tag closes. Text and markup close their own kind first.
        int Opened(string name, bool loose)
        {
            work.Spend(open.Count);
            var at = open.FindLastIndex(e => e.Loose == loose && e.Is(name));
            return at >= 0 ? at : open.FindLastIndex(e => e.Is(name));
        }

        // After a tag that runs over lines, a new one is in hand.
        void Past(int from, int to)
        {
            if (!text.AsSpan(from, to - from).Contains('\n')) return;
            asText = quoted = false;
        }

        for (var i = 0; i < text.Length;)
        {
            work.Spend(1);
            var c = text[i];
            if (c == '\n')
            {
                lineBegins = true;
                asText = quoted = false;
                i++;
                continue;
            }

            if (lineBegins && !char.IsWhiteSpace(c))
            {
                lineBegins = false;
                asText = i + 1 < text.Length && ((c == '@' && text[i + 1] == ':') || (c == '/' && text[i + 1] == '/'));
            }

            if (c == '@')
            {
                var end = RazorText.AfterExpression(text, i, work);
                // @if (…) and @foreach (…) say nothing themselves; @name does.
                if (!IsStatement(text, i, end)) Say();
                else if (end < text.Length && text[end] == ' ' && NextIs(text, end, '(', out var bracket))
                    end = Math.Max(end, RazorText.AfterBracket(text, bracket, 4096, work));
                i = Math.Max(end, i + 1);
                continue;
            }

            if (c != '<')
            {
                if (char.IsLetterOrDigit(c)) Say();
                if (c == '"' && (i == 0 || text[i - 1] != '\\')) quoted = !quoted;
                else if (c == '{' && !quoted) blocks.Push(++lastBlock);
                else if (c == '}' && !quoted && blocks.Count > 1) blocks.Pop();
                // One case of a switch is on the page at a time.
                else if (blocks.Count > 1 && c is 'c' or 'd' && (i == 0 || !char.IsLetterOrDigit(text[i - 1]))
                    && (string.CompareOrdinal(text, i, "case ", 0, 5) == 0 || string.CompareOrdinal(text, i, "default:", 0, 8) == 0))
                {
                    if (blocks.Count > 1) blocks.Pop();
                    blocks.Push(++lastBlock);
                }
                i++;
                continue;
            }

            var start = i;
            if (i + 1 < text.Length && text[i + 1] == '/')
            {
                var closing = TagName.Match(text, i + 2);
                if (closing.Success)
                {
                    var at = Opened(closing.Value, asText || quoted);
                    if (at >= 0)
                    {
                        Leave(at + 1);
                        open.RemoveRange(at, open.Count - at);
                    }
                    else if (!asText && !quoted)
                    {
                        faults.Add(new MarkupFault("no-start-tag", LineAt(i), IsVoid(closing.Value)
                            ? $"</{closing.Value}> closes nothing: <{closing.Value}> takes no end tag."
                            : $"</{closing.Value}> closes nothing: no <{closing.Value}> is open here."));
                    }
                }

                var gt = text.IndexOf('>', i);
                i = gt < 0 ? text.Length : gt + 1;
                Past(start, i);
                continue;
            }

            var tag = TagName.Match(text, i + 1);
            // List<Row> in C# is a type, not an element.
            var generic = i > 0 && (char.IsLetterOrDigit(text[i - 1]) || text[i - 1] == '_')
                && (char.IsUpper(text[Math.Min(i + 1, text.Length - 1)]) || CsharpTypes.Contains(tag.Value));
            if (!tag.Success || generic || !EndsName(text, tag.Index + tag.Length))
            {
                i++;
                continue;
            }

            if (EndsBefore.TryGetValue(tag.Value, out var ends) && !IsCased(tag.Value))
            {
                bool Stops(MarkupElement e) => Holds.Contains(e.Name) || e.IsComponent;
                for (;;)
                {
                    work.Spend(open.Count);
                    var last = open.FindLastIndex(e => Stops(e) || Array.Exists(ends, e.Is));
                    if (last < 0 || Stops(open[last])) break;
                    Leave(last);
                    open.RemoveRange(last, open.Count - last);
                }
            }

            // The next paragraph ends the last.
            if (tag.Value is "p" or "P" && open.Count > 0 && open[^1].Is("p"))
            {
                Leave(open.Count - 1);
                open.RemoveAt(open.Count - 1);
            }

            var element = new MarkupElement(tag.Value, LineAt(i), open.Count > 0 ? open[^1] : null) { Block = blocks.Peek(), Loose = asText || quoted };
            elements.Add(element);
            i = Attributes(text, tag.Index + tag.Length, element, faults, LineAt, work, out var selfClosed);
            if (element.Attributes.TryGetValue("class", out var classes)) Words(classes, element, work);
            if (element["alt"] is { Length: > 0 } || (element["aria-label"] is { Length: > 0 } && open.Count > 0)) Say();
            // What a component draws is not in the markup, and neither is what a select shows of its choice.
            if (element.IsComponent || element.Is("selectedcontent")) Say();
            Past(start, i);

            if (IsVoid(element.Name) || selfClosed) continue;

            if (element.Is("style") || element.Is("script"))
            {
                var end = text.IndexOf("</" + element.Name, i, StringComparison.OrdinalIgnoreCase);
                if (end < 0) end = text.Length;
                if (element.Is("style")) styles.Add((text[i..end], element.Line));
                i = end;
            }
            else if (open.Count >= MaxDepth)
            {
                throw new McpException(
                    $"{element.Describe()} on line {element.Line} stands inside {MaxDepth} other elements, so an element is most likely never closed. "
                    + "Nothing was checked. Close it, or check one component at a time.");
            }

            open.Add(element);
        }

        Leave(0);
        return new MarkupDocument(elements, styles, faults);
    }

    // <Col> is a component; <col> and <COL> are the element.
    private static bool IsCased(string name) => char.IsUpper(name[0]) && name.AsSpan(1).ContainsAnyInRange('a', 'z');

    private static bool IsVoid(string name) => Void.Contains(name) && !IsCased(name);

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
    private static string Blank(string source, MarkupWork work)
    {
        var text = source.ToCharArray();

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

        var blanked = new string(text);
        for (var block = CodeBlock.Match(blanked); block.Success;)
        {
            var end = RazorText.AfterBracket(blanked, block.Index + block.Length - 1, blanked.Length, work);
            Out(block.Index, end < 0 ? source.Length : end);
            if (end < 0) break;
            block = CodeBlock.Match(blanked, end);
        }

        return new string(text);
    }

    private static int Attributes(
        string text, int i, MarkupElement element, List<MarkupFault> faults, Func<int, int> lineAt, MarkupWork work, out bool selfClosed)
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
                i = Math.Max(i + 1, RazorText.AfterExpression(text, i, work));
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
                    i = text[i] == '@' ? Math.Max(i + 1, RazorText.AfterExpression(text, i, work)) : i + 1;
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
                    i = text[i] == '@' ? Math.Max(i + 1, RazorText.AfterExpression(text, i, work)) : i + 1;
                i = Math.Min(i, text.Length);
                value = text[from..i];
            }

            element.Attributes.TryAdd(name, value);
        }

        return i;
    }

    /// <summary>The words of a class list: names, expressions, and the names inside an expression.</summary>
    private static void Words(string value, MarkupElement element, MarkupWork work)
    {
        var start = 0;
        for (var i = 0; i <= value.Length;)
        {
            if (i < value.Length && !char.IsWhiteSpace(value[i]))
            {
                i = value[i] == '@' ? Math.Min(value.Length, Math.Max(i + 1, RazorText.AfterExpression(value, i, work))) : i + 1;
                continue;
            }

            if (i > start)
            {
                var word = value[start..i];
                var isExpression = word.AsSpan().ContainsAny('@', '{', '(');
                element.Add(new ClassWord(word, isExpression, false));
                if (word[0] == '@')
                    foreach (var name in Names(word)) element.Add(name);
            }

            start = ++i;
        }
    }

    /// <summary>The class names an expression may write: its string literals, but not one it only compares.</summary>
    private static IEnumerable<ClassWord> Names(string expression)
    {
        foreach (var (value, before, after) in RazorText.Literals(expression))
        {
            if (IsCompared(expression.AsSpan()[before].TrimEnd(), expression.AsSpan()[after].TrimStart())) continue;
            foreach (var name in value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                yield return new ClassWord(name, name.Contains('{', StringComparison.Ordinal), true);
        }
    }

    private static bool IsCompared(ReadOnlySpan<char> before, ReadOnlySpan<char> after) =>
        before.EndsWith("==") || before.EndsWith("!=") || before.EndsWith("[") || before.EndsWith(" is") || before.EndsWith(" or")
        || after.StartsWith("==") || after.StartsWith("!=") || after.StartsWith("=>");
}
