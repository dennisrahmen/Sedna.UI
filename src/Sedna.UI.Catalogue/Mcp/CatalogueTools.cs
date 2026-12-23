using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Navigation;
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
internal sealed class CatalogueTools(CatalogueIndex index, VersionEnvelope versions, DesignGuide guide)
{
    private const int MaxSearchResults = 25;
    private const int MaxExamples = 5;
    private const int MaxClasses = 10;

    /// <summary>The markup one <c>get_example</c> answer carries whole, in characters: more than
    /// the longest example, so one asked for alone is never cut.</summary>
    internal const int MarkupBudget = 64 * 1024;

    /// <summary>What an example that does not fit is cut to.</summary>
    private const int CutMarkup = 8 * 1024;

    /// <summary>The mean tier at which a goal is a match on its words rather than on scattered
    /// letters — a word start in its sentence or a phrase — and is ranked above the pages.</summary>
    private const int GoalFloor = 800;

    /// <summary>What makes a name a selector rather than a class name.</summary>
    private static readonly char[] SelectorPunctuation = [' ', '[', ':', '>', ',', '+', '~'];

    /// <summary>The values <c>kind</c> accepts. An unknown one is an error, not zero hits.</summary>
    private static readonly string[] Kinds = ["goal", "example", "class", "token", "page"];

    /// <summary>The sections <c>get_integration_guide</c> serves.</summary>
    private static readonly string[] Sections = ["host-page", "branding", "javascript", "rules", "graph", "editor", "charts", "upgrade"];

