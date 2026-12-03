using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// The buttons of the reconnect and error bars work from <c>data-status-action</c>, wired by the
/// library's Blazor initializer with the object the framework hands it, and with no handler of the
/// app's own.
/// </summary>
/// <remarks>
/// The bars are shown when the circuit is gone, so a Blazor handler cannot run, and an inline
/// <c>onclick</c> is blocked by a policy without <c>'unsafe-inline'</c>. A reload is observed as
/// a second load of the document: <c>location.reload</c> cannot be replaced, and a counter kept in
/// <c>sessionStorage</c> survives it.
/// </remarks>
public class StatusBarActionTests : ScriptTestBase
{
    private const string Bars = """
        <div id="blazor-error-ui" style="display: block">
            <button id="reload" type="button" data-status-action="reload">Reload</button>
            <button id="dismiss" type="button" data-status-action="dismiss">Dismiss</button>
        </div>
        <button id="resume" type="button" data-status-action="resume">Resume</button>
        <button id="retry" type="button" data-status-action="retry">Retry</button>
        <script type="module">
            import { afterStarted } from '/Sedna.UI.lib.module.js';
            afterStarted(window.Blazor);
            window.wired = true;
        </script>
        """;

    private async Task<IPage> Open(string blazorStub)
    {
        var page = await base.Open(Bars, beforeLoad: p =>
        {
            p.AddInitScriptAsync($$"""
                sessionStorage.setItem('loads', String((Number(sessionStorage.getItem('loads')) || 0) + 1));
                window.calls = [];
                {{blazorStub}}
                """).GetAwaiter().GetResult();
        });
        await page.WaitForFunctionAsync("() => window.wired === true");
        return page;
    }

    private static Task<int> Loads(IPage page) =>
        page.EvaluateAsync<int>("() => Number(sessionStorage.getItem('loads'))");

    private static async Task<string[]> Calls(IPage page) =>
        await page.EvaluateAsync<string[]>("() => window.calls");

    /// <summary>Clicks, and waits for the navigation that a reload is; fails if none comes.</summary>
    private static async Task ClickAndReload(IPage page, string selector)
    {
        var loaded = new TaskCompletionSource();
        void OnLoad(object? sender, IPage p) => loaded.TrySetResult();
        page.Load += OnLoad;
        try
        {
            await page.ClickAsync(selector);
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally { page.Load -= OnLoad; }
        Assert.Equal(2, await Loads(page));
    }

    /// <summary>The page's frames pass, which is long enough for any reload a click would have started: a reload begins in the click's own handlers.</summary>
    private static async Task NotReloaded(IPage page)
    {
        await Js.Frames(page, 10);
        Assert.Equal(1, await Loads(page));
    }

    private const string Settles = "window.Blazor = { resumeCircuit: () => { calls.push('resume'); return Promise.resolve(true); }, reconnect: () => { calls.push('reconnect'); return Promise.resolve(true); } };";
    private const string Refuses = "window.Blazor = { resumeCircuit: () => { calls.push('resume'); return Promise.resolve(false); }, reconnect: () => { calls.push('reconnect'); return Promise.resolve(false); } };";
    private const string Rejects = "window.Blazor = { resumeCircuit: () => { calls.push('resume'); return Promise.reject(new Error('gone')); }, reconnect: () => { calls.push('reconnect'); return Promise.reject(new Error('gone')); } };";

    [Fact]
    public async Task Resume_keeps_the_page_when_the_circuit_comes_back()
    {
        if (NoBrowser) return;
        var page = await Open(Settles);

        await page.ClickAsync("#resume");

        Assert.Equal(["resume"], await Calls(page));
        await NotReloaded(page);
    }

    [Fact]
    public async Task Resume_reloads_when_the_circuit_cannot_be_resumed_or_the_call_fails()
    {
        if (NoBrowser) return;
        foreach (var stub in new[] { Refuses, Rejects })
        {
            var page = await Open(stub);
            await ClickAndReload(page, "#resume");
        }
    }

    [Fact]
    public async Task Retry_reconnects_then_resumes_and_reloads_only_when_both_fail()
    {
        if (NoBrowser) return;
        var page = await Open(Settles);
        await page.ClickAsync("#retry");
        Assert.Equal(["reconnect"], await Calls(page));
        await NotReloaded(page);

        const string reconnectFailsResumeWorks = "window.Blazor = { reconnect: () => { calls.push('reconnect'); return Promise.resolve(false); }, resumeCircuit: () => { calls.push('resume'); return Promise.resolve(true); } };";
        page = await Open(reconnectFailsResumeWorks);
        await page.ClickAsync("#retry");
        await page.WaitForFunctionAsync("() => window.calls.length === 2");
        Assert.Equal(["reconnect", "resume"], await Calls(page));
        await NotReloaded(page);

        page = await Open(Refuses);
        await ClickAndReload(page, "#retry");
    }

    [Fact]
    public async Task Reload_reloads_and_dismiss_hides_the_error_bar()
    {
        if (NoBrowser) return;
        var page = await Open(Settles);

        await page.ClickAsync("#dismiss");
        Assert.Equal("none", await page.EvaluateAsync<string>("() => document.getElementById('blazor-error-ui').style.display"));
        await NotReloaded(page);

        page = await Open(Settles);
        await ClickAndReload(page, "#reload");
    }

    [Fact]
    public async Task A_value_that_is_not_an_action_does_nothing()
    {
        if (NoBrowser) return;
        var page = await Open(Settles);
        await Js.Run(page, "() => document.getElementById('resume').setAttribute('data-status-action', 'constructor')");

        await page.ClickAsync("#resume");

        Assert.Empty(await Calls(page));
        await NotReloaded(page);
    }
}
