using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// A test that walks every page does it as one test, so a page that stalls leaves the run silent until
/// the hang timer fires. Every await in such a loop is either the fixture's own (already bounded) or
/// goes through <see cref="RouteWait"/>, which fails at the page that stalled and names it.
/// </summary>
public class RouteLoopWaitTests
{
    private static readonly Regex Loop = new(@"foreach\s*\(var\s+\w+\s+in\s+RoutedPages\.", RegexOptions.Compiled);
    private static readonly string[] Allowed =
    [
        "await RouteWait.Of(",
        "await Bounded.Within(",
        "await app.OpenAsync(",
        "await app.OpenInteractiveAsync(",
        "await app.GotoInteractiveAsync(",
    ];

    /// <summary>The awaits in a route loop's body that wait on something other than the fixture or a <c>RouteWait</c>.</summary>
    internal static List<string> Unbounded(string source)
    {
        var found = new List<string>();
        foreach (Match m in Loop.Matches(source))
        {
            // Only a loop with a braced body: a one-line iterator has no awaits of its own.
            var close = source.IndexOf(')', m.Index);
            var open = close < 0 ? -1 : source.IndexOf('{', close);
            if (open < 0 || source[(close + 1)..open].Trim().Length > 0) continue;
            int depth = 0, end = open;
            for (; end < source.Length; end++)
            {
                if (source[end] == '{') depth++;
                else if (source[end] == '}' && --depth == 0) break;
            }
            var body = source[open..end];
            if (!body.Contains("page", StringComparison.Ordinal)) continue;
            foreach (Match a in Regex.Matches(body, @"await\s[^;\r\n]*"))
            {
                var text = a.Value;
                if (!Regex.IsMatch(text, @"\bpage\b", RegexOptions.IgnoreCase)) continue;
                if (!Allowed.Any(p => text.StartsWith(p, StringComparison.Ordinal)))
                    found.Add(text.Trim());
            }
        }
        return found;
    }

    [Fact]
    public void Every_browser_wait_in_a_loop_over_routes_is_bounded_and_names_the_route()
    {
        var problems = new List<string>();
        var walkers = 0;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue.Tests"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                              && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                              && !f.EndsWith("RouteLoopWaitTests.cs", StringComparison.Ordinal)))
        {
            var source = File.ReadAllText(file);
            if (Loop.IsMatch(source) && source.Contains("page", StringComparison.Ordinal)) walkers++;
            problems.AddRange(Unbounded(source).Select(a => $"{Path.GetFileName(file)}: {a}"));
        }

        // The guard is vacuous if it stopped finding the walkers.
        Assert.True(walkers >= 2, $"Only {walkers} files walk the routes with a page; the scan has stopped finding them.");
        Assert.True(problems.Count == 0, "A browser call in a loop over routes is not bounded:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_guard_finds_a_bare_wait_in_a_loop_and_passes_a_bounded_one()
    {
        const string bare = "foreach (var route in RoutedPages.Scanned) { var page = await app.OpenAsync(route); await page.CloseAsync(); }";
        const string bounded = "foreach (var route in RoutedPages.Scanned) { var page = await app.OpenAsync(route); await RouteWait.Of(route, page.CloseAsync(), \"closing\"); }";
        Assert.Single(Unbounded(bare));
        Assert.Empty(Unbounded(bounded));
    }
}
