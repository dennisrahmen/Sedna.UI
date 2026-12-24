using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The design guide over MCP: <c>search</c> finds a goal from the words a developer types,
/// <c>get_guide</c> answers every topic it names, and <c>get_page</c> carries the entry.
/// </summary>
/// <remarks>
/// The search test is what keeps goal search right as the guide grows: every phrase of every
/// goal, typed as it is written, has to bring that goal back as the first goal and among the
/// first hits overall. A new goal whose phrases another goal answers better fails here, naming
/// both.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class McpGuideTests(CatalogueAppFixture app)
{
    /// <summary>How far down the hits a goal may come and still be what the agent reads first.</summary>
    private const int TopHits = 3;

    private McpClient Mcp => new(app.Client);

    [Fact]
    public async Task Every_phrase_finds_its_goal_first()
    {
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        var goals = GuideFiles.Guide.Goals;
        Assert.NotEmpty(goals);

        // The searches are independent reads of one running app; issuing them side by side
        // keeps this test from being the longest in the project.
        var queries = goals.SelectMany(goal => goal.Phrases.Append(goal.Goal).Select(query => (goal, query)));
        await Parallel.ForEachAsync(queries, new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (item, _) =>
        {
            var (goal, query) = item;
            var hits = (await Mcp.Tool("search", new { query, limit = 25 }))
                .GetProperty("hits").EnumerateArray().ToList();
            var firstGoal = hits.FindIndex(h => h.GetProperty("kind").GetString() == "goal");

            if (firstGoal < 0)
                problems.Add($"\"{query}\" finds no goal; it should find \"{goal.Id}\".");
            else if (hits[firstGoal].GetProperty("ref").GetString() != goal.Id)
                problems.Add($"\"{query}\" finds the goal \"{hits[firstGoal].GetProperty("ref").GetString()}\" "
                             + $"before \"{goal.Id}\". Make the phrase say what only \"{goal.Id}\" is about.");
            else if (firstGoal >= TopHits)
                problems.Add($"\"{query}\" ranks \"{goal.Id}\" {firstGoal + 1}th, after "
                             + string.Join(", ", hits.Take(firstGoal).Select(h => h.GetProperty("ref").GetString())) + ".");
        });

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Order(StringComparer.Ordinal)));
    }

    [Theory]
    // Sentences no goal was written with, the way an agent asks for a page.
    [InlineData("let the user sort a table", "sort-a-list")]
    [InlineData("let the user page through results", "page-through-results")]
    [InlineData("show a kpi on a dashboard", "show-a-key-figure")]
    [InlineData("let the user edit cells in a grid", "edit-cells-in-place")]
    [InlineData("show disk usage against its quota", "show-usage-against-a-limit")]
    public async Task A_sentence_about_the_user_finds_the_goal(string query, string goal)
    {
        var hits = (await Mcp.Tool("search", new { query, limit = TopHits }))
            .GetProperty("hits").EnumerateArray().ToList();

        Assert.True(hits.Count > 0 && hits[0].GetProperty("ref").GetString() == goal,
            $"\"{query}\" ranks {string.Join(", ", hits.Select(h => h.GetProperty("ref").GetString()))}, not \"{goal}\" first.");
    }

    [Fact]
    public async Task A_query_spread_over_a_pages_goals_finds_the_page_and_its_goals_first()
    {
        // As a consuming app's agent typed it: the page's name and words from each of its three
        // goals. No one candidate holds all nine words, and the AND used to drop every one.
        var hits = (await Mcp.Tool("search", new { query = "first-run tour spotlight coach mark welcome new user", limit = 5 }))
            .GetProperty("hits").EnumerateArray().Select(h => h.GetProperty("ref").GetString()).ToList();

        Assert.All(["/spotlight", "point-out-something-new", "take-a-guided-tour", "welcome-a-new-user"], r => Assert.Contains(r, hits));
    }

    [Theory]
    // Searches a consuming app's agent made and found nothing for.
    [InlineData("topbar responsive hide button on phone narrow width")]
    [InlineData("which buttons show at phone width")]
    public async Task The_narrow_header_is_found_by_the_words_an_agent_typed(string query)
    {
        var hits = (await Mcp.Tool("search", new { query, limit = TopHits }))
            .GetProperty("hits").EnumerateArray().Select(h => h.GetProperty("ref").GetString()).ToList();

        Assert.Contains("fit-the-header-on-a-phone", hits);
    }

    [Fact]
    public async Task Every_page_is_found_with_its_goals_by_its_name_and_their_words()
    {
        // Every guide entry, asked for the way the report above asked for one: its title and the
        // first phrase of each goal it lists. The page and its goals come before the other pages and
        // goals; and its title beside one goal's phrase brings back that goal and the page.
        var problems = new ConcurrentBag<string>();
        var guide = GuideFiles.Guide;
        var entries = guide.Entries
            .Select(e => (Entry: e, Page: CataloguePages.All.FirstOrDefault(p => p.Route == e.Page), Goals: guide.GoalsOf(e)))
            .Where(x => x.Page is not null && x.Goals.Count > 0)
            .ToList();
        Assert.NotEmpty(entries);

        await Parallel.ForEachAsync(entries, new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (item, _) =>
        {
            var (entry, page, goals) = item;
            var query = page!.Label + " " + string.Join(' ', goals.Select(g => g.Phrases[0]));
            var refs = (await Mcp.Tool("search", new { query, limit = 25 }))
                .GetProperty("hits").EnumerateArray().Select(h => h.GetProperty("ref").GetString()).ToList();

            // The page and its goals, in any order, ahead of the other pages and goals. A phrase of one
            // goal is often another's too, so there is room for others.
            var answers = refs.Where(r => r!.StartsWith('/') || guide.Goal(r) is not null).ToList();
            var room = 3 * (goals.Count + 1);
            var late = goals.Select(g => g.Id).Prepend(entry.Page)
                .Where(r => answers.IndexOf(r) is var at && (at < 0 || at > room)).ToList();
            if (late.Count > 0 && room < answers.Count)
                problems.Add($"\"{query}\" does not rank {string.Join(", ", late)} among its first {room + 1} pages and goals: "
                             + string.Join(", ", answers.Take(room + 1)) + ".");

            foreach (var goal in goals)
            {
                var one = $"{page.Label} {goal.Phrases[0]}";
                async Task<List<string?>> Of(string kind) => (await Mcp.Tool("search", new { query = one, kind }))
                    .GetProperty("hits").EnumerateArray().Select(h => h.GetProperty("ref").GetString()).ToList();
                var (found, pages) = (await Of("goal"), await Of("page"));
                if (!found.Take(TopHits + 2).Contains(goal.Id) || !pages.Contains(entry.Page))
                    problems.Add($"\"{one}\" ranks {string.Join(", ", found)} and {string.Join(", ", pages)}, without {goal.Id} or {entry.Page}.");
            }
        });

        Assert.True(problems.IsEmpty, string.Join(Environment.NewLine, problems.Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task A_goal_hit_opens_its_primary_answer()
    {
        var goal = GuideFiles.Guide.Goals[0];
        var hit = (await Mcp.Tool("search", new { query = goal.Phrases[0], kind = "goal" }))
            .GetProperty("hits")[0];

        Assert.Equal("goal", hit.GetProperty("kind").GetString());
        Assert.Equal(goal.PrimaryPage, hit.GetProperty("page").GetString());
        Assert.Equal(goal.Goal, hit.GetProperty("title").GetString());
    }

    [Fact]
    public async Task The_kind_goal_returns_goals_alone()
    {
        var hits = (await Mcp.Tool("search", new { query = "table", kind = "goal" })).GetProperty("hits").EnumerateArray().ToList();

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal("goal", h.GetProperty("kind").GetString()));
    }

    [Fact]
    public async Task Get_guide_lists_the_principles_and_serves_each_section()
    {
        var guide = GuideFiles.Guide;
        var list = await Mcp.Tool("get_guide", new { topic = "principles" });
        var ids = list.GetProperty("sections").EnumerateArray().Select(s => s.GetProperty("id").GetString()).ToList();
        Assert.Equal(guide.Sections.Select(s => s.Id), ids);

        // Omitted is principles.
        Assert.Equal("principles", (await Mcp.Tool("get_guide", new { })).GetProperty("topic").GetString());

        foreach (var section in guide.Sections)
        {
            var markdown = (await Mcp.Tool("get_guide", new { topic = section.Id })).GetProperty("markdown").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(markdown), $"get_guide(\"{section.Id}\") returned no text.");
            // An agent is not reading the repository: every link it is handed is absolute.
            Assert.DoesNotContain("](../", markdown, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Get_guide_answers_a_goal_with_its_parts()
    {
        var index = app.Services.GetRequiredService<CatalogueIndex>();
        var placed = 0;
        foreach (var goal in GuideFiles.Guide.Goals)
        {
            var result = await Mcp.Tool("get_guide", new { topic = goal.Id });
            var answer = result.GetProperty("answer").EnumerateArray().ToList();

            Assert.Equal(goal.Answer.Count, answer.Count);
            Assert.Equal(goal.PrimaryPage, Assert.Single(answer, a => a.GetProperty("role").GetString() == "primary")
                .GetProperty("page").GetString());
            Assert.Equal(goal.Avoid, result.GetProperty("avoid").GetString());
            foreach (var part in answer.Where(a => a.GetProperty("page").GetString()!.Contains('#', StringComparison.Ordinal)))
            {
                if (!part.TryGetProperty("example", out var example)) continue;
                var given = Assert.Single(index.Examples, e => e.Id == example.GetString());
                Assert.Equal(given.Place, part.GetProperty("page").GetString());
                placed++;
            }
        }

        Assert.True(placed > 0, "No goal names the example that answers it.");

        var all = await Mcp.Tool("get_guide", new { topic = "goals" });
        Assert.Equal(GuideFiles.Guide.Goals.Count, all.GetProperty("groups").EnumerateArray().Sum(g => g.GetProperty("goals").EnumerateObject().Count()));
    }

    [Fact]
    public async Task Get_guide_and_get_page_answer_a_page_with_its_entry()
    {
        foreach (var entry in GuideFiles.Guide.Entries)
        {
            var byGuide = await Mcp.Tool("get_guide", new { topic = entry.Page });
            Assert.Equal(entry.UseFor, byGuide.GetProperty("entry").GetProperty("useFor").GetString());

            var byPage = await Mcp.Tool("get_page", new { id = entry.Page });
            var guide = byPage.GetProperty("guide");
            Assert.Equal(entry.UseFor, guide.GetProperty("useFor").GetString());
            Assert.Equal(entry.CombineWith.Count, guide.GetProperty("combineWith").GetArrayLength());
            Assert.Equal(entry.Goals, guide.GetProperty("goals").EnumerateArray().Select(g => g.GetProperty("id").GetString()));
        }
    }

    [Fact]
    public async Task A_page_with_no_entry_says_why_rather_than_failing()
    {
        var result = await Mcp.Tool("get_guide", new { topic = "/getting-started" });

        Assert.False(result.TryGetProperty("entry", out _));
        Assert.Contains("no design-guide entry", result.GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_topic_names_the_topics()
    {
        var message = await Mcp.Failure("get_guide", new { topic = "no-such-topic" });

        foreach (var form in new[] { "principles", "goals", "/table", "spacing" })
            Assert.Contains(form, message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_handshake_says_to_start_from_the_goal()
    {
        var result = await Mcp.Rpc("initialize", new
        {
            protocolVersion = "2025-06-18",
            capabilities = new { },
            clientInfo = new { name = "test", version = "1.0" },
        });
        var instructions = result.GetProperty("instructions").GetString()!;

        Assert.Contains("get_guide", instructions, StringComparison.Ordinal);
        Assert.Contains("Start from the goal", instructions, StringComparison.Ordinal);
    }
}
