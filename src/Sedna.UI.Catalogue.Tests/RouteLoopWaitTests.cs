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
    // A local that holds routes: assigned, in one statement, from the registry.
    private static readonly Regex RouteLocal = new(@"\b(?:var|string\[\]|List<string>|IEnumerable<string>|IReadOnlyList<string>)\s+(\w+)\s*=(?![^;]*\.(?:First|Single|Last)(?:OrDefault)?\()[^;]*RoutedPages\.", RegexOptions.Compiled);
    private static readonly Regex LoopHead = new(@"\b(?:foreach|for)\s*\(", RegexOptions.Compiled);
    private static readonly string[] Allowed =
    [
        "await RouteWait.",
        "await Bounded.Within(",
        "await app.OpenAsync(",
        "await app.OpenInteractiveAsync(",
        "await app.GotoInteractiveAsync(",
    ];

    /// <summary>
    /// The awaits in the body of a loop over routes that are not the fixture's own (already bounded) or a
    /// <c>RouteWait</c>. A loop is over routes when its header names the registry or a local that was assigned from it,
    /// as a <c>foreach</c> or a <c>for</c>, with a braced body or one statement.
    /// </summary>
    internal static List<string> Unbounded(string source)
    {
        var found = new List<string>();
        var locals = RouteLocal.Matches(source).Select(m => m.Groups[1].Value).ToHashSet();
        foreach (Match m in LoopHead.Matches(source))
        {
            // The header: to the parenthesis that closes the one this loop opened.
            int depth = 0, close = m.Index + m.Length - 1;
            for (; close < source.Length; close++)
            {
                if (source[close] == '(') depth++;
                else if (source[close] == ')' && --depth == 0) break;
            }
            if (close >= source.Length) continue;
            var head = source[m.Index..close];
            if (!head.Contains("RoutedPages.", StringComparison.Ordinal)
                && !locals.Any(l => Regex.IsMatch(head, $@"\b{Regex.Escape(l)}\b"))) continue;
            var from = close + 1;
            while (from < source.Length && char.IsWhiteSpace(source[from])) from++;
            string body;
            if (from < source.Length && source[from] == '{')
            {
                int d = 0, end = from;
                for (; end < source.Length; end++)
                {
                    if (source[end] == '{') d++;
                    else if (source[end] == '}' && --d == 0) break;
                }
                body = source[from..end];
            }
            else
            {
                var semi = source.IndexOf(';', from);
                body = semi < 0 ? "" : source[from..semi];
            }
            foreach (Match a in Regex.Matches(body, @"await\s[^;\r\n]*"))
            {
                var text = a.Value;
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
            if (source.Contains("RoutedPages.", StringComparison.Ordinal) && source.Contains("page", StringComparison.Ordinal)) walkers++;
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

        // A wait on a locator, which says nothing of a page by name.
        Assert.Single(Unbounded("foreach (var route in RoutedPages.All) { await app.Client.GetStringAsync(route); }"));
        Assert.Single(Unbounded("foreach (var route in RoutedPages.All) { var l = x.Locator(\"a\"); await l.ClickAsync(); }"));

        // A loop over a local that holds routes, as a foreach and as a for, and one statement without braces.
        Assert.Single(Unbounded("var routes = RoutedPages.Scanned.ToList(); foreach (var r in routes) { await l.ClickAsync(); }"));
        Assert.Single(Unbounded("var routes = RoutedPages.Scanned.ToList(); for (var i = 0; i < routes.Count; i++) { await l.ClickAsync(); }"));
        Assert.Single(Unbounded("foreach (var route in RoutedPages.All) await l.ClickAsync();"));
        Assert.Empty(Unbounded("var routes = RoutedPages.Scanned.ToList(); foreach (var r in routes) { await RouteWait.Of(r, l.ClickAsync(), \"click\"); }"));

        // A loop over something that is not a route collection is not this guard's.
        Assert.Empty(Unbounded("foreach (var item in items) { await l.ClickAsync(); }"));
    }
}
