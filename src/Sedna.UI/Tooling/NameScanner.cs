#pragma warning disable CA1307 // netstandard2.0, which the class check is built for, has no overload that takes a StringComparison.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sedna.UI.Tooling;

/// <summary>What a place is.</summary>
internal enum NameState
{
    /// <summary>A use of the name.</summary>
    Use,

    /// <summary>A string that may be a class.</summary>
    Maybe,

    /// <summary>A class completed at run time.</summary>
    Built,

    /// <summary>The name in an id, an address or text, which only the script's report lists.</summary>
    Text,
}

/// <summary>One place an old name is written.</summary>
/// <param name="start">The first character, counted from the start of the file.</param>
/// <param name="kind">The kind of name.</param>
/// <param name="written">The name as the file has it: for a class completed at run time, its beginning.</param>
/// <param name="state">What the place is.</param>
/// <param name="name">The old name and what became of it.</param>
/// <param name="most">For a class completed at run time: whether most classes that begin so are old.</param>
internal sealed class NameFinding(int start, string kind, string written, NameState state, RenamedName name, bool most)
{
    public int Start { get; } = start;
    public string Kind { get; } = kind;
    public string Written { get; } = written;
    public NameState State { get; } = state;
    public RenamedName Name { get; } = name;
    public bool Most { get; } = most;

    /// <summary>What to tell the reader about this place.</summary>
    public string Says => State switch
    {
        NameState.Maybe => "'" + Written + "' may be a class. " + Name.Describe(),
        NameState.Built => "'" + Written + "' is completed at run time. " + Name.Describe() + " Check by hand what it can become.",
        _ => Name.Describe(),
    };
}

/// <summary>
/// Reads an app's markup, stylesheets, C# and scripts for the places an old name is written, and
/// tells a class from an id, an address or a sentence that holds the same letters.
/// </summary>
/// <remarks>
/// <c>build/rename-classes.py</c> holds the same scanner in Python, function for function: the app
/// that converts its files with the script and the app whose build checks them get one answer. The
/// fixture app under <c>src/Sedna.UI.Tests/Packaging/RenameFixture/</c> holds the two to it.
/// </remarks>
internal sealed class NameScanner
{
    public static readonly string[] Markup = [".razor", ".cshtml", ".html", ".htm"];
    public static readonly string[] Styles = [".css", ".scss", ".less"];
    public static readonly string[] Code = [".cs", ".js", ".mjs", ".ts"];

    /// <summary>Stands in a string or an attribute for what an expression puts there.</summary>
    private const char Hole = '\x01';

