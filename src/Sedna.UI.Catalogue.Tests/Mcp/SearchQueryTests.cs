using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What people and agents type, and what has to come first: <c>Mcp/search-queries.txt</c> asked of
/// <see cref="CatalogueRanker"/>.
/// </summary>
/// <remarks>
/// The table is the search's specification. A query that misses is a word missing in
/// <c>Data/search-words.txt</c> or a phrase missing on a goal far more often than a weight in the
/// ranker.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class SearchQueryTests(CatalogueAppFixture app)
{
    private sealed record Query(string Text, string[] Accepted, int Within);

    private CatalogueRanker Ranker => app.Services.GetRequiredService<CatalogueRanker>();

    private static List<Query> Queries()
    {
        using var reader = new StreamReader(typeof(SearchQueryTests).Assembly.GetManifestResourceStream("search-queries.txt")!);
        var queries = reader.ReadToEnd().Split('\n')
            .Where(l => l.Contains('|', StringComparison.Ordinal) && l[0] != '#')
            .Select(l => l.Split('|', StringSplitOptions.TrimEntries))
            .Select(p => new Query(p[0], p[1].Split(',', StringSplitOptions.TrimEntries),
                p.Length > 2 ? int.Parse(p[2], CultureInfo.InvariantCulture) : 1))
            .ToList();
        Assert.NotEmpty(queries);
        return queries;
    }

    private static bool Answers(SearchEntry entry, string accepted) =>
        accepted.StartsWith("absent:", StringComparison.Ordinal) ? entry.Kind == "absent" && entry.Ref == accepted[7..]
        : entry.Ref == accepted || (accepted[0] == '/' && entry.Page.Split('#')[0] == accepted);

    [Fact]
    public void Every_query_is_answered_first_by_what_it_asks_for()
    {
        var problems = new List<string>();
        foreach (var (text, accepted, within) in Queries())
        {
            var hits = Ranker.Find(text).Hits;
            if (accepted is ["none"])
            {
                if (hits.Count > 0) problems.Add($"\"{text}\" is about nothing here and finds {hits[0].Entry.Ref}.");
                continue;
            }

            if (!hits.Take(within).Any(h => accepted.Any(a => Answers(h.Entry, a))))
                problems.Add($"\"{text}\" finds {string.Join(", ", hits.Take(3).Select(h => h.Entry.Ref))}, not {string.Join(" or ", accepted)}.");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Every_other_name_belongs_to_a_page_or_an_example_there_is()
    {
        var words = app.Services.GetRequiredService<SearchWords>();
        var examples = app.Services.GetRequiredService<CatalogueIndex>().Examples.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var routes = CataloguePages.All.Select(p => p.Route).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(words.OtherNames);
        Assert.DoesNotContain(words.OtherNames.Keys, k => !routes.Contains(k) && !examples.Contains(k));
        Assert.NotEmpty(words.Subjects);
        Assert.DoesNotContain(words.Subjects, s => !routes.Contains(s.Page));
    }

    [Fact]
    public void The_same_query_is_answered_the_same_way_every_time()
    {
        string[] Refs() => Ranker.Find("sort a table").Hits.Select(h => h.Entry.Ref).ToArray();
        var first = Refs();
        Assert.All(Enumerable.Range(0, 3), _ => Assert.Equal(first, Refs()));
    }

    [Fact]
    public void A_search_reads_the_index_without_taking_the_catalogue_apart_again()
    {
        // Every entry's text was once normalised on every call, tens of megabytes each.
        var ranker = Ranker;
        ranker.Find("sort a table by a column");

        var before = GC.GetAllocatedBytesForCurrentThread();
        ranker.Find("sort a table by a column");
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < 2_000_000, $"One search allocates {allocated:N0} bytes.");
    }

    [Fact]
    public async Task A_misspelt_query_says_how_it_was_read_and_a_vain_one_says_so()
    {
        var mcp = new McpClient(app.Client);

        var corrected = await mcp.Tool("search", new { query = "calender" });
        Assert.Equal("calendar", corrected.GetProperty("correctedTo").GetString());

        var absent = await mcp.Tool("search", new { query = "gantt chart" });
        Assert.Equal("absent", absent.GetProperty("hits")[0].GetProperty("kind").GetString());

        var nothing = await mcp.Tool("search", new { query = "quantum tunnel" });
        Assert.Empty(nothing.GetProperty("hits").EnumerateArray());
        Assert.False(nothing.TryGetProperty("correctedTo", out _));
        Assert.False(string.IsNullOrEmpty(nothing.GetProperty("note").GetString()));
    }
}
