using System.Text.RegularExpressions;

namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// Locates the shipped assets on disk and provides the small amount of CSS
/// parsing the guard tests need.
/// </summary>
/// <remarks>
/// The tests read the real files rather than a copy: a test asserting things
/// about a duplicate of the stylesheet proves nothing about what ships.
/// </remarks>
internal static class Assets
{
    /// <summary>Repository root — the directory holding the solution file.</summary>
    public static string RepoRoot { get; } = FindRepoRoot();

    public static string ProjectDir => Path.Combine(RepoRoot, "src", "Sedna.UI");
    public static string WwwrootDir => Path.Combine(ProjectDir, "wwwroot");

    /// <summary>The commented copy of a generated bundle, which ships under readable/ in the
    /// package and is never served. The served copy is the same text without comments.</summary>
    public static string Readable(string fileName) => Path.Combine(ProjectDir, "readable", fileName);
    public static string CssPath => Path.Combine(ProjectDir, "wwwroot", "css", "Sedna.UI.css");
    public static string JsPath => Path.Combine(ProjectDir, "wwwroot", "js", "Sedna.UI.js");
    public static string GraphJsPath => Path.Combine(ProjectDir, "wwwroot", "js", "Sedna.UI.graph.js");
    public static string BootJsPath => Path.Combine(ProjectDir, "wwwroot", "js", "Sedna.UI.boot.js");
    public static string TokensPath =>
        Path.Combine(ProjectDir, "wwwroot", "tokens", "Sedna.UI.tokens.json");
    public static string IconCssPath =>
        Path.Combine(ProjectDir, "wwwroot", "lib", "remixicon", "remixicon.css");

    public static string Css => File.ReadAllText(CssPath);

    /// <summary>
    /// The shipped file a URL path names — <c>/js/Sedna.UI.graph.js</c> is
    /// <c>wwwroot/js/Sedna.UI.graph.js</c> — or null when there is none. A path that
    /// climbs out of <c>wwwroot</c> is none.
    /// </summary>
    public static string? WwwrootFile(string urlPath)
    {
        var relative = Uri.UnescapeDataString(urlPath).TrimStart('/');
        if (relative.Length == 0) return null;
        var root = Path.GetFullPath(WwwrootDir) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
    }

