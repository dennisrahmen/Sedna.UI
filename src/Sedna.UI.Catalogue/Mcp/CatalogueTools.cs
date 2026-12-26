using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Tooling;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// The MCP tools for writing a page: one verb each, no overlap. <see cref="ReferenceTools"/>
/// holds the ones around that loop.
/// </summary>
/// <remarks>
/// <para>
/// Shaped around one workflow — an agent writing a page in a consuming app, knowing
/// roughly what it wants ("a filter bar above a sortable table with status badges")
/// and needing the exact markup plus enough semantics to pick the right variant.
/// <c>search</c> → <c>get_example</c> → <c>describe_class</c> is the whole loop, and
/// <c>get_guide</c> answers the question before it: which part, for what the user has to do.
/// </para>
/// <para>
/// Every tool is read-only, and <b>there must never be one that writes</b>.
/// The endpoint is public and unauthenticated; a client honouring the read-only
/// hint calls these without prompting, which is only safe while that stays true.
/// </para>
/// <para>
/// <c>search</c> returns references and never markup: a search that returned markup
/// would spend the context window on the first call.
/// </para>
/// <para>
/// <b>No tool declares an output schema.</b> Every one of them returns an anonymous
/// object, which the SDK cannot describe, so <c>UseStructuredContent</c> made it
/// advertise the placeholder <c>{"type":"object","properties":{"result":true}}</c> —
/// a boolean subschema, legal JSON Schema and rejected by the Zod validator in the
/// MCP TypeScript SDK. A client that validates a tool list therefore dropped every
/// tool while the server stayed connected and its instructions loaded, which is a
/// failure with no error anywhere. The payload is the JSON text of the response, read
/// from <c>content[0].text</c> as it always was.
/// </para>
/// <para>
/// <b>Every rejection is an <see cref="McpException"/></b>, whose message the SDK
/// propagates to the caller; any other exception type reaches it as the bare
/// "An error occurred invoking 'x'.", which tells a model nothing and leaves it
/// guessing at the limit or the spelling. So a rejection here always names the
/// limit it broke or the values it may use.
/// </para>
/// </remarks>
[McpServerToolType]
internal sealed class CatalogueTools(
    CatalogueIndex index, CatalogueRanker ranker, VersionEnvelope versions, DesignGuide guide, ApiReference api)
{
    internal const int MaxSearchResults = 25;

    /// <summary>The longest value the list of every token writes out.</summary>
    private const int LongValue = 48;

    private const int MaxOffset = 200;
    internal const int MaxExamples = 5;
    internal const int MaxClasses = 10;

    /// <summary>The examples <c>describe_class</c> names for a class, beside their count.</summary>
    private const int ShownExamples = 5;

    /// <summary>The markup one <c>get_example</c> answer carries whole, in characters: more than
    /// the longest example, so one asked for alone is never cut.</summary>
    internal const int MarkupBudget = 64 * 1024;

    /// <summary>What an example that does not fit is cut to.</summary>
    private const int CutMarkup = 8 * 1024;

    /// <summary>What makes a name a selector rather than a class name.</summary>
    private static readonly char[] SelectorPunctuation = [' ', '[', ':', '>', ',', '+', '~'];

    /// <summary>The values <c>kind</c> accepts. An unknown one is an error, not zero hits.</summary>
    private static readonly string[] Kinds = ["goal", "example", "class", "token", "page", "icon"];

    [McpServerTool(Name = "search", Title = "Search the catalogue", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [McpMeta("anthropic/alwaysLoad", true)]
    [Description("""
        Find Sedna.UI markup, classes, tokens, icons and pages. The first call for any UI work.
        Query with what the user should be able to do ("let the user upload a file"), a component
        ("accordion") or a class. Returns references, no markup: pass a goal's ref to get_guide, an
        example's to get_example, a page's to get_page, a class's to describe_class. A hit of kind
        "absent" says that the library has no such part, and what comes closest. A name an older
        release had is answered under renamed with what to write now.
        """)]
    public object Search(
        [Description("A few words: \"let the user sort a table\", \"date picker\", \"badge--go\", \"ri-delete\".")]
        [MaxLength(McpLimits.Query)] string query,
        [Description("Only this kind. Icons are searched only with kind \"icon\" or a query that starts with \"ri-\".")]
        [AllowedValues("goal", "example", "class", "token", "page", "icon", null)]
        [MaxLength(McpLimits.Short)] string? kind = null,
        [Description("How many hits, 1 to 25.")]
        [Range(1, MaxSearchResults)] int limit = 10,
        [Description("How many hits to skip: nextOffset of the answer before.")]
        [Range(0, MaxOffset)] int offset = 0,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        // An unknown kind used to return zero hits, which reads as "the catalogue has
        // none of those" rather than "that is not a kind".
        if (kind is not null && !Kinds.Contains(kind, StringComparer.OrdinalIgnoreCase))
            throw new McpException(
                $"Unknown kind \"{kind}\". Use one of: {string.Join(", ", Kinds)} — "
                + "or omit it to search everything.");

        kind = kind?.ToLowerInvariant();

        var words = CatalogueRanker.CountWords(query);
        if (words > McpLimits.QueryTerms)
            throw new McpException(
                $"query has {words} distinct words; the limit is {McpLimits.QueryTerms}. "
                + "Search for what the user should be able to do in a sentence, or one class name.");

        // A name a release renamed is on no page any more: what replaced it, and the hits for that.
        var renamed = Renames.Searched(query) is { } gone && !index.Declares(query.Trim().TrimStart('.')) ? gone : null;
        if (renamed is { New.Count: > 0 }) query = string.Join(' ', renamed.New);

        var icons = kind == "icon" || (kind is null && query.TrimStart().StartsWith("ri-", StringComparison.OrdinalIgnoreCase));
        var result = icons
            ? ranker.Find(IconNames.InFontWords(query), e => e.Kind == "icon")
            : ranker.Find(query, e => kind is null ? e.Kind != "icon" : e.Kind == kind);

        limit = Math.Clamp(limit, 1, MaxSearchResults);
        offset = Math.Clamp(offset, 0, MaxOffset);
        var page = result.Hits.Skip(offset).Take(limit).Select(h => h.Entry).ToList();
        var next = offset + page.Count;

        return new
        {
            meta = versions.For(installedVersion,
                page.Where(h => h.Kind is "class" or "example").Select(h => (h.Ref, Since(h)))),
            renamed = renamed is null ? null : new[] { Renames.Describe(renamed, versions) },
            correctedTo = result.CorrectedTo,
            unmatched = result.Hits.Count > 0 && result.Unmatched.Count > 0 ? result.Unmatched : null,
            note = renamed is not null
                ? renamed.Describe() + (renamed.New.Count > 0 ? " The hits are for the new name." : "")
                : result.Hits.Count == 0
                ? "Nothing matches. Search in English for what the user should be able to do, or call get_page without an id for every page."
                : result.Close || offset > 0 ? null
                : "No close match: these only share a word with the query. The library may not have this; do not invent a class.",
            hits = page.Select(h => new
            {
                kind = h.Kind,
                @ref = h.Ref,
                title = h.Title == h.Ref ? null : h.Title,
                blurb = h.Blurb.Length == 0 ? null : h.Kind == "absent" ? h.Blurb : Trim(h.Blurb),
                page = h.Page.Length == 0 || h.Page == h.Ref ? null : h.Page,
                since = h.Kind is "class" or "example" && Since(h) is null ? Unreleased : null,
            }),
            total = result.Hits.Count,
            nextOffset = next < result.Hits.Count && next <= MaxOffset ? next : (int?)null,
        };
    }

    [McpServerTool(Name = "get_example", Title = "Get an example's markup", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        The exact markup of up to 5 examples, ready to paste into a .razor or .html file, with the
        classes and C# members each uses and the release that has them. Ids come from search,
        get_guide or get_page, as "Badge/Semantic"; a place such as "/table#sorting" works too.
        """)]
    public object GetExample(
        [Description("Example ids, e.g. [\"Badge/Semantic\"]. At most 5.")]
        [MaxLength(MaxExamples)] string[] ids,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (ids is null || ids.Length == 0)
            throw new McpException(
                "ids is required: one or more example ids from search, e.g. [\"Badge/Semantic\"].");

        if (ids.Length > MaxExamples)
            throw new McpException(
                $"At most {MaxExamples} ids per call; {ids.Length} were requested. Split them across calls.");

        var asked = ids.Select(id => (Id: id, Example: index.Example(id) ?? index.At(OnSite(id)))).ToList();
        var found = asked.Select(a => a.Example).OfType<IndexedExample>().Distinct().ToList();

        var left = MarkupBudget;
        return new
        {
            meta = versions.For(installedVersion, found.SelectMany(Reported)),
            examples = found.Select(e => new
            {
                id = e.Id,
                page = e.Place,
                title = e.Title,
                blurb = e.Blurb,
                language = e.Language,
                markup = Fit(e.Markup, ref left, out var truncated),
                truncated = truncated ? true : (bool?)null,
                classes = e.Classes,
                csharp = e.Members.Count == 0 ? null : e.Members,
                since = Since(SinceExample(e)),
            }),
            notFound = asked.Where(a => a.Example is null).Select(a => MissingExample(a.Id)).ToList(),
        };
    }

    private object MissingExample(string id)
    {
        if (Page(id) is { } page)
        {
            var on = index.Examples.Where(e => e.Route == page.Route).ToList();
            return new
            {
                id,
                note = $"That is a page. get_page with {page.Route} describes each of its examples.",
                nearest = on.Take(12).Select(e => e.Id),
            };
        }

        var name = id[(id.LastIndexOf('/') + 1)..];
        var near = index.Examples
            .Where(e => string.Equals(e.Id[(e.Id.IndexOf('/', StringComparison.Ordinal) + 1)..], name, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Id)
            .Concat(SearchText.Nearest(id, index.Examples.Select(e => e.Id)))
            .Concat(ranker.Find(string.Join(' ', SearchText.Words(id).Take(McpLimits.QueryTerms)), e => e.Kind == "example").Hits.Take(3).Select(h => h.Entry.Ref))
            .Distinct(StringComparer.Ordinal).Take(3).ToList();
        return new { id, note = "No example has this id. Ids come from search and get_page.", nearest = near };
    }

    [McpServerTool(Name = "describe_class", Title = "Describe a CSS class", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        What a CSS class does: its rules in the shipped stylesheet, its variants and parts, the
        attributes and pseudo-classes that put it in a state, and examples that use it. Use it to
        choose a variant. A class an older release had is answered with what replaced it. For a token
        use get_tokens, for C# describe_api.
        """)]
    public object DescribeClass(
        [Description("Class names, with or without the leading dot. At most 10.")]
        [MaxLength(MaxClasses)] string[] names,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (names is null || names.Length == 0)
            throw new McpException(
                "names is required: one or more class names, with or without the leading dot.");

        if (names.Length > MaxClasses)
            throw new McpException(
                $"At most {MaxClasses} names per call; {names.Length} were requested. "
                + "Split them across calls.");

        var found = names.Select(index.Class).OfType<IndexedClass>().Distinct().ToList();
        var missing = names.Where(n => index.Class(n) is null).ToList();

        // An id the stylesheet declares, asked of a tool that indexes classes. Answering
        // `notFound` read as "the library does not style that" and cost an app twenty
        // lines of its own CSS for a rule the sheet already ships, so the rules come
        // back — under their own key, because they are not classes.
        var others = missing
            .Select(index.IdSelector).OfType<IndexedClass>()
            .DistinctBy(c => c.Name, StringComparer.Ordinal)
            .ToList();

        return new
        {
            meta = versions.For(installedVersion,
                found.Select(c => ("." + c.Name, versions.SinceClass(c.Name)))),
            classes = found.Select(c => new
            {
                name = "." + c.Name,
                page = c.Page.Length == 0 ? null : c.Page,
                layer = c.Layer,
                // Read from the stylesheet the app serves, so it cannot drift from
                // what a browser would apply. The class's own rules first.
                declarations = c.Declarations,
                moreRules = c.MoreRules == 0 ? (int?)null : c.MoreRules,
                // Derived from the selectors by build/class-states.sh: the block, its
                // block--modifier classes, and what is written on the same compound as this
                // class — so an attribute on an ancestor is never reported as its state.
                family = "." + c.States.Family,
                variants = c.States.Variants.Select(m => "." + m),
                parts = Dotted(c.Parts.Except(c.States.Variants, StringComparer.Ordinal)),
                states = new
                {
                    attributes = c.States.Attributes,
                    pseudoClasses = c.States.PseudoClasses,
                },
                combinedWith = Dotted(c.States.CombinedWith.Except(c.States.Variants, StringComparer.Ordinal)),
                usedByExamples = c.UsedByExamples.OrderByDescending(id => index.Example(id)?.Route == c.Page).Take(ShownExamples),
                usedByExampleCount = c.UsedByExamples.Count,
                changed = Renames.ChangedSince("class", c.Name, installedVersion, versions),
                since = Since(versions.SinceClass(c.Name)),
            }),
            otherSelectors = others.Count == 0 ? null : others.Select(c => new
            {
                name = "#" + c.Name,
                layer = c.Layer,
                declarations = c.Declarations,
                usedByExamples = c.UsedByExamples,
            }),
            // A name a release renamed: what replaced it, so an upgrade converts by the map
            // and not by guessing from a prefix.
            renamed = missing.Select(Renames.Of).OfType<RenamedName>().Select(r => Renames.Describe(r, versions)),
            notFound = missing,
            notes = missing.Select(n => new { name = n, note = WhyNotAClass(n), nearest = NearClasses(n) }),
        };
    }

    private static List<string>? Dotted(IEnumerable<string> names)
    {
        var dotted = names.Select(n => "." + n).ToList();
        return dotted.Count == 0 ? null : dotted;
    }

    private List<string>? NearClasses(string name)
    {
        if (name.IndexOfAny(SelectorPunctuation) >= 0 || name.StartsWith('#') || name.StartsWith("--", StringComparison.Ordinal)
            || name.StartsWith("data-", StringComparison.Ordinal) || Renames.Of(name) is not null) return null;
        return Dotted(SearchText.Nearest(name.TrimStart('.'), index.Classes.Select(c => c.Name)));
    }

    /// <summary>Why a name came back in <c>notFound</c>, in one sentence.</summary>
    /// <remarks>
    /// Silence is the expensive answer here. An empty result reads as a statement about
    /// the library — "there is no such thing" — when it is a statement about the tool,
    /// and an agent acting on the first writes markup that does nothing.
    /// </remarks>
    private string WhyNotAClass(string name)
    {
        if (Renames.Of(name) is { } rename) return rename.Describe();

        if (name.StartsWith('#'))
            return index.IdSelector(name) is not null
                ? "An id, not a class — this tool indexes classes. The stylesheet does declare it: "
                  + "its rules are under otherSelectors."
                : "An id, not a class — this tool indexes classes, and the stylesheet declares no "
                  + "rule for this id either.";

        if (name.StartsWith("--", StringComparison.Ordinal))
            return "A token, not a class: get_tokens with this name has its values.";

        if (name.TrimStart('[').StartsWith("data-", StringComparison.Ordinal))
            return "An attribute, not a class: search with its name finds the examples that use it.";

        if (name.IndexOfAny(SelectorPunctuation) >= 0)
            return "A selector, not a class name — pass one class at a time, without the dot or "
                   + "anything around it.";

        if (name.TrimStart('.').StartsWith("ri-", StringComparison.Ordinal))
            return "An icon, not a library class: search with kind \"icon\" finds one by its name.";

        return "No class of that name is declared. Try search, which also matches a class by what "
               + "its rules say.";
    }

    /// <summary>A place on the site as its address alone: without the origin.</summary>
    private static string OnSite(string address)
    {
        var place = address.Trim();
        if (place.StartsWith(CatalogueLinks.Site, StringComparison.OrdinalIgnoreCase)) place = place[CatalogueLinks.Site.Length..];
        return place.StartsWith('/') ? place : "/" + place;
    }

    /// <summary>The page a route, an old route, an address or a title names.</summary>
    private static CataloguePage? Page(string id)
    {
        var route = OnSite(id).Split('#', '?')[0];
        if (route.Length > 1) route = route.TrimEnd('/');
        if (route.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) route = route[..^3];
        if (CataloguePages.Moved.GetValueOrDefault(route) is { } moved) route = moved.Split('#')[0];
        return CataloguePages.All.FirstOrDefault(p => string.Equals(p.Route, route, StringComparison.OrdinalIgnoreCase))
            ?? CataloguePages.All.FirstOrDefault(p => string.Equals(p.Label, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The routes a wrong one may have meant: the nearest in letters, then what the search finds.</summary>
    private IEnumerable<string> NearPages(string id) =>
        SearchText.Nearest(OnSite(id).Split('#')[0], CataloguePages.All.Select(p => p.Route))
            .Concat(ranker.Find(id, e => e.Kind == "page").Hits.Take(3).Select(h => h.Entry.Ref))
            .Distinct(StringComparer.Ordinal).Take(3);

    [McpServerTool(Name = "get_page", Title = "Get a catalogue page", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        One catalogue page: what the component is for, what goes with it, and the id, title and
        description of every example on it, without the markup. Without an id: every page.
        """)]
    public object GetPage(
        [Description("A route from search, e.g. \"/table\". Omit to list every page.")]
        [MaxLength(McpLimits.Name)] string? id = null,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return new
            {
                meta = versions.For(installedVersion),
                pages = CataloguePages.All.Select(p => new { id = p.Route, title = p.Label, group = p.Group, blurb = p.Blurb }),
            };
        }

        if (Page(id) is not { } page)
            throw new McpException(
                $"No page \"{id}\".{(NearPages(id).ToList() is { Count: > 0 } near ? $" Did you mean {string.Join(", ", near)}?" : "")} "
                + "Call get_page without an id for the list.");

        var examples = index.Examples.Where(e => e.Route == page.Route).ToList();
        return new
        {
            meta = versions.For(installedVersion, examples.Select(e => (e.Id, SinceExample(e)))),
            id = page.Route,
            title = page.Label,
            blurb = page.Blurb,
            // What the page is for, what it is combined with and what it is not for. Absent on a
            // reference page, which documents no component.
            guide = guide.EntryFor(page.Route) is { } entry ? Entry(entry) : null,
            examples = examples.Select(e => new
            {
                id = e.Id,
                title = e.Title,
                blurb = e.Blurb.Length == 0 ? null : e.Blurb,
                csharp = e.Members.Count == 0 ? null : e.Members,
                since = Since(SinceExample(e)),
            }),
        };
    }

    /// <summary>The fixed topics <c>get_guide</c> takes beside an id or a route.</summary>
    private const string Principles = "principles";
    private const string GoalList = "goals";

    [McpServerTool(Name = "get_guide", Title = "Get design guidance", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        Which component to use and how to compose a page. Pass a goal id from search, a page route
        such as "/table", or a principle: composition, spacing, colour, actions, feedback, density,
        motion, words. Returns the page to start from, the parts around it and the usual mistake.
        "goals" lists every goal, "principles" every section.
        """)]
    public object GetGuide(
        [Description("A goal id, a page route such as \"/table\", a section id, \"goals\" or \"principles\". Omit for principles.")]
        [MaxLength(McpLimits.Name)] string? topic = null)
    {
        var name = string.IsNullOrWhiteSpace(topic) ? Principles : topic.Trim();
        var meta = versions.For(null);

        if (string.Equals(name, Principles, StringComparison.OrdinalIgnoreCase))
        {
            return new
            {
                meta,
                topic = Principles,
                url = CatalogueLinks.Site + Principles,
                intro = GuideMarkdown.Absolute(guide.Intro),
                sections = guide.Sections.Select(s => new { id = s.Id, title = s.Title }),
                next = "get_guide with a section id for its text, or with \"goals\" for what the user can do.",
            };
        }

        if (string.Equals(name, GoalList, StringComparison.OrdinalIgnoreCase))
        {
            return new
            {
                meta,
                topic = GoalList,
                // An id and its sentence on one line: the list is read whole, and search finds one goal.
                groups = guide.Goals.GroupBy(g => g.Group).Select(g => new
                {
                    group = g.Key,
                    goals = g.ToDictionary(x => x.Id, x => WithoutLead(x.Goal)),
                }),
                next = "Each goal begins \"Let the user\". get_guide with an id says which parts answer it.",
            };
        }

        if (guide.Section(name.ToLowerInvariant()) is { } section)
        {
            return new
            {
                meta,
                topic = section.Id,
                title = section.Title,
                url = CatalogueLinks.Site + "principles#" + section.Id,
                markdown = GuideMarkdown.Absolute(section.Markdown),
            };
        }

        if (guide.Goal(name.ToLowerInvariant()) is { } goal)
        {
            return new
            {
                meta,
                topic = goal.Id,
                goal = goal.Goal,
                answer = goal.Answer.Select(a => new
                {
                    page = a.Page,
                    title = DesignGuide.LabelOf(a.Page),
                    // What get_example takes, where the place is a section of a page.
                    example = index.At(a.Page)?.Id,
                    role = a.Role,
                    useFor = guide.EntryFor(DesignGuide.Split(a.Page).Route)?.UseFor,
                }),
                how = goal.How,
                avoid = goal.Avoid,
                next = "get_example with an example above for its markup, or get_page with a page for its examples.",
            };
        }

        if (Page(name) is { } page)
        {
            if (guide.EntryFor(page.Route) is { } entry)
                return new { meta, topic = page.Route, title = page.Label, entry = Entry(entry) };

            return new
            {
                meta,
                topic = page.Route,
                title = page.Label,
                note = "This page has no design-guide entry: it documents no component of its own, or its "
                       + "group's entries are not written yet. get_guide with \"goals\" lists what the user can do.",
            };
        }

        var near = SearchText.Nearest(name, guide.Goals.Select(g => g.Id).Concat(guide.Sections.Select(s => s.Id)))
            .Concat(ranker.Find(name, e => e.Kind == "goal").Hits.Take(3).Select(h => h.Entry.Ref))
            .Distinct(StringComparer.Ordinal).Take(3).ToList();
        throw new McpException(
            $"Unknown topic \"{topic}\".{(near.Count > 0 ? $" Did you mean {string.Join(", ", near)}?" : "")} "
            + $"Use \"{Principles}\", a section id ({string.Join(", ", guide.Sections.Select(s => s.Id))}), "
            + $"\"{GoalList}\", a goal id from search with kind \"goal\", "
            + "or a page route such as \"/table\" — or omit it for principles.");
    }

    /// <summary>A goal without the words every goal begins with.</summary>
    internal static string WithoutLead(string goal)
    {
        const string Lead = "Let the user ";
        return goal.StartsWith(Lead, StringComparison.Ordinal) && goal.Length > Lead.Length
            ? char.ToUpperInvariant(goal[Lead.Length]) + goal[(Lead.Length + 1)..]
            : goal;
    }

    /// <summary>One page's guide entry, as get_page and get_guide return it.</summary>
    private object Entry(GuideEntry entry) => new
    {
        useFor = entry.UseFor,
        combineWith = entry.CombineWith.Select(c => new { page = c.Page, title = DesignGuide.LabelOf(c.Page), how = c.How }),
        notFor = entry.NotFor.Select(n => new { text = n.Text, instead = n.Instead, title = DesignGuide.LabelOf(n.Instead) }),
        goals = guide.GoalsOf(entry).Select(g => new { id = g.Id, goal = g.Goal }),
    };

    [McpServerTool(Name = "get_tokens", Title = "Get design tokens", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        The design tokens (CSS variables) and their values, by name part: "brand", "radius",
        "space". For writing brand.css: redefine a listed token, never add a name. Without a filter:
        every token with its value in the light theme.
        """)]
    public object GetTokens(
        [Description("Part of a token's name, e.g. \"brand\". Then every theme's value is answered too.")]
        [MaxLength(McpLimits.Name)] string? filter = null,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        var part = string.IsNullOrWhiteSpace(filter) ? null : filter.Trim();
        // A dot, a var() or a space around the name is how it was copied.
        if (part is not null && part.StartsWith("var(", StringComparison.Ordinal)) part = part[4..].TrimEnd(')');

        if (part is not null && !index.TokenNames.Any(t => t.Contains(part, StringComparison.OrdinalIgnoreCase)))
        {
            var near = SearchText.Nearest(part.StartsWith("--", StringComparison.Ordinal) ? part : "--" + part, index.TokenNames)
                .Concat(ranker.Find(part, e => e.Kind == "token").Hits.Take(3).Select(h => h.Entry.Ref))
                .Distinct(StringComparer.Ordinal).Take(3).ToList();
            throw new McpException(
                $"No token's name contains \"{part}\".{(near.Count > 0 ? $" Did you mean {string.Join(", ", near)}?" : "")} "
                + "Omit filter for every token.");
        }

        var blocks = new List<object>();
        var others = new List<object>();
        var seen = new List<(string, string?)>();

        foreach (var block in index.Tokens.RootElement.GetProperty("blocks").EnumerateArray())
        {
            var media = block.GetProperty("media").GetString();
            var selector = block.GetProperty("selector").GetString();
            var all = block.GetProperty("tokens");
            if (part is null && blocks.Count > 0)
            {
                others.Add(new { media, selector, count = all.EnumerateObject().Count() });
                continue;
            }

            var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var token in all.EnumerateObject())
            {
                if (part is not null && !token.Name.Contains(part, StringComparison.OrdinalIgnoreCase)) continue;
                var value = token.Value.GetString() ?? string.Empty;
                // The whole list is read for its names; a formula is asked for by one of them.
                tokens[token.Name] = part is null && value.Length > LongValue ? value.Split('(', ' ')[0] + "…" : value;
                seen.Add((token.Name, versions.SinceToken(token.Name)));
            }

            if (tokens.Count > 0) blocks.Add(new { media, selector, tokens });
        }

        return new
        {
            meta = versions.For(installedVersion, seen),
            // An ordered array, not a map keyed by theme: `:root` appears more than
            // once across the blocks, and a map would silently lose the later ones.
            blocks,
            otherBlocks = others.Count == 0 ? null : others,
            note = "Redefine these in your own stylesheet, loaded after the library's. "
                   + "Only names the library already declares."
                   + (part is null ? " A value that ends in … is a formula; a filter answers it whole, and what each theme and media query under otherBlocks changes." : ""),
        };
    }

    [McpServerTool(Name = "get_integration_guide", Title = "Get the integration guide", ReadOnly = true, Destructive = false,
        Idempotent = true, OpenWorld = false)]
    [Description("""
        How to install Sedna.UI, set up the host page, brand an app, and the full rules and
        references. Call once when setting up or upgrading an app, not for a page. An answer names
        the headings it leaves out; pass one as heading for its text.
        """)]
    public object GetIntegrationGuide(
        [Description("host-page: install, host page, Content Security Policy. rules: every rule for an app's CLAUDE.md. Omit for host-page.")]
        [AllowedValues("host-page", "branding", "javascript", "rules", "accessibility", "graph", "editor", "charts", "orb", "qr", "barcode", "json-view", "gantt", "signature", "crop", "upgrade", null)]
        [MaxLength(McpLimits.Short)] string? section = null,
        [Description("One heading of the section's document, from headings in an answer before.")]
        [MaxLength(McpLimits.Name)] string? heading = null)
    {
        var name = section?.ToLowerInvariant() ?? "host-page";
        if (!IntegrationGuide.Sections.Contains(name))
            throw new McpException(
                $"Unknown section \"{section}\". Use one of: {string.Join(", ", IntegrationGuide.Sections)} — "
                + "or omit it for host-page.");

        var asked = string.IsNullOrWhiteSpace(heading) ? null : heading.Trim().TrimStart('#').Trim();
        var answer = IntegrationGuide.Read(name, asked, api)
            ?? throw new McpException(
                $"{name} has no heading \"{heading}\". It has: {string.Join("; ", IntegrationGuide.HeadingsOf(name))}.");

        return new
        {
            meta = versions.For(null),
            section = name,
            heading = asked,
            markdown = answer.Markdown,
            headings = answer.Headings.Count == 0 ? null : answer.Headings,
        };
    }

    /// <summary>
    /// The release something first shipped in, or the literal <c>"unreleased"</c>.
    /// </summary>
    /// <remarks>
    /// Never null. The MCP SDK serialises with <c>WhenWritingNull</c>, so a null
    /// <c>since</c> vanishes from the response entirely — and "unreleased" becomes
    /// indistinguishable from "not reported", which is the one distinction this
    /// field exists to make. A word a model can read beats a missing key.
    /// </remarks>
    private const string Unreleased = "unreleased";

    private static string Since(string? version) => version ?? Unreleased;

    /// <summary>A blurb short enough to scan in a result list.</summary>
    private static string Trim(string blurb)
    {
        if (blurb.Length <= 160) return blurb;
        var cut = blurb.LastIndexOf(' ', 160);
        return blurb[..(cut > 0 ? cut : 160)] + "…";
    }

    private string? Since(SearchEntry hit) => hit.Kind switch
    {
        "class" => versions.SinceClass(hit.Ref),
        "example" => index.Example(hit.Ref) is { } example ? SinceExample(example) : null,
        _ => versions.LatestRelease,
    };

    /// <summary>The release an example's content needs — its classes and its C# both.</summary>
    private string? SinceExample(IndexedExample example) =>
        versions.SinceExample(example.Id, example.Classes, example.Members);

    /// <summary>
    /// Everything one example uses, named the way a warning should name it, with the
    /// release each first shipped in.
    /// </summary>
    private IEnumerable<(string Name, string? Since)> Reported(IndexedExample example) =>
        example.Classes.Select(c => ("." + c, versions.SinceClass(c)))
            .Concat(example.Members.Select(m => (m, versions.SinceMember(m))));

    /// <summary>
    /// An example's markup, whole while the answer has room for it. Copied markup has to be
    /// complete, so an example is cut only when the ones before it in the same call used the
    /// room up, and the cut says to ask for it alone.
    /// </summary>
    internal static string Fit(string markup, ref int left, out bool truncated)
    {
        truncated = markup.Length > left;
        if (!truncated)
        {
            left -= markup.Length;
            return markup;
        }

        // Cut at a tag boundary, so the result is still parseable.
        var cut = markup.LastIndexOf('<', Math.Min(CutMarkup, markup.Length - 1));
        return markup[..(cut > 0 ? cut : Math.Min(CutMarkup, markup.Length))]
               + "\n<!-- truncated; call get_example with this id alone for the whole of it -->";
    }
}