    [McpServerTool(Name = "search", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        Search the Sedna.UI catalogue for user goals, examples, CSS classes, design tokens and
        pages. Returns references only — call get_example for the markup, get_guide for a goal.
        This is the first call for any "how do I build X" question; phrase it as what the user
        should be able to do ("let the user upload a file") and a goal comes first.
        """)]
    public object Search(
        [Description("What you are looking for, e.g. \"let the user sort a table\", \"sortable table\" or \"badge--go\".")]
        [MaxLength(McpLimits.Query)] string query,
        [Description("Restrict to one of: goal, example, class, token, page. Omit for everything.")]
        [MaxLength(McpLimits.Short)] string? kind = null,
        [Description("How many hits to return. Clamped to 25.")]
        int limit = 10,
        [Description("The Sedna.UI version your app has installed, e.g. \"0.2.0\". "
                     + "Supplying it flags results your version does not have.")]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        // An unknown kind used to return zero hits, which reads as "the catalogue has
        // none of those" rather than "that is not a kind".
        if (kind is not null && !Kinds.Contains(kind, StringComparer.OrdinalIgnoreCase))
            throw new McpException(
                $"Unknown kind \"{kind}\". Use one of: {string.Join(", ", Kinds)} — "
                + "or omit it to search everything.");

        kind = kind?.ToLowerInvariant();

        var terms = CatalogueRanker.Terms(query).ToList();
        var distinctTerms = terms.Distinct(StringComparer.Ordinal).Count();
        if (distinctTerms > McpLimits.QueryTerms)
            throw new McpException(
                $"query has {distinctTerms} distinct words; the limit is {McpLimits.QueryTerms}. "
                + "Search for what the user should be able to do in a sentence, or one class name.");
        var hits = new List<Hit>();

        if (kind is null or "goal")
        {
            // A query that is a page's own name — "drawer", "tabs" — asks for that page, so no
            // goal is lifted above it, even one that lists the name among its phrases.
            var asked = string.Join(' ', terms);
            var namesAPage = CataloguePages.All.Any(p =>
                string.Equals(p.Route.TrimStart('/').Replace('-', ' '), asked, StringComparison.OrdinalIgnoreCase)
                || string.Equals(p.Label, asked, StringComparison.OrdinalIgnoreCase));

            foreach (var goal in guide.Goals)
            {
                // Each phrase is scored as a name of the goal as well as its id, so a query that
                // IS one of its phrases scores as an exact name; the goal's sentence and phrases
                // are the short fields, its how and avoid the long ones.
                (int Score, string MatchedOn)? best = null;
                foreach (var name in goal.Phrases.Prepend(goal.Id))
                {
                    var score = CatalogueRanker.Score(terms, name,
                        goal.Phrases.Prepend(goal.Goal), [goal.How, goal.Avoid]);
                    if (score is not null && (best is null || score.Value.Score > best.Value.Score)) best = score;
                }

                if (best is null) continue;

                // Above a page when every word lands in a name or a sentence: a reader who typed
                // what the user should be able to do wants the answer before the parts.
                var boost = best.Value.Score >= GoalFloor && !namesAPage ? 100 : 0;
                hits.Add(new Hit("goal", goal.Id, goal.Goal, Trim(goal.How), goal.PrimaryPage, [],
                    best.Value.Score + boost, best.Value.MatchedOn));
            }
        }

        if (kind is null or "example")
        {
            foreach (var example in index.Examples)
            {
                // The ids sit in the short fields beside the classes: an example is
                // asked for by the thing it is about, and for a host-page snippet that
                // thing is an id rather than a class.
                var score = CatalogueRanker.Score(terms, example.Id,
                    [example.Title, example.Page, string.Join(' ', example.Classes),
                     string.Join(' ', example.Ids), string.Join(' ', example.Attributes)],
                    [example.Blurb, example.Markup], example.Blurb);
                if (score is null) continue;

                // Capped: the shell example names forty classes, and a search
                // result carrying all of them is the context-window cost this tool
                // exists to avoid. get_example returns the full list.
                hits.Add(new Hit("example", example.Id, example.Title, Trim(example.Blurb),
                    example.Route, example.Classes.Take(8).ToList(),
                    score.Value.Score, score.Value.MatchedOn));
            }
        }

        if (kind is null or "class")
        {
            foreach (var css in index.Classes)
            {
                var score = CatalogueRanker.Score(terms, css.Name,
                    [css.Name, string.Join(' ', css.Modifiers)], [css.AllDeclarations]);
                if (score is null) continue;

                hits.Add(new Hit("class", "." + css.Name, "." + css.Name,
                    $"In layer {css.Layer}. Used by {css.UsedByExamples.Count} example(s).",
                    css.UsedByExamples.FirstOrDefault() ?? string.Empty,
                    css.Modifiers, score.Value.Score, score.Value.MatchedOn));
            }
        }

        if (kind is null or "token")
        {
            foreach (var token in TokenNames())
            {
                var score = CatalogueRanker.Score(terms, token, [token], []);
                if (score is null) continue;

                hits.Add(new Hit("token", token, token, "Design token.", "/tokens", [],
                    score.Value.Score, score.Value.MatchedOn));
            }
        }

        if (kind is null or "page")
        {
            foreach (var page in CataloguePages.All)
            {
                var score = CatalogueRanker.Score(terms, page.Route.TrimStart('/'),
                    [page.Label, page.Keywords], [page.Blurb]);
                if (score is null) continue;

                // A page outranks an example that merely contains the thing: "badge"
                // should find the Badges page first.
                hits.Add(new Hit("page", page.Route, page.Label, page.Blurb, page.Route, [],
                    score.Value.Score + 50, score.Value.MatchedOn));
            }
        }

        if (kind is null or "goal" or "page") LiftNamedPages(terms, hits, kind);

        var clamped = Math.Clamp(limit, 1, MaxSearchResults);

        // Stable: ties keep source order, so two identical calls return identical JSON.
        var ranked = hits.OrderByDescending(h => h.Score).ToList();

        return new
        {
            meta = versions.For(installedVersion,
                ranked.Take(clamped).Where(h => h.Kind is "class" or "example")
                    .Select(h => (h.Ref, Since(h)))),
            hits = ranked.Take(clamped),
            total = ranked.Count,
            truncated = ranked.Count > clamped,
        };
    }

    [McpServerTool(Name = "get_example", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        The exact markup for one or more catalogue examples, byte-for-byte what the site renders.
        Paste it into a .razor page or an .html file — it is valid in both. Call after search.
        """)]
    public object GetExample(
        [Description("Example ids from search, e.g. [\"Badge/Semantic\"]. At most 5.")]
        [MaxLength(MaxExamples)] string[] ids,
        [Description("The Sedna.UI version your app has installed.")]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (ids is null || ids.Length == 0)
            throw new McpException(
                "ids is required: one or more example ids from search, e.g. [\"Badge/Semantic\"].");

        if (ids.Length > MaxExamples)
            throw new McpException(
                $"At most {MaxExamples} ids per call; {ids.Length} were requested. "
                + "Split them across calls, or use get_page for every example on one page.");

        var found = ids.Select(index.Example).OfType<IndexedExample>().ToList();
        var missing = ids.Where(id => index.Example(id) is null).ToList();

        var left = MarkupBudget;
        return new
        {
            meta = versions.For(installedVersion, found.SelectMany(Reported)),
            examples = found.Select(e => new
            {
                id = e.Id,
                page = e.Page,
                url = e.Route,
                title = e.Title,
                blurb = e.Blurb,
                language = e.Language,
                markup = Fit(e.Markup, ref left, out var truncated),
                truncated,
                classes = e.Classes,
                csharp = e.Members,
                since = Since(SinceExample(e)),
            }),
            notFound = missing,
        };
    }

