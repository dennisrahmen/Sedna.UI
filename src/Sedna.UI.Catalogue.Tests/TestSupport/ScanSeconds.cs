using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// About how many seconds the page scans spend on a route in CI, per engine, which is what
/// <see cref="Shard"/> evens out.
/// </summary>
/// <remarks>
/// Each job runs one engine, and a page can take several times as long in one as in the other. The
/// numbers are in <c>scan-seconds.json</c>, written from a run's log by
/// <c>build/test-results.py seconds --write</c>. A number that is out of date, or a route that is
/// gone, makes the shards less even and changes nothing about what is scanned.
/// </remarks>
internal static class ScanSeconds
{
    private static readonly IReadOnlyDictionary<string, Dictionary<string, int>> Table =
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(File.ReadAllText(
            Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue.Tests", "TestSupport", "scan-seconds.json")))!;

    /// <summary>The seconds of a route in an engine; a page not measured yet counts as the middle one.</summary>
    public static int Of(string route, string engine) =>
        Table[engine].TryGetValue(route, out var seconds)
            ? seconds
            : Table[engine].Values.Order().ElementAt(Table[engine].Count / 2);
}
