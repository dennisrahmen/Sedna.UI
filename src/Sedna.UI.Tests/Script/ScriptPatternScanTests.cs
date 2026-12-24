using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Rules the browser script's parts keep, each held here because breaking it shows only in a case few pages meet: a
/// watch that is never let go, a length written in the wrong pixels, a template a renderer filled.
/// </summary>
public class ScriptPatternScanTests
{
    private static readonly string[] Directories =
        ["js-parts", "graph-parts", "chart-parts", "editor-parts", "orb-parts", "signature-parts", "qr-parts"];

    private static IEnumerable<(string File, string Text)> Parts() =>
        Directories.SelectMany(d => Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, d), "*.js"))
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => (Path.GetRelativePath(Assets.ProjectDir, f).Replace('\\', '/'),
                Regex.Replace(File.ReadAllText(f), @"/\*.*?\*/|(?<![:'""\\])//[^\n]*", m => new string('\n', m.Value.Count(c => c == '\n')), RegexOptions.Singleline)));

    private static int Line(string text, int at) => text[..at].Count(c => c == '\n') + 1;

    [Fact]
    public void The_stop_function_of_whenGone_is_kept()
    {
        var offenders = Parts().SelectMany(p => Regex.Matches(p.Text, @"(?m)(?:^|[;{}]|\))[ \t]*(?:window\.sednaUi\.|ui\.)?(?:_\.)?layer\.whenGone\(")
            .Select(m => $"{p.File}:{Line(p.Text, m.Index + m.Length)}")).ToList();
        Assert.True(offenders.Count == 0,
            "These calls drop the function whenGone returns, so each opening leaves one more watch on the page. Keep it, and call it "
            + "when the thing it guards closes:\n  " + string.Join("\n  ", offenders));
    }

    /// <summary>One job, one implementation: what may only be written in the shared internals.</summary>
    [Theory]
    [InlineData(@"\\u00a0", "js-parts/00-core.js", "Say a sentence of the app's with ui._.say or ui._.sayText, which also makes a repeated one heard")]
    [InlineData(@"\.overflow[XY]?\b(?!-)", "js-parts/00-core.js js-parts/20-tips.js", "Ask ui._.scroller, ui._.scrolls or ui._.scrollerOf what scrolls")]
    [InlineData(@"\[popovertarget=""' ?\+", "js-parts/00-core.js", "Find a panel's button with ui._.targeting, which escapes the id")]
    public void A_shared_job_is_done_in_one_place(string pattern, string allowed, string instead)
    {
        Assert.Contains(Parts(), p => allowed.Split(' ').Contains(p.File) && Regex.IsMatch(p.Text, pattern));
        var offenders = Parts().Where(p => p.File.StartsWith("js-parts/", StringComparison.Ordinal) && !allowed.Split(' ').Contains(p.File))
            .SelectMany(p => Regex.Matches(p.Text, pattern).Select(m => $"{p.File}:{Line(p.Text, m.Index)}")).ToList();
        Assert.True(offenders.Count == 0, $"{instead}:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void An_active_descendant_is_always_named_through_idOf()
    {
        var writes = Parts().Where(p => p.File.StartsWith("js-parts/", StringComparison.Ordinal))
            .SelectMany(p => Regex.Matches(p.Text, @"'aria-activedescendant', (?<v>[^;]*);").Select(m => (p.File, Value: m.Groups["v"].Value))).ToList();
        Assert.NotEmpty(writes);
        var offenders = writes.Where(w => !w.Value.Contains("idOf(", StringComparison.Ordinal)).Select(w => $"{w.File}: {w.Value}").ToList();
        Assert.True(offenders.Count == 0, "A row without an id is not named to a screen reader. Take it from ui._.idOf:\n  " + string.Join("\n  ", offenders));
    }

    /// <summary>Parts that measure or read a pointer and write lengths, and need no zoom, with the reason.</summary>
    private static readonly Dictionary<string, string> NoZoom = new(StringComparer.Ordinal)
    {
        ["js-parts/23-combo.js"] = "compares two boxes on screen, and scrolls a list only to its start",
        ["js-parts/51-toast.js"] = "a toast stands in a region on the body, above any zoomed frame",
    };

    [Fact]
    public void A_part_that_measures_on_screen_and_writes_a_length_reckons_with_the_zoom()
    {
        var offenders = Parts()
            .Where(p => Regex.IsMatch(p.Text, @"getBoundingClientRect|\bclient[XY]\b")
                && Regex.IsMatch(p.Text, @"\+ 'px|\}px|\bscroll(?:By|To)\(|\.scroll(?:Left|Top) ?[-+]?= ")
                && !p.Text.Contains("oomOf(", StringComparison.Ordinal) && !NoZoom.ContainsKey(p.File))
            .Select(p => p.File).ToList();
        Assert.True(offenders.Count == 0,
            "These parts read the viewport's pixels and write an element's own without zoomOf; under a CSS zoom, as in a kiosk frame, "
            + "the two differ. Divide by ui._.zoomOf(el), or name the part in NoZoom with the reason:\n  " + string.Join("\n  ", offenders));
    }

    /// <summary>The parts that may read a template's <c>content</c>, with the reason.</summary>
    private static readonly Dictionary<string, string> Content = new(StringComparer.Ordinal)
    {
        ["js-parts/00-core.js"] = "ui._.fill, which reads both places",
        ["js-parts/30-markdown.js"] = "its own template, filled through innerHTML",
        ["graph-parts/54-detail.js"] = "cloneTemplate, which reads both places",
        ["chart-parts/51-tip.js"] = "the tip's rows, read from both places",
    };

    [Fact]
    public void A_template_is_read_where_a_renderer_puts_its_children_as_well()
    {
        var offenders = Parts().Where(p => !Content.ContainsKey(p.File))
            .SelectMany(p => Regex.Matches(p.Text, @"\.content\.(?:cloneNode|firstElementChild|children|querySelector|childNodes)")
                .Select(m => $"{p.File}:{Line(p.Text, m.Index)}")).ToList();
        Assert.True(offenders.Count == 0,
            "These read a template's content only. Blazor's renderer appends to the template element, whose content is then empty. "
            + "Use ui._.fill, or read both and name the part in Content:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void A_graph_that_waited_for_a_plugin_asks_whether_it_is_still_there()
    {
        var offenders = Parts().Where(p => p.File.StartsWith("graph-parts/", StringComparison.Ordinal))
            .SelectMany(p => Regex.Matches(p.Text, @"await plugin\([^;]*;(?!\s*await plugin\()(?<next>[^}]{0,160})")
                .Where(m => p.File != "graph-parts/30-layouts.js" && !m.Groups["next"].Value.Contains("disposed", StringComparison.Ordinal))
                .Select(m => $"{p.File}:{Line(p.Text, m.Index)}")).ToList();
        Assert.True(offenders.Count == 0,
            "These go on after loading a plugin without asking g.disposed; the graph may have been removed meanwhile:\n  " + string.Join("\n  ", offenders));
    }
}