    // Every pattern that is tried at one place begins with ^ and is matched against the stretch from there.
    private static readonly Regex Ident = new(@"[\w-]+");
    private static readonly Regex Word = new(@"\S+");
    private static readonly Regex Plain = new(@"^-?[A-Za-z_][\w-]*$");
    private static readonly Regex TagName = new(@"^[A-Za-z][\w:.-]*");
    private static readonly Regex MarkupInString = new("<[A-Za-z]");
    private static readonly Regex AttributeName = new("""^[^\s=>"'/]+""");
    private static readonly Regex Unquoted = new(@"^[^\s>]+");
    private static readonly Regex Control = new(@"^(?:if|for|foreach|while|switch|using|lock|try|do)\b");
    private static readonly Regex Continued = new(@"^\s*(?:else\s+if|else|catch|finally|while)\b");
    private static readonly Regex CodeBlock = new(@"^(?:code|functions)\s*(?=\{)");
    private static readonly HashSet<string> Void = new(StringComparer.Ordinal)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };
    private static readonly Regex Char = new(@"^'(?:\\[^\n']+|\\'|[^'\\\n])'");
    private static readonly Regex StringPrefix = new("^[$@]+\"");
    private static readonly Regex RegexLiteral = new(@"^/(?![*/])(?:\\.|\[(?:\\.|[^\]\\\n])*\]|[^/\\\n\[])+/[a-z]*");
    private static readonly Regex CodeIdent = new(@"^[A-Za-z_$][\w$]*");
    private static readonly Regex Selector = new("""^\s*[.\[][\w\s.#>+~,:()\[\]="'*^$|\\\x01-]+$""");
    private static readonly Regex ScriptPath = new(@"^sednaUi(?:\.[\w$]+)+");
    private static readonly Regex DataSet = new(@"^\.([A-Za-z]\w*)");
    private static readonly Regex Bracket = new(
        """^\[\s*([\w-]+)\s*(?:([~|^$*]?=)\s*(?:\\?"([^"\]\\]*)\\?"|\\?'([^'\]\\]*)\\?'|([\w-]+))\s*)?[iIsS]?\s*\]""");
    private static readonly Regex Before = new(@"(?:[\w-]*(?:\.[\w-]+|\[[^\]\n]*\]|::?[\w-]+)*)$");
    private static readonly Regex After = new(@"^(?:\.[\w-]+|\[[^\]\n]*\]|::?[\w-]+)*");
    private static readonly Regex ClassInCompound = new(@"\.([\w-]+)");

    // What a string is, by the name it is assigned to or the call it is handed to.
    private static readonly Regex ClassName = new("(?:class|classes|classname|classnames|classlist|css)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex OtherName = new(
        "(?:id|ids|name|names|key|route|url|uri|href|path|src|slug|anchor|fragment|file|title|text|label|message|ref|for|page)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Keyed = new(@"^\s*(?:\]\s*=|,|:)[^,;]*$");
    private static readonly Regex ElseArm = new(@"^\s*:\s*$");
    private static readonly Regex ClassListCall = new(@"class(?:list|names)\s*\??\.\s*\w+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex AttributeCall = new("(?:^attr|[aA]ttribute(?:Async|NS)?)$");
    private static readonly Regex SelectorCall = new(
        @"(?:^[qQ]uerySelector(?:All)?|^[cC]losest|^[mM]atches|^is|^[fF]ind(?:All)?|^filter|^not|^\$|^jQuery|^[lL]ocator)$");
    private static readonly Regex ClassCall = new("^(?:add|remove|has|toggle|set)class", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex OtherCall = new(
        @"(?:(?:ById|Async|Section)|^(?:Navigate|NavigateTo|Map\w*|Log\w*|Write\w*|Get\w*|Set\w*|nameof|Equals"
        + "|[sS]tartsWith|[eE]ndsWith|[cC]ontains|[iI]ncludes|[iI]ndexOf|getItem|setItem|ContainsKey|TryGetValue))$");
    private static readonly Regex PassingCall = new(
        "^(?:|if|while|return|switch|foreach|for|await|typeof|and|or|not|when|in|[jJ]oin|[cC]oncat|Format|Trim)$");
    private static readonly Regex Assigned = new(@"([\w$]+)\s*(?:\?\?|\|\||&&|\+)?$");
    private static readonly Regex ComparedBefore = new(@"(?:[=!]=|\b(?:case|is|not|or))$");
    private static readonly Regex ComparedAfter = new("^(?:[=!]=|=>)");
    private static readonly Regex Switch = new(@"\bswitch$");
    private static readonly Regex LastName = new(@"[.\s?]+");

    private readonly string _text;
    private readonly RenamedNames _names;
    private readonly Dictionary<(int Start, string Kind), NameFinding> _found = [];
    private int _shift;

    private NameScanner(string text, RenamedNames names) => (_text, _names) = (text, names);

    /// <summary>Every place in a file, in order. The path says what the file is.</summary>
    public static IReadOnlyList<NameFinding> Scan(string text, string path, RenamedNames names)
    {
        if (!names.Wanted(text)) return [];
        var scanner = new NameScanner(text, names);
        if (Is(path, Markup)) scanner.ReadMarkup(text, 0, text.Length, Is(path, [".razor", ".cshtml"]));
        else if (Is(path, Styles)) scanner.ReadStyles(text, 0, text.Length, !Is(path, [".css"]));
        else scanner.ReadCode(text, 0, text.Length, Is(path, [".cs"]), false);
        return [.. scanner._found.Values.OrderBy(f => f.Start).ThenBy(f => f.Kind, StringComparer.Ordinal)];
    }

    private static bool Is(string path, string[] endings) => endings.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>The first answer for a place stands: the outer reading knows more than the inner one.</summary>
    private void Add(int start, string kind, NameState state, RenamedName name, string? written = null, bool most = false)
    {
        start += _shift;
        if (!_found.ContainsKey((start, kind))) _found.Add((start, kind), new NameFinding(start, kind, written ?? name.Old, state, name, most));
    }

    /// <summary>Runs a scan over a stretch of the text whose holes are blanked, at its own place.</summary>
    private void Inside(int offset, Action scan)
    {
        _shift += offset;
        try
        {
            scan();
        }
        finally
        {
            _shift -= offset;
        }
    }

    // ── A list of classes ──

    /// <summary>Every old class among the words of a list; a word that touches a hole is built.</summary>
    private void ReadClassList(string t, NameState state, bool joinedBefore = false, bool joinedAfter = false)
    {
        var words = Word.Matches(t).Cast<Match>().ToList();
        var whole = new HashSet<string>(words.Select(w => w.Value).Where(w => w.IndexOf(Hole) < 0), StringComparer.Ordinal);
        foreach (var word in words)
        {
            var hole = word.Value.IndexOf(Hole);
            if (joinedBefore && word.Index == 0) continue;
            if (joinedAfter && word.Index + word.Length == t.Length) Built(word.Index, word.Value);
            else if (hole >= 0) Built(word.Index, word.Value.Substring(0, hole));
            else if (_names.OldClass(word.Value, whole) is { } name) Add(word.Index, "class", state, name);
        }
    }

    private void Built(int at, string prefix)
    {
        var (old, most) = _names.Starting(prefix);
        if (old.Count > 0) Add(at, "class", NameState.Built, _names.Of("class", old[0])!, prefix, most);
    }

    /// <summary>Old names in prose, an id or an address: named in the script's report, never changed.</summary>
    private void ReadText(string t, int a, int b)
    {
        for (var m = Ident.Match(t, a, b - a); m.Success; m = m.NextMatch())
        {
            if (m.Value.IndexOf('-') < 0) continue; // an ordinary word of the language
            foreach (var kind in new[] { "class", "token" })
                if (_names.Of(kind, m.Value) is { } name)
                    Add(m.Index, kind, NameState.Text, name);
        }
    }

    // ── Styles ──

    private void ReadStyles(string t, int a, int b, bool nested)
    {
        var i = a;
        while (i < b)
        {
            var c = t[i];
            if (Has(t, "/*", i, b))
            {
                i = Past(t, "*/", i + 2, b);
            }
            else if (nested && Has(t, "//", i, b))
            {
                i = Past(t, "\n", i, b);
            }
            else if (c is '"' or '\'')
            {
                i = PastQuote(t, i, b);
            }
            else if (c == '[')
            {
                var m = At(Bracket, t, i, b);
                if (m.Success) ReadBracket(t, a, b, m);
                i = m.Success ? m.Index + m.Length : i + 1;
            }
            else if (c == '.')
            {
                var end = PastIdent(t, i + 1, b);
                if (end == i + 1 || char.IsDigit(t[i + 1]))
                {
                    i++;
                    continue;
                }
                ReadSelector(t, a, b, i, end);
                i = end;
            }
            else
            {
                var end = PastIdent(t, i, b);
                if (end == i)
                {
                    i++;
                    continue;
                }
                var word = t.Substring(i, end - i);
                if (_names.Of("token", word) is { } name) Add(i, "token", NameState.Use, name);
                i = end;
                if (word.Equals("url", StringComparison.OrdinalIgnoreCase) && Has(t, "(", i, b)) i = Past(t, ")", i, b);
            }
        }
    }

    private void ReadSelector(string t, int a, int b, int dot, int end)
    {
        var word = t.Substring(dot + 1, end - dot - 1);
        if (Has(t, "#{", end, b) || Has(t, "@{", end, b) || (end < b && t[end] == Hole))
        {
            Built(dot + 1, word);
            return;
        }
        var beside = new HashSet<string>(ClassesOf(CompoundAround(t, a, b, dot, end)), StringComparer.Ordinal);
        if (_names.OldClass(word, beside) is { } name) Add(dot + 1, "class", NameState.Use, name);
    }

    private void ReadBracket(string t, int a, int b, Match m)
    {
        var attribute = m.Groups[1].Value;
        var written = new[] { 3, 4, 5 }.Select(g => m.Groups[g]).FirstOrDefault(g => g.Success);
        if (attribute == "class")
        {
            var word = (written?.Value ?? "").Trim();
            var at = (written?.Index ?? m.Index) + (written?.Value ?? "").IndexOf(word, StringComparison.Ordinal);
            var kind = m.Groups[2].Value;
            if (_names.Of("class", word) is { } name) Add(at, "class", kind == "~=" ? NameState.Use : NameState.Maybe, name);
            else if (kind is "*=" or "^=") Built(at, word);
            return;
        }
        if (!_names.Attributes.TryGetValue(attribute, out var changes)) return;
        foreach (var (value, name) in changes)
        {
            if (name.On.Count > 0 && !name.On.Overlaps(ClassesOf(CompoundAround(t, a, b, m.Index, m.Index + m.Length)))) continue;
            if (value is null || value == written?.Value) Add(m.Groups[1].Index, "attribute", NameState.Use, name);
        }
    }

    // ── Markup ──

    /// <summary>The text and the tags of a stretch. With <paramref name="element"/>, one element alone; answers where it ends.</summary>
    private int ReadMarkup(string t, int a, int b, bool razor, bool element = false, string? escape = null)
    {
        var depth = 0;
        var i = a;
        while (i < b)
        {
            if (Has(t, "<!--", i, b))
            {
                i = Past(t, "-->", i, b);
            }
            else if (razor && Has(t, "@*", i, b))
            {
                i = Past(t, "*@", i, b);
            }
            else if (Has(t, "</", i, b))
            {
                i = Past(t, ">", i, b);
                depth--;
                if (element && depth <= 0) return i;
            }
            else if (t[i] == '<' && At(TagName, t, i + 1, b).Success)
            {
                (var tag, i, var closed) = ReadTag(t, i, b, razor, escape);
                var lower = tag.ToLowerInvariant();
                if (lower is "style" or "script" && !closed)
                {
                    var end = t.IndexOf("</" + lower, i, b - i, StringComparison.OrdinalIgnoreCase);
                    if (end < 0) end = b;
                    if (lower == "style") ReadStyles(t, i, end, false);
                    else ReadCode(t, i, end, false, false);
                    i = end;
                }
                if (!closed && !Void.Contains(tag)) depth++;
                else if (element && depth == 0) return i;
            }
            else if (razor && t[i] == '@')
            {
                i = ReadTransition(t, i, b);
            }
            else
            {
                var end = PastIdent(t, i, b);
                if (end > i) ReadText(t, i, end);
                i = end > i ? end : i + 1;
            }
        }
        return b;
    }

    /// <summary>Past what an @ in the text of a page starts: a block, an expression, or nothing.</summary>
    private int ReadTransition(string t, int i, int b)
    {
        var n = i + 1;
        if (i > 0 && (char.IsLetterOrDigit(t[i - 1]) || t[i - 1] is '_' or '-')) return n;
        if (Has(t, "@", n, b)) return n + 1;
        if (Has(t, "{", n, b)) return ReadCode(t, n + 1, b, true, true, '}');
        var block = At(CodeBlock, t, n, b);
        if (block.Success) return ReadCode(t, block.Index + block.Length + 1, b, true, true, '}');
        var control = At(Control, t, n, b);
        if (!control.Success) return ReadExpression(t, i, b, false, false);
        var at = control.Index + control.Length;
        while (true)
        {
            at = PastSpace(t, at, b);
            if (Has(t, "(", at, b)) at = PastSpace(t, ReadCode(t, at + 1, b, true, true, ')'), b);
            if (!Has(t, "{", at, b)) return at;
            at = ReadCode(t, at + 1, b, true, true, '}');
            var more = At(Continued, t, at, b);
            if (!more.Success) return at;
            at = more.Index + more.Length;
        }
    }

    /// <summary>Past "@(...)" or "@name.Member(...)[...]", reading what is inside its brackets.</summary>
    private int ReadExpression(string t, int i, int b, bool inClass, bool inUse)
    {
        var start = i + 1;
        if (Has(t, "(", start, b)) return ReadCode(t, start + 1, b, true, true, ')', inClass, "", inUse);
        i = start;
        while (i < b)
        {
            if (t[i] is '(' or '[' && i > start)
                i = ReadCode(t, i + 1, b, true, true, t[i] == '(' ? ')' : ']', inClass, t[i] == '(' ? t.Substring(start, i - start) : "", inUse);
            else if (IsWord(t[i]) || (t[i] == '.' && i + 1 < b && IsWord(t[i + 1]))) i++;
            else break;
        }
        return i;
    }

    /// <summary>An attribute as written: its name and where, and its value with holes, or null without one.</summary>
    private readonly struct Written(string name, int at, int first, string? value)
    {
        public string Name { get; } = name;
        public int At { get; } = at;
        public int First { get; } = first;
        public string? Value { get; } = value;
    }

    /// <summary>One start tag from its "&lt;": its name, where it ends, and whether it closes itself.</summary>
    private (string Tag, int End, bool Closed) ReadTag(string t, int start, int b, bool razor, string? escape)
    {
        var tag = At(TagName, t, start + 1, b).Value;
        var i = start + 1 + tag.Length;
        var closed = false;
        var attributes = new List<Written>();
        while (true)
        {
            i = PastSpace(t, i, b);
            if (i >= b) break;
            if (t[i] == '>')
            {
                i++;
                break;
            }
            if (Has(t, "/>", i, b))
            {
                (i, closed) = (i + 2, true);
                break;
            }
            if (razor && Has(t, "@*", i, b))
            {
                i = Past(t, "*@", i, b);
                continue;
            }
            if (razor && Has(t, "@(", i, b))
            {
                i = ReadExpression(t, i, b, false, false);
                continue;
            }
            var m = At(AttributeName, t, i, b);
            if (!m.Success)
            {
                i++;
                continue;
            }
            var at = i;
            i += m.Length;
            var equals = PastSpace(t, i, b);
            if (!Has(t, "=", equals, b))
            {
                attributes.Add(new Written(m.Value, at, 0, null));
                continue;
            }
            i = PastSpace(t, equals + 1, b);
            var quote = escape is not null && Has(t, escape, i, b) ? escape : i < b && t[i] is '"' or '\'' ? t[i].ToString() : "";
            var first = i + quote.Length;
            var (value, end) = ReadValue(t, first, b, quote, razor, m.Value, tag);
            i = Math.Min(b, end + quote.Length);
            attributes.Add(new Written(m.Value, at, first, value));
        }
        ReadAttributes(t, tag, start, attributes);
        return (tag, i, closed);
    }

    /// <summary>An attribute's value up to its quote, with a hole for each Razor expression, and its end.</summary>
    private (string Value, int End) ReadValue(string t, int i, int b, string quote, bool razor, string name, string tag)
    {
        if (quote.Length == 0 && !(razor && Has(t, "@", i, b)))
        {
            var m = At(Unquoted, t, i, b);
            return m.Success ? (m.Value, m.Index + m.Length) : ("", i);
        }
        if (quote == "'" && razor && name[0] == '@')
        {
            // An event or a directive whose value is C# as it stands.
            var end = t.IndexOf('\'', i, b - i);
            if (end < 0) end = b;
            ReadCode(t, i, end, true, true);
            return (new string(Hole, end - i), end);
        }
        var inClass = IsClassAttribute(name);
        var inUse = IsUse(tag, name);
        var read = new StringBuilder();
        while (i < b && !(quote.Length > 0 && Has(t, quote, i, b)))
        {
            if (razor && t[i] == '@' && !Has(t, "@@", i, b))
            {
                var end = ReadExpression(t, i, b, inClass, inUse);
                read.Append(Hole, end - i);
                i = end;
                if (quote.Length == 0) break;
            }
            else
            {
                var step = Math.Min(razor && t[i] == '@' ? 2 : 1, b - i);
                read.Append(t, i, step);
                i += step;
            }
        }
        return (read.ToString(), i);
    }

    private void ReadAttributes(string t, string tag, int start, List<Written> attributes)
    {
        var on = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attribute in attributes)
            if (attribute.Value is not null && attribute.Name.Equals("class", StringComparison.OrdinalIgnoreCase))
                on = new HashSet<string>(Words(attribute.Value).Where(w => w.IndexOf(Hole) < 0), StringComparer.Ordinal);
        foreach (var attribute in attributes)
        {
            if (_names.Attributes.TryGetValue(attribute.Name, out var changes))
                foreach (var (old, name) in changes)
                    if ((name.On.Count == 0 || name.On.Overlaps(on)) && (old is null || attribute.Value == old))
                        Add(attribute.At, "attribute", NameState.Use, name);
            if (attribute.Value is not { } value) continue;
            var lower = attribute.Name.ToLowerInvariant();
            if (IsClassAttribute(attribute.Name))
                Inside(attribute.First, () => ReadClassList(value, NameState.Use));
            else if (lower.EndsWith("style", StringComparison.Ordinal) && lower.IndexOf('-') < 0)
                Inside(attribute.First, () => ReadStyles(value, 0, value.Length, false));
            else if (IsUse(tag, attribute.Name))
            {
                if (value.StartsWith("#", StringComparison.Ordinal)) ReadSymbol(t, start, attribute.First + 1, value.Substring(1));
            }
            else if (lower.StartsWith("on", StringComparison.Ordinal) && attribute.Name == lower && value.IndexOf(Hole) < 0)
                Inside(attribute.First, () => ReadCode(value, 0, value.Length, false, false)); // an event attribute of HTML
            else
                Inside(attribute.First, () => ReadText(value, 0, value.Length));
        }
    }

    /// <summary>The id a &lt;use&gt; points at, inside a state illustration whose symbol the library writes.</summary>
    private void ReadSymbol(string t, int start, int at, string symbol)
    {
        if (_names.Of("id", symbol) is not { } name || start == 0) return;
        var svg = t.LastIndexOf("<svg", start - 1, StringComparison.Ordinal);
        if (svg < 0 || t.IndexOf("state-art", svg, Past(t, ">", svg, t.Length) - svg, StringComparison.Ordinal) < 0) return;
        // A page that declares a symbol of that id points at its own.
        if (!Regex.IsMatch(_text, """<symbol\b[^>]*\bid\s*=\s*["']""" + Regex.Escape(symbol) + """["']""")) Add(at, "id", NameState.Use, name);
    }

    // ── C# and JavaScript ──

    /// <summary>A string: from its prefix to past its quote, its content, and the holes in the content.</summary>
    private sealed class Literal(int open, int start, int end, int close, List<(int Start, int End, int Inner)> holes, string escape)
    {
        public int Open { get; } = open;
        public int Start { get; } = start;
        public int End { get; } = end;
        public int Close { get; } = close;
        public List<(int Start, int End, int Inner)> Holes { get; } = holes;
        public string Escape { get; } = escape;
        public string Content { get; set; } = "";
        public string Where { get; set; } = "";
    }

    /// <summary>C# or JavaScript up to the bracket that closes it, or to the end; answers where it ends.</summary>
    private int ReadCode(string t, int a, int b, bool cs, bool razor, char until = '\0', bool inClass = false, string call = "", bool inUse = false)
    {
        var literals = new List<Literal>();
        var blanks = new List<(int Start, int End, char With)>();
        var depth = 0;
        var i = a;
        var last = ""; // the last piece of code read: a name, or one other character
        var (stop, after) = (b, b);
        while (i < b)
        {
            var c = t[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            var end = Has(t, "//", i, b) ? Past(t, "\n", i, b)
                : Has(t, "/*", i, b) ? Past(t, "*/", i + 2, b)
                : razor && Has(t, "@*", i, b) ? Past(t, "*@", i + 2, b) : 0;
            if (end > 0)
            {
                blanks.Add((i, end, ' '));
                i = end;
                continue;
            }
            if (c == '\'' && cs)
            {
                var m = At(Char, t, i, b);
                end = m.Success ? i + m.Length : i + 1;
                blanks.Add((i, end, ' '));
                (i, last) = (end, "'");
            }
            else if (c is '"' or '\'' or '`' || (cs && c is '$' or '@' && At(StringPrefix, t, i, b).Success))
            {
                var literal = ReadLiteral(t, i, b, cs);
                end = literal?.Close ?? i + 1;
                if (literal is not null) literals.Add(literal);
                blanks.Add((i, end, '"'));
                (i, last) = (end, "\"");
            }
            else if (c == '/' && !cs && (last is "" or "return" || (last.Length == 1 && "(,=:[!&|?{};+".Contains(last)))
                     && At(RegexLiteral, t, i, b) is { Success: true } regex)
            {
                blanks.Add((i, i + regex.Length, ' '));
                (i, last) = (i + regex.Length, "\"");
            }
            else if (razor && c == '<' && (last.Length == 0 || (last.Length == 1 && "@{};:>".Contains(last))) && At(TagName, t, i + 1, b).Success)
            {
                end = ReadMarkup(t, i, b, true, true);
                blanks.Add((i, end, ';'));
                (i, last) = (end, ";");
            }
            else if (until != '\0' && c is '(' or '[' or '{')
            {
                depth++;
                last = c.ToString();
                i++;
            }
            else if (until != '\0' && c is ')' or ']' or '}')
            {
                if (depth == 0)
                {
                    (stop, after) = (i, i + 1);
                    break;
                }
                depth--;
                last = c.ToString();
                i++;
            }
            else
            {
                var m = At(CodeIdent, t, i, b);
                if (m.Success) ReadIdentifier(t, i, m.Value, cs);
                last = m.Success ? m.Value : c.ToString();
                i += m.Success ? m.Length : 1;
            }
        }

        if (literals.Count == 0) return after;
        var masked = t.ToCharArray(a, stop - a);
        foreach (var (first, end, with) in blanks)
            for (var n = first - a; n < Math.Min(end - a, masked.Length); n++)
                masked[n] = with;
        var mask = new string(masked);
        Literal? previous = null;
        foreach (var literal in literals)
        {
            var content = t.ToCharArray(literal.Start, literal.End - literal.Start);
            foreach (var (first, end, _) in literal.Holes)
                for (var n = first - literal.Start; n < end - literal.Start; n++)
                    content[n] = Hole;
            literal.Content = new string(content);
            (literal.Where, var before, var behind) = ContextOf(mask, literal.Open - a, literal.Close - a, previous, a, inClass, call);
            var classy = Judge(t, literal, before, behind, inUse);
            foreach (var (_, end, inner) in literal.Holes) ReadCode(t, inner, Math.Max(inner, end - 1), cs, razor, '\0', classy);
            previous = literal;
        }
        return after;
    }

    /// <summary>Reads one string by what it is; answers whether it is a list of classes.</summary>
    private bool Judge(string t, Literal literal, bool joinedBefore, bool joinedAfter, bool inUse)
    {
        var (content, where, at) = (literal.Content, literal.Where, literal.Start);
        var word = content.Trim();
        if (MarkupInString.IsMatch(content))
        {
            Inside(at, () => ReadMarkup(content, 0, content.Length, false, false, literal.Escape));
            return false;
        }
        if (inUse && content.StartsWith("#", StringComparison.Ordinal))
        {
            ReadSymbol(t, literal.Open, at + 1, content.Substring(1));
            return false;
        }
        if (where == "selector" || (where is "" or "name" && Selector.IsMatch(content)))
        {
            Inside(at, () => ReadStyles(content, 0, content.Length, false));
            return false;
        }
        ReadOtherNames(content, at, word);
        if (where == "class")
        {
            Inside(at, () => ReadClassList(content, NameState.Use, joinedBefore, joinedAfter));
            return true;
        }
        var words = Words(content);
        if (where.Length == 0 && words.Length > 0 && words.All(w => w.IndexOf(Hole) >= 0 || Plain.IsMatch(w)))
        {
            var known = words.Count(_names.Known.Contains);
            var open = joinedAfter || words.Any(w => w.IndexOf(Hole) >= 0);
            if (words.Length > 1 && (known > 1 || (known == 1 && open)))
            {
                Inside(at, () => ReadClassList(content, NameState.Use, joinedBefore, joinedAfter));
                return true;
            }
            // A lone word without a hyphen is a word of the language, and so are several.
            if (words.Any(w => w.IndexOf('-') >= 0)
                && (words.Length == 1 || words.Any(w => w.IndexOf('-') >= 0 && _names.Of("class", w) is null)))
            {
                Inside(at, () => ReadClassList(content, NameState.Maybe, joinedBefore, joinedAfter));
                return false;
            }
        }
        Inside(at, () => ReadText(content, 0, content.Length));
        return false;
    }

    /// <summary>The names a string can hold that are no class: a token, an attribute, a script member.</summary>
    private void ReadOtherNames(string content, int at, string word)
    {
        var start = at + content.IndexOf(word, StringComparison.Ordinal);
        foreach (Match m in Ident.Matches(content))
        {
            if (_names.Of("token", m.Value) is { } name
                && (m.Value == word || content.Substring(0, m.Index).TrimEnd().EndsWith("var(", StringComparison.Ordinal)
                    || content.Substring(m.Index + m.Length).TrimStart().StartsWith(":", StringComparison.Ordinal)))
                Add(at + m.Index, "token", NameState.Use, name);
        }
        if (word.IndexOf('-') >= 0 && _names.Attributes.TryGetValue(word, out var changes))
            foreach (var (value, name) in changes)
                if (value is null && name.On.Count == 0)
                    Add(start, "attribute", NameState.Use, name);
        var path = ScriptPath.Match(word);
        if (path.Success && path.Length == word.Length) ReadScript(word, start);
    }

    private void ReadScript(string path, int at)
    {
        for (var dot = path.LastIndexOf('.'); dot >= 0; path = path.Substring(0, dot), dot = path.LastIndexOf('.'))
        {
            if (_names.Of("script", path) is not { } name) continue;
            Add(at, "script", NameState.Use, name);
            return;
        }
    }

    private void ReadIdentifier(string t, int at, string word, bool cs)
    {
        if (cs)
        {
            if (!_names.Members.TryGetValue(word, out var members)) return;
            foreach (var (holder, name) in members)
            {
                if (holder is null)
                {
                    Add(at, "csharp", NameState.Use, name);
                }
                else if (t.Substring(Math.Max(0, at - 80), at - Math.Max(0, at - 80)).TrimEnd().EndsWith(".", StringComparison.Ordinal))
                {
                    // Another type can have a member of that name: the file has to name the library's.
                    var named = Regex.IsMatch(_text, @"\b" + Regex.Escape(holder) + @"\b");
                    Add(at, "csharp", named ? NameState.Use : NameState.Text, name);
                }
            }
        }
        else if (word == "sednaUi")
        {
            var path = At(ScriptPath, t, at, t.Length);
            if (path.Success) ReadScript(path.Value, at);
        }
        else if (word == "dataset")
        {
            var field = At(DataSet, t, at + word.Length, t.Length);
            if (!field.Success) return;
            var attribute = "data-" + Regex.Replace(field.Groups[1].Value, "[A-Z]", u => "-" + u.Value.ToLowerInvariant());
            if (!_names.Attributes.TryGetValue(attribute, out var changes)) return;
            foreach (var (value, name) in changes)
                if (value is null && name.On.Count == 0)
                    Add(field.Groups[1].Index, "attribute", NameState.Use, name);
        }
    }

    /// <summary>What a string in code is, and whether it is joined to what stands before and after.</summary>
    /// <returns>
    /// "class", "selector", "name" (of an attribute), "other" (an id, an address, a key, text), or
    /// "" where the code does not say.
    /// </returns>
    private static (string Where, bool Before, bool After) ContextOf(
        string mask, int start, int end, Literal? previous, int offset, bool inClass, string call)
    {
        var last = start;
        while (last > 0 && char.IsWhiteSpace(mask[last - 1])) last--;
        var after = PastSpace(mask, end, mask.Length);
        var opens = last > 0 ? mask[last - 1] : '\0';
        var closes = after < mask.Length ? mask[after] : '\0';
        var (joinedBefore, joinedAfter) = (opens == '+', closes == '+');
        (string, bool, bool) Answer(string where) => (where, joinedBefore, joinedAfter);

        if (ComparedBefore.IsMatch(Back(mask, last, 8)) || At(ComparedAfter, mask, after, mask.Length).Success) return Answer("other");
        if (opens == '[' && closes == ']') return Answer("other");
        if (previous is not null)
        {
            var between = mask.Substring(previous.Close - offset, start - (previous.Close - offset));
            if (previous.Content.ToLowerInvariant() is "class" or "classname" && Keyed.IsMatch(between)) return Answer("class");
            if (ElseArm.IsMatch(between)) return Answer(previous.Where);
        }

        var (depth, listed, i) = (0, false, last - 1);
        var floor = Math.Max(0, i - 2000);
        for (; i >= floor; i--)
        {
            var c = mask[i];
            if (c is ')' or ']' or '}')
            {
                depth++;
            }
            else if (depth > 0)
            {
                if (c is '(' or '[' or '{') depth--;
            }
            else if (c == ';')
            {
                break;
            }
            else if (c == '{')
            {
                if (!Switch.IsMatch(Back(mask, i, 20).TrimEnd())) break;
                listed = false;
            }
            else if (c == '[')
            {
                listed = false;
            }
            else if (c == '(')
            {
                if (CalledAs(Callee(mask, i), previous, i, offset) is { } where) return Answer(where);
                listed = false;
            }
            else if (c == ',')
            {
                listed = true;
            }
            else if (!listed && c is ':' or '=')
            {
                var next = i + 1 < last ? mask[i + 1] : '\0';
                if (c == '=' && (next == '=' || (i > 0 && mask[i - 1] is '=' or '!' or '<' or '>'))) continue;
                var target = Back(mask, i, 400).TrimEnd();
                if (c == '=' && next == '>' && target.EndsWith(")", StringComparison.Ordinal)) target = target.Substring(0, Opening(target)).TrimEnd();
                var name = Assigned.Match(Back(target, target.Length, 100));
                if (name.Success && ClassName.IsMatch(name.Groups[1].Value)) return Answer("class");
                if (name.Success && OtherName.IsMatch(name.Groups[1].Value)) return Answer("other");
            }
        }
        if (i < 0 && call.Length > 0 && CalledAs(call, previous, -1, offset) is { } called) return Answer(called);
        return Answer(inClass && i < 0 ? "class" : "");
    }

    /// <summary>What is called by a bracket, with what it is called on: "el.classList.add".</summary>
    private static string Callee(string mask, int paren)
    {
        var end = paren;
        while (end > 0 && char.IsWhiteSpace(mask[end - 1])) end--;
        if (end > 0 && mask[end - 1] == '>')
        {
            // The type arguments of a generic call.
            var depth = 0;
            while (end > 0)
            {
                end--;
                if (mask[end] == '>') depth++;
                else if (mask[end] == '<') depth--;
                if (depth == 0 || mask[end] is ';' or '{' or '}') break;
            }
        }
        var start = end;
        while (start > 0)
        {
            var c = mask[start - 1];
            if (IsWord(c) || c is '$' or '.' or '?')
            {
                start--;
            }
            else if (char.IsWhiteSpace(c))
            {
                var before = start - 1;
                while (before > 0 && char.IsWhiteSpace(mask[before - 1])) before--;
                if (!((start < mask.Length && mask[start] is '.' or '?') || (before > 0 && mask[before - 1] == '.'))) break;
                start = before;
            }
            else
            {
                break;
            }
        }
        return mask.Substring(start, end - start);
    }

    /// <summary>What a string handed to a call is, or null where the call only passes it on.</summary>
    private static string? CalledAs(string path, Literal? previous, int paren, int offset)
    {
        var name = LastName.Split(path).Last();
        if (ClassListCall.IsMatch(path)) return "class";
        if (AttributeCall.IsMatch(name)) return previous is null || previous.Open - offset < paren ? "name" : "other";
        if (SelectorCall.IsMatch(name)) return "selector";
        if (ClassName.IsMatch(name) || ClassCall.IsMatch(name)) return "class";
        if (OtherCall.IsMatch(name)) return "other";
        return PassingCall.IsMatch(name) ? null : "";
    }

    /// <summary>Where the bracket opens that the last character closes.</summary>
    private static int Opening(string text)
    {
        var depth = 0;
        for (var i = text.Length - 1; i >= 0; i--)
        {
            if (text[i] is ')' or ']' or '}') depth++;
            else if (text[i] is '(' or '[' or '{' && --depth == 0) return i;
        }
        return 0;
    }

    /// <summary>The string that opens here, or null when it does not close on its line.</summary>
    private static Literal? ReadLiteral(string t, int i, int b, bool cs)
    {
        var start = i;
        var dollars = 0;
        var verbatim = false;
        while (cs && t[i] is '$' or '@')
        {
            if (t[i] == '$') dollars++;
            else verbatim = true;
            i++;
        }
        var holes = new List<(int Start, int End, int Inner)>();
        if (cs && Has(t, "\"\"\"", i, b))
        {
            var n = i;
            while (n < b && t[n] == '"') n++;
            var quotes = t.Substring(i, n - i);
            var end = t.IndexOf(quotes, n, b - n, StringComparison.Ordinal);
            if (end < 0) return null;
            var close = end + quotes.Length;
            for (; close < b && t[close] == '"'; close++) end++;
            for (var hole = n; dollars > 0; )
            {
                hole = t.IndexOf(new string('{', dollars), hole, end - hole, StringComparison.Ordinal);
                if (hole < 0) break;
                var done = Closing(t, hole, end);
                holes.Add((hole, done, hole + dollars));
                hole = done;
            }
            return new Literal(start, n, end, close, holes, "\"");
        }
        var quote = t[i];
        var at = i + 1;
        while (at < b)
        {
            var c = t[at];
            if (verbatim && Has(t, "\"\"", at, b)) at += 2;
            else if (c == quote) return new Literal(start, i + 1, at, at + 1, holes, verbatim ? "\"\"" : "\\" + quote);
            else if (c == '\\' && !verbatim) at += 2;
            else if (c is '\r' or '\n' && !verbatim && quote != '`') return null;
            else if ((quote == '`' && Has(t, "${", at, b)) || (dollars > 0 && c == '{' && !Has(t, "{{", at, b)))
            {
                var inner = at + (quote == '`' ? 2 : 1);
                var end = Closing(t, inner - 1, b);
                holes.Add((at, end, inner));
                at = end;
            }
            else at += dollars > 0 && c == '{' ? 2 : 1;
        }
        return null;
    }

    // ── Steps through a text ──

    /// <summary>Past the bracket that closes the one here; a string inside is stepped over.</summary>
    private static int Closing(string t, int i, int b)
    {
        var depth = 0;
        while (i < b)
        {
            var c = t[i];
            if (c is '"' or '\'' or '`')
            {
                i = PastQuote(t, i, b);
                continue;
            }
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}' && --depth == 0) return i + 1;
            i++;
        }
        return b;
    }

    /// <summary>The characters before a place, no more than a number of them.</summary>
    private static string Back(string t, int end, int most) => t.Substring(Math.Max(0, end - most), end - Math.Max(0, end - most));

    private static Match At(Regex pattern, string t, int i, int b) => i < b ? pattern.Match(t, i, b - i) : Match.Empty;

    private static bool Has(string t, string mark, int i, int b) => i + mark.Length <= b && string.CompareOrdinal(t, i, mark, 0, mark.Length) == 0;

    private static int Past(string t, string mark, int i, int b)
    {
        var end = i < b ? t.IndexOf(mark, i, b - i, StringComparison.Ordinal) : -1;
        return end < 0 ? b : end + mark.Length;
    }

    private static int PastSpace(string t, int i, int b)
    {
        while (i < b && char.IsWhiteSpace(t[i])) i++;
        return i;
    }

    private static int PastIdent(string t, int i, int b)
    {
        while (i < b && (IsWord(t[i]) || t[i] == '-')) i++;
        return i;
    }

    /// <summary>Past the string that opens here, or past its quote alone when the line ends first.</summary>
    private static int PastQuote(string t, int i, int b)
    {
        for (var at = i + 1; at < b && t[at] is not ('\r' or '\n'); at += t[at] == '\\' ? 2 : 1)
            if (t[at] == t[i])
                return at + 1;
        return i + 1;
    }

    /// <summary>The compound selector around a part of it, without that part.</summary>
    private static string CompoundAround(string t, int a, int b, int start, int end)
    {
        var from = Math.Max(a, start - 300);
        return Before.Match(t.Substring(from, start - from)).Value + " " + At(After, t, end, b).Value;
    }

    private static IEnumerable<string> ClassesOf(string compound) => ClassInCompound.Matches(compound).Cast<Match>().Select(m => m.Groups[1].Value);

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool IsClassAttribute(string name) =>
        name.EndsWith("class", StringComparison.OrdinalIgnoreCase) && name.IndexOf('-') < 0 && name.IndexOf(':') < 0;

    private static bool IsUse(string tag, string name) =>
        tag.Equals("use", StringComparison.OrdinalIgnoreCase) && name.ToLowerInvariant() is "href" or "xlink:href";
}
