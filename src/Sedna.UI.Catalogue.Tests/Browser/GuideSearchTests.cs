using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The topbar search offers a goal for every phrase written for it, ranked by the library's own
/// matcher in the browser — the one the reader actually types into.
/// </summary>
/// <remarks>
/// <c>sednaUi.search.rank</c> is the ranking the panel shows, so asking it directly checks every
/// phrase without typing each one; a goal, or the page that is its answer, has to be inside the rows the panel shows before it says
/// how many more there are. A row above it is one whose title begins with what was typed.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class GuideSearchTests(CatalogueAppFixture app)
{
    /// <summary>The rows the results panel shows (25-search.js's MAX).</summary>
    private const int Shown = 8;

    [BrowserFact]
    public async Task Every_phrase_offers_its_goal_in_the_topbar_search()
    {
        var page = await app.OpenInteractiveAsync("/");
        // The index is fetched when a reader first goes to the search.
        await page.Locator("#cat-search").FocusAsync();
        await page.WaitForFunctionAsync("() => sednaUi.search.rank('data grid').length > 0");

        var problems = new List<string>();
        foreach (var goal in GuideFiles.Guide.Goals)
        {
            foreach (var phrase in goal.Phrases)
            {
                var ranked = await page.EvaluateAsync<Ranked[]>(
                    "q => sednaUi.search.rank(q).map(i => ({ title: i.title, href: i.href || '', tag: i.tag || '' }))", phrase);
                var answer = goal.PrimaryPage.Split('#')[0];
                if (!ranked.Take(Shown).Any(r => r.Tag == "goal" ? r.Title == CatalogueTools.WithoutLead(goal.Goal) : r.Href.Split('#')[0] == answer))
                    problems.Add($"\"{phrase}\" does not offer \"{goal.Goal}\" in the rows the panel shows, but: {string.Join("; ", ranked.Take(Shown).Select(r => r.Title))}.");
            }
        }

        await page.CloseAsync();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [BrowserFact]
    public async Task Every_other_name_of_a_part_offers_its_page_in_the_topbar_search()
    {
        var page = await app.OpenInteractiveAsync("/");
        // The index is asked for when the field is first used.
        await page.Locator("#cat-search").FocusAsync();
        await page.WaitForFunctionAsync("() => sednaUi.search.rank('data grid').length > 0");

        var problems = new List<string>();
        var names = app.Services.GetRequiredService<SearchWords>().OtherNames.Where(n => n.Key[0] == '/').ToList();
        Assert.NotEmpty(names);
        foreach (var (route, others) in names)
        {
            foreach (var name in others)
            {
                var ranked = await page.EvaluateAsync<Ranked[]>("q => sednaUi.search.rank(q).map(i => ({ href: i.href || '', title: i.title }))", name);
                var shown = ranked.Take(Shown).ToList();
                // A word that most of the titles shown carry is answered by those, not by another name.
                var titled = shown.Count(r => r.Title.Contains(name, StringComparison.OrdinalIgnoreCase)) >= Shown * 3 / 4;
                if (!titled && !shown.Any(r => r.Href.Split('#')[0] == route))
                    problems.Add($"\"{name}\" does not offer {route} in the rows the panel shows, but: {string.Join("; ", shown.Select(r => r.Title))}.");
            }
        }

        await page.CloseAsync();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private sealed class Ranked
    {
        public string Href { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
    }
}
