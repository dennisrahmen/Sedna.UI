using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// A catalogue page's prerendered HTML as Markdown: what <c>/&lt;route&gt;.md</c>, a request
/// that asks for <c>text/markdown</c> and <c>/llms-full.txt</c> answer with.
/// </summary>
/// <remarks>
/// <para>
/// Reads the page's <c>&lt;main&gt;</c> and nothing around it. A demo is left out, because its
/// markup is the code block printed under it; a control, an icon and a heading's link icon are
/// left out, because they are chrome. A code block keeps its source verbatim, fenced in the
/// language <c>CatCode</c> writes as <c>data-lang</c>.
/// </para>
/// <para>
/// No package, as with <c>GuideMarkdown</c>: the input is HTML this app renders, so the parser
/// only has to read what Blazor writes — every element closed, void elements bare — and an
/// element it does not know is a block.
/// </para>
/// </remarks>
internal static partial class HtmlMarkdown
{
    [GeneratedRegex("""<!--.*?-->|<(script|style|template)\b[^>]*>.*?</\1\s*>|<(/?)([a-zA-Z][a-zA-Z0-9-]*)((?:[^>"']|"[^"]*"|'[^']*')*?)(/?)>|[^<]+|<""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Token();

    [GeneratedRegex("""([a-zA-Z_:][-a-zA-Z0-9_:.]*)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s"'>]+)))?""")]
    private static partial Regex Attribute();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExtraBlankLines();