    /// <summary>
    /// The media type a web server sends for a shipped file. A module script is refused
    /// under any type that is not JavaScript, so the graph's import depends on this.
    /// </summary>
    public static string ContentTypeOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".js" or ".mjs" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".json" => "application/json; charset=utf-8",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        ".ico" => "image/x-icon",
        ".woff2" => "font/woff2",
        ".woff" => "font/woff",
        ".txt" => "text/plain; charset=utf-8",
        ".html" => "text/html; charset=utf-8",
        _ => "application/octet-stream",
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Sedna.UI.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            $"Could not find Sedna.UI.slnx above {AppContext.BaseDirectory}.");
    }

    /// <summary>
    /// Blanks out /* … */ comments so prose about colours is never scanned as
    /// CSS, keeping every newline so reported line numbers still match the file.
    /// </summary>
    public static string StripComments(string css) =>
        Regex.Replace(
            css,
            @"/\*.*?\*/",
            m => new string('\n', m.Value.Count(c => c == '\n')),
            RegexOptions.Singleline);

    /// <summary>
    /// A token block: a rule whose selector is <c>:root</c> plus zero or more
    /// attribute filters and nothing else — <c>:root</c>,
    /// <c>:root[data-variant="light"]</c>, <c>:root[data-variant="light"][data-cvd="1"]</c>.
    /// A selector with a descendant (<c>:root[data-density="compact"] .table</c>) is
    /// a normal rule, not a token block.
    /// </summary>
    private static readonly Regex TokenBlockPattern = new(
        @"(?<selector>:root(?:\[[^\]]*\]|:not\(\[[^\]]*\]\))*)\s*\{(?<body>[^{}]*)\}",
        RegexOptions.Compiled);

    public static IEnumerable<(string Selector, string Body)> TokenBlocks(string css) =>
        TokenBlockPattern.Matches(css)
            .Select(m => (m.Groups["selector"].Value, m.Groups["body"].Value));

    /// <summary>
    /// Every line with the token blocks masked out, and its real 1-based line number
    /// so a failure message points at somewhere that exists.
    /// </summary>
    /// <remarks>
    /// Masks by character range rather than skipping whole lines. Skipping the line
    /// exempted anything sharing a line with a token block — most reachably the
    /// closing brace, where `} .btn { color: red }` would never be scanned. Lengths
    /// and newlines are preserved so line numbers still match the file.
    /// </remarks>
    public static IEnumerable<(string Line, int Number)> LinesOutsideTokenBlocks(string css)
    {
        var masked = new System.Text.StringBuilder(css);
        foreach (var block in TokenBlockPattern.Matches(css).Cast<Match>())
            for (var i = block.Index; i < block.Index + block.Length; i++)
                if (masked[i] != '\n') masked[i] = ' ';

        var number = 0;
        foreach (var line in masked.ToString().Split('\n'))
        {
            number++;
            if (line.Trim().Length > 0) yield return (line, number);
        }
    }

    /// <summary>
    /// Every <c>@media</c> block as (condition, body), matched by counting braces
    /// rather than by regex, so a nested rule inside the block does not truncate it.
    /// </summary>
    public static IEnumerable<(string Condition, string Body)> MediaBlocks(string css) => AtBlocks(css, "media");

    /// <summary>The same for any block at-rule — <c>@container</c>.</summary>
    public static IEnumerable<(string Condition, string Body)> AtBlocks(string css, string atRule)
    {
        foreach (var open in Regex.Matches(css, "@" + atRule + @"([^{]*)\{").Cast<Match>())
        {
            var depth = 1;
            var i = open.Index + open.Length;
            while (i < css.Length && depth > 0)
            {
                if (css[i] == '{') depth++;
                else if (css[i] == '}') depth--;
                i++;
            }

            // depth 0 means we found the matching brace; i is one past it.
            if (depth == 0)
            {
                var bodyStart = open.Index + open.Length;
                yield return (open.Groups[1].Value.Trim(), css[bodyStart..(i - 1)]);
            }
        }
    }

    /// <summary>
    /// Rules opening directly inside a block body as (selector, body), ignoring
    /// anything nested deeper. Used to ask "does this block style anything, or only
    /// remap tokens on :root?".
    /// </summary>
    public static IEnumerable<(string Selector, string Body)> TopLevelRules(string blockBody)
    {
        var depth = 0;
        var start = 0;
        var selector = string.Empty;
        var bodyStart = 0;

        for (var i = 0; i < blockBody.Length; i++)
        {
            if (blockBody[i] == '{')
            {
                if (depth == 0)
                {
                    selector = blockBody[start..i].Trim();
                    bodyStart = i + 1;
                }

                depth++;
            }
            else if (blockBody[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    yield return (selector, blockBody[bodyStart..i]);
                    start = i + 1;
                }
            }
        }
    }

    /// <summary>
    /// Collapses runs of whitespace, so a wrapped selector or declaration reports on one
    /// line and compares equal to its single-line form.
    /// </summary>
    public static string Squash(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    /// <summary>Every custom property declared anywhere in the sheet.</summary>
    public static ISet<string> DeclaredCustomProperties(string css) =>
        Regex.Matches(css, @"(?<![\w-])(--[a-z0-9-]+)\s*:", RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>One part of the stylesheet as it is written, comments included.</summary>
    public static string CssPart(string name) => File.ReadAllText(Path.Combine(ProjectDir, "css-parts", name));

    /// <summary>The selectors of a selector list, split at the commas outside any bracket.</summary>
    public static IEnumerable<string> SplitSelectors(string list)
    {
        var depth = 0;
        var current = new System.Text.StringBuilder();
        foreach (var c in list)
        {
            if (c == '(') depth++;
            if (c == ')') depth--;
            if (c == ',' && depth == 0)
            {
                if (current.ToString().Trim() is { Length: > 0 } s) yield return s;
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        if (current.ToString().Trim() is { Length: > 0 } last) yield return last;
    }

    /// <summary>Every custom property referenced through var().</summary>
    public static ISet<string> ReferencedCustomProperties(string css) =>
        Regex.Matches(css, @"var\(\s*(--[a-z0-9-]+)", RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The <c>@layer</c> preludes — the ordering statement and each block's opener.
    /// </summary>
    /// <remarks>
    /// The layer names are dotted, so a class-selector regex reads <c>sedna.paint</c> as
    /// <c>.paint</c>. Stripping the preludes removes six phantom classes without a
    /// hand-maintained list of them, which would drift the moment a layer is added.
    /// </remarks>
    private static readonly Regex LayerPrelude = new(@"@layer[^{;]*[;{]", RegexOptions.Compiled);

    /// <summary>
    /// Every distinct class name appearing in a selector. Pass comment-stripped CSS.
    /// </summary>
    /// <remarks>
    /// This is the definition behind the "CSS classes" figure on the catalogue landing
    /// page, so it has to count classes and nothing else. It still counts a class the
    /// library only styles rather than owns — the Blazor reconnect states — because
    /// they are genuinely classes in the sheet; a caller that cares about ownership
    /// filters them itself.
    /// </remarks>
    public static ISet<string> ClassSelectors(string css) =>
        Regex.Matches(LayerPrelude.Replace(css, string.Empty), @"\.(-?[a-z][a-z0-9-]*)",
                RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Icon classes that actually carry a glyph, which is what "bundled icons" means.
    /// </summary>
    /// <remarks>
    /// Counting every <c>.ri-*</c> selector instead includes the 16 sizing utilities —
    /// <c>.ri-lg</c>, <c>.ri-fw</c>, <c>.ri-2x</c> and the rest — which are not icons.
    /// That is how the landing page came to advertise 3,245 of them.
    /// </remarks>
    public static ISet<string> IconGlyphClasses(string iconCss) =>
        Regex.Matches(iconCss, @"\.(ri-[a-z0-9-]+):before", RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
}
