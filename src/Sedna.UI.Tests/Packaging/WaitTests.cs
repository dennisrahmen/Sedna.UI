using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;
using Sedna.UI.Tests.Script;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// No test, in either test project, waits on the test runner's clock.
/// </summary>
/// <remarks>
/// <para>
/// A wait in milliseconds on the runner's side proves something only on a machine fast
/// enough: under load the commands that reach the page arrive late, its frames come late,
/// and a timer that should have fired has not — or a transition that should still be
/// running has ended. Every one of these failed a release run at some point. What a test
/// waits on instead says what it is waiting for:
/// </para>
/// <list type="bullet">
/// <item>a result — <c>WaitForFunctionAsync</c>, an <c>Expect</c>, a load state;</item>
/// <item>the page's own timers — the page clock, paused with <c>clockPausedAt</c> and run
/// with <c>page.Clock.RunForAsync</c>;</item>
/// <item>nothing happening after a change — <c>Js.Frames</c>, the frames every handler has
/// run by;</item>
/// <item>time passing on the page — <c>page.Clock.RunForAsync</c>: a page that is to see time pass,
/// whether a timer fires or does not, runs on the page clock (paused with <c>clockPausedAt</c> and resumed,
/// or <c>context.Clock.InstallAsync</c>), and the test runs the time itself;</item>
/// <item>an animation's middle or end — paused and seeked, or finished with <c>Js.Settle</c>.</item>
/// </list>
/// <para>
/// A timer inside a page script is the same wait moved into the page: <c>setTimeout(r, 300)</c>
/// still races whatever the page is doing against the wall clock. One with a delay is allowed
/// only where the timer is the scenario — an app that acts a moment later, a step that must
/// land before the library's own timer on the same clock — and the line says so with
/// <c>page-timer:</c> and why. A zero delay is a task yield, and fine.
/// </para>
/// <para>
/// A wait for a result is not given a shorter limit than the suite's patience either: a cap of
/// a few seconds adds nothing but a way to fail on a loaded runner, and what a test proves
/// did not happen it proves with the page clock or its frames, never with a timeout.
/// </para>
/// </remarks>
public class WaitTests
{
    private static readonly Regex RunnerWait = new(@"\bWaitForTimeoutAsync\(|\bTask\.Delay\(|\bThread\.Sleep\(", RegexOptions.Compiled);
    /// <summary>A page timer with a delay that is not zero, a delay held in a variable, or any interval.</summary>
    private static readonly Regex PageTimer = new(@"\bsetInterval\(|\bsetTimeout\((?!.*,\s*0\s*\))", RegexOptions.Compiled);
    private static readonly Regex ShortLimit = new(@"\bTimeout\s*=\s*([0-9_]+)\b", RegexOptions.Compiled);

    /// <summary>
    /// Playwright's own limit on a wait, which the suite leaves as it is: no wait is written with less. An
    /// <c>Expect</c> has a default of its own (<c>Expectations.cs</c>), which none is written with either.
    /// </summary>
    private const int Patience = 30_000;