    [GeneratedRegex(@"[ \t]+\n")]
    private static partial Regex TrailingSpace();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static readonly HashSet<string> Void = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };

    private static readonly HashSet<string> Inline = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "abbr", "b", "cite", "code", "data", "del", "dfn", "em", "i", "ins", "kbd", "label", "mark",
        "output", "q", "s", "samp", "small", "span", "strong", "sub", "sup", "time", "u", "var", "br", "img",
    };

    /// <summary>Elements that are interface, not content.</summary>
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "button", "canvas", "dialog", "iframe", "input", "select", "svg", "textarea", "video", "audio", "picture",
        "object", "meter", "progress",
    };

    /// <summary>Classes whose element is a demo or chrome around the text.</summary>
    private static readonly string[] SkippedClasses = ["ex-demo", "cat-anchor", "code-block-lip", "cat-tier"];

    /// <summary>
    /// The page's <c>&lt;main&gt;</c> as Markdown, with every link made absolute against
    /// <paramref name="site"/>. Null when the HTML has no <c>&lt;main&gt;</c>.
    /// </summary>
    public static string? FromPage(string html, string site)
    {
        var main = Find(Parse(html), n => n.Name == "main");
        if (main is null)
            return null;

        var text = new Writer(site).Blocks(main.Children);
        text = TrailingSpace().Replace(text, "\n");
        return ExtraBlankLines().Replace(text, "\n\n").Trim() + "\n";
    }

    private sealed class Node(string name, Dictionary<string, string> attributes)
    {
        public string Name { get; } = name;
        public Dictionary<string, string> Attributes { get; } = attributes;
        public List<Node> Children { get; } = [];
        public string? Text { get; init; }

        public string? Attr(string name) => Attributes.GetValueOrDefault(name);

        public bool HasClass(string name) =>
            Attr("class") is { } classes && classes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(name);
    }

    private static Node Parse(string html)
    {
        var root = new Node("#root", []);
        var stack = new List<Node> { root };

        foreach (Match m in Token().Matches(html))
        {
            var token = m.Value;
            if (token.StartsWith("<!--", StringComparison.Ordinal) || m.Groups[1].Success)
                continue;

            if (!m.Groups[3].Success)
            {
                stack[^1].Children.Add(new Node("#text", []) { Text = WebUtility.HtmlDecode(token) });
                continue;
            }

            var name = m.Groups[3].Value.ToLowerInvariant();
            if (m.Groups[2].Value == "/")
            {
                // Close the nearest open element of that name; a stray close tag is ignored.
                var at = stack.FindLastIndex(n => n.Name == name);
                if (at > 0)
                    stack.RemoveRange(at, stack.Count - at);
                continue;
            }

            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match a in Attribute().Matches(m.Groups[4].Value))
            {
                var value = a.Groups[2].Success ? a.Groups[2].Value
                    : a.Groups[3].Success ? a.Groups[3].Value
                    : a.Groups[4].Value;
                attributes[a.Groups[1].Value] = WebUtility.HtmlDecode(value);
            }

            var node = new Node(name, attributes);
            stack[^1].Children.Add(node);
            if (!Void.Contains(name) && m.Groups[5].Value != "/")
                stack.Add(node);
        }

        return root;
    }

    private static Node? Find(Node node, Func<Node, bool> match)
    {
        if (match(node))
            return node;
        foreach (var child in node.Children)
        {
            if (Find(child, match) is { } found)
                return found;
        }
        return null;
    }

    private static string RawText(Node node) =>
        node.Text ?? string.Concat(node.Children.Select(RawText));

    private sealed class Writer(string site)
    {
        private static bool IsSkipped(Node n) =>
            Skipped.Contains(n.Name)
            || n.Attr("aria-hidden") == "true"
            || (n.Attributes.TryGetValue("hidden", out var hidden) && hidden != "until-found")
            || n.Attr("role") == "tablist"
            || SkippedClasses.Any(n.HasClass);

        private static bool IsInline(Node n) => n.Name == "#text" || Inline.Contains(n.Name);

        /// <summary>A run of nodes as blocks, each run of inline nodes a paragraph.</summary>
        public string Blocks(IReadOnlyCollection<Node> nodes)
        {
            // Links with nothing between them are a list: on the page each has a line of its own.
            var shown = nodes.Where(n => n.Name == "#text" ? !string.IsNullOrWhiteSpace(n.Text) : !IsSkipped(n)).ToList();
            var links = shown.Count > 1 && shown.TrueForAll(n => n.Name == "a");

            var output = new StringBuilder();
            var run = new StringBuilder();

            void Flush()
            {
                var paragraph = run.ToString().Trim();
                if (paragraph.Length > 0)
                    output.Append("\n\n").Append(paragraph).Append("\n\n");
                run.Clear();
            }

            var inList = false;
            foreach (var node in nodes)
            {
                if (node.Name != "#text" && IsSkipped(node))
                    continue;

                // A link that holds blocks is a tile: one item of a list of its neighbours.
                if (node.Name == "a" && (links || HoldsBlocks(node)))
                {
                    Flush();
                    var item = InlineOf(node).Trim();
                    if (item.Length > 0)
                    {
                        output.Append(inList ? "" : "\n\n").Append("- ").Append(item).Append('\n');
                        inList = true;
                    }
                    continue;
                }

                if (IsInline(node))
                {
                    if (inList && node.Name == "#text" && string.IsNullOrWhiteSpace(node.Text))
                        continue;
                    inList = false;
                    run.Append(InlineOf(node));
                    continue;
                }
                inList = false;
                Flush();
                output.Append(Block(node));
            }
            Flush();
            return output.ToString();
        }

        private static bool HoldsBlocks(Node node) =>
            node.Children.Any(c => c.Name != "#text" && !IsSkipped(c) && (!IsInline(c) || HoldsBlocks(c)));

        private string Block(Node node)
        {
            switch (node.Name)
            {
                case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                    var level = node.Name[1] - '0';
                    return $"\n\n{new string('#', level)} {Inlines(node.Children).Trim()}\n\n";

                case "p":
                    return $"\n\n{Inlines(node.Children).Trim()}\n\n";

                case "pre":
                    return Fence(RawText(node), node.Attr("data-lang"));

                case "ul" or "ol":
                    return List(node);

                case "table":
                    return Table(node);

                case "blockquote":
                    var quoted = Blocks(node.Children).Trim();
                    return "\n\n" + string.Join("\n", quoted.Split('\n').Select(l => l.Length == 0 ? ">" : "> " + l)) + "\n\n";

                case "hr":
                    return "\n\n---\n\n";

                case "dt" or "summary":
                    return $"\n\n**{Inlines(node.Children).Trim()}**\n\n";

                default:
                    return Blocks(node.Children);
            }
        }

        private static string Fence(string code, string? lang)
        {
            code = code.Replace("\r\n", "\n", StringComparison.Ordinal).Trim('\n');
            var longest = Regex.Matches(code, "`+").Select(m => m.Length).DefaultIfEmpty(0).Max();
            var fence = new string('`', Math.Max(3, longest + 1));
            return $"\n\n{fence}{lang}\n{code}\n{fence}\n\n";
        }

        private string List(Node node)
        {
            var ordered = node.Name == "ol";
            var items = new StringBuilder("\n\n");
            var number = 1;
            foreach (var item in node.Children.Where(c => c.Name == "li" && !IsSkipped(c)))
            {
                var marker = ordered ? $"{number++}. " : "- ";
                var body = ExtraBlankLines().Replace(Blocks(item.Children).Trim(), "\n\n");
                if (body.Length == 0)
                    continue;
                var indent = new string(' ', marker.Length);
                var lines = body.Split('\n');
                items.Append(marker).Append(lines[0]).Append('\n');
                foreach (var line in lines.Skip(1))
                    items.Append(line.Length == 0 ? "" : indent + line).Append('\n');
            }
            return items.Append('\n').ToString();
        }

        private string Table(Node node)
        {
            var rows = new List<List<string>>();
            Collect(node);

            void Collect(Node n)
            {
                foreach (var child in n.Children)
                {
                    if (child.Name == "tr")
                    {
                        rows.Add(child.Children
                            .Where(c => c.Name is "th" or "td")
                            .Select(c => Whitespace().Replace(Inlines(c.Children), " ").Trim().Replace("|", "\\|", StringComparison.Ordinal))
                            .ToList());
                    }
                    else if (child.Name is "thead" or "tbody" or "tfoot")
                    {
                        Collect(child);
                    }
                }
            }

            if (rows.Count == 0)
                return string.Empty;

            var width = rows.Max(r => r.Count);
            foreach (var row in rows)
                row.AddRange(Enumerable.Repeat(string.Empty, width - row.Count));

            var table = new StringBuilder("\n\n");
            table.Append("| ").Append(string.Join(" | ", rows[0])).Append(" |\n");
            table.Append('|').Append(string.Concat(Enumerable.Repeat(" --- |", width))).Append('\n');
            foreach (var row in rows.Skip(1))
                table.Append("| ").Append(string.Join(" | ", row)).Append(" |\n");
            return table.Append('\n').ToString();
        }

        private string Inlines(IEnumerable<Node> nodes) =>
            string.Concat(nodes.Where(n => n.Name == "#text" || !IsSkipped(n)).Select(InlineOf));

        private string InlineOf(Node node)
        {
            if (node.Name == "#text")
                return Whitespace().Replace(node.Text ?? string.Empty, " ");

            if (IsSkipped(node))
                return string.Empty;

            switch (node.Name)
            {
                case "code" or "kbd" or "samp":
                    var code = Whitespace().Replace(RawText(node), " ");
                    if (code.Trim().Length == 0)
                        return code;
                    var ticks = code.Contains('`', StringComparison.Ordinal) ? "``" : "`";
                    var pad = code.StartsWith('`') || code.EndsWith('`') ? " " : "";
                    return ticks + pad + code + pad + ticks;

                case "strong" or "b":
                    return Wrap("**", Inlines(node.Children));

                case "em":
                    return Wrap("*", Inlines(node.Children));

                case "i":
                    // An icon font's glyph is an empty <i>; text in one is emphasis.
                    return Wrap("*", Inlines(node.Children));

                case "br":
                    return "\n";

                case "img":
                    var alt = node.Attr("alt");
                    return string.IsNullOrWhiteSpace(alt) || node.Attr("src") is not { } src
                        ? string.Empty
                        : $"![{alt}]({Absolute(src)})";

                case "a":
                    var text = Inlines(node.Children).Trim();
                    var href = node.Attr("href");
                    if (text.Length == 0)
                        text = node.Attr("aria-label") ?? string.Empty;
                    if (text.Length == 0)
                        return string.Empty;
                    return string.IsNullOrEmpty(href) || href == "#" || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                        ? text
                        : $"[{text}]({Absolute(href)})";

                default:
                    // An inline element holding blocks — a tile that is one link — keeps them as text.
                    return node.Children.Any(c => c.Name != "#text" && !IsInline(c))
                        ? " " + Whitespace().Replace(Blocks(node.Children), " ").Trim() + " "
                        : Inlines(node.Children);
            }
        }

        private static string Wrap(string mark, string text)
        {
            var trimmed = text.Trim();
            if (trimmed.Length == 0)
                return text;
            var lead = text.Length > text.TrimStart().Length ? " " : "";
            var tail = text.Length > text.TrimEnd().Length ? " " : "";
            return lead + mark + trimmed + mark + tail;
        }

        /// <summary>A link as written under <c>&lt;base href="/"&gt;</c>, made absolute.</summary>
        private string Absolute(string href)
        {
            if (Uri.TryCreate(href, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https" or "mailto")
                return href;
            return new Uri(new Uri(site), href).ToString();
        }
    }
}
