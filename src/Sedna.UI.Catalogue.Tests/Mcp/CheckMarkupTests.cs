using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Mcp.Markup;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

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
    [InlineData("""<button class="btn btn--icon" type="button" aria-hidden="true"><i class="ri-close-line"></i></button>""", "missing-name")]
    [InlineData("""<div class="card"><input class="form-input" type="text" /></div>""", "missing-name")]
    [InlineData("""<div class="tabs" role="tablist"><button class="tab" role="tab" type="button">All</button></div>""", "missing-name")]
    [InlineData("""<dialog class="modal" id="ask"><h2>Delete?</h2></dialog>""", "missing-name")]
    [InlineData("""<dialog class="modal" aria-label="Delete"><form method="dialog" @onsubmit="Save"><button class="btn">OK</button></form></dialog>""", "dialog-form")]
    [InlineData("""<div class="toolbar"><button class="btn" type="button" data-menu-toggle>More</button><div class="menu"></div></div>""", "menu-holder")]
    [InlineData("""<div class="menu-anchor"><button class="btn" type="button" data-menu-toggle>More</button></div>""", "menu-holder")]
    [InlineData("""<div class="user-widget"><div class="menu-anchor"><button class="user-trigger" type="button" data-menu-toggle>AF</button><div class="menu"></div></div></div>""", "menu-holder")]
    [InlineData("""<div class="card" style="padding: var(--no-such-token)">x</div>""", "unknown-token")]
    [InlineData("""<style>.card { padding: 0 }</style><div class="card">x</div>""", "library-rule")]
    [InlineData("""<div class="card>x</div>""", "unclosed-attribute")]
    [InlineData("""<div class="card"><div class="card-body">x</div>""", "unclosed-element")]
    [InlineData("""<div class="card"><span class="badge">x</div>""", "unclosed-element")]
    [InlineData("""<div class="card">x</div></div>""", "no-start-tag")]
    [InlineData("""<div class="card">a<br>b</br></div>""", "no-start-tag")]
    [InlineData("""<div class="card"><b><i>x</b></i></div>""", "no-start-tag")]
    [InlineData("""<div class="card" id="a">x</div><div class="card" id="a">y</div>""", "duplicate-id")]
    [InlineData("""@if (_open) { <div class="card" id="a">x</div><div class="card" id="a">y</div> }""", "duplicate-id")]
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
    // A dialog that is named, one whose attributes the app adds, and a form that closes one.
    [InlineData("""<dialog class="modal" aria-labelledby="t"><h2 id="t">Delete?</h2><form method="dialog"><button class="btn">OK</button></form></dialog>""")]
    [InlineData("""<dialog class="modal" @attributes="Rest"><form @onsubmit="Save"><button class="btn">OK</button></form></dialog>""")]
    // A menu in its anchor, in the user widget, and one a component writes.
    [InlineData("""<div class="menu-anchor"><button class="btn" type="button" data-menu-toggle>More</button><div class="menu"></div></div>""")]
    [InlineData("""<div class="user-widget"><button class="user-trigger" type="button" data-menu-toggle>AF</button>@if (_in) { <div class="menu"></div> }</div>""")]
    [InlineData("""<div class="menu-anchor"><button class="btn" type="button" data-menu-toggle>More</button><RowMenu /></div>""")]
    // Neither a comment nor a string in the code is markup.
    [InlineData("""<!-- <i class="old-thing"></i> -->@* <i class="old-thing"></i> *@<div class="card">x</div>""")]
    [InlineData("""<div class="card">x</div>@code { private string _html = "<b class=\"old-thing\">"; private List<Row> _rows = []; }""")]
    // Which of the classes it is depends on the page.
    [InlineData("""<span class="badge badge--@tone">x</span>""")]
    // The dialog's part is in a component of its own.
    [InlineData("""<div class="modal-footer"><button class="btn" type="button">OK</button></div>""")]
    // HTML lets these end tags be left out.
    [InlineData("""<ul class="card"><li>a<li>b</ul><table class="table"><tr><td>a<td>b<tr><td>c</table><p>a<p>b""")]
    // Razor text, strings and types hold tags that are no elements of the page.
    [InlineData("""
        <div class="card">
            @if (_first)
            {
                @:<div class="card-body">
            }
            else
            {
                @:<div class="card-body card-body--flush">
            }
            x
            @:</div>
        </div>
        """)]
    [InlineData("""<div class="card">@{ var names = new List<string>(); var html = "<b>"; /* It's */ }x</div>""")]
    [InlineData("""
        <div class="card">x</div>
        @code { // It's a list
            private List<string> _names = []; private char _quote = '"'; private string _html = "<b>"; }
        """)]
    // Only one of the two is ever on the page.
    [InlineData("""@if (_a) { <div class="card" id="a">x</div> } else { <div class="card" id="a">y</div> }""")]
    [InlineData("""@switch (_a) { case 1: <div class="card" id="a">x</div> break; default: <div class="card" id="a">y</div> break; }""")]
    [InlineData("""<template><div id="a">x</div></template><template><div id="a">y</div></template><div class="card">x</div>""")]
    // A component is not the void element of its name.
    [InlineData("""<div class="card"><Col>x</Col></div>""")]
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

    public static TheoryData<string> Cases() => new(RenameCase.All.Where(c => c.File == "page.razor").Select(c => c.Name));

    /// <summary>The script, the class check of an app's build and this tool have one idea of an old name.</summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public async Task An_old_name_means_what_the_class_check_says(string name)
    {
        var expected = RenameCase.Of(name).Check;

        var result = await Mcp.Tool("check_markup", new { markup = RenameCase.Of(name).Before });

        string[] Of(string list, string key) => result.TryGetProperty(list, out var found)
            ? [.. found.EnumerateArray().Select(f => Bare(f.GetProperty(key).GetString()!)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]
            : [];
        Assert.Equal(Distinct(expected.Where(c => c.Code != '3')), Of("renamed", "name"));
        Assert.Equal(Distinct(expected.Where(c => c.Code == '3')), Of("toCheck", "written"));
        if (expected.Count > 0 && expected.Any(c => c.Code != '3')) Assert.False(result.GetProperty("ok").GetBoolean());

        static string[] Distinct(IEnumerable<(char Code, string Written)> places) =>
            [.. places.Select(p => Bare(p.Written)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        static string Bare(string written) => written.TrimStart('.', '#').Split("=\"#*")[0].Replace("\"", "", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""<dl class="kv"><dt>a</dt><dd>b</dd></dl>""", ".kv")]
    [InlineData("""<div class="cal-week-body"></div>""", ".cal-week-body")]
    [InlineData("""<button class="btn" type="button" data-copy-target=".code">Copy</button>""", "data-copy-target")]
    public async Task A_name_that_works_differently_now_is_listed_for_an_app_of_before(string markup, string name)
    {
        var before = await Mcp.Tool("check_markup", new { markup, installedVersion = "0.40.1" });
        Assert.Contains(before.GetProperty("toCheck").EnumerateArray(), p => p.GetProperty("written").GetString() == name);

        var now = await Mcp.Tool("check_markup", new { markup });
        Assert.False(now.TryGetProperty("toCheck", out _), "Nothing tells the old use from the new, so an app of today is not asked to look.");
    }

    [Fact]
    public async Task An_old_name_says_how_often_it_is_used()
    {
        var result = await Mcp.Tool("check_markup", new { markup = "<i class=\"badge badge--ok\"></i>\n<i class=\"badge file-item--done\"></i>\n<i class=\"file-item--done\"></i>" });

        var renamed = result.GetProperty("renamed").EnumerateArray().Single(r => r.GetProperty("name").GetString() == ".file-item--done");
        Assert.Equal(2, renamed.GetProperty("line").GetInt32());
        Assert.Equal(2, renamed.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Elements_that_stand_too_deep_are_refused_in_words()
    {
        var said = await Mcp.Failure("check_markup", new { markup = string.Concat(Enumerable.Repeat("<div class=\"card\">", 1000)) });

        Assert.Contains("never closed", said, StringComparison.Ordinal);
        Assert.Contains("line 1", said, StringComparison.Ordinal);
    }

    /// <summary>Whatever markup leaves open, it is refused in words or read with work in proportion to its length.</summary>
    [Theory]
    [MemberData(nameof(Tangles.All), MemberType = typeof(Tangles))]
    public void The_work_grows_with_the_markup_and_not_with_its_square(string start, string repeated)
    {
        const int Times = 4;
        var tools = ActivatorUtilities.CreateInstance<MarkupTools>(app.Services);
        var small = Tangles.Of(start, repeated, McpLimits.Markup / Times);
        var large = Tangles.Of(start, repeated, McpLimits.Markup);

        if (Steps(small) is { } few && Steps(large) is { } many)
            Assert.True(many <= few * (Times + 1), $"{few} steps became {many} with {Times} times the markup.");

        // What the reader does not count is compared by time: four times the markup may take ten times as long,
        // never sixteen. The least of a few runs, and the pause of a busy machine on top.
        var (quarter, whole) = (Least(small), Least(large));
        Assert.True(whole <= (10 * quarter) + TimeSpan.FromMilliseconds(100), $"{quarter.TotalMilliseconds} ms became {whole.TotalMilliseconds} ms.");

        static long? Steps(string markup)
        {
            var work = new MarkupWork(markup.Length);
            try
            {
                MarkupReader.Read(markup, work);
                return work.Steps;
            }
            catch (McpException)
            {
                return null;
            }
        }

        TimeSpan Least(string markup) => Enumerable.Range(0, 3).Min(_ =>
        {
            var clock = Stopwatch.StartNew();
            try
            {
                var answer = JsonSerializer.SerializeToElement(tools.CheckMarkup(markup));
                Assert.False(answer.GetProperty("ok").GetBoolean() && Steps(markup) is null);
            }
            catch (McpException e)
            {
                Assert.NotEmpty(e.Message);
            }
            return clock.Elapsed;
        });
    }
}
