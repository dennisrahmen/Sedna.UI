using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// The running catalogue and a browser instance, started once for the whole
/// suite. The engine is <c>SEDNA_UI_BROWSER</c>, as in the library's own suite.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="WebApplicationFactory{TEntryPoint}"/>'s default server is in-memory
/// and has no socket, so Playwright cannot reach it. <c>UseKestrel(0)</c> binds a
/// free port and <c>StartServer()</c> writes the resolved address into
/// <c>ClientOptions.BaseAddress</c> — which is the whole port-discovery story, and
/// the reason this is not a <c>dotnet run</c> in the background: no process to
/// kill on a failure path, no port to guess, and readiness is the return of a
/// method rather than a poll.
/// </para>
/// <para>
/// It is Kestrel either way, so nothing about the fidelity of what is being tested
/// changes.
/// </para>
/// <para>
/// A collection fixture rather than one instance per class: starting the app and
/// launching a browser costs more than the page work in most of these tests.
/// </para>
/// </remarks>
public sealed class CatalogueAppFixture : IAsyncLifetime
{
    // Shared with the library's own suite. Two suites, one switch.
    private const string OptOutEnvVar = "SEDNA_UI_BROWSER_TESTS";

    // The base factory owns the one WithWebHostBuilder derives from it, and disposes it.
    private WebApplicationFactory<Program>? _baseFactory;
    private WebApplicationFactory<Program>? _factory;
    private IPlaywright? _playwright;

    /// <summary>The launched browser, or null when none could be started.</summary>
    public IBrowser? Browser { get; private set; }

    /// <summary>Playwright's first line of complaint, or null when the launch worked.</summary>
    public string? Unavailable { get; private set; }

    /// <summary>Where the app is listening. Real HTTP on a real port.</summary>
    public Uri BaseAddress { get; private set; } = new("http://localhost/");

    /// <summary>The running app's services.</summary>
    public IServiceProvider Services => _factory!.Services;

    /// <summary>
    /// The <see cref="HttpClient"/> against the running app, which keeps no cookies. One for every test: each
    /// client holds its sockets open, and one per request leaves the process without any.
    /// </summary>
    public HttpClient Client { get; private set; } = null!;

