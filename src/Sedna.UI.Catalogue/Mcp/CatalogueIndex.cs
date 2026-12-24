using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Components.Docs;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>One example, as the MCP server sees it.</summary>
internal sealed record IndexedExample(
    string Id,
    string Page,
    string Route,
    string Title,
    string Blurb,
    string Markup,
    string Language,
    bool Live,
    IReadOnlyList<string> Classes,
    IReadOnlyList<string> Ids,
    IReadOnlyList<string> Members)
{
    /// <summary>The <c>data-*</c> attributes the markup carries — the script's behaviours are
    /// switched on by them, and an agent asks for one by its attribute.</summary>
    public IReadOnlyList<string> Attributes { get; init; } = [];

    /// <summary>The heading the example stands under. A companion file adds its name to the title and
    /// has no heading of its own: it stands under that of the example that presents it.</summary>
    public string Heading { get; init; } = Title;

    /// <summary>The example's section on its page, as a goal names a place: <c>/table#sorting</c>.</summary>
    public string Place => $"{Route}#{Slug.From(Heading)}";
}

/// <summary>One CSS class, with what the stylesheet actually says about it.</summary>
/// <param name="Declarations">The rules that say most about it, its own first.</param>
/// <param name="Parts">The other classes its name begins: <c>.card-head</c> for <c>.card</c>.</param>
internal sealed record IndexedClass(
    string Name,
    string Layer,
    string Declarations,
    IReadOnlyList<string> Parts,
    IReadOnlyList<string> UsedByExamples)
{
    /// <summary>How many rules name it beside those in <see cref="Declarations"/>.</summary>
    public int MoreRules { get; init; }

    /// <summary>What search reads: every rule about it, uncapped — the rules that name only
    /// a few classes where it has any.</summary>
    public string AllDeclarations { get; init; } = Declarations;

    /// <summary>Its family, variants and states, from <c>Data/class-states.json</c>.</summary>
    public ClassStates States { get; init; } = ClassStates.None;

    /// <summary>The page whose examples use it most, or empty when none does.</summary>
    public string Page { get; init; } = string.Empty;
}

/// <summary>
/// One class's variants and states, as <c>build/class-states.sh</c> derives them from the
/// stylesheet: the block it belongs to, the block's modifiers, and what is written on the same
/// compound as the class — attribute selectors, state pseudo-classes and other classes.
/// </summary>
internal sealed record ClassStates(
    string Family,
    IReadOnlyList<string> Variants,
    IReadOnlyList<string> Attributes,
    IReadOnlyList<string> PseudoClasses,
    IReadOnlyList<string> CombinedWith)
{
    public static ClassStates None { get; } = new(string.Empty, [], [], [], []);
}

