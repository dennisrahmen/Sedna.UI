using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// <c>check_markup</c> is worth calling only if it is right: it accepts every example of the
/// catalogue, and names what is wrong with markup that differs from them.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class CheckMarkupTests(CatalogueAppFixture app)
{
    /// <summary>The prefix of the examples' own classes.</summary>
    private const string OwnPrefix = "ex";

    private McpClient Mcp => new(app.Client);

    private static readonly string[] Lists = ["unknown", "unknownIcons", "problems", "notLibrary", "renamed"];

    private static List<string> Rules(JsonElement result) =>
        result.TryGetProperty("problems", out var problems)
            ? problems.EnumerateArray().Select(p => p.GetProperty("rule").GetString()!).ToList()
            : [];

    [Fact]
    public async Task Every_example_passes()
    {
        var examples = app.Services.GetRequiredService<CatalogueIndex>().Examples.Where(e => e.Language == "html").ToList();
        Assert.NotEmpty(examples);

        var problems = new List<string>();
        foreach (var example in examples)
        {
            var result = await Mcp.Tool("check_markup", new { markup = example.Markup, appPrefix = OwnPrefix });
            foreach (var list in Lists)
                if (result.TryGetProperty(list, out var found)) problems.Add($"{example.Id}, {list}: {found}");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Theory]
    [InlineData("""<span class="badge--go">Paid</span>""", "missing-base")]
    [InlineData("""<div class="btn">Save</div>""", "wrong-element")]
    [InlineData("""<div class="btn btn--go">Save</div>""", "wrong-element")]
    [InlineData("""<nav class="pagination"><span class="page-link" role="link">Next</span></nav>""", "wrong-element")]
    [InlineData("""<div class="card"><div class="modal-footer"><button class="btn" type="button">OK</button></div></div>""", "wrong-place")]
    [InlineData("""<button class="btn btn--icon" type="button"><i class="ri-close-line"></i></button>""", "missing-name")]
    [InlineData("""<div class="card"><input class="form-input" type="text" /></div>""", "missing-name")]
    [InlineData("""<div class="tabs" role="tablist"><button class="tab" role="tab" type="button">All</button></div>""", "missing-name")]
    [InlineData("""<div class="card" style="padding: var(--no-such-token)">x</div>""", "unknown-token")]
    [InlineData("""<style>.card { padding: 0 }</style><div class="card">x</div>""", "library-rule")]
    [InlineData("""<div class="card>x</div>""", "unclosed-attribute")]
    public async Task What_differs_from_every_example_is_named(string markup, string rule)
    {
        var result = await Mcp.Tool("check_markup", new { markup });

        Assert.Contains(rule, Rules(result));
        Assert.False(result.GetProperty("ok").GetBoolean());
    }

    [Theory]
    // The button's name may come with the attributes it is given.
    [InlineData("""<button class="btn btn--icon" type="button" @attributes="Rest"><i class="ri-close-line"></i></button>""")]
    // A link and a label may be a button; what a component draws is its own.
    [InlineData("""<a class="btn btn--go" href="/orders">Open</a><NavLink class="nav-link" href="/">Home</NavLink>""")]
    [InlineData("""<InputText class="form-input" @bind-Value="_name" />""")]
    // A link that leads nowhere now.
    [InlineData("""<nav class="pagination" aria-label="Pages"><span class="page-link" role="link" aria-disabled="true">Next</span></nav>""")]
    // A label around the field names it.
    [InlineData("""<label class="form-label">Name <input class="form-input" type="text" /></label>""")]
    // Neither a comment nor a string in the code is markup.
    [InlineData("""<!-- <i class="old-thing"></i> -->@* <i class="old-thing"></i> *@<div class="card">x</div>""")]
    [InlineData("""<div class="card">x</div>@code { private string _html = "<b class=\"old-thing\">"; private List<Row> _rows = []; }""")]
    // Which of the classes it is depends on the page.
    [InlineData("""<span class="badge badge--@tone">x</span>""")]
    // The dialog's part is in a component of its own.
    [InlineData("""<div class="modal-footer"><button class="btn" type="button">OK</button></div>""")]
    public async Task What_the_markup_cannot_show_is_no_problem(string markup)
    {
        var result = await Mcp.Tool("check_markup", new { markup });

        Assert.True(result.GetProperty("ok").GetBoolean(), result.ToString());
    }

    [Theory]
    [InlineData("just a sentence")]
    [InlineData(".card { padding: 0 }")]
    [InlineData("""<p>No class at all</p>""")]
    public async Task Markup_with_nothing_to_check_is_not_ok(string markup)
    {
        var result = await Mcp.Tool("check_markup", new { markup });

        Assert.False(result.GetProperty("ok").GetBoolean());
        Assert.Equal(0, result.GetProperty("checkedClasses").GetInt32());
        Assert.False(string.IsNullOrEmpty(result.GetProperty("note").GetString()));
    }

    [Fact]
    public async Task Another_librarys_component_is_not_the_librarys()
    {
        var result = await Mcp.Tool("check_markup", new { markup = """<MudButton Color="Color.Primary">Save</MudButton>""" });

        Assert.Equal("MudButton", result.GetProperty("notLibrary")[0].GetProperty("name").GetString());
        Assert.False(result.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task The_apps_own_classes_are_left_out_by_their_prefix()
    {
        var result = await Mcp.Tool("check_markup", new { markup = """<div class="card shop-total">x</div>""", appPrefix = "shop" });

        Assert.True(result.GetProperty("ok").GetBoolean(), result.ToString());
        Assert.Equal(["shop-total"], result.GetProperty("appClasses").EnumerateArray().Select(c => c.GetString()!).ToArray());
    }

    [Fact]
    public async Task A_problem_says_the_line_it_is_on()
    {
        var result = await Mcp.Tool("check_markup", new { markup = "<div class=\"card\">\n  <span class=\"badge--go\">Paid</span>\n</div>" });

        Assert.Equal(2, Assert.Single(result.GetProperty("problems").EnumerateArray()).GetProperty("line").GetInt32());
    }
}