    /// <summary>A line that gives a wait less than <see cref="Patience"/>.</summary>
    private static bool CutsShort(string line) =>
        ShortLimit.Match(line) is { Success: true } m
        && int.Parse(m.Groups[1].Value.Replace("_", "", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture) < Patience;

    [Fact]
    public void No_test_waits_on_the_runner_s_clock() =>
        AssertNone(line => RunnerWait.IsMatch(line),
            "Wait on a result, the page clock, Js.Frames or the animations instead:");

    [Fact]
    public void No_page_script_in_a_test_waits_on_a_timer_unless_the_timer_is_the_scenario() =>
        AssertNone(line => PageTimer.IsMatch(line) && !line.Contains("page-timer:", StringComparison.Ordinal),
            "Wait on an event, frames or the animations — or mark a timer that is the scenario with `page-timer:` and why:");

    [Fact]
    public void No_wait_is_given_less_than_the_suite_s_patience() =>
        AssertNone(CutsShort, $"Leave the limit at its default; a cap under {Patience} ms only adds a way to fail under load:");

    [Theory]
    [InlineData("await page.WaitForSelectorAsync(\"[data-interactive='true']\", new() { Timeout = 15_000 });", true)]
    [InlineData("    null, new() { Timeout = 29999 });", true)]
    [InlineData("await page.WaitForSelectorAsync(\"#a\", new() { Timeout = 30_000 });", false)]
    [InlineData("await page.WaitForSelectorAsync(\"#a\");", false)]
    public void The_guard_knows_a_wait_that_is_cut_short(string line, bool offends) => Assert.Equal(offends, CutsShort(line));

    /// <summary>
    /// A clock read that is compared or added to — a deadline, a frame loop that counts the page's milliseconds. A read that is
    /// only subtracted (a duration a test measures and reports) is not a wait.
    /// </summary>
    private static readonly Regex Deadline = new(
        @"(?:performance\.now\(\)|Date\.now\(\)|document\.timeline\.currentTime|new Date\(\)\.getTime\(\))\s*(?:\+|<|>|<=|>=)"
        + @"|(?:[0-9_a-zA-Z)\]]\s*(?:\+|<|>)\s*)(?:performance\.now\(\)|Date\.now\(\)|document\.timeline\.currentTime)"
        + @"|performance\.now\(\)\s*-[^;]*[<>]|Date\.now\(\)\s*-[^;]*[<>]|\bElapse\(", RegexOptions.Compiled);

    [Fact]
    public void No_page_script_in_a_test_waits_out_a_deadline_on_its_own_clock() =>
        AssertNone(line => Deadline.IsMatch(line),
            "Run the page clock (page.Clock.RunForAsync) instead of counting the page's milliseconds in frames:");

    /// <summary>The planted forms of a wait that this guard has been seen to miss, and must catch.</summary>
    [Theory]
    [InlineData("const until = performance.now() + ms;")]
    [InlineData("const until = Date.now() + 300;")]
    [InlineData("const step = () => performance.now() < until ? requestAnimationFrame(step) : done();")]
    [InlineData("const step = () => performance.now() - t0 < 400 ? requestAnimationFrame(step) : done();")]
    [InlineData("const until = 300 + performance.now();")]
    [InlineData("while (Date.now() - started < 500) { }")]
    [InlineData("const gone = document.timeline.currentTime > 1000;")]
    [InlineData("const until = document.timeline.currentTime + 500;")]
    [InlineData("await new Promise(r => setTimeout(r, ms));")]
    [InlineData("await new Promise(r => setTimeout(r, 80));")]
    [InlineData("const tick = setInterval(() => n++, 50);")]
    [InlineData("await Js.Elapse(page, 300);")]
    public void The_guard_catches_a_wait_planted_in_each_form(string line) =>
        Assert.True(Deadline.IsMatch(line) || PageTimer.IsMatch(line), line);

    [Theory]
    [InlineData("const ms = performance.now() - t0;")]
    [InlineData("await new Promise(r => setTimeout(r, 0));")]
    [InlineData("const t = performance.now();")]
    public void The_guard_leaves_a_measurement_and_a_task_yield_alone(string line) =>
        Assert.False(Deadline.IsMatch(line) || PageTimer.IsMatch(line), line);

    /// <summary>
    /// The waits in a page's real milliseconds that stay, and why. A page timer is the scenario where an app acts
    /// a moment after the library does, on the page's own clock and next to a timer of the library's.
    /// </summary>
    private static readonly Dictionary<string, string> PageTimersThatStay = new(StringComparer.Ordinal)
    {
        ["WorkflowFollowTests.cs"] = "the app's changes arriving inside one smooth scroll",
        ["DragTests.cs"] = "an app that moves the dropped item a moment after the library's own event, on the same clock",
        ["RowSelectTests.cs"] = "a virtualized list that renders once the scroll has rested",
        ["EditorWriteBackTests.cs"] = "the editor's own pause before it writes a long document, which is the behaviour under test",
    };

    /// <summary>How many timers each of those files keeps; a second one in a listed file is a new wait.</summary>
    private static readonly Dictionary<string, int> PageTimerCount = new(StringComparer.Ordinal)
    {
        ["WorkflowFollowTests.cs"] = 1,
        ["DragTests.cs"] = 1,
        ["RowSelectTests.cs"] = 1,
        ["EditorWriteBackTests.cs"] = 2,
    };

    [Fact]
    public void The_page_timers_that_stay_are_the_ones_listed_with_their_reasons()
    {
        var counted = new[] { "Sedna.UI.Tests", "Sedna.UI.Catalogue.Tests" }
            .Select(p => Path.Combine(Assets.RepoRoot, "src", p))
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => Path.GetFileName(f) != nameof(WaitTests) + ".cs")
            .Select(f => (Name: Path.GetFileName(f), Count: File.ReadAllLines(f).Count(l => l.Contains("page-timer:", StringComparison.Ordinal) && !l.TrimStart().StartsWith("//", StringComparison.Ordinal))))
            .Where(x => x.Count > 0)
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .ToDictionary(x => x.Name, x => x.Count);
        Assert.Equal(PageTimersThatStay.Keys.Order(StringComparer.Ordinal), counted.Keys.Order(StringComparer.Ordinal));
        Assert.All(PageTimerCount, p => Assert.Equal(p.Value, counted[p.Key]));
    }