/// <summary>
/// Everything the MCP server can answer questions about, built once at startup
/// from the embedded example sources, the embedded pages, and the shipped
/// stylesheet.
/// </summary>
/// <remarks>
/// Nothing here is hand-listed. The examples come from the same embedded resources
/// the pages render, and the classes come from the stylesheet the app serves — so
/// an agent cannot be told about markup that is not on the site, or about a class
/// the sheet does not define.
/// </remarks>
internal sealed class CatalogueIndex
{
    private static readonly Regex ExampleTag = new(
        """<Cat(?<kind>Example|Snippet)\s+(?<attrs>[^>]*?)/?>""",
        RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex Attribute = new(
        @"(?<name>\w+)=""(?<value>[^""]*)""", RegexOptions.Compiled);

    private static readonly Regex ClassAttribute = new(
        @"class=""(?<value>[^""@]*)""", RegexOptions.Compiled);

    /// <summary>A class name written in prose, e.g. <c>`.spotlight-lock` goes on body</c>.</summary>
    /// <remarks>
    /// The lookbehind is what keeps <c>sednaUi.spotlight</c> and <c>ids.Length</c> out
    /// of it; the rest is kept out by matching against what the stylesheet declares.
    /// </remarks>
    private static readonly Regex MentionedClass = new(
        @"(?<![\w-])\.(-?[a-zA-Z][a-zA-Z0-9-]*)", RegexOptions.Compiled);

    private readonly HashSet<string> _declared;

    public CatalogueIndex(IWebHostEnvironment environment)
    {
        RawStylesheet = ReadStaticAsset(environment, "css/Sedna.UI.css");

        // Classes first, without their usage: an example's class list is matched
        // against what the sheet declares, and the usage is the same relation read
        // the other way round. One extraction of "what does this stylesheet declare",
        // not two.
        var (declaredClasses, declaredIds) = BuildSelectors(RawStylesheet);
        PublicApi = ReadPublicApi();
        Examples = BuildExamples(
            declaredClasses.Select(c => c.Name).ToHashSet(StringComparer.Ordinal), PublicApi);
        var states = ReadClassStates();
        _examples = Examples.ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);
        Classes = WithUsage(declaredClasses, Examples, e => e.Classes)
            .Select(c => c with { States = states.GetValueOrDefault(c.Name, ClassStates.None), Page = PageOf(c) })
            .ToList();
        _declared = Classes.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        ClassStateNames = states.Keys.ToHashSet(StringComparer.Ordinal);
        Ids = WithUsage(declaredIds, Examples, e => e.Ids);
        Tokens = ReadTokens(environment);
        TokenNames = Tokens.RootElement.GetProperty("blocks").EnumerateArray()
            .SelectMany(b => b.GetProperty("tokens").EnumerateObject().Select(t => t.Name))
            .ToHashSet(StringComparer.Ordinal);
        RootTokens = Tokens.RootElement.GetProperty("blocks").EnumerateArray()
            .First(b => b.GetProperty("selector").GetString() == ":root").GetProperty("tokens").EnumerateObject()
            .Select(t => KeyValuePair.Create(t.Name, t.Value.GetString() ?? string.Empty)).ToList();

        // The names with a glyph, and beside them the ones that only size or space an icon.
        var icons = ReadStaticAsset(environment, "lib/remixicon/remixicon.css");
        IconNames = IconGlyph.Matches(icons).Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Icons = IconClass.Matches(icons).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
    }

    private readonly Dictionary<string, IndexedExample> _examples;

    private static readonly Regex IconGlyph = new(@"\.(ri-[a-z0-9-]+):+before", RegexOptions.Compiled);
    private static readonly Regex IconClass = new(@"\.(ri-[a-z0-9-]+)", RegexOptions.Compiled);

    /// <summary>Every Remix Icon class the bundled icon font declares, <c>ri-fw</c> and
    /// <c>ri-2x</c> among them, for <c>check_markup</c>.</summary>
    public IReadOnlySet<string> Icons { get; }

    /// <summary>The icons themselves, in alphabetical order.</summary>
    public IReadOnlyList<string> IconNames { get; }

    /// <summary>Every token the export names, in any block.</summary>
    public IReadOnlySet<string> TokenNames { get; }

    /// <summary>The tokens of the first <c>:root</c> block with their values: the light theme's.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> RootTokens { get; }

    /// <summary>The shipped stylesheet, verbatim — served as an MCP resource.</summary>
    public string RawStylesheet { get; }

    public IReadOnlyList<IndexedExample> Examples { get; }

    public IReadOnlyList<IndexedClass> Classes { get; }

    /// <summary>Every class <c>Data/class-states.json</c> describes — for the test that holds it
    /// to the stylesheet.</summary>
    public IReadOnlySet<string> ClassStateNames { get; }

    /// <summary>
    /// The <c>#id</c> selectors the stylesheet declares — today only Blazor's own
    /// <c>#blazor-error-ui</c>, which every host page carries.
    /// </summary>
    /// <remarks>
    /// Indexed for one reason: <c>describe_class</c> answering <c>notFound</c> to
    /// <c>#blazor-error-ui</c> read as "the library does not style that" rather than
    /// "this tool indexes classes", and an agent then wrote its own twenty lines for a
    /// rule the sheet already ships. A tool that cannot see something must say so
    /// rather than report nothing.
    /// </remarks>
    public IReadOnlyList<IndexedClass> Ids { get; }

    /// <summary>The token export, verbatim — an ordered array of blocks.</summary>
    public JsonDocument Tokens { get; }

