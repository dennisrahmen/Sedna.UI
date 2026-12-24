using Microsoft.Playwright;

namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// A browser instance and the opt-out gate, shared by every test class that needs a
/// real browser.
/// </summary>
/// <remarks>
/// <para>
/// The browser binaries are not restored with the package, and a test that passes
/// without asserting anything is worse than one that fails — so a missing browser is a
/// <b>failure by default</b>. Install it once:
/// </para>
/// <code>pwsh bin/Debug/net10.0/playwright.ps1 install chromium webkit</code>
/// <para>
/// The floor is two engines, so the suite runs once per engine: <c>SEDNA_UI_BROWSER</c> is
/// <c>chromium</c> (the default) or <c>webkit</c>, and CI runs both. Any other value is a
/// failure, so a typo cannot quietly fall back to the default engine.
/// </para>
/// <para>
/// <c>SEDNA_UI_BROWSER_TESTS=0</c> opts out, for running the source scans alone. A browser
/// test is marked <see cref="BrowserFactAttribute"/> or <see cref="BrowserTheoryAttribute"/>
/// and is then reported as skipped, with the reason.
/// </para>
/// <para>
/// One browser per test process. xUnit creates one instance of the class per test method
/// and per theory row, and <see cref="IAsyncLifetime"/> runs around each of them, so a
/// browser launched there was launched and torn down once per test. The Playwright driver
/// and the browser are instead started by the first test that asks, under a lock, and
/// shared by every class running in parallel. What a test must not share is state, so each
/// test gets its own <see cref="IBrowserContext"/> from <see cref="NewContextAsync"/> —
/// its own cookies, storage, permissions and pages — which is closed when the test ends.
/// Nothing may call <c>NewContextAsync</c> on the browser itself: a context made there is
/// not closed until the process exits and is the leak this arrangement exists to prevent.
/// </para>
/// <para>
/// A browser that dies mid-run — WebKit can crash — fails the tests that were on it, with
/// Playwright's own closed-target error, and the next test to start gets a fresh one. The
/// browser and the driver are closed when the process exits.
/// </para>
/// </remarks>
public abstract class BrowserTestBase : IAsyncLifetime
{
    private readonly List<IBrowserContext> _contexts = new();
    private readonly List<ICDPSession> _coverage = new();
    private IBrowser? _browser;

    /// <summary>Playwright's first line of complaint, or null when the launch worked.</summary>
    private string? _unavailable;

    /// <summary>The engine this run drives: <c>chromium</c> or <c>webkit</c>.</summary>
    protected static string Engine => BrowserEngine.Name;

    /// <summary>
    /// Starts V8 coverage collection on a page the test has just created, before it navigates —
    /// a no-op unless <c>SEDNA_UI_JS_COVERAGE_DIR</c> is set. Taken when the test ends, before
    /// its contexts close.
    /// </summary>
    protected async Task TrackCoverageAsync(IBrowserContext context, IPage page)
    {
        if (await JsCoverage.AttachAsync(context, page) is { } session)
            lock (_contexts) _coverage.Add(session);
    }

    /// <summary>
    /// A new context in the shared browser, closed when the test ends. Every context a test
    /// opens comes from here, with whatever options it needs.
    /// </summary>
    protected async Task<IBrowserContext> NewContextAsync(BrowserNewContextOptions? options = null)
    {
        if (_browser is null) throw new InvalidOperationException(BrowserSkip.NoBrowser(_unavailable));
        var context = await _browser.NewContextAsync(options);
        lock (_contexts) _contexts.Add(context);
        return context;
    }

    public async Task InitializeAsync()
    {
        // Opted out means no browser at all, not "whichever happens to be installed". Only the
        // tests of a browser class that need none get here: the others are skipped.
        if (BrowserSkip.OptedOut)
        {
            _unavailable = $"{BrowserSkip.OptOutEnvVar}=0";
            return;
        }

        try
        {
            _browser = await SharedBrowser.GetAsync();
        }
        catch (Exception ex) when (SharedBrowser.IsLaunchFailure(ex))
        {
            // Almost always "Executable doesn't exist" — the binaries were never
            // downloaded. Recorded rather than thrown, so a test of this class that needs no
            // browser still runs; one that asks for a context fails with the reason.
            _unavailable = ex.Message.Split('\n')[0];
        }
    }

    public async Task DisposeAsync()
    {
        IBrowserContext[] contexts;
        ICDPSession[] sessions;
        lock (_contexts)
        {
            contexts = _contexts.ToArray();
            sessions = _coverage.ToArray();
            _contexts.Clear();
            _coverage.Clear();
        }

        await JsCoverage.DrainAsync(sessions);

        // A context on a browser that has died cannot be closed, and its test has already
        // failed on the closed target; a live browser that will not close one is a defect.
        foreach (var context in contexts)
        {
            try
            {
                await context.CloseAsync();
            }
            catch (PlaywrightException) when (_browser is { IsConnected: false })
            {
                // The browser died under the test, which has already failed on it.
            }
        }
    }

    // convert-tests: remove from here
    /// <summary>True when no browser started. Only for a test not yet marked as a browser test.</summary>
    protected bool NoBrowser => _unavailable is not null;
    // convert-tests: to here
}
