using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The calls the MCP page shows are real: each is made, and everything the snippet writes under it
/// is in the answer. The answer may hold more, because a snippet is shortened.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class McpSnippetTests(CatalogueAppFixture app)
{
    // "search { … }" on one line, then the answer from a line that is "{" to one that is "}".
    private static readonly Regex Call = new(@"^(?<tool>[a-z_]+) (?<arguments>\{[^\n]*\})\s+(?<answer>^\{$.*?^\}$)",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.Singleline);

    [Fact]
    public async Task Every_call_the_page_shows_answers_what_it_shows()
    {
        var mcp = new McpClient(app.Client);
        var problems = new List<string>();
        var calls = 0;
        foreach (var file in Directory.GetFiles(Path.Combine(CatalogueAssets.ExamplesDir, "Mcp"), "*Call.txt"))
        {
            foreach (Match call in Call.Matches((await File.ReadAllTextAsync(file)).ReplaceLineEndings("\n")))
            {
                calls++;
                var answer = await mcp.Tool(call.Groups["tool"].Value, JsonDocument.Parse(call.Groups["arguments"].Value).RootElement);
                Compare(JsonDocument.Parse(call.Groups["answer"].Value).RootElement, answer,
                    $"{Path.GetFileName(file)}, {call.Groups["tool"].Value}", problems);
            }
        }

        Assert.True(calls > 0, "No snippet of the MCP page shows a call.");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    private static void Compare(JsonElement shown, JsonElement real, string at, List<string> problems)
    {
        switch (shown.ValueKind)
        {
            case JsonValueKind.Object when real.ValueKind == JsonValueKind.Object:
                foreach (var field in shown.EnumerateObject())
                {
                    if (real.TryGetProperty(field.Name, out var value)) Compare(field.Value, value, $"{at}.{field.Name}", problems);
                    else problems.Add($"{at} has no {field.Name}.");
                }

                break;

            case JsonValueKind.Array when real.ValueKind == JsonValueKind.Array:
                foreach (var item in shown.EnumerateArray())
                {
                    var held = real.EnumerateArray().Any(r =>
                    {
                        var differences = new List<string>();
                        Compare(item, r, at, differences);
                        return differences.Count == 0;
                    });
                    if (!held) problems.Add($"{at} holds nothing like {item}; it is {real}.");
                }

                break;

            default:
                if (shown.ToString() != real.ToString()) problems.Add($"{at} is {real}, not {shown}.");
                break;
        }
    }
}