    /// <summary>
    /// Every public C# type and member the library exports, as <c>Type</c> and
    /// <c>Type.Member</c>.
    /// </summary>
    /// <remarks>
    /// Read by reflection from the assembly this app has actually referenced, which
    /// makes it the truth about the surface — and it is deliberately a SECOND
    /// implementation of the same question <c>build/api-inventory.sh</c> answers by
    /// parsing source across every tag. Reflection cannot see an old tag and the parser
    /// cannot see the compiler's view, so <c>McpVersionTests</c> holds the two against
    /// each other at HEAD: a parse that ever drifts from the real surface is reported
    /// rather than quietly attributing a member to the wrong release.
    /// </remarks>
    public IReadOnlySet<string> PublicApi { get; }

    public IndexedExample? Example(string id) => _examples.GetValueOrDefault(id);

    /// <summary>The example at a place on a page, <c>/table#sorting</c>, as a goal names it.</summary>
    public IndexedExample? At(string place) =>
        Examples.Where(e => string.Equals(e.Place, place, StringComparison.OrdinalIgnoreCase))
            // The example itself before its companion file.
            .MinBy(e => e.Title.Length);

    /// <summary>
    /// Whether the stylesheet declares exactly this class, spelled as a <c>class</c> attribute
    /// spells it: a class name is case-sensitive and carries no dot.
    /// </summary>
    public bool Declares(string name) => _declared.Contains(name);

