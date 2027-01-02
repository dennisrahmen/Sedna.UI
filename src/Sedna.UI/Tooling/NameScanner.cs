#pragma warning disable CA1307 // netstandard2.0, which the class check is built for, has no overload that takes a StringComparison.
using System;
using System.Collections.Generic;
using System.IO;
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

    /// <summary>A class or an id completed at run time.</summary>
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
/// <param name="most">For a name completed at run time: whether it is likely an old one.</param>
/// <param name="among">For a name completed at run time: the old names it can be.</param>
internal sealed class NameFinding(
    int start, string kind, string written, NameState state, RenamedName name, bool most, IReadOnlyList<RenamedName>? among = null)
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
        NameState.Built => "'" + Written + "' is completed at run time. " + RenamedName.DescribeMany(among ?? [Name]),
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

    // What one scan may do: steps for each character of the file, and strings and markup inside one another.
    private const int StepsPerCharacter = 200;
    private const int StepsAtLeast = 200_000;
    private const int MaxNesting = 64;

    // A regular expression of JavaScript, and the name of a call, are shorter than this.
    private const int LongestPattern = 1000;

    // Every pattern that is tried at one place begins with ^ and is matched against the stretch from there.
    private static readonly Regex Ident = new(@"[\w-]+");
    private static readonly Regex Word = new(@"\S+");
    private static readonly Regex Quoted = new("""["']([\w-]+)["']""");
    private static readonly Regex SelectorOfId = new("""(?<!=)["']#[\w-]""");

    // "NavigationManager Nav" of a field, a property, a parameter or an @inject line: the type and the name.
    private static readonly Regex Declared = new(@"(?<![\w.])([A-Z][\w.]*)(?:<[^<>\n]*>)?\??[ \t]+([A-Za-z_]\w*)\s*[;=,){]");
    private static readonly Regex Injected = new(@"@inject[ \t]+([\w.]+)(?:<[^<>\n]*>)?[ \t]+(\w+)");
    private static readonly Regex OwnType = new(@"\b(?:class|record|struct|interface|enum)[ \t]+([A-Za-z_]\w*)");
    private static readonly Regex Receiver = new(@"([A-Za-z_]\w*)[!?]*\s*\.$");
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
    private static readonly Regex ClassInSelector = new(@"\.([\w-]+)");
    private static readonly Regex SameElement = new(":(?:is|not|where|matches|-webkit-any|-moz-any)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex NextStatement = new(@"[;{}]|,[^,]*=>");
    private static readonly Regex CalledLast = new(@"^[\s@({$!]*(?:[\w$]+[?!]?\.)*([\w$]+)");
    private static readonly Regex Symbol = new("""<symbol\b[^<>]*\bid\s*=\s*["']([^"']+)["']""");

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
    private readonly HashSet<string> _lone = new(StringComparer.Ordinal);
    private readonly List<(int Start, string Word)> _loose = [];
    private readonly List<(int Start, int End, string Word, RenamedName Name)> _open = [];
    private readonly long _most;
    private int _shift;
    private int _nesting;
    private Group? _group;
    private bool _art;
    private int _drawn;
    private string? _computed;
    private HashSet<string>? _symbols;
    private HashSet<string>? _present;
    private HashSet<string>? _quoted;
    private bool? _selectors;
    private HashSet<(string Name, string Type)>? _declared;
    private HashSet<string>? _receivers;

    private NameScanner(string text, RenamedNames names) =>
        (_text, _names, _most) = (text, names, StepsAtLeast + (long)StepsPerCharacter * text.Length);

    /// <summary>The steps taken so far.</summary>
    private long Steps { get; set; }

    /// <summary>Every place in a file, in order. The path says what the file is.</summary>
    /// <exception cref="InvalidDataException">The file is nested too deep, or too tangled, to be read.</exception>
    public static IReadOnlyList<NameFinding> Scan(string text, string path, RenamedNames names) => Scan(text, path, names, out _);

    /// <summary>The same, with the steps it took, which grow with the length of the file and not faster.</summary>
    internal static IReadOnlyList<NameFinding> Scan(string text, string path, RenamedNames names, out long steps)
    {
        steps = 0;
        if (!names.Wanted(text)) return [];
        var scanner = new NameScanner(text, names);
        if (Is(path, Markup)) scanner.ReadMarkup(text, 0, text.Length, Is(path, [".razor", ".cshtml"]));
        else if (Is(path, Styles)) scanner.ReadStyles(text, 0, text.Length, !Is(path, [".css"]));
        else scanner.ReadCode(text, 0, text.Length, Is(path, [".cs"]), false);
        scanner.Finish();
        steps = scanner.Steps;
        return [.. scanner._found.Values.OrderBy(f => f.Start).ThenBy(f => f.Kind, StringComparer.Ordinal)];
    }

    /// <summary>What the strings of one class attribute, or of one statement, say together about an element's classes.</summary>
    private sealed class Group
    {
        /// <summary>The classes that are certainly on the element.</summary>
        public HashSet<string> Words { get; } = new(StringComparer.Ordinal);

        /// <summary>Classes named beside it: in a selector, or in a string that may be a class list.</summary>
        public HashSet<string> Near { get; } = new(StringComparer.Ordinal);

        /// <summary>A class that is the library's beside certain others only, and whether its element is not in the string.</summary>
        public List<(int Start, string Word, NameState State, bool Elsewhere)> Pending { get; } = [];

        /// <summary>The words only an expression knows.</summary>
        public List<(int Start, int End)> Holes { get; } = [];

        /// <summary>Where class lists are written.</summary>
        public List<int> Literals { get; } = [];
    }

    /// <summary>The classes and attributes a selector asks of one element.</summary>
    private sealed class Compound
    {
        public HashSet<string> Classes { get; } = new(StringComparer.Ordinal);

        /// <summary>The compound its :is() or :not() stands in.</summary>
        public Compound? Outer { get; set; }

        /// <summary>Whether it holds an &amp;.</summary>
        public bool Nested { get; set; }
    }

    /// <summary>Counts work. A file that asks for more than its length explains is refused, and not half read.</summary>
    private void Spend(int steps)
    {
        Steps += Math.Max(1, steps);
        if (Steps > _most) throw new InvalidDataException("It is too tangled to be read: quotes or brackets that never close make every stretch count many times.");
    }

    private void Enter()
    {
        if (++_nesting > MaxNesting) throw new InvalidDataException($"Strings and markup stand more than {MaxNesting} deep inside one another.");
    }

    private static bool Is(string path, string[] endings) => endings.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>The first answer for a place stands: the outer reading knows more than the inner one.</summary>
    private void Add(
        int start, string kind, NameState state, RenamedName name, string? written = null, bool most = false, IReadOnlyList<RenamedName>? among = null)
    {
        Put(start + _shift, kind, state, name, written, most, among);
    }

    private void Put(
        int start, string kind, NameState state, RenamedName name, string? written = null, bool most = false, IReadOnlyList<RenamedName>? among = null)
    {
        if (!_found.ContainsKey((start, kind))) _found.Add((start, kind), new NameFinding(start, kind, written ?? name.Old, state, name, most, among));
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
    private void ReadClassList(string t, NameState state, bool joinedBefore = false, bool joinedAfter = false, bool elsewhere = false)
    {
        Spend(t.Length);
        var words = Word.Matches(t).Cast<Match>().ToList();
        var whole = new HashSet<string>(words.Select(w => w.Value).Where(w => w.IndexOf(Hole) < 0), StringComparer.Ordinal);
        var group = _group!;
        (state == NameState.Use ? group.Words : group.Near).UnionWith(whole);
        group.Literals.Add(_shift);
        foreach (var word in words)
        {
            var hole = word.Value.IndexOf(Hole);
            if (joinedBefore && word.Index == 0) continue;
            if (joinedAfter && word.Index + word.Length == t.Length) Built(word.Index, word.Value);
            else if (hole >= 0)
            {
                if (word.Value.Trim(Hole).Length > 0)
                    Built(word.Index, word.Value.Substring(0, hole), word.Index + hole + _shift, word.Index + word.Value.LastIndexOf(Hole) + 1 + _shift);
                else group.Holes.Add((word.Index + _shift, word.Index + word.Length + _shift));
            }
            else if (_names.OldClass(word.Value, whole) is { } name) Add(word.Index, "class", state, name);
            else if (_names.Paired.ContainsKey(word.Value)) group.Pending.Add((word.Index + _shift, word.Value, state, elsewhere));
        }
    }

    /// <summary>Every string of a class attribute or a statement is read: decides what one of them alone does not.</summary>
    private void Settle(Group group, HashSet<string>? written = null, string tag = "")
    {
        foreach (var (start, word, state, elsewhere) in group.Pending)
        {
            if (_names.BesideOneOf(word, group.Words) is { } sure) Put(start, "class", state, sure);
            else if (_names.BesideOneOf(word, group.Near) is { } near) Put(start, "class", NameState.Maybe, near);
            else
            {
                _lone.Add(word);
                if (elsewhere) _loose.Add((start, word));
            }
        }
        group.Literals.Sort();
        foreach (var (start, end) in group.Holes)
        {
            // Blazor's own link marks itself; a string in the expression was judged by itself.
            var inside = group.Literals.BinarySearch(start);
            if (inside < 0) inside = ~inside;
            if (tag == "NavLink" || (inside < group.Literals.Count && group.Literals[inside] < end)) continue;
            foreach (var word in _names.Paired.Keys)
                if (_names.BesideOneOf(word, group.Words) is { } name && !name.Attributes.Any(a => written?.Contains(RenamedName.Split(a).Name) == true))
                    _open.Add((start, end, word, name));
        }
    }

    /// <summary>Every word of the file.</summary>
    private HashSet<string> Present => _present ??= new HashSet<string>(Ident.Matches(_text).Cast<Match>().Select(m => m.Value), StringComparer.Ordinal);

    /// <summary>What only the whole file can answer.</summary>
    private void Finish()
    {
        foreach (var (start, word) in _loose)
            if (_names.BesideOneOf(word, Present) is { } name)
                Put(start, "class", NameState.Maybe, name);
        foreach (var (start, end, word, name) in _open)
        {
            var shown = Shown(_text, start, end);
            var called = CalledLast.Match(shown);
            var likely = _lone.Contains(word) || (called.Success && called.Groups[1].Value.ToLowerInvariant().Contains(word));
            Put(start, "class", NameState.Built, name, shown, likely);
        }
    }

    /// <summary>An expression as a report shows it: its first line, and no more than a line holds.</summary>
    private static string Shown(string t, int start, int end)
    {
        var line = t.IndexOfAny(['\r', '\n'], start, end - start);
        return t.Substring(start, Math.Min(60, (line < 0 ? end : line) - start));
    }

    /// <summary>Every string of the file that is one word.</summary>
    private HashSet<string> QuotedWords => _quoted ??= [.. Quoted.Matches(_text).Cast<Match>().Select(m => m.Groups[1].Value)];

    /// <summary>A class completed at run time: by the strings of its expression, by those of the file, or by what there is.</summary>
    private void Built(int at, string prefix, int from = 0, int to = 0)
    {
        var (old, most) = _names.Starting(prefix);
        if (old.Count == 0) return;
        Spend(to - from);
        var written = Quoted.Matches(_text.Substring(from, to - from)).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        var among = old.Where(o => written.Contains(o.Substring(prefix.Length))).ToList();
        // Every class the expression names is one of today.
        if (among.Count == 0 && written.Count > 0 && written.All(w => _names.IsCurrent(prefix + w))) return;
        if (among.Count == 0) among = [.. old.Where(o => QuotedWords.Contains(o.Substring(prefix.Length)))];
        var names = (among.Count > 0 ? among : old).Select(o => _names.Of("class", o)!).ToList();
        Add(at, "class", NameState.Built, names[0], prefix, most || among.Count > 0, names);
    }

    /// <summary>Whether the file has a string that is the selector of an id.</summary>
    private bool WritesSelectors() => _selectors ??= SelectorOfId.IsMatch(_text);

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
        var rule = a;
        var filled = 0;
        Dictionary<int, Compound>? places = null;
        var about = new HashSet<string>(StringComparer.Ordinal);
        var above = new Stack<HashSet<string>>(); // the classes of the element each open rule is about
        above.Push(about);
        Compound CompoundAt(int at)
        {
            places ??= Compounds(t, rule, b, nested, above.Peek(), out about);
            return places.TryGetValue(at, out var compound) ? compound : new Compound();
        }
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
            else if (c is '{' or '}' or ';')
            {
                if (c == '{' && i > a && t[i - 1] is '#' or '@')
                {
                    filled++; // #{$name} and @{name} stand in a rule and open none
                }
                else if (c == '}' && filled > 0)
                {
                    filled--;
                }
                else
                {
                    if (c == '{')
                    {
                        if (PastSpace(t, rule, i) is var first && first < i && t[first] == '@')
                        {
                            above.Push(above.Peek());
                        }
                        else
                        {
                            CompoundAt(i);
                            above.Push(about);
                        }
                    }
                    else if (c == '}' && above.Count > 1)
                    {
                        above.Pop();
                    }
                    (rule, places) = (i + 1, null);
                }
                i++;
            }
            else if (c == '[')
            {
                var m = At(Bracket, t, i, b);
                if (m.Success) ReadBracket(m, CompoundAt(i));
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
                ReadSelector(t, b, i, end, CompoundAt(i));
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

    /// <summary>
    /// The selector that starts here: the compound at each "." and "[", and the classes of what it is
    /// about. :is() and :not() ask of the same element, and so does &amp; in a nested rule.
    /// </summary>
    private Dictionary<int, Compound> Compounds(string t, int i, int b, bool nested, HashSet<string> above, out HashSet<string> about)
    {
        var from = i;
        var places = new Dictionary<int, Compound>();
        var made = new List<Compound>();
        var subjects = new List<Compound>();
        var frames = new Stack<(Compound In, bool Same)>(); // an open bracket: the compound it stands in, and whether it is about the same element
        Compound Make()
        {
            var compound = new Compound();
            made.Add(compound);
            return compound;
        }
        var current = Make();
        var gap = false;
        void Subject()
        {
            if (frames.Count == 0) subjects.Add(current);
            else if (frames.Peek().Same) current.Outer = frames.Peek().In;
        }

        while (i < b)
        {
            var c = t[i];
            if (c is '"' or '\'')
            {
                i = PastQuote(t, i, b);
            }
            else if (Has(t, "/*", i, b))
            {
                i = Past(t, "*/", i + 2, b);
            }
            else if (nested && Has(t, "//", i, b))
            {
                i = Past(t, "\n", i, b);
            }
            else if (Has(t, "#{", i, b) || Has(t, "@{", i, b))
            {
                i = Past(t, "}", i, b);
            }
            else if (c is '{' or '}' or ';')
            {
                break;
            }
            else if (char.IsWhiteSpace(c) || c is '>' or '+' or '~')
            {
                gap = true;
                i++;
            }
            else if (c == '(')
            {
                frames.Push((current, SameElement.IsMatch(Back(t, i, 12))));
                current = Make();
                gap = false;
                i++;
            }
            else if (c == ')')
            {
                Subject();
                if (frames.Count > 0) current = frames.Pop().In;
                gap = false;
                i++;
            }
            else if (c == ',')
            {
                Subject();
                current = Make();
                gap = false;
                i++;
            }
            else
            {
                if (gap) current = Make();
                gap = false;
                if (c == '&') current.Nested = true;
                var end = i + 1;
                if (c == '[')
                {
                    if (At(Bracket, t, i, b) is { Success: true } m)
                    {
                        places[i] = current;
                        end = i + m.Length;
                    }
                }
                else
                {
                    var word = c == '.' ? i + 1 : i;
                    end = Math.Max(end, PastIdent(t, word, b));
                    if (c == '.' && end > word)
                    {
                        places[i] = current;
                        var name = t.Substring(word, end - word);
                        if (_names.Telling.Contains(name)) current.Classes.Add(name);
                    }
                }
                i = end;
            }
        }
        Spend(i - from);
        Subject();
        // A compound is made after the one it stands in, so one pass hands the classes down.
        foreach (var compound in made)
        {
            if (compound.Nested) compound.Classes.UnionWith(above);
            if (compound.Outer is not null) compound.Classes.UnionWith(compound.Outer.Classes);
        }
        about = new HashSet<string>(subjects.SelectMany(s => s.Classes), StringComparer.Ordinal);
        return places;
    }

    private void ReadSelector(string t, int b, int dot, int end, Compound compound)
    {
        var word = t.Substring(dot + 1, end - dot - 1);
        if (Has(t, "#{", end, b) || Has(t, "@{", end, b) || (end < b && t[end] == Hole)) Built(dot + 1, word);
        else if (_names.OldClass(word, compound.Classes) is { } name) Add(dot + 1, "class", NameState.Use, name);
    }

    private void ReadBracket(Match m, Compound compound)
    {
        var attribute = m.Groups[1].Value;
        var written = new[] { 3, 4, 5 }.Select(g => m.Groups[g]).FirstOrDefault(g => g.Success);
        if (attribute == "class")
        {
            var word = (written?.Value ?? "").Trim();
            var at = (written?.Index ?? m.Index) + (written?.Value ?? "").IndexOf(word, StringComparison.Ordinal);
            var kind = m.Groups[2].Value;
            if (_names.OldClass(word, compound.Classes) is { } name) Add(at, "class", kind == "~=" ? NameState.Use : NameState.Maybe, name);
            else if (kind is "*=" or "^=") Built(at, word);
            return;
        }
        if (!_names.Attributes.TryGetValue(attribute, out var changes)) return;
        foreach (var (value, name) in changes)
            if ((name.On.Count == 0 || name.On.Overlaps(compound.Classes)) && RenamedNames.Takes(value, written?.Value)
                && _names.Differs(attribute, name, written?.Value, Hole, WritesSelectors))
                Add(m.Groups[1].Index, "attribute", NameState.Use, name);
    }

    // ── Markup ──

    /// <summary>The text and the tags of a stretch. With <paramref name="element"/>, one element alone; answers where it ends.</summary>
    private int ReadMarkup(string t, int a, int b, bool razor, bool element = false, string? escape = null)
    {
        Enter();
        var end = MarkupEnd(t, a, b, razor, element, escape);
        _nesting--;
        Spend(end - a);
        return end;
    }

    private int MarkupEnd(string t, int a, int b, bool razor, bool element, string? escape)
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
            else if (At(CodeIdent, t, i, b) is { Success: true } m)
            {
                ReadIdentifier(t, i, m.Value, true);
                i += m.Length;
            }
            else if (IsWord(t[i]) || (t[i] == '.' && i + 1 < b && IsWord(t[i + 1]))) i++;
            else break;
        }
        return i;
    }

    /// <summary>An attribute as written: its name and where, and its value with holes, or null without one.</summary>
    private readonly struct Written(string name, int at, int first, string? value, Group? group = null)
    {
        public Group? Group { get; } = group;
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
        var outer = _group;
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
            _group = IsClassAttribute(m.Value) ? new Group() : null;
            (_drawn, _computed) = (0, null);
            var (value, end) = ReadValue(t, first, b, quote, razor, m.Value, tag);
            i = Math.Min(b, end + quote.Length);
            attributes.Add(new Written(m.Value, at, first, value, _group));
            if (IsUse(tag, m.Value)) ReadDrawing(t, first, end, value);
        }
        _group = null;
        ReadAttributes(tag, attributes);
        _group = outer;
        if (tag.Equals("svg", StringComparison.OrdinalIgnoreCase)) _art = t.IndexOf("state-art", start, i - start, StringComparison.Ordinal) >= 0;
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
        if (quote.Length > 0 && razor && name[0] == '@' && (quote == "'" || !Has(t, "@", i, b)))
        {
            // An event or a directive whose value is C# as it stands.
            var end = t.IndexOf(quote, i, b - i, StringComparison.Ordinal);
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

    private void ReadAttributes(string tag, List<Written> attributes)
    {
        var names = new HashSet<string>(attributes.Select(a => a.Name.ToLowerInvariant()), StringComparer.Ordinal);
        var on = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attribute in attributes)
            if (attribute.Value is not null && attribute.Name.Equals("class", StringComparison.OrdinalIgnoreCase))
                on = new HashSet<string>(Words(attribute.Value).Where(w => w.IndexOf(Hole) < 0), StringComparer.Ordinal);
        foreach (var attribute in attributes)
        {
            if (_names.Attributes.TryGetValue(attribute.Name, out var changes))
                foreach (var (old, name) in changes)
                    if ((name.On.Count == 0 || name.On.Overlaps(on)) && RenamedNames.Takes(old, attribute.Value)
                        && _names.Differs(attribute.Name, name, attribute.Value, Hole, WritesSelectors))
                        Add(attribute.At, "attribute", NameState.Use, name);
            if (attribute.Value is not { } value) continue;
            var lower = attribute.Name.ToLowerInvariant();
            if (attribute.Group is { } group)
            {
                _group = group;
                Inside(attribute.First, () => ReadClassList(value, NameState.Use));
                Settle(group, lower == "class" ? names : null, tag);
                _group = null;
            }
            else if (lower.EndsWith("style", StringComparison.Ordinal) && lower.IndexOf('-') < 0)
                Inside(attribute.First, () => ReadStyles(value, 0, value.Length, false));
            else if (IsUse(tag, attribute.Name))
                continue; // read as its value was
            else if (lower.StartsWith("on", StringComparison.Ordinal) && attribute.Name == lower && value.IndexOf(Hole) < 0)
                Inside(attribute.First, () => ReadCode(value, 0, value.Length, false, false)); // an event attribute of HTML
            else
                Inside(attribute.First, () => ReadText(value, 0, value.Length));
        }
    }

    /// <summary>The id a &lt;use&gt; points at, or that an expression completes it at run time.</summary>
    private void ReadDrawing(string t, int first, int end, string value)
    {
        var hole = value.IndexOf(Hole);
        if (hole < 0)
        {
            if (value.StartsWith("#", StringComparison.Ordinal)) ReadSymbol(first + 1, value.Substring(1));
            return;
        }
        if (!_art || value[0] is not ('#' or Hole)) return;
        var prefix = value[0] == '#' ? value.Substring(1, hole - 1) : _computed;
        if (prefix is null && _drawn > 0) return; // every drawing the expression names is written out
        var old = _names.AllOf("id").Where(n => n.Old.StartsWith(prefix ?? "", StringComparison.Ordinal))
            .OrderBy(n => n.Old, StringComparer.Ordinal).ToList();
        if (old.Count == 0) return;
        // A file that writes the ids of today, and no old one, was converted.
        if (_converted ??= _names.AllOf("id").Any(n => n.New.Any(Present.Contains))
            && !_names.AllOf("id").Any(n => _text.IndexOf("\"" + n.Old + "\"", StringComparison.Ordinal) >= 0 || _text.IndexOf("'" + n.Old + "'", StringComparison.Ordinal) >= 0)) return;
        var named = old.Where(n => QuotedWords.Contains(n.Old.Substring((prefix ?? "").Length))).ToList();
        var among = named.Count > 0 ? named : old;
        Add(first, "id", NameState.Built, among[0], Shown(t, first, end), true, among);
    }

    private bool? _converted;

    /// <summary>An id written out, inside a state illustration whose symbol the library writes.</summary>
    private void ReadSymbol(int at, string symbol)
    {
        if (!_art || _names.Of("id", symbol) is not { } name) return;
        // A page that declares a symbol of that id points at its own.
        _symbols ??= new HashSet<string>(Symbol.Matches(_text).Cast<Match>().Select(m => m.Groups[1].Value), StringComparer.Ordinal);
        if (!_symbols.Contains(symbol)) Add(at, "id", NameState.Use, name);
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
        Enter();
        var after = CodeEnd(t, a, b, cs, razor, until, inClass, call, inUse);
        _nesting--;
        Spend(after - a);
        return after;
    }

    private int CodeEnd(string t, int a, int b, bool cs, bool razor, char until, bool inClass, string call, bool inUse)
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
                     && At(RegexLiteral, t, i, Math.Min(b, i + LongestPattern)) is { Success: true } regex)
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
        var shared = _group;
        var group = shared ?? new Group();
        foreach (var literal in literals)
        {
            if (shared is null && previous is not null && At(NextStatement, mask, previous.Close - a, literal.Open - a).Success)
            {
                Settle(group);
                group = new Group();
            }
            _group = group;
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
        _group = shared;
        if (shared is null) Settle(group);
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
            var hole = content.IndexOf(Hole);
            if (hole >= 0 || joinedAfter)
            {
                _computed = hole < 0 ? content.Substring(1) : content.Substring(1, hole - 1);
            }
            else
            {
                _drawn++;
                ReadSymbol(at + 1, content.Substring(1));
            }
            return false;
        }
        if (where == "selector" || (where is "" or "name" && Selector.IsMatch(content)))
        {
            Inside(at, () => ReadStyles(content, 0, content.Length, false));
            _group!.Near.UnionWith(ClassInSelector.Matches(content).Cast<Match>().Select(m => m.Groups[1].Value));
            return false;
        }
        ReadOtherNames(content, at, word);
        if (where is "class" or "classes")
        {
            Inside(at, () => ReadClassList(content, NameState.Use, joinedBefore, joinedAfter, where == "classes"));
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
            foreach (Match m in Word.Matches(content))
                if (_names.Paired.ContainsKey(m.Value))
                    _group!.Pending.Add((at + m.Index + _shift, m.Value, NameState.Maybe, false));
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
                && (m.Value == word || Back(content, BackSpace(content, m.Index), 4) == "var("
                    || Has(content, ":", PastSpace(content, m.Index + m.Length, content.Length), content.Length)))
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
                    // The app's own field or parameter can have the name of a type that went: SednaUi, of the type ISednaUi.
                    if (!Receivers().Contains(word) || Declares(word, word)) Add(at, "csharp", NameState.Use, name);
                }
                else if (name.Extends is { } extends)
                {
                    if (CalledOn(t, at, word.Length, holder, extends) is { } state) Add(at, "csharp", state, name);
                }
                else if (t.Substring(Math.Max(0, at - 80), at - Math.Max(0, at - 80)).TrimEnd().EndsWith(".", StringComparison.Ordinal))
                {
                    // Another type can have a member of that name: the file has to name the library's.
                    Add(at, "csharp", Present.Contains(holder) ? NameState.Use : NameState.Text, name);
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

    /// <summary>
    /// What a member with the name of a removed extension method is, by what it is called on, or null for the app's own.
    /// </summary>
    /// <remarks>
    /// The type itself, and what the file declares with the extended type, are certain. What it declares with
    /// another type is the app's. A receiver from another file (an @inject in _Imports.razor) counts when it is
    /// named after the type, as Nav is after NavigationManager; any other is only listed.
    /// </remarks>
    private NameState? CalledOn(string t, int at, int length, string holder, string extends)
    {
        var before = Back(t, at, 80).TrimEnd();
        if (!before.EndsWith(".", StringComparison.Ordinal)) return null;
        var receiver = Receiver.Match(before).Groups[1].Value;
        if (receiver == holder || receiver == extends) return NameState.Use;
        if (Receivers().Contains(receiver)) return Declares(receiver, extends) ? NameState.Use : null;
        if (!Has(t, "(", PastSpace(t, at + length, t.Length), t.Length)) return null; // a property, or a method that is only named
        static string Start(string name) => name.TrimStart('_').ToLowerInvariant() is { Length: > 3 } lower ? lower.Substring(0, 3) : name.TrimStart('_').ToLowerInvariant();
        return Start(receiver) == Start(extends) ? NameState.Use : NameState.Text;
    }

    /// <summary>Every name the file declares: a field, a parameter, a variable, an injected service, a type.</summary>
    private HashSet<string> Receivers()
    {
        if (_receivers is not null) return _receivers;
        _declared = [];
        foreach (var pattern in new[] { Declared, Injected })
            foreach (Match m in pattern.Matches(_text))
                _declared.Add((m.Groups[2].Value, m.Groups[1].Value.Substring(m.Groups[1].Value.LastIndexOf('.') + 1)));
        foreach (Match m in OwnType.Matches(_text)) _declared.Add((m.Groups[1].Value, m.Groups[1].Value));
        return _receivers = [.. _declared.Select(d => d.Name)];
    }

    private bool Declares(string name, string type) => Receivers().Contains(name) && _declared!.Contains((name, type));

    /// <summary>What a string in code is, and whether it is joined to what stands before and after.</summary>
    /// <returns>
    /// "class", "classes" (a call that changes the list of an element named elsewhere), "selector", "name" (of an attribute), "other" (an id, an address, a key, text), or
    /// "" where the code does not say.
    /// </returns>
    private (string Where, bool Before, bool After) ContextOf(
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
    private string Callee(string mask, int paren)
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
        Spend(paren - start);
        return mask.Substring(start, end - start);
    }

    /// <summary>What a string handed to a call is, or null where the call only passes it on.</summary>
    private static string? CalledAs(string path, Literal? previous, int paren, int offset)
    {
        var name = LastName.Split(path).Last();
        if (ClassListCall.IsMatch(path) || ClassCall.IsMatch(name)) return "classes";
        if (AttributeCall.IsMatch(name)) return previous is null || previous.Open - offset < paren ? "name" : "other";
        if (SelectorCall.IsMatch(name)) return "selector";
        if (ClassName.IsMatch(name)) return "class";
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
    private Literal? ReadLiteral(string t, int i, int b, bool cs)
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
            Spend(1);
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
    private int Closing(string t, int i, int b)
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
            Spend(1);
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

    private int Past(string t, string mark, int i, int b)
    {
        var end = i < b ? t.IndexOf(mark, i, b - i, StringComparison.Ordinal) : -1;
        Spend((end < 0 ? b : end) - i);
        return end < 0 ? b : end + mark.Length;
    }

    private static int BackSpace(string t, int end)
    {
        while (end > 0 && char.IsWhiteSpace(t[end - 1])) end--;
        return end;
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
    private int PastQuote(string t, int i, int b)
    {
        var at = i + 1;
        while (at < b && t[at] != t[i] && t[at] is not ('\r' or '\n')) at += t[at] == '\\' ? 2 : 1;
        Spend(at - i);
        return at < b && t[at] == t[i] ? at + 1 : i + 1;
    }

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool IsClassAttribute(string name) =>
        name.EndsWith("class", StringComparison.OrdinalIgnoreCase) && name.IndexOf('-') < 0 && name.IndexOf(':') < 0;

    private static bool IsUse(string tag, string name) =>
        tag.Equals("use", StringComparison.OrdinalIgnoreCase) && name.ToLowerInvariant() is "href" or "xlink:href";
}