    [McpServerTool(Name = "describe_class", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        What a CSS class actually does: the rules the shipped stylesheet declares for it, its
        cascade layer, its modifiers, its family's variants, the states its rules answer to —
        the attribute selectors and pseudo-classes written on the class itself — and which
        examples use it. Use it to choose between variants, to find the attribute that puts a
        class in a state, or to check a class an app already styles before upgrading.
        """)]
    public object DescribeClass(
        [Description("Class names, with or without the leading dot. At most 10.")]
        [MaxLength(MaxClasses)] string[] names,
        [Description("The Sedna.UI version your app has installed.")]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (names is null || names.Length == 0)
            throw new McpException(
                "names is required: one or more class names, with or without the leading dot.");

        if (names.Length > MaxClasses)
            throw new McpException(
                $"At most {MaxClasses} names per call; {names.Length} were requested. "
                + "Split them across calls.");

        var found = names.Select(index.Class).OfType<IndexedClass>().ToList();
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
                layer = c.Layer,
                // Read from the stylesheet the app serves, so it cannot drift from
                // what a browser would apply.
                declarations = c.Declarations,
                modifiers = c.Modifiers.Select(m => "." + m),
                // Derived from the selectors by build/class-states.sh: the block, its
                // block--modifier classes, and what is written on the same compound as this
                // class — so an attribute on an ancestor is never reported as its state.
                family = "." + c.States.Family,
                variants = c.States.Variants.Select(m => "." + m),
                states = new
                {
                    attributes = c.States.Attributes,
                    pseudoClasses = c.States.PseudoClasses,
                },
                combinedWith = c.States.CombinedWith.Select(m => "." + m),
                usedByExamples = c.UsedByExamples,
                since = Since(versions.SinceClass(c.Name)),
            }),
            otherSelectors = others.Select(c => new
            {
                name = "#" + c.Name,
                layer = c.Layer,
                declarations = c.Declarations,
                usedByExamples = c.UsedByExamples,
            }),
            // A name a release renamed: what replaced it, so an upgrade converts by the map
            // and not by guessing from a prefix.
            renamed = missing.Select(Renames.Of).OfType<Renames.Rename>().Select(r => new
            {
                name = "." + r.Old,
                use = r.New.Select(n => "." + n),
                since = r.Release,
            }),
            notFound = missing,
            notes = missing.Select(n => new { name = n, note = WhyNotAClass(n) }),
        };
    }

    /// <summary>Why a name came back in <c>notFound</c>, in one sentence.</summary>
    /// <remarks>
    /// Silence is the expensive answer here. An empty result reads as a statement about
    /// the library — "there is no such thing" — when it is a statement about the tool,
    /// and an agent acting on the first writes markup that does nothing.
    /// </remarks>
    private string WhyNotAClass(string name)
    {
        if (name.StartsWith('#'))
            return index.IdSelector(name) is not null
                ? "An id, not a class — this tool indexes classes. The stylesheet does declare it: "
                  + "its rules are under otherSelectors."
                : "An id, not a class — this tool indexes classes, and the stylesheet declares no "
                  + "rule for this id either.";

        if (name.IndexOfAny(SelectorPunctuation) >= 0)
            return "A selector, not a class name — pass one class at a time, without the dot or "
                   + "anything around it.";

        if (Renames.Of(name) is { } rename)
            return $"Renamed in {rename.Release}: use {string.Join(" ", rename.New.Select(n => "." + n))} "
                   + "together, as renamed lists — replace the whole class, not its prefix.";

        return "No class of that name is declared. Try search, which also matches a class by what "
               + "its rules say.";
    }

    [McpServerTool(Name = "get_page", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        With an id, every example on one catalogue page — one call instead of five — and the
        page's design-guide entry: what it is for, what to combine it with, what it is not for.
        Without one, the list of pages, which is the fastest way to see what the library covers.
        """)]
    public object GetPage(
        [Description("A route from search, e.g. \"/table\". Omit to list every page.")]
        [MaxLength(McpLimits.Name)] string? id = null,
        [Description("The Sedna.UI version your app has installed.")]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        if (id is null)
        {
            return new
            {
                meta = versions.For(installedVersion),
                pages = CataloguePages.All.Select(p => new
                {
                    id = p.Route,
                    title = p.Label,
                    group = p.Group,
                    section = p.Section,
                    blurb = p.Blurb,
                    exampleCount = index.Examples.Count(e => e.Route == p.Route),
                }),
            };
        }

        var route = id.StartsWith('/') ? id : "/" + id;
        var page = CataloguePages.All.FirstOrDefault(p =>
            string.Equals(p.Route, route, StringComparison.OrdinalIgnoreCase));

        if (page is null)
            return new { meta = versions.For(installedVersion), notFound = id };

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
                blurb = e.Blurb,
                classes = e.Classes,
                csharp = e.Members,
                since = Since(SinceExample(e)),
            }),
        };
    }

    /// <summary>The fixed topics <c>get_guide</c> takes beside an id or a route.</summary>
    private const string Principles = "principles";
    private const string GoalList = "goals";

    [McpServerTool(Name = "get_guide", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        The Sedna.UI design guide — which part answers what the app's user has to do, and how to
        compose a page with it. A goal id (search returns them as kind "goal") gives the page to
        start from, the parts around it, how they combine and the usual mistake. A page route,
        e.g. "/table", gives that component's entry: use it for, combine with, not for, and the
        goals it answers. "principles" lists the sections on composition, spacing, colour,
        actions, feedback, density, motion and words, and a section id returns one; "goals" lists
        every goal.
        """)]
    public object GetGuide(
        [Description("\"principles\", a section id, \"goals\", a goal id, or a page route such as \"/table\". Omit for principles.")]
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
                goals = guide.Goals.Select(g => new { id = g.Id, goal = g.Goal, group = g.Group, start = g.PrimaryPage }),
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
                group = goal.Group,
                phrases = goal.Phrases,
                answer = goal.Answer.Select(a => new
                {
                    page = a.Page,
                    title = DesignGuide.LabelOf(a.Page),
                    role = a.Role,
                    useFor = guide.EntryFor(DesignGuide.Split(a.Page).Route)?.UseFor,
                }),
                how = goal.How,
                avoid = goal.Avoid,
                next = "get_page or get_example on the primary page for the markup.",
            };
        }

        var route = name.StartsWith('/') ? name : "/" + name;
        if (CataloguePages.All.FirstOrDefault(p =>
                string.Equals(p.Route, DesignGuide.Split(route).Route, StringComparison.OrdinalIgnoreCase)) is { } page)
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

        throw new McpException(
            $"Unknown topic \"{topic}\". Use \"{Principles}\", a section id ({string.Join(", ", guide.Sections.Select(s => s.Id))}), "
            + $"\"{GoalList}\", a goal id from search with kind \"goal\" (e.g. \"{guide.Goals.FirstOrDefault()?.Id}\"), "
            + "or a page route such as \"/table\" — or omit it for principles.");
    }

    /// <summary>One page's guide entry, as get_page and get_guide return it.</summary>
    private object Entry(GuideEntry entry) => new
    {
        useFor = entry.UseFor,
        combineWith = entry.CombineWith.Select(c => new { page = c.Page, title = DesignGuide.LabelOf(c.Page), how = c.How }),
        notFor = entry.NotFor.Select(n => new { text = n.Text, instead = n.Instead, title = DesignGuide.LabelOf(n.Instead) }),
        goals = guide.GoalsOf(entry).Select(g => new { id = g.Id, goal = g.Goal }),
    };

    [McpServerTool(Name = "get_tokens", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [Description("""
        The design tokens, as an ordered list of blocks. Every colour in the library resolves
        through one of these, and redefining them in your own brand.css rebrands the whole app.
        Never declare a token name the library does not already define.
        """)]
    public object GetTokens(
        [Description("Substring filter on the token name, e.g. \"brand\". Omit for all of them.")]
        [MaxLength(McpLimits.Name)] string? filter = null,
        [Description("The Sedna.UI version your app has installed.")]
        [MaxLength(McpLimits.Short)] string? installedVersion = null)
    {
        var blocks = new List<object>();
        var seen = new List<(string, string?)>();

        foreach (var block in index.Tokens.RootElement.GetProperty("blocks").EnumerateArray())
        {
            var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var token in block.GetProperty("tokens").EnumerateObject())
            {
                if (filter is not null
                    && !token.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;

                tokens[token.Name] = token.Value.GetString() ?? string.Empty;
                seen.Add((token.Name, versions.SinceToken(token.Name)));
            }

            if (tokens.Count == 0) continue;

            blocks.Add(new
            {
                media = block.GetProperty("media").ValueKind == JsonValueKind.Null
                    ? null
                    : block.GetProperty("media").GetString(),
                selector = block.GetProperty("selector").GetString(),
                tokens,
            });
        }

        return new
        {
            meta = versions.For(installedVersion, seen),
            // An ordered array, not a map keyed by theme: `:root` appears three
            // times across the blocks, and a map would silently lose two of them.
            blocks,
            note = "Redefine these in your own stylesheet, loaded after the library's. "
                   + "Only names the library already declares.",
        };
    }

    [McpServerTool(Name = "get_integration_guide", ReadOnly = true, Destructive = false,
        Idempotent = true, OpenWorld = false)]
    [Description("""
        How to install, set up and configure Sedna.UI in an app: the host page with its load order, the branding
        recipe, the JavaScript and C# surface, the rules a consuming app follows, the graph's,
        the rich-text editor's and the chart's references, and — for an app moving to a newer release — every
        class each release renamed, old name to the classes that look the same. Call once when
        integrating or upgrading, not per page.
        """)]
    public object GetIntegrationGuide(
        [Description("One of: host-page, branding, javascript, rules, graph, editor, charts, upgrade. Omit for host-page.")]
        [MaxLength(McpLimits.Short)] string? section = null)
    {
        var name = section?.ToLowerInvariant() ?? "host-page";
        var markdown = name switch
        {
            "host-page" => Docs.Read("getting-started.md"),
            "branding" => Docs.Read("getting-started.md"),
            "javascript" => Docs.Read("architecture.md"),
            "rules" => Docs.Read("CLAUDE.consuming-app.md"),
            "graph" => Docs.Read("graph.md"),
            "editor" => Docs.Read("editor.md"),
            "charts" => Docs.Read("charts.md"),
            "upgrade" => Upgrade(),
            _ => throw new McpException(
                $"Unknown section \"{section}\". Use one of: {string.Join(", ", Sections)} — "
                + "or omit it for host-page."),
        };

        return new { meta = versions.For(null), section = name, markdown };
    }

    /// <summary>
    /// The upgrade section: where each release's breaking changes are, and every class each
    /// release renamed, as markdown an agent can follow without another call.
    /// </summary>
    private static string Upgrade()
    {
        var md = new System.Text.StringBuilder();
        md.AppendLine("# Upgrading Sedna.UI");
        md.AppendLine();
        md.AppendLine("Each release's breaking changes are listed first in its notes on the GitHub releases page. "
            + "Before 1.0 a breaking change ships in a minor version. Class renames are below, and attached "
            + "to each release as renames-<version>.json. `describe_class` answers an old name with what replaced it.");
        foreach (var map in Renames.All)
        {
            md.AppendLine();
            md.AppendLine($"## {map.From} → {map.Release}");
            md.AppendLine();
            md.AppendLine(map.About);
            md.AppendLine();
            md.AppendLine("| Old | Use |");
            md.AppendLine("|---|---|");
            foreach (var r in map.Renames)
                md.AppendLine($"| `.{r.Old}` | {string.Join(" ", r.New.Select(n => $"`.{n}`"))} |");
        }
        return md.ToString();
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

    /// <summary>Above every ordinary hit: a page the query names by its title, and its goals.</summary>
    private const int Named = 1500;

    /// <summary>Below <see cref="Named"/> by more than a lifted goal rises: a page reached only
    /// through one of its goals, and that page's goals.</summary>
    private const int ByGoal = 1100;

    /// <summary>
    /// A query that names a page — its title or its route — or one of the goals its guide
    /// entry lists, and whose every other word is that page's or its goals', is a question about
    /// that page. It and the goals the query touches go first, whatever the AND of the ordinary
    /// ranking made of a query spread over several goals.
    /// </summary>
    /// <remarks>
    /// <para>
    /// "first-run tour spotlight coach mark welcome new user" names <c>/spotlight</c> and
    /// touches all three of its goals, and found nothing: no single candidate carries all nine
    /// words, so the AND dropped every one. The words are matched whole, or as the start of a
    /// word — "mark" is "marks" — and a page's own words cover its label, route, keywords and
    /// blurb and the ids, sentences and phrases of its goals.
    /// </para>
    /// <para>
    /// The order inside the lift: the page's goals that matched every word on their own, in the
    /// ranking's own order, then those whose phrase the query holds, then the page, then the
    /// goals that carry some of the other words. A page named by its title outranks one reached
    /// through a goal, the longer title and the one earlier in the query first. A query that is
    /// one candidate's whole name is left as the ranking had it, except that the page whose goal
    /// it names comes up behind that goal; and a page reached through a goal alone is not lifted
    /// while another page's goal matched every word too.
    /// </para>
    /// </remarks>
    private void LiftNamedPages(List<string> terms, List<Hit> hits, string? kind)
    {
        if (terms.Count == 0) return;
        // A query that is a class's, a token's or a page's own name asks for that one.
        if (hits.Any(h => h.Kind != "goal" && h.Score >= CatalogueRanker.WholeName)) return;
        var wholeGoals = hits.Where(h => h.Kind == "goal" && h.Score >= CatalogueRanker.WholeName)
            .Select(h => h.Ref).ToHashSet(StringComparer.Ordinal);
        var query = " " + string.Join(' ', terms) + " ";

        // The goals that matched every word on their own, at a goal's strength, and their scores.
        var strong = hits.Where(h => h.Kind == "goal" && h.Score >= GoalFloor)
            .GroupBy(h => h.Ref, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Max(h => h.Score), StringComparer.Ordinal);

        foreach (var page in CataloguePages.All)
        {
            var entry = guide.EntryFor(page.Route);
            var goals = entry is null ? [] : guide.GoalsOf(entry);
            var ids = goals.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);

            // The name the query holds, the longest of the title and the route.
            var pageNames = new[] { page.Label, page.Route.TrimStart('/') }
                .Select(CatalogueRanker.Normalise).Where(n => n.Length > 0).ToList();
            var named = pageNames.Where(n => query.Contains(" " + n + " ", StringComparison.Ordinal))
                .OrderByDescending(n => n.Length).FirstOrDefault();
            var namesPage = named is not null && wholeGoals.Count == 0;
            var namedGoals = goals.Where(g => GoalNames(g).Any(n => query.Contains(" " + n + " ", StringComparison.Ordinal)))
                .Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
            if (!namesPage && namedGoals.Count == 0) continue;

            // Reached through a goal alone, while another page's goal matched too: that one may
            // be the answer, and a goal asked for by its whole name is only this page's if it owns it.
            if (!namesPage && (!strong.Keys.All(ids.Contains) || !wholeGoals.All(ids.Contains))) continue;

            var own = string.Join(' ', new[] { page.Label, page.Route, page.Keywords, page.Blurb }
                .Concat(goals.SelectMany(GoalWords)));
            if (!terms.All(t => Covers(own, t))) continue;

            // The words beyond the page's name say which of its goals are asked about.
            var nameWords = namesPage ? named!.Split(' ').ToHashSet(StringComparer.Ordinal) : [];
            var asked = terms.Where(t => !nameWords.Contains(t)).ToList();

            // A longer title, and one earlier in the query, before a shorter or later one.
            var at = namesPage ? query[..query.IndexOf(" " + named + " ", StringComparison.Ordinal)].Count(c => c == ' ') : 0;
            var baseScore = namesPage ? Named + 10 * Math.Min(nameWords.Count, 4) + Math.Max(0, 9 - at) : ByGoal;

            if (kind is null or "page")
            {
                hits.RemoveAll(h => h.Kind == "page" && h.Ref == page.Route);
                hits.Add(new Hit("page", page.Route, page.Label, page.Blurb, page.Route, [], baseScore, "name"));
            }

            if (kind is not (null or "goal")) continue;
            foreach (var goal in goals)
            {
                var words = string.Join(' ', GoalWords(goal));
                var touched = asked.Count(t => Covers(words, t));
                if (touched == 0 && !namedGoals.Contains(goal.Id) && !strong.ContainsKey(goal.Id)) continue;

                var score = strong.TryGetValue(goal.Id, out var strict) ? baseScore + 100 + strict / 10
                    : namedGoals.Contains(goal.Id) ? baseScore + 50 + Math.Min(touched, 49)
                    : baseScore - 100 + Math.Min(touched, 49);
                var existing = hits.FindIndex(h => h.Kind == "goal" && h.Ref == goal.Id);
                if (existing >= 0 && hits[existing].Score >= score) continue;
                if (existing >= 0) hits.RemoveAt(existing);
                hits.Add(new Hit("goal", goal.Id, goal.Goal, Trim(goal.How), goal.PrimaryPage, [], score, "goal"));
            }
        }
    }

    private static IEnumerable<string> GoalNames(GuideGoal goal) =>
        goal.Phrases.Prepend(goal.Goal).Prepend(goal.Id).Select(CatalogueRanker.Normalise);

    private static IEnumerable<string> GoalWords(GuideGoal goal) =>
        goal.Phrases.Prepend(goal.Goal).Prepend(goal.Id);

    /// <summary>The term as a whole word of the text, or as the start of one of three letters or more.</summary>
    private static bool Covers(string text, string term) =>
        CatalogueRanker.Terms(text).Any(w => w == term || (term.Length >= 3 && w.StartsWith(term, StringComparison.Ordinal)));

    /// <summary>A blurb short enough to scan in a result list.</summary>
    private static string Trim(string blurb) =>
        blurb.Length <= 160 ? blurb : blurb[..blurb.LastIndexOf(' ', 160)] + "…";

    private string? Since(Hit hit) => hit.Kind switch
    {
        "class" => versions.SinceClass(hit.Ref),
        // From the example itself, never from hit.Classes: those are capped at eight
        // for the result list, and a floor computed from a truncated list is an
        // understated one — the direction that gets an agent to copy something its
        // app does not have.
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

    private IEnumerable<string> TokenNames() =>
        index.Tokens.RootElement.GetProperty("blocks").EnumerateArray()
            .SelectMany(b => b.GetProperty("tokens").EnumerateObject().Select(t => t.Name))
            .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// An example's markup, whole while the answer has room for it. Copied markup has to be
    /// complete, so an example is cut only when the ones before it in the same call used the
    /// room up, and the cut says to ask for it alone.
    /// </summary>
    private static string Fit(string markup, ref int left, out bool truncated)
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
