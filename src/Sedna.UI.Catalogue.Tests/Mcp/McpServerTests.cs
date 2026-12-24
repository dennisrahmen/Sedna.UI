using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The server itself: what it says it is, which methods it answers, how an answer is written, and
/// what building its index costs.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class McpServerTests(CatalogueAppFixture app)
{
    private static readonly Regex Entity = new(@"&(#\d+|#x[0-9a-f]+|[a-z]+);|</", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private McpClient Mcp => new(app.Client);

    [Fact]
    public void The_instructions_fit_what_a_client_keeps_and_name_every_surface()
    {
        Assert.InRange(McpInstructions.Text.Length, 1, McpInstructions.Longest);

        // The registry's names are longer than a sentence has room for; the last word tells them apart.
        var missing = Surfaces.All.Where(s => !McpInstructions.Text.Contains(s.Name.Split(' ')[^1], StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Name).ToList();
        Assert.True(missing.Count == 0, "The instructions do not name: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task The_handshake_and_the_server_card_say_the_same()
    {
        var info = (await Mcp.Rpc("initialize", new
        {
            protocolVersion = "2025-06-18",
            capabilities = new { },
            clientInfo = new { name = "test", version = "1.0" },
        })).GetProperty("serverInfo");

        Assert.Equal(SiteMeta.Name, info.GetProperty("title").GetString());
        Assert.Equal(ServerCard.Description, info.GetProperty("description").GetString());
        Assert.Equal(app.Services.GetRequiredService<VersionEnvelope>().LatestRelease, info.GetProperty("version").GetString());

        var icon = new Uri(info.GetProperty("icons")[0].GetProperty("src").GetString()!);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync(icon.AbsolutePath)).StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("DELETE")]
    public async Task A_method_the_endpoint_does_not_have_is_answered_with_405(string method)
    {
        // 404 would read as no server at this address.
        using var request = new HttpRequestMessage(new HttpMethod(method), "/mcp");
        var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(["POST"], response.Content.Headers.Allow);
    }

    [Fact]
    public async Task Markup_is_written_as_markup()
    {
        // The default encoder writes every < of it as six characters an agent reads and pays for.
        var text = (await Mcp.Rpc("tools/call", new { name = "get_example", arguments = new { ids = new[] { "Badge/Semantic" } } }))
            .GetProperty("content")[0].GetProperty("text").GetString()!;

        Assert.Contains("<span", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u00", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_resource_there_is_none_of_is_an_error_that_names_the_others()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "resources/read", @params = new { uri = "sednaui://docs/no-such-doc" } }),
        };
        request.Headers.Add("Accept", "application/json, text/event-stream");
        var body = await (await app.Client.SendAsync(request)).Content.ReadAsStringAsync();

        using var answer = JsonDocument.Parse(body[body.IndexOf('{', StringComparison.Ordinal)..]);
        var error = answer.RootElement.GetProperty("error");
        Assert.Equal(-32602, error.GetProperty("code").GetInt32());
        Assert.Contains("getting-started", error.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_name_that_is_nearly_right_is_answered_with_the_nearest()
    {
        var example = await Mcp.Tool("get_example", new { ids = new[] { "Badge/Semantics" } });
        Assert.Contains("Badge/Semantic", example.GetProperty("notFound")[0].GetProperty("nearest").EnumerateArray().Select(n => n.GetString()));

        Assert.Contains("/table", await Mcp.Failure("get_page", new { id = "/tabel" }), StringComparison.Ordinal);
        Assert.Contains("--brand", await Mcp.Failure("get_tokens", new { filter = "--brnad" }), StringComparison.Ordinal);
    }

    [Fact]
    public void No_blurb_carries_a_tag_or_an_entity()
    {
        var examples = app.Services.GetRequiredService<CatalogueIndex>().Examples;
        Assert.NotEmpty(examples);
        Assert.DoesNotContain(examples, e => Entity.IsMatch(e.Title + " " + e.Blurb));
    }

    [Fact]
    public async Task Every_place_a_goal_names_can_be_asked_for()
    {
        var places = GuideFiles.Guide.Goals.SelectMany(g => g.Answer).Select(a => a.Page)
            .Where(p => p.Contains('#', StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(places);

        var silent = new List<string>();
        foreach (var place in places)
        {
            var result = await Mcp.Tool("get_example", new { ids = new[] { place } });
            if (result.GetProperty("examples").GetArrayLength() == 0
                && result.GetProperty("notFound")[0].GetProperty("nearest").GetArrayLength() == 0) silent.Add(place);
        }

        Assert.True(silent.Count == 0, "get_example answers neither with an example nor with a near one for: " + string.Join(", ", silent));
    }

    [Fact]
    public void Building_the_index_does_not_copy_the_stylesheet_over_and_over()
    {
        // Building it once allocated more than half a gigabyte, which a small host answers with a restart.
        var environment = app.Services.GetRequiredService<IWebHostEnvironment>();
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = new CatalogueIndex(environment);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < 300_000_000, $"Building the index allocates {allocated:N0} bytes.");
    }
}