    /// <summary>A class as a person asks for it, with or without the dot and in any case.</summary>
    public IndexedClass? Class(string name)
    {
        // A leading '#' is never a class, however the rest of it reads: without this,
        // `#card` would answer with `.card`'s rules for a selector that matches
        // nothing of the sort.
        if (name.StartsWith('#')) return null;

        var bare = name.TrimStart('.');
        return Classes.FirstOrDefault(c => string.Equals(c.Name, bare, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The rules the stylesheet declares for an <c>#id</c>, if it declares any.</summary>
    public IndexedClass? IdSelector(string name)
    {
        var bare = name.TrimStart('#');
        return Ids.FirstOrDefault(c => string.Equals(c.Name, bare, StringComparison.OrdinalIgnoreCase));
    }

    // ── Examples ────────────────────────────────────────────────────────────

    private static List<IndexedExample> BuildExamples(
        IReadOnlySet<string> declared, IReadOnlySet<string> api)
    {
        var metadata = PageMetadata();
        var members = api.Where(a => a.Contains('.', StringComparison.Ordinal))
            .Select(a => a[(a.LastIndexOf('.') + 1)..]).ToHashSet(StringComparer.Ordinal);
        var examples = new List<IndexedExample>();

        foreach (var resource in ExampleSource.Names)
        {
            // …Examples.Badge.Semantic.razor -> ("Badge", "Semantic", "razor")
            var tail = resource[(resource.IndexOf(".Examples.", StringComparison.Ordinal)
                                 + ".Examples.".Length)..];
            var parts = tail.Split('.');
            if (parts.Length < 3) continue;

            var folder = parts[0];
            var name = parts[1];
            var extension = parts[^1];
            var id = $"{folder}/{name}";

            var markup = ExampleSource.For($"{folder}/{name}.{extension}");
            var meta = metadata.GetValueOrDefault(id);
            // The page that renders it, read off that page's @page directive. Only an example
            // no page renders falls back to the page its folder is named after.
            var route = meta?.Route ?? CataloguePages.All
                .FirstOrDefault(p => string.Equals(PageId(p), folder,
                    StringComparison.OrdinalIgnoreCase))?.Route ?? "/";

            examples.Add(new IndexedExample(
                Id: id,
                Page: meta?.Page ?? folder,
                Route: route,
                Title: meta?.Title ?? Humanise(name),
                Blurb: meta?.Blurb ?? string.Empty,
                Markup: markup,
                Language: extension == "razor" ? "html" : extension,
                Live: extension == "razor",
                Classes: ClassesIn(markup, live: extension == "razor", declared),
                Ids: IdsIn(markup),
                Members: MembersIn(markup, api, members))
            {
                Heading = meta?.Heading ?? Humanise(name),
                Attributes = DataAttributes.Matches(markup).Select(m => m.Value)
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
            });
        }

        return examples.OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
    }

    private sealed record ExampleMeta(string Page, string Route, string Title, string Blurb, string Heading);

    private static readonly Regex PageDirective = new(
        @"^@page\s+""(?<route>[^""]+)""", RegexOptions.Compiled | RegexOptions.Multiline);

    /// <summary>
    /// Each example's title and prose, read out of the page that renders it.
    /// </summary>
    /// <remarks>
    /// A regex over the page source rather than a second hand-kept list. It cannot
    /// silently lose an example: the index is built from the example resources, and
    /// a page tag that fails to match only costs the title, which
    /// <c>McpIndexTests</c> asserts is present for every one.
    /// <para>
    /// An example belongs to the page that renders it, never to the folder it is filed in:
    /// the C# examples all live in <c>Examples/Interop/</c> and are rendered on
    /// <c>/graph-blazor</c>, <c>/workflow-run</c> and <c>/card</c> as well, and the MCP
    /// server's own snippets live in <c>Examples/Mcp/</c> for a page routed
    /// <c>/mcp-server</c>. Filed by folder, those pages answered <c>get_page</c> with no
    /// examples at all. An example two pages render belongs to the one its folder is named
    /// after, and otherwise to the first by route.
    /// </para>
    /// </remarks>
    private static Dictionary<string, ExampleMeta> PageMetadata()
    {
        var assembly = typeof(CatalogueIndex).Assembly;
        var all = new List<(string Id, ExampleMeta Meta)>();

        foreach (var resource in assembly.GetManifestResourceNames()
                     .Where(n => n.Contains(".Components.Pages.", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is null) continue;
            using var reader = new StreamReader(stream);
            var source = reader.ReadToEnd();
            var route = PageDirective.Match(source) is { Success: true } directive
                ? directive.Groups["route"].Value
                : null;
            var page = route is null ? null
                : CataloguePages.All.FirstOrDefault(p => string.Equals(p.Route, route, StringComparison.OrdinalIgnoreCase));
            // A component that is not a registered page — the layout, a shared part — files
            // nothing: its examples belong to whichever page renders them.
            if (page is null) continue;

            foreach (var tag in ExampleTag.Matches(source).Cast<Match>())
            {
                var attrs = Attribute.Matches(tag.Groups["attrs"].Value)
                    .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value,
                        StringComparer.Ordinal);

                string? id = null;
                if (attrs.TryGetValue("TExample", out var type))
                {
                    // "Examples.Badge.Semantic" -> "Badge/Semantic"
                    var parts = type.Split('.');
                    if (parts.Length >= 3) id = $"{parts[^2]}/{parts[^1]}";
                }
                else if (attrs.TryGetValue("Name", out var path))
                {
                    id = Path.ChangeExtension(path, null);
                }

                if (id is null || !attrs.TryGetValue("Title", out var title)) continue;

                var blurb = Blurb(source, tag.Index + tag.Length);
                all.Add((id, new ExampleMeta(PageId(page), page.Route, CatTitle.Plain(title), blurb, CatTitle.Plain(title))));

                // A companion file is printed by the same example, so it is found under
                // that example's page and title rather than as an untitled orphan.
                if (attrs.TryGetValue("Companion", out var companion))
                {
                    var companionId = Path.ChangeExtension(companion, null);
                    all.Add((companionId, new ExampleMeta(
                        PageId(page),
                        page.Route,
                        $"{CatTitle.Plain(title)} — {Path.GetFileName(companion)}",
                        blurb,
                        CatTitle.Plain(title))));
                }
            }
        }

        return all
            .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(x => string.Equals(x.Meta.Page, g.Key.Split('/')[0], StringComparison.OrdinalIgnoreCase))
                      .ThenBy(x => x.Meta.Route, StringComparer.Ordinal)
                      .First().Meta,
                StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Regex InlineTag = new(
        @"</?(?:a|abbr|b|code|em|i|kbd|q|samp|small|span|strong|sub|sup|u|var|CatLink)\b[^>]*>", RegexOptions.Compiled);
    private static readonly Regex AnyTag = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex Space = new(@"\s+", RegexOptions.Compiled);

    // "Live — open each." tells a reader of the page that the demo works; it says nothing about the part.
    private static readonly Regex LiveNote = new(@"^Live\b[^.]{0,60}\.\s+(?=\S)", RegexOptions.Compiled);

    /// <summary>The prose between an example's opening tag and its close, as plain text.</summary>
    private static string Blurb(string source, int from)
    {
        var end = source.IndexOf("</Cat", from, StringComparison.Ordinal);
        // A link inside the prose closes with the same letters.
        while (end >= 0 && string.CompareOrdinal(source, end, "</CatLink", 0, 9) == 0)
            end = source.IndexOf("</Cat", end + 5, StringComparison.Ordinal);
        if (end < 0) return string.Empty;

        var text = AnyTag.Replace(InlineTag.Replace(source[from..end], string.Empty), " ");
        text = WebUtility.HtmlDecode(text).Replace("@@", "@", StringComparison.Ordinal);
        return LiveNote.Replace(Space.Replace(text, " ").Trim(), string.Empty);
    }

    /// <summary>
    /// The library's exported C# surface, by reflection over the referenced assembly.
    /// </summary>
    /// <remarks>
    /// Only what somebody writes in their own code is listed. Everything the compiler
    /// synthesises is skipped — property accessors, operators, records'
    /// <c>Equals</c>/<c>GetHashCode</c>/<c>ToString</c>/<c>Deconstruct</c>/<c>&lt;Clone&gt;$</c>
    /// and <c>EqualityContract</c>, and anything inherited rather than declared — because
    /// none of it appears in an example and none of it is a capability an app waits for a
    /// release to get.
    /// </remarks>
    internal static HashSet<string> ReadPublicApi()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var type in typeof(ISednaUi).Assembly.GetExportedTypes())
        {
            names.Add(type.Name);

            foreach (var member in type.GetMembers(
                         BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static
                         | BindingFlags.DeclaredOnly))
            {
                if (member is MethodBase { IsSpecialName: true }) continue;
                if (member is ConstructorInfo) continue;
                if (Synthesised.Contains(member.Name)) continue;
                if (member.Name.StartsWith('<')) continue;

                names.Add($"{type.Name}.{member.Name}");
            }
        }

        return names;
    }

    /// <summary>Members the compiler writes, which nobody types into an example.</summary>
    private static readonly HashSet<string> Synthesised = new(StringComparer.Ordinal)
    {
        "Equals", "GetHashCode", "ToString", "Deconstruct", "PrintMembers", "EqualityContract",
        "GetType", "Clone",
        // An enum's backing field, which reflection reports as a public instance field
        // of every enum and nobody has ever typed.
        "value__",
    };

    /// <summary>The public C# surface an example writes.</summary>
    /// <remarks>
    /// The same shape as <see cref="ClassesIn"/>, and for the same reason: a
    /// <c>.txt</c> snippet of <c>ISednaUi</c> calls declares no classes at all, so
    /// without this it had no floor and reported itself as shipping in whatever the
    /// newest release happened to be. A mention only counts when the library actually
    /// exports that name, which is what keeps <c>Task</c>, <c>await</c> and an app's own
    /// identifiers out.
    /// </remarks>
    private static List<string> MembersIn(string markup, IReadOnlySet<string> api, HashSet<string> members)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var match in Identifier.Matches(markup).Cast<Match>())
        {
            var name = match.Groups[1].Value;
            // A bare `Group` or `Title` is a word before it is a member, so a member
            // name only counts qualified — `PaletteCommand.Group`, or the type itself.
            if (api.Contains(name)) found.Add(name);
        }

        foreach (var match in QualifiedIdentifier.Matches(markup).Cast<Match>())
        {
            var name = match.Groups[1].Value;
            if (members.Contains(name)) found.Add(name);
        }

        return found.ToList();
    }

