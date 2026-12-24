using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// Which page documents a class: the one that is about the class or its block, and not the one whose
/// examples happen to write it most. Nearly every page has a button on it.
/// </summary>
/// <remarks>
/// A page is a candidate when the design guide has an entry for it. It is about a name when it is named
/// after it or its <see cref="CataloguePage.Keywords"/> list it. A name no page is about is asked again as
/// the block it is a part of: <c>.empty-state-title</c>, then <c>.empty-state</c>.
/// </remarks>
internal sealed class ClassPages
{
    private static readonly Regex Mention = new(@"(?<![\w-])\.(-?[a-zA-Z][\w-]*)", RegexOptions.Compiled);

    private readonly IReadOnlySet<string> _declared;
    private readonly List<(CataloguePage Page, HashSet<string> Keywords, HashSet<string> Words)> _pages;
    private readonly Dictionary<(string Name, string Route), int> _named = [];
    private readonly Dictionary<(string Name, string Route), int> _used = [];
    private readonly Dictionary<string, int> _prose = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _markup = new(StringComparer.Ordinal);

    public ClassPages(IReadOnlySet<string> declared, IReadOnlyList<IndexedExample> examples, IEnumerable<(string Route, string Source)> sources, DesignGuide guide)
    {
        _declared = declared;
        _pages = [.. CataloguePages.All.Where(p => guide.EntryFor(p.Route) is not null)
            .Select(p => (p, p.Keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal), Words(p.Route.TrimStart('/'))))];

        foreach (var (route, source) in sources)
            foreach (var written in Mention.Matches(source).Select(m => m.Groups[1].Value))
            {
                _prose[route] = _prose.GetValueOrDefault(route) + 1;
                // A part named is its block named too.
                foreach (var name in Wider(written).Prepend(written).Distinct(StringComparer.Ordinal))
                    _named[(name, route)] = _named.GetValueOrDefault((name, route)) + 1;
            }

        foreach (var example in examples)
            foreach (var name in example.Classes)
            {
                _markup[example.Route] = _markup.GetValueOrDefault(example.Route) + 1;
                _used[(name, example.Route)] = _used.GetValueOrDefault((name, example.Route)) + 1;
            }
    }

    /// <summary>The route of the page that documents a class, or empty when no page shows it.</summary>
    public string Of(IndexedClass css)
    {
        string[] names = [css.Name, .. Wider(css.Name)];
        foreach (var name in names)
        {
            if (_pages.Find(p => p.Page.Route == "/" + name || p.Page.Route == "/" + name + "s").Page is { } own) return own.Route;
            if (Best(name, _pages.Where(p => p.Keywords.Contains(name) && (Named(name, p.Page) > 0 || Used(name, p.Page) > 0))) is { } about) return about;
        }

        // The registry names a scale of utilities once: sedna-gap for .sedna-gap-12.
        for (var i = css.Name.LastIndexOf('-'); i > "sedna-".Length && css.Name.StartsWith("sedna-", StringComparison.Ordinal); i = css.Name.LastIndexOf('-', i - 1))
            if (_pages.Find(p => p.Keywords.Contains(css.Name[..i])).Page is { } scale) return scale.Route;

        // A utility is on every page, so the utilities' own pages come first.
        if (css.Name.StartsWith("sedna-", StringComparison.Ordinal)
            && Best(css.Name, _pages.Where(p => p.Page.Group == CataloguePages.Utilities && (Named(css.Name, p.Page) > 0 || Used(css.Name, p.Page) > 0))) is { } utility)
            return utility;

        var block = names[^1];
        return Best(block, _pages.Where(p => Named(block, p.Page) > 0))
            ?? Best(block, _pages.Where(p => Used(block, p.Page) > 0))
            ?? Best(css.Name, _pages.Where(p => Used(css.Name, p.Page) > 0))
            ?? (css.UsedByExamples.Count == 0 ? string.Empty : CataloguePages.All.Where(p => Used(css.Name, p) > 0).Select(p => p.Route).FirstOrDefault(string.Empty));
    }

    private int Named(string name, CataloguePage page) => _named.GetValueOrDefault((name, page.Route));

    private int Used(string name, CataloguePage page) => _used.GetValueOrDefault((name, page.Route));

    private string? Best(string name, IEnumerable<(CataloguePage Page, HashSet<string> Keywords, HashSet<string> Words)> pages)
    {
        var own = Words(name);
        return pages
            .OrderByDescending(p => p.Words.IsSubsetOf(own))
            // How much of the page is about it: a long page names and uses more of everything.
            .ThenByDescending(p => (Named(name, p.Page) / Math.Sqrt(_prose.GetValueOrDefault(p.Page.Route) + 20))
                + (2.0 * Used(name, p.Page) / Math.Sqrt(_markup.GetValueOrDefault(p.Page.Route) + 50)))
            .ThenBy(p => p.Page.Route, StringComparer.Ordinal)
            .Select(p => p.Page.Route).FirstOrDefault();
    }

    /// <summary>The words of a name or a route, one form for one and many.</summary>
    private static HashSet<string> Words(string name) =>
        name.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(w => w.TrimEnd('s')).ToHashSet(StringComparer.Ordinal);

    /// <summary>The declared names a name is a variant or a part of, the nearest first.</summary>
    private IEnumerable<string> Wider(string name)
    {
        for (var i = name.Length - 1; i > 0; i--)
            if (name[i] == '-' && name[i - 1] != '-' && _declared.Contains(name[..i])) yield return name[..i];
    }
}
