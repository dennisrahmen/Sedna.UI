using System.Text.Json;
using Sedna.UI.Catalogue.Components.Docs;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>Everything the search can answer with, from the registry, the guide and the index.</summary>
internal static class SearchEntries
{
    /// <summary>
    /// The goals, the pages, the examples, the classes, the tokens, the icons, and the subjects
    /// the library has no part for, in the order that breaks a tie.
    /// </summary>
    public static IEnumerable<SearchEntry> All(CatalogueIndex index, DesignGuide guide, SearchWords words)
    {
        foreach (var subject in words.Subjects)
            yield return new SearchEntry("absent", subject.Id, subject.Title, subject.Note, subject.Page) { Names = [subject.Title, .. subject.Names] };

        foreach (var goal in guide.Goals)
            yield return new SearchEntry("goal", goal.Id, goal.Goal, goal.How, goal.PrimaryPage)
            {
                Names = [goal.Id, goal.Goal, .. goal.Phrases],
                Text = $"{goal.How} {goal.Avoid}",
            };

        foreach (var page in CataloguePages.All)
            yield return new SearchEntry("page", page.Route, page.Label, page.Blurb, page.Route)
            {
                Names = [page.Label, page.Route, .. words.OtherNames.GetValueOrDefault(page.Route, [])],
                Tags = page.Keywords,
                Text = $"{page.Blurb} {page.Group} {page.Section} {guide.EntryFor(page.Route)?.UseFor}",
            };

        foreach (var example in index.Examples)
            yield return new SearchEntry("example", example.Id, example.Title, example.Blurb, example.Place)
            {
                Names = [example.Title, example.Id, .. words.OtherNames.GetValueOrDefault(example.Id, [])],
                Tags = string.Join(' ', [.. example.Classes, .. example.Ids, .. example.Attributes, .. example.Members]),
                Text = example.Blurb,
                Source = example.Markup,
                Classes = example.Classes,
            };

        foreach (var css in index.Classes)
            yield return new SearchEntry("class", "." + css.Name, "." + css.Name, css.Declarations, css.Page)
            {
                Names = [css.Name],
                Source = css.AllDeclarations,
            };

        foreach (var (name, value) in index.RootTokens)
            yield return new SearchEntry("token", name, name, value, "/tokens") { Names = [name] };

        foreach (var icon in index.IconNames)
            yield return new SearchEntry("icon", icon, icon, string.Empty, "/getting-started") { Names = [icon[3..], icon] };
    }
}