    /// <summary>A page as the server sends it, by its route; one that does not answer with success fails the test.</summary>
    public async Task<string> Html(string route)
    {
        var response = await Client.GetAsync(new Uri(route, UriKind.Relative));
        Assert.True(response.IsSuccessStatusCode, $"{route} returned {(int)response.StatusCode}.");
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>True when the caller has deliberately opted out of the browser tests.</summary>
    public static bool OptedOut => Environment.GetEnvironmentVariable(OptOutEnvVar) == "0";

    /// <summary>True when no browser started, so a browser test would assert nothing.</summary>
    public bool NoBrowser => Unavailable is not null;

    public async Task InitializeAsync()
    {
        // The server's address is the test's own choice. The .NET container images — the
        // Playwright image the release runs in among them — set ASPNETCORE_HTTP_PORTS=8080,
        // which binds the app to [::]:8080 beside the port asked for here, and a client
        // cannot connect to an unspecified address. The variables are this process's only.
        foreach (var name in new[] { "ASPNETCORE_HTTP_PORTS", "ASPNETCORE_HTTPS_PORTS", "ASPNETCORE_URLS", "DOTNET_HTTP_PORTS", "DOTNET_URLS" })
            Environment.SetEnvironmentVariable(name, null);

        // No outbound call from a test run: the latest release's class history is
        // fetched from GitHub in production, and an empty URL turns that off.
        _baseFactory = new WebApplicationFactory<Program>();
        // And a free port only: without an address of its own, Kestrel also binds its default,
        // 127.0.0.1:5000, which macOS gives to its AirPlay receiver — the app then fails to
        // start, or a browser reaches AirPlay and gets a 403 instead of the catalogue.
        _factory = _baseFactory.WithWebHostBuilder(b => b
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("ReleasedHistory:Url", "")
            .UseSetting("Mcp:CallerTokenLimit", "100000"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseAddress = _factory.ClientOptions.BaseAddress;
        Client = _factory.CreateClient(new() { BaseAddress = BaseAddress, HandleCookies = false });

        // Opted out means no browser at all, not "whichever happens to be installed".
        if (OptedOut)
        {
            Unavailable = $"{OptOutEnvVar}=0";
            return;
        }

        try
        {
            _playwright = await Bounded.Within(Playwright.CreateAsync(), Bounded.Start, "Starting the Playwright driver");
            Browser = await Bounded.Within(BrowserEngine.Of(_playwright).LaunchAsync(new() { Headless = true, Timeout = (float)Bounded.Start.TotalMilliseconds }),
                Bounded.Start, $"Launching {BrowserEngine.Name}");
        }
        catch (Exception ex)
        {
            // Almost always "Executable doesn't exist" — the binaries were never
            // downloaded. Recorded rather than thrown so the source scans still run.
            Unavailable = ex.Message.Split('\n')[0];
        }
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Bounded.Within(Browser.DisposeAsync().AsTask(), Bounded.Stop, "Closing the browser");
        _playwright?.Dispose();
        if (_factory is not null) await Bounded.Within(_factory.DisposeAsync().AsTask(), Bounded.Stop, "Stopping the catalogue");
        if (_baseFactory is not null) await Bounded.Within(_baseFactory.DisposeAsync().AsTask(), Bounded.Stop, "Stopping the catalogue's base host");
    }

    /// <summary>The absolute URL of a route on the running app.</summary>
    public string Url(string route) => new Uri(BaseAddress, route).ToString();

    /// <summary>
    /// Opens a page and waits for the Blazor circuit, so a test that clicks a C#
    /// handler is not racing the connection.
    /// </summary>
    /// <remarks>
    /// Waits on <c>data-interactive</c>, which the layout renders from
    /// <c>RendererInfo.IsInteractive</c> — Blazor's own signal, rather than a sleep
    /// long enough to usually work. Tests that only read computed CSS do not need
    /// this and should use <see cref="OpenAsync"/>.
    /// </remarks>
    public async Task<IPage> OpenInteractiveAsync(string route)
    {
        var page = await OpenAsync(route);
        await page.WaitForSelectorAsync("[data-interactive='true']");
        return page;
    }

    /// <summary>
    /// Loads a route in a page the caller owns and waits for what a scan of the page needs: the
    /// document and its images loaded, and the circuit connected — whose first render replaces
    /// what the server rendered, so a scan before it reads a document about to be swapped out.
    /// </summary>
    /// <remarks>
    /// Instead of <c>WaitUntilState.NetworkIdle</c>, which waits a fixed half second after the
    /// last request on every load whatever the page was doing. Waits on <c>data-interactive</c>,
    /// Blazor's own signal, never on a clock. A timeout names the route.
    /// </remarks>
    public async Task<IResponse?> GotoInteractiveAsync(IPage page, string route)
    {
        var response = await Bounded.Within(page.GotoAsync(Url(route), new() { WaitUntil = WaitUntilState.Load }), Bounded.Start, $"{route}: loading the document");
        try { await page.WaitForSelectorAsync("[data-interactive='true']"); }
        catch (TimeoutException ex) { throw new TimeoutException($"{route}: the circuit never connected.", ex); }
        // The one reader of a computed colour, for the scans that read one.
        await Bounded.Within(Sedna.UI.Tests.TestSupport.ColourReader.Install(page), Bounded.Stop, $"{route}: installing the colour reader");
        return response;
    }

    /// <summary>Opens a page and waits for the server-rendered document.</summary>
    public async Task<IPage> OpenAsync(string route)
    {
        // The driver opens the page and the browser loads it: neither has a limit of its own that a test could see.
        var page = await Bounded.Within(Browser!.NewPageAsync(), Bounded.Start, $"{route}: opening a page");
        var response = await Bounded.Within(page.GotoAsync(Url(route), new() { WaitUntil = WaitUntilState.Load }), Bounded.Start, $"{route}: loading the document");

        Assert.NotNull(response);
        Assert.True(response!.Ok, $"{route} returned {response.Status}.");
        return page;
    }

    /// <summary>
    /// The gate. Called by one test in this suite; the assertion is what stops a
    /// missing browser from being a silent pass.
    /// </summary>
    public void AssertBrowserAvailable()
    {
        if (OptedOut) return;

        Assert.True(Unavailable is null,
            "No browser could be launched, so every browser test would have asserted nothing. Run "
            + $"`pwsh src/Sedna.UI.Tests/bin/Debug/net10.0/playwright.ps1 install {BrowserEngine.Name}`, "
            + $"or set {OptOutEnvVar}=0 to run only the source scans. Playwright said: {Unavailable}");
    }
}

/// <summary>
/// Binds every browser test class in this suite to one running app and one
/// browser.
/// </summary>
[CollectionDefinition(Name)]
public sealed class CatalogueAppCollection : ICollectionFixture<CatalogueAppFixture>
{
    public const string Name = "catalogue app";
}
