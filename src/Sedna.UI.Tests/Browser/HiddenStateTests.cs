using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// A state that puts the app's own element away hides it whatever that element carries. A layout utility
/// sets <c>display</c> in a later layer than the components, so a folded card whose body was a
/// <c>.sedna-col</c> stayed open. The rules that hide such an element stand in <c>81-hidden-states.css</c>.
/// </summary>
public class HiddenStateTests : ScriptTestBase
{
    /// <summary>One fixture per rule of the part. <c>@</c> is where the utility's class goes, on the element that is hidden.</summary>
    private static readonly (string Rule, int Width, string Html)[] Fixtures =
    [
        (".card--folded", 800, """<div class="card card--folded"><div class="card-head">Head</div><div class="card-body @" data-t>Body</div></div>"""),
        (".choice-dependent--hide", 800, """<label class="form-check"><input type="checkbox"> Forward</label><div class="choice-dependent choice-dependent--hide @" data-t>To</div>"""),
        ("[data-group-hidden]", 800, """<div class="sticky-group-head"><button class="sticky-group-toggle" type="button" data-group-toggle aria-expanded="false">Later</button></div><div class="@" data-t>Row</div>"""),
        (".workflow--focus", 800, """<ol class="workflow workflow--focus"><li class="workflow-step" data-state="done"><div class="workflow-node"><div class="workflow-node-head">Head</div><div class="@" data-t>Body</div></div></li></ol>"""),
        (".breadcrumb--fold > .breadcrumb-item:not(:first-child, .breadcrumb-more, :nth-last-child(-n+2))", 400, """<nav><ol class="breadcrumb breadcrumb--fold"><li class="breadcrumb-item">Files</li><li class="breadcrumb-item breadcrumb-more">…</li><li class="breadcrumb-item @" data-t>2026</li><li class="breadcrumb-item">Dock 4</li><li class="breadcrumb-item">Week 38</li></ol></nav>"""),
        (".page-head-actions--fold", 400, """<div class="page-head"><div class="page-head-actions page-head-actions--fold"><div class="@" data-t>Refresh</div><div class="actions-more">More</div></div></div>"""),
        (".toolbar-actions--fold", 400, """<div class="toolbar"><div class="toolbar-actions toolbar-actions--fold"><div class="@" data-t>Export</div><div class="actions-more">More</div></div></div>"""),
        (".toolbar--compact", 400, """<div class="toolbar toolbar--compact" data-stuck><div class="toolbar-keep">Search</div><div class="@" data-t>Filter</div></div>"""),
        (".table-stack-only", 800, """<div class="table-stack-only @" data-t>Sort by</div>"""),
        (".sidebar.collapsed .sidebar-wide", 800, """<aside class="sidebar collapsed"><div class="sidebar-wide @" data-t>Status</div></aside>"""),
        (".layout--responsive .sidebar .sidebar-wide", 800, """<div class="layout layout--responsive"><aside class="sidebar"><div class="sidebar-wide @" data-t>Status</div></aside></div>"""),
        (".layout--responsive .topbar-wide", 400, """<div class="layout layout--responsive"><header class="topbar"><div class="topbar-wide @" data-t>Status</div></header></div>"""),
        (".topbar--responsive .topbar-wide", 400, """<header class="topbar topbar--responsive"><div class="topbar-wide @" data-t>Status</div></header>"""),
    ];

    private static string Part(string name) => Assets.StripComments(File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", name)));

    private static IEnumerable<string> Hiding(string css) =>
        Regex.Matches(css, @"(?<=^|[{};])(?<s>[^{};]+)\{(?<b>[^{}]*)\}")
            .Where(m => Regex.IsMatch(m.Groups["b"].Value, @"(?<![-\w])display:\s*none"))
            .SelectMany(m => Assets.SplitSelectors(m.Groups["s"].Value)).Select(Assets.Squash);

    /// <summary>Every class of the utilities' part that sets a display.</summary>
    private static List<string> Utilities() =>
        Regex.Matches(Part("80-utilities.css"), @"(?<=^|[{};])(?<s>[^{};]+)\{(?<b>[^{}]*)\}")
            .Where(m => Regex.IsMatch(m.Groups["b"].Value, @"(?<![-\w])display:\s*(?!none)"))
            .SelectMany(m => Assets.SplitSelectors(m.Groups["s"].Value)).Select(s => s.Trim())
            .Where(s => Regex.IsMatch(s, @"^\.[\w-]+$")).Select(s => s[1..]).Distinct().ToList();

    [Fact]
    public void Every_rule_of_the_part_has_a_fixture()
    {
        var without = Hiding(Part("81-hidden-states.css")).Where(s => !Fixtures.Any(f => s.Contains(f.Rule, StringComparison.Ordinal))).ToList();
        Assert.True(without.Count == 0, "Add a fixture for: " + string.Join("; ", without));
    }

    /// <summary>
    /// A rule whose last part names no class and no tag hides whatever stands there, so it belongs in the part.
    /// The ones listed hide what the library's own script or a table made, or a slot whose display is the library's in both states.
    /// </summary>
    [Fact]
    public void No_component_hides_an_unnamed_element_from_its_own_layer()
    {
        string[] own = [".graph-", ".gantt", ".panel-grid", ".tree ", ".table--stack", ".page-toc", ".carousel", ".chat-composer-send [data-when]"];
        var css = string.Concat(Directory.GetFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css").Select(Path.GetFileName)
            .Where(f => string.CompareOrdinal(f, "10") > 0 && string.CompareOrdinal(f, "72") < 0).Select(f => Part(f!)));
        var loose = Hiding(css).Where(s =>
        {
            // What is inside a :not() or a :has() says which, not what.
            var bare = s;
            for (var before = ""; before != bare;) { before = bare; bare = Regex.Replace(bare, @":(?:not|has|is|where)\([^()]*\)", "", RegexOptions.None); }
            var last = Regex.Split(bare.Trim(), @"\s*[>+~]\s*|\s+")[^1];
            return !last.Contains("::", StringComparison.Ordinal) && !Regex.IsMatch(last, @"[.#][\w-]+|^[a-z]") && !own.Any(o => s.Contains(o, StringComparison.Ordinal));
        }).Where(s => !s.Contains(":is(", StringComparison.Ordinal)).ToList();
        Assert.True(loose.Count == 0, "Move to 81-hidden-states.css: " + string.Join("; ", loose));
    }

    [BrowserFact]
    public async Task A_hidden_element_stays_hidden_whatever_utility_it_carries()
    {
        var utilities = Utilities();
        Assert.Contains("sedna-col", utilities);
        foreach (var byWidth in Fixtures.GroupBy(f => f.Width))
        {
            var html = string.Concat(byWidth.SelectMany(f => utilities.Select(u =>
                $"""<section data-case="{f.Rule.Replace('"', ' ')} with .{u}">{f.Html.Replace("@", u, StringComparison.Ordinal)}</section>""")));
            var (page, _) = await OpenStyled(html);
            await page.SetViewportSizeAsync(byWidth.Key, 800);
            await Js.Settle(page);
            var shown = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('[data-t]')].filter(e => getComputedStyle(e).display !== 'none').map(e => e.closest('[data-case]').dataset.case)");
            Assert.True(shown.Length == 0, "Still shown: " + string.Join("; ", shown));
        }
    }
}
