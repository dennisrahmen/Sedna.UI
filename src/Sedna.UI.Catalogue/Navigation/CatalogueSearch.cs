using Sedna.UI.Catalogue.Components.Docs;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Mcp;

namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// What the topbar search can find: every page, every goal in the design guide, and every
/// example on a page.
/// </summary>
/// <remarks>
/// <para>
/// Built once at startup from the same two sources everything else on the site is
/// — <see cref="CataloguePages"/> and the embedded example resources — so a page
/// or an example cannot exist without being findable, and the search cannot offer
/// a result that is not there.
/// </para>
/// <para>
/// An example carries the classes it uses as keywords rather than its prose. That
/// is what makes <c>badge--go</c> land on the example that writes it, which is the
/// question this site is actually asked; full text is the MCP server's
/// <c>search</c> tool, which does not have to fit in a dropdown.
/// </para>
/// <para>
/// A goal carries its phrases as keywords and opens its primary answer, so typing what the
/// user should be able to do — "upload a file", "data grid" — offers the part to start from.
/// <c>GuideSearchTests</c> types every phrase into the box.
/// </para>
/// <para>
/// The browser ranks this list with the library's own matcher, as an app's search does, so the box
/// answers while a page is still connecting. The words come from where the MCP server's search has
/// them: <see cref="SearchWords"/>' other names for a part, and the German ones, each on the page
/// that <see cref="CatalogueRanker"/> answers with.
/// </para>
/// </remarks>
internal sealed class CatalogueSearch
{
    public CatalogueSearch(CatalogueIndex index, DesignGuide guide, SearchWords words, CatalogueRanker ranker)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(guide);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(ranker);

        var labels = CataloguePages.All.ToDictionary(p => p.Route, p => p.Label, StringComparer.Ordinal);

        // A word of another language belongs to the page its English finds.
        var foreign = words.Translations
            .Select(t => (t.Word, Found: ranker.Find(t.English, e => e.Kind == "page")))
            .Where(t => t.Found.Close)
            .ToLookup(t => t.Found.Hits[0].Entry.Ref, t => t.Word, StringComparer.Ordinal);

        var pages = CataloguePages.All.Select(page => new SearchItem
        {
            Title = page.Label,
            Href = page.Route,
            Code = page.Route,
            Meta = page.Blurb,
            // Commas make each a name of its own, so the last counts as much as the first.
            Keywords = string.Join(", ", words.OtherNames.GetValueOrDefault(page.Route, [])
                .Concat(foreign[page.Route])
                .Concat($"{page.Keywords} {page.Group} {page.Section}".Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)),
        });

        var goals = guide.Goals.Select(goal => new SearchItem
        {
            // Every goal begins with the same words, and here the reader is that user.
            Title = CatalogueTools.WithoutLead(goal.Goal),
            Href = goal.PrimaryPage,
            Meta = DesignGuide.LabelOf(goal.PrimaryPage),
            Tag = "goal",
            // The phrases first: the ranking demotes a match by how far into the field it is.
            Keywords = $"{string.Join(", ", goal.Phrases)}, {goal.Id.Replace('-', ' ')}",
        });

        var examples = index.Examples.Select(example => new SearchItem
        {
            Title = example.Title,
            // The anchor CatExample renders, so a result opens at the section
            // rather than at the top of a page holding a dozen of them.
            Href = $"{example.Route}#{Slug.From(example.Title)}",
            Meta = labels.GetValueOrDefault(example.Route, example.Page),
            Tag = "example",
            Keywords = words.OtherNames.TryGetValue(example.Id, out var names)
                ? $"{string.Join(", ", names)}, {string.Join(' ', example.Classes)}"
                : string.Join(' ', example.Classes),
        });

        Items = [.. pages, .. goals, .. examples];
    }

    /// <summary>The whole index, in the order the ranking uses to break ties.</summary>
    public IReadOnlyList<SearchItem> Items { get; }
}
