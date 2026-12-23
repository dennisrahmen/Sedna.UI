using System.Text.Json;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Every tool's input is bounded, in the schema it publishes and again when it is called.
/// </summary>
/// <remarks>
/// Every string and list a tool takes has a limit, and a call within the limits is answered. The limits are
/// generous: a real query is a sentence, and the tests below pass one of the longest a person would write.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class McpInputBoundTests(CatalogueAppFixture app)
{
    private McpClient Mcp => new(app.Client);

    [Fact]
    public async Task Every_text_and_list_parameter_declares_its_bound()
    {
        var tools = (await Mcp.Rpc("tools/list")).GetProperty("tools").EnumerateArray().ToList();
        Assert.NotEmpty(tools);

        var unbounded = new List<string>();
        foreach (var tool in tools)
        {
            foreach (var property in tool.GetProperty("inputSchema").GetProperty("properties").EnumerateObject())
            {
                var type = property.Value.TryGetProperty("type", out var t) ? t.ToString() : "";
                if (type.Contains("string", StringComparison.Ordinal) && !property.Value.TryGetProperty("maxLength", out _))
                    unbounded.Add($"{tool.GetProperty("name")}.{property.Name} (maxLength)");
                if (type.Contains("array", StringComparison.Ordinal) && !property.Value.TryGetProperty("maxItems", out _))
                    unbounded.Add($"{tool.GetProperty("name")}.{property.Name} (maxItems)");
            }
        }

        Assert.True(unbounded.Count == 0,
            "A tool parameter is unbounded; put [MaxLength] on it (McpLimits): " + string.Join(", ", unbounded));
    }

    [Fact]
    public async Task A_query_of_a_sentence_is_answered_with_hits_and_a_long_one_within_the_limits_is_answered()
    {
        var sentence = await Mcp.Tool("search", new { query = "let the user pick several people from a list and filter it while typing" });
        Assert.True(sentence.GetProperty("hits").GetArrayLength() > 0, "A sentence about what the user should be able to do finds something.");

        var long_ = string.Join(' ', Enumerable.Repeat("let the user pick several people from a long list", 6));
        Assert.True(long_.Length > 200 && long_.Length <= McpLimits.Query);
        var answered = await Mcp.Rpc("tools/call", new { name = "search", arguments = new { query = long_ } });
        Assert.False(answered.TryGetProperty("isError", out var error) && error.GetBoolean());
    }

    [Fact]
    public async Task A_query_over_the_length_limit_is_refused_in_words()
    {
        var said = await Mcp.Failure("search", new { query = new string('a', McpLimits.Query + 1) });

        Assert.Contains("query", said, StringComparison.Ordinal);
        Assert.Contains(McpLimits.Query.ToString(), said, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("99999999999")]
    [InlineData("-99999999999")]
    [InlineData("\"99999999999\"")]
    [InlineData("1e300")]
    public async Task A_number_the_tool_cannot_hold_is_refused_in_words(string limit)
    {
        var said = await Mcp.Failure("search", new { query = "badge", limit = JsonDocument.Parse(limit).RootElement });

        Assert.Contains("\"limit\"", said, StringComparison.Ordinal);
        Assert.DoesNotContain("An error occurred", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_query_of_too_many_words_is_refused_in_words()
    {
        var query = string.Join(' ', Enumerable.Range(0, McpLimits.QueryTerms + 1).Select(i => "w" + i));
        Assert.True(query.Length <= McpLimits.Query);

        var said = await Mcp.Failure("search", new { query });

        Assert.Contains(McpLimits.QueryTerms.ToString(), said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_list_over_its_limit_and_an_item_over_the_length_limit_are_refused()
    {
        var said = await Mcp.Failure("get_example", new { ids = Enumerable.Repeat("Badge/Semantic", 6).ToArray() });
        Assert.Contains("At most 5", said, StringComparison.Ordinal);

        said = await Mcp.Failure("describe_class", new { names = new[] { new string('a', McpLimits.Name + 1) } });
        Assert.Contains(McpLimits.Name.ToString(), said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Markup_with_more_distinct_classes_than_a_page_holds_is_refused()
    {
        var markup = string.Join(' ', Enumerable.Range(0, McpLimits.MarkupClasses + 1)
            .Select(i => $"<i class=\"c{i}\"></i>"));
        Assert.True(markup.Length < McpLimits.Markup);

        var said = await Mcp.Failure("check_markup", new { markup });

        Assert.Contains(McpLimits.MarkupClasses.ToString(), said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_worst_input_each_bound_allows_is_answered()
    {
        var worst = new (string Tool, object Arguments)[]
        {
            ("search", new { query = string.Join(' ', Enumerable.Range(0, McpLimits.QueryTerms).Select(i => "term" + i)) }),
            ("check_markup", new
            {
                markup = string.Join("", Enumerable.Range(0, McpLimits.MarkupClasses)
                    .Select(i => $"<i class=\"unknown-class-{i:D4}\"></i>")),
            }),
            ("check_markup", new { markup = new string(' ', McpLimits.Markup - 8) + "class = " }),
            ("check_markup", new { markup = string.Concat(Enumerable.Repeat("class=\"", McpLimits.Markup / 7)) }),
        };

        foreach (var (tool, arguments) in worst)
        {
            // A limit for an answer that never comes, not a speed: how long one takes is the machine's.
            var result = await Bounded.Within(Mcp.Rpc("tools/call", new { name = tool, arguments }), Bounded.Stop, $"{tool} on the largest input its bounds allow");

            Assert.False(result.TryGetProperty("isError", out var error) && error.GetBoolean(),
                $"{tool} refused an input inside its bounds: {result.GetProperty("content")[0].GetProperty("text").GetString()}");
        }
    }
}
