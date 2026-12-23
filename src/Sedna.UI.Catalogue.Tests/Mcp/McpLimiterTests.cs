using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The MCP endpoint's two limits both apply: the calls running at once, whoever makes them, and
/// each caller's own. Neither counts anything outside the endpoint.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
public class McpLimiterTests
{
    private const string Call = """{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}""";

    private static WebApplicationFactory<Program> App(WebApplicationFactory<Program> root, params (string Key, string Value)[] settings) =>
        root.WithWebHostBuilder(b =>
        {
            b.UseSetting("ReleasedHistory:Url", "");
            foreach (var (key, value) in settings) b.UseSetting(key, value);
        });

    private static async Task<HttpStatusCode> Post(HttpClient client, string caller, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = content ?? new StringContent(Call, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Accept", "application/json, text/event-stream");
        request.Headers.Add("X-Real-IP", caller);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task The_calls_running_at_once_are_limited_across_callers_and_nothing_else_is()
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var app = App(root, ("Mcp:ConcurrentCalls", "1"), ("Mcp:QueuedCalls", "0"));
        // The factory's redirect handler reads a body to its end before sending it.
        using var client = app.CreateClient(new() { AllowAutoRedirect = false });

        // A call whose body is still arriving is a call that is running.
        using var body = new HeldContent(Call);
        var held = Post(client, "192.0.2.1", body);
        await body.Started.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Post(client, "192.0.2.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Post(client, "192.0.2.3"));

        foreach (var address in new[] { "/", "/mcp-server", "/health", "/mcp/server-card" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri(address, UriKind.Relative))).StatusCode);
        using var negotiate = await client.PostAsync(new Uri("/_blazor/negotiate?negotiateVersion=1", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);

        body.Release();
        Assert.Equal(HttpStatusCode.OK, await held.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task A_call_that_finds_no_place_waits_for_one()
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var app = App(root, ("Mcp:ConcurrentCalls", "1"), ("Mcp:QueuedCalls", "1"));
        using var client = app.CreateClient(new() { AllowAutoRedirect = false });

        using var body = new HeldContent(Call);
        var held = Post(client, "192.0.2.1", body);
        await body.Started.WaitAsync(TimeSpan.FromSeconds(30));
        var waiting = Post(client, "192.0.2.2");

        body.Release();
        Assert.Equal(HttpStatusCode.OK, await held.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Equal(HttpStatusCode.OK, await waiting.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task One_callers_open_calls_leave_room_for_the_others()
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var app = App(root, ("Mcp:CallerConcurrentCalls", "1"), ("Mcp:QueuedCalls", "0"));
        using var client = app.CreateClient(new() { AllowAutoRedirect = false });

        using var body = new HeldContent(Call);
        var held = Post(client, "192.0.2.1", body);
        await body.Started.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Post(client, "192.0.2.1"));
        Assert.Equal(HttpStatusCode.OK, await Post(client, "192.0.2.2"));

        body.Release();
        Assert.Equal(HttpStatusCode.OK, await held.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public async Task Each_caller_has_a_limit_of_its_own()
    {
        await using var root = new WebApplicationFactory<Program>();
        // One a minute comes back, so none does while the test runs: the budget refills all the time, not at each period's end.
        await using var app = App(root, ("Mcp:CallerTokenLimit", "2"), ("Mcp:CallerTokensPerMinute", "1"));
        using var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await Post(client, "192.0.2.1"));
        Assert.Equal(HttpStatusCode.OK, await Post(client, "192.0.2.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Post(client, "192.0.2.1"));
        Assert.Equal(HttpStatusCode.OK, await Post(client, "192.0.2.2"));
    }

    /// <summary>
    /// A JSON body that waits for <see cref="Release"/> with its last character. More blanks than the
    /// request's pipe holds go first, so <see cref="Started"/> is reached only once the endpoint, past
    /// both limits, is reading.
    /// </summary>
    private sealed class HeldContent : HttpContent
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly byte[] _json;

        public HeldContent(string json)
        {
            _json = Encoding.UTF8.GetBytes(new string(' ', 128 * 1024) + json);
            Headers.ContentType = new("application/json");
        }

        public Task Started => _started.Task;

        public void Release() => _release.TrySetResult();

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(_json.AsMemory(0, _json.Length - 1));
            await stream.FlushAsync();
            _started.TrySetResult();
            await _release.Task;
            await stream.WriteAsync(_json.AsMemory(_json.Length - 1));
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