    private static readonly Regex FixtureAwait = new(
        @"Playwright\.CreateAsync\(|\.LaunchAsync\(|\bBrowser\.DisposeAsync\(|\b_(base)?[fF]actory\.DisposeAsync\(", RegexOptions.Compiled);

    /// <summary>
    /// A fixture waits on another process — the driver, the browser, the server — and
    /// <c>--blame-hang</c> times tests, not fixtures, so one that never answers holds a run
    /// silent until the job is cancelled. Starting and stopping them goes through
    /// <c>Bounded.Within</c>, which fails at the wait and names it.
    /// </summary>
    [Fact]
    public void A_fixture_starts_and_stops_the_driver_the_browser_and_the_server_within_a_limit()
    {
        var offenders = new List<string>();
        foreach (var project in new[] { "Sedna.UI.Tests", "Sedna.UI.Catalogue.Tests" })
        {
            var dir = Path.Combine(Assets.RepoRoot, "src", project);
            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var sep = Path.DirectorySeparatorChar;
                if (file.Contains($"{sep}bin{sep}", StringComparison.Ordinal) || file.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                    || Path.GetFileName(file) is "Bounded.cs" or "WaitTests.cs") continue;

                var text = File.ReadAllText(file);
                foreach (Match m in FixtureAwait.Matches(text))
                {
                    var from = Math.Max(0, m.Index - 60);
                    if (!text.AsSpan(from, m.Index - from).Contains("Bounded.Within(", StringComparison.Ordinal))
                        offenders.Add($"{Path.GetRelativePath(Assets.RepoRoot, file)}:{text.AsSpan(0, m.Index).Count('\n') + 1}");
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "Wrap the await in Bounded.Within(task, Bounded.Start or Bounded.Stop, \"what it waits for\"):\n" + string.Join('\n', offenders));
    }

    private static void AssertNone(Func<string, bool> offends, string message, Func<string, bool>? onlyFiles = null)
    {
        var offenders = new[] { "Sedna.UI.Tests", "Sedna.UI.Catalogue.Tests" }
            .Select(p => Path.Combine(Assets.RepoRoot, "src", p))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && Path.GetFileName(f) != nameof(WaitTests) + ".cs"
                        && (onlyFiles is null || onlyFiles(f)))
            .SelectMany(f => File.ReadAllLines(f)
                .Select((line, i) => (line, i))
                .Where(x => offends(x.line) && !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .Select(x => $"{Path.GetRelativePath(Assets.RepoRoot, f)}:{x.i + 1}"))
            .ToList();

        Assert.True(offenders.Count == 0, message + "\n" + string.Join('\n', offenders));
    }
}
