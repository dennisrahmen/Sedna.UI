using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// A browser call inside a loop over routes, with a limit and the route in its message.
/// </summary>
/// <remarks>
/// A test that walks many pages is one test: when a page stalls, nothing finishes and the run is
/// silent until the hang timer fires, naming only the test. Each call here fails at the page that
/// stalled. <c>RouteLoopWaitTests</c> holds every such loop to it.
/// </remarks>
internal static class RouteWait
{
    public static Task<T> Of<T>(string route, Task<T> call, string what) =>
        Bounded.Within(call, Bounded.Stop, $"{route}: {what}");

    public static Task Of(string route, Task call, string what) =>
        Bounded.Within(call, Bounded.Stop, $"{route}: {what}");

    /// <summary>The markup a route is served as; a status that is not a success fails with the route named.</summary>
    public static async Task<string> Text(HttpClient client, string route)
    {
        var response = await Of(route, client.GetAsync(new Uri(route, UriKind.Relative)), "requesting the page");
        Assert.True(response.IsSuccessStatusCode, $"{route} returned {(int)response.StatusCode}.");
        return await Of(route, response.Content.ReadAsStringAsync(), "reading the page");
    }
}
