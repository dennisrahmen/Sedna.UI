using System.Diagnostics;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// <c>build/test-results.py</c>, which fails a slice of the suite whose tests did not run and
/// writes the page scans' times.
/// </summary>
public sealed class TestResultsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("sedna-results-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Trx(params (string Name, string Outcome, string Message)[] results)
    {
        var path = Path.Combine(_dir, "slice.trx");
        File.WriteAllText(path, $"""
            <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>
            {string.Join('\n', results.Select(r => $"<UnitTestResult testName=\"{System.Security.SecurityElement.Escape(r.Name)}\" outcome=\"{r.Outcome}\" duration=\"00:01:02.4000000\"><Output><ErrorInfo><Message>{r.Message}</Message></ErrorInfo></Output></UnitTestResult>"))}
            </Results></TestRun>
            """);
        return path;
    }

    private static (int Exit, string Output) Run(params string[] args)
    {
        var info = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add("-I");
        info.ArgumentList.Add(Path.Combine(Assets.RepoRoot, "build", "test-results.py"));
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    [Fact]
    public void A_skip_for_what_the_engine_cannot_do_passes()
    {
        var (exit, output) = Run("check", "--engine", "webkit", Trx(("A", "Passed", ""), ("B", "NotExecuted", "webkit cannot: RawTouch")));
        Assert.True(exit == 0, output);
        Assert.Contains("1 test(s) ran, 1 skipped", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SEDNA_UI_BROWSER_TESTS=0")]
    [InlineData("chromium cannot: RawTouch")]
    [InlineData("later")]
    [InlineData("")]
    public void Any_other_skip_fails_and_is_named(string reason)
    {
        var (exit, output) = Run("check", "--engine", "webkit", Trx(("A", "Passed", ""), ("The_one", "NotExecuted", reason)));
        Assert.Equal(1, exit);
        Assert.Contains("The_one", output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_in_which_nothing_ran_fails()
    {
        Assert.Equal(1, Run("check", "--engine", "chromium", Trx()).Exit);
        Assert.Equal(1, Run("check", "--engine", "webkit", Trx(("A", "NotExecuted", "webkit cannot: RawTouch"))).Exit);
    }

    [Fact]
    public void The_reasons_are_the_ones_the_marks_write()
    {
        // The words are in two files, one of them Python: this holds them together.
        var source = File.ReadAllText(Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Tests", "TestSupport", "BrowserFact.cs"));
        Assert.Contains("$\"{BrowserEngine.Name} cannot: ", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_failures_are_written_with_their_messages()
    {
        var (exit, output) = Run("failures", "--title", "rest, webkit", Trx(("A", "Passed", ""), ("The_one", "Failed", "Expected 1")));
        Assert.Equal(0, exit);
        Assert.Contains("rest, webkit", output, StringComparison.Ordinal);
        Assert.Contains("The_one", output, StringComparison.Ordinal);
        Assert.Contains("Expected 1", output, StringComparison.Ordinal);
        Assert.Contains("No failed test in the results", Run("failures", "--title", "x").Output, StringComparison.Ordinal);
    }

    [Fact]
    public void The_scan_times_are_added_up_per_page_and_engine()
    {
        var log = Path.Combine(_dir, "run.log");
        File.WriteAllLines(log,
        [
            "test (scan 1/2, chromium)\tTest\t2026-01-01T00:00:00Z   Passed Scans.One(route: \"/table\") [1 m 3 s]",
            "test (scan 1/2, chromium)\tTest\t2026-01-01T00:00:00Z   Passed Scans.Two(route: \"/table\") [400 ms]",
            "test (scan 2/2, webkit)\tTest\t2026-01-01T00:00:00Z   Passed Scans.One(route: \"/table\") [< 1 ms]",
            "test (catalogue, webkit)\tTest\t2026-01-01T00:00:00Z   Passed Other.Test(route: \"/table\") [9 s]",
        ]);
        var (exit, output) = Run("seconds", log);
        Assert.True(exit == 0, output);
        Assert.Matches("""(?s)"chromium": \{\s*"/table": 63\s*\}.*"webkit": \{\s*"/table": 1\s*\}""", output);

        var trx = Trx(("Scans.One(route: \"/card\")", "Passed", ""));
        Assert.Matches("""(?s)"webkit": \{\s*"/card": 62\s*\}""", Run("seconds", "--engine", "webkit", trx).Output);
        Assert.Equal(1, Run("seconds", trx).Exit);
    }
}