    /// <summary>The ids an example's markup carries.</summary>
    /// <remarks>
    /// So that an example is findable by the thing it is about. The error-bar snippet
    /// is about <c>#blazor-error-ui</c> and named it nowhere a search could see, so a
    /// search for that id returned the reconnect banner — a different mechanism, on
    /// the strength of the word "Blazor" in its blurb — and the agent that copied it
    /// styled the wrong element.
    /// </remarks>
    private static List<string> IdsIn(string markup) =>
        IdAttribute.Matches(markup)
            .Select(m => m.Groups["value"].Value)
            .Where(id => id.Length > 0 && !id.Contains('@', StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

    private static readonly Regex DataAttributes = new(
        @"\bdata-[a-z][a-z0-9-]*", RegexOptions.Compiled);

    private static readonly Regex IdAttribute = new(
        @"\bid=""(?<value>[^""]*)""", RegexOptions.Compiled);

    /// <summary>A PascalCase identifier standing on its own — a type name.</summary>
    private static readonly Regex Identifier = new(
        @"(?<![\w.])([A-Z][A-Za-z0-9]*)(?![\w])", RegexOptions.Compiled);

    /// <summary>An identifier reached through something — <c>Ui.ToastAsync</c>, <c>x.Href</c>.</summary>
    private static readonly Regex QualifiedIdentifier = new(
        @"[\w\]\)]\.([A-Z][A-Za-z0-9]*)", RegexOptions.Compiled);

    /// <summary>The classes an example is about.</summary>
    /// <remarks>
    /// A live example applies every class it is about, so its <c>class</c>
    /// attributes are the whole answer. A code-only snippet does not: the JS
    /// snippets name the classes their API puts on the page in prose, and reading
    /// only the attributes reported <c>Spotlight/SpotlightLock</c> as shipping in
    /// the release its <c>.btn</c> markup came from rather than the one that added
    /// <c>.spotlight-lock</c> — an understated <c>since</c>, which is the direction
    /// that gets an agent to copy something its app does not have. A mention only
    /// counts when the stylesheet declares it.
    /// </remarks>
    private static List<string> ClassesIn(string markup, bool live, IReadOnlySet<string> declared)
    {
        IEnumerable<string> found = ClassAttribute.Matches(markup)
            .SelectMany(m => m.Groups["value"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (!live)
        {
            found = found.Concat(MentionedClass.Matches(markup)
                .Select(m => m.Groups[1].Value)
                .Where(declared.Contains));
        }

        return found
            .Where(c => !c.StartsWith("ri-", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();
    }

    // ── Classes ─────────────────────────────────────────────────────────────

    /// <summary>
    /// What the stylesheet declares, in one pass: the classes, and the <c>#id</c>
    /// selectors beside them.
    /// </summary>
    /// <remarks>
    /// One walk, two outputs — an id is found by the same rule walker that finds a
    /// class, so the two answers cannot disagree about what the sheet contains.
    /// </remarks>
    // How many classes a rule may name and still be about each of them, for search.
    private const int Focused = 4;

    /// <summary>How many rules an answer about one class carries.</summary>
    private const int ShownRules = 12;

    private static readonly Regex Comment = new(@"/\*.*?\*/", RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly Regex ClassName = new(@"\.(-?[a-zA-Z][a-zA-Z0-9-]*)", RegexOptions.Compiled);
    private static readonly Regex IdName = new(@"#(-?[a-zA-Z][a-zA-Z0-9-]*)", RegexOptions.Compiled);

    /// <summary>A rule about one name: how much it is about it, lower first, and its text.</summary>
    private readonly record struct Named(CssSelector.About About, bool Focused, string Rule);

    private static (List<IndexedClass> Classes, List<IndexedClass> Ids) BuildSelectors(string rawCss)
    {
        var classes = new Dictionary<string, (string Layer, List<Named> Rules)>(StringComparer.Ordinal);
        var ids = new Dictionary<string, (string Layer, List<Named> Rules)>(StringComparer.Ordinal);

        // Comments out first. The walker takes everything between one rule's closing
        // brace and the next opening brace as the selector, and this stylesheet
        // documents itself heavily — without this, `.accordion` reports a screenful
        // of box-drawing characters as its declaration.
        foreach (var (selector, body, layer, condition) in Rules(Comment.Replace(rawCss, " ")))
        {
            var parts = CssSelector.Parts(Squash(selector));
            var declarations = Squash(body);
            var whole = Rule(string.Join(", ", parts), declarations, condition);

            void Add(Dictionary<string, (string Layer, List<Named> Rules)> to, Regex names, char sigil)
            {
                var named = names.Matches(selector).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
                foreach (var name in named)
                {
                    if (!to.TryGetValue(name, out var found)) to[name] = found = (layer, []);

                    var about = parts.Min(p => CssSelector.Of(p, sigil, name));
                    // A list of selectors is about each name through the selectors that hold it.
                    var text = parts.Count > Focused
                        ? Rule(string.Join(", ", parts.Where(p => CssSelector.Of(p, sigil, name) < CssSelector.About.Excluded)), declarations, condition)
                        : whole;
                    // A rule that names a handful of classes is about them; one that lists
                    // dozens — the forced-colours focus rule — is about none in particular,
                    // and searching it made every class it names an equal hit.
                    found.Rules.Add(new Named(about, named.Count <= Focused, text));
                }
            }

            Add(classes, ClassName, '.');
            Add(ids, IdName, '#');
        }

        return (Selectors(classes, parts: true), Selectors(ids, parts: false));
    }

    /// <summary>One selector family, as the index reports it.</summary>
    /// <remarks>
    /// <c>.card-head</c> is a part of <c>.card</c>, while an id has no such family —
    /// nothing is a part of <c>#blazor-error-ui</c>, and reporting one would invent a
    /// relationship the sheet does not have.
    /// </remarks>
    private static List<IndexedClass> Selectors(
        Dictionary<string, (string Layer, List<Named> Rules)> found, bool parts)
    {
        // Ordinal order puts every name behind the one that begins it, so a family is one run.
        var names = found.Keys.Order(StringComparer.Ordinal).ToArray();
        var classes = new List<IndexedClass>(names.Length);

        for (var i = 0; i < names.Length; i++)
        {
            var name = names[i];
            var (layer, rules) = found[name];

            var own = new List<string>();
            for (var j = i + 1; parts && j < names.Length && names[j].StartsWith(name, StringComparison.Ordinal); j++)
                if (names[j][name.Length] == '-') own.Add(names[j]);

            // The rule for the class alone, then its states, then the rest, each in the sheet's
            // order. One that names it only to leave it out says nothing about it, unless it is all
            // there is.
            var about = rules.Where(r => r.About < CssSelector.About.Excluded).OrderBy(r => r.About).ToList();
            if (about.Count == 0) about = rules;
            var search = about.Where(r => r.Focused).ToList();

            classes.Add(new IndexedClass(name, layer,
                string.Join("\n", about.Take(ShownRules).Select(r => r.Rule)), own, [])
            {
                MoreRules = Math.Max(0, about.Count - ShownRules),
                AllDeclarations = string.Join("\n", (search.Count > 0 ? search : about).Select(r => r.Rule)),
            });
        }

        return classes;
    }

    /// <summary>The page a class is documented on: the one whose examples write it most.</summary>
    private string PageOf(IndexedClass css)
    {
        if (css.UsedByExamples.Count == 0) return string.Empty;
        var family = css.States.Family.Length > 0 ? css.States.Family : css.Name;
        return css.UsedByExamples.Select(id => _examples[id])
            .GroupBy(e => e.Route, StringComparer.Ordinal)
            .OrderByDescending(g => g.Key.AsSpan(1).StartsWith(family, StringComparison.Ordinal))
            .ThenByDescending(g => g.Count() / Math.Sqrt(Examples.Count(e => e.Route == g.Key)))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .First().Key;
    }

    /// <summary>The same relation as an example's class list, read the other way round.</summary>
    private static List<IndexedClass> WithUsage(
        List<IndexedClass> selectors,
        IReadOnlyList<IndexedExample> examples,
        Func<IndexedExample, IReadOnlyList<string>> namesIn)
    {
        var usage = examples
            .SelectMany(e => namesIn(e).Select(c => (Name: c, e.Id)))
            .GroupBy(x => x.Name, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Id).ToList(),
                StringComparer.Ordinal);

        return selectors
            .Select(c => c with { UsedByExamples = usage.GetValueOrDefault(c.Name, []) })
            .ToList();
    }

    /// <summary>
    /// Every rule as (selector, body, layer, condition), at any depth: a rule inside
    /// <c>@media</c>, <c>@container</c> or <c>@supports</c> is a rule of its layer too,
    /// and <c>condition</c> names the blocks it sits in.
    /// </summary>
    /// <remarks>
    /// The layer is read from the enclosing block rather than derived a second time
    /// from a part's <c>NN-</c> prefix, so it cannot disagree with what the
    /// generator wrote. Only the top level was read once, so a class declared only
    /// under a media query — <c>.table--stack</c> among them — was reported as not
    /// declared at all.
    /// </remarks>
    private static IEnumerable<(string Selector, string Body, string Layer, string Condition)> Rules(string css)
    {
        // One frame per open block: its prelude, where its body starts, and the layer and the
        // conditions inside it.
        var frames = new List<(string Prelude, int BodyStart, string Layer, string Condition)>();

        for (var i = 0; i < css.Length; i++)
        {
            if (css[i] == '{')
            {
                var prelude = css[LastBoundary(css, i + 1)..i].Trim();
                var (layer, condition) = frames.Count == 0 ? (string.Empty, string.Empty) : (frames[^1].Layer, frames[^1].Condition);
                if (prelude.StartsWith("@layer", StringComparison.Ordinal)) layer = prelude[6..].Trim();
                else if (prelude.StartsWith('@')) condition = condition.Length == 0 ? Squash(prelude) : $"{condition} {Squash(prelude)}";
                frames.Add((prelude, i + 1, layer, condition));
            }
            else if (css[i] == '}')
            {
                if (frames.Count == 0) continue;
                var (selector, bodyStart, layer, condition) = frames[^1];
                frames.RemoveAt(frames.Count - 1);

                // A dot or a hash: bare element rules carry no name to index, and an
                // id-only rule is exactly the one that was invisible — every
                // #blazor-error-ui rule was dropped here before it reached the walker's
                // caller, which is why the tool could only answer notFound.
                if (!selector.StartsWith('@') && selector.AsSpan().ContainsAny('.', '#'))
                    yield return (selector, css[bodyStart..i], layer, condition);
            }
        }
    }

    private static int LastBoundary(string css, int bodyStart)
    {
        var i = bodyStart - 2;
        while (i > 0 && css[i] != '}' && css[i] != '{' && css[i] != ';') i--;
        return i + 1;
    }

    // A rule as the index reports it, inside the at-rules it sits in.
    private static string Rule(string selector, string body, string condition) =>
        condition.Length == 0 ? $"{selector} {{ {body} }}" : $"{condition} {{ {selector} {{ {body} }} }}";

    private static string Squash(string s) => Space.Replace(s, " ").Trim();

    /// <summary>
    /// <c>Data/class-states.json</c>, generated by <c>build/class-states.sh</c> from the same
    /// stylesheet and embedded: class name to its family, variants and states.
    /// </summary>
    private static Dictionary<string, ClassStates> ReadClassStates()
    {
        var assembly = typeof(CatalogueIndex).Assembly;
        using var stream = assembly.GetManifestResourceStream(
                               assembly.GetManifestResourceNames()
                                   .First(n => n.EndsWith("class-states.json", StringComparison.Ordinal)))
                           ?? throw new InvalidOperationException(
                               "class-states.json is not embedded. Run build/class-states.sh.");
        using var document = JsonDocument.Parse(stream);

        static IReadOnlyList<string> List(JsonElement entry, string key) =>
            entry.TryGetProperty(key, out var list)
                ? list.EnumerateArray().Select(v => v.GetString()!).ToList()
                : [];

        return document.RootElement.GetProperty("classes").EnumerateObject()
            .ToDictionary(
                p => p.Name,
                p => new ClassStates(
                    p.Value.GetProperty("family").GetString()!,
                    List(p.Value, "variants"),
                    List(p.Value, "attributes"),
                    List(p.Value, "pseudoClasses"),
                    List(p.Value, "combinedWith")),
                StringComparer.Ordinal);
    }

    // ── Files the app already serves ────────────────────────────────────────

    private static JsonDocument ReadTokens(IWebHostEnvironment environment) =>
        JsonDocument.Parse(ReadStaticAsset(environment, "tokens/Sedna.UI.tokens.json"));

    /// <summary>
    /// Reads a file the library ships, through the same static-web-asset provider
    /// that serves it to the browser — so the MCP server and the site cannot
    /// describe different bytes.
    /// </summary>
    private static string ReadStaticAsset(IWebHostEnvironment environment, string path)
    {
        var file = environment.WebRootFileProvider.GetFileInfo($"_content/Sedna.UI/{path}");
        if (!file.Exists)
            throw new InvalidOperationException(
                $"The library asset \"{path}\" is not being served. The static web assets manifest "
                + "is missing or the project reference is broken.");

        using var reader = new StreamReader(file.CreateReadStream());
        return reader.ReadToEnd();
    }

    private static string PageId(CataloguePage page) =>
        page.Route == "/" ? "Index"
            : string.Concat(page.Route.TrimStart('/').Split('-')
                .Select(p => char.ToUpperInvariant(p[0]) + p[1..]));

    private static string Humanise(string pascal) =>
        Regex.Replace(pascal, "(?<!^)([A-Z])", " $1");
}
