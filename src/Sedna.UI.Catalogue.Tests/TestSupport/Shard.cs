using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// The trait that marks a scan of every catalogue page, on a class or on one test of it, which CI splits across jobs with
/// <c>SEDNA_UI_SHARD</c>.
/// </summary>
public static class ScanKind
{
    /// <summary>The trait's name.</summary>
    public const string Name = "Kind";

    /// <summary>The value for a test that walks every page.</summary>
    public const string Scan = "Scan";
}

/// <summary>
/// Which share of the catalogue's routes this run scans, chosen by <c>SEDNA_UI_SHARD=k/n</c>.
/// </summary>
/// <remarks>
/// <para>
/// The routes are dealt out by how long their scans take in this run's engine (<see cref="ScanSeconds"/>), the longest
/// first, each to the shard with the least so far: a run is as slow as its slowest shard, and a few
/// pages take many times what most do. The result depends on the list of routes and those seconds
/// alone, so every job of an engine works out the same shares.
/// </para>
/// <para>
/// Unset means every route. A malformed value, a <c>k</c> outside <c>1..n</c> or an <c>n</c>
/// below 1 throws, as an unknown <c>SEDNA_UI_BROWSER</c> does, so a typo cannot run nothing
/// and report green.
/// </para>
/// <para>
/// A shard that holds no route — only possible when <c>n</c> exceeds the number of routes — is
/// legal and runs nothing: <c>ShardTests</c> proves the shards of any <c>n</c> are disjoint and
/// together exactly the catalogue, so an empty one lost no page.
/// </para>
/// </remarks>
internal readonly record struct Shard(int K, int N)
{
    public const string EnvVar = "SEDNA_UI_SHARD";

    /// <summary>The whole catalogue: one shard of one.</summary>
    public static Shard Whole => new(1, 1);

    /// <summary>The shard this run was asked for.</summary>
    public static Shard Current => Parse(Environment.GetEnvironmentVariable(EnvVar));

    public static Shard Parse(string? value)
    {
        if (string.IsNullOrEmpty(value)) return Whole;
        var parts = value.Split('/');
        if (parts.Length != 2
            || !int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var k)
            || !int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            || n < 1 || k < 1 || k > n)
            throw new InvalidOperationException(
                $"{EnvVar}={value} names no shard. Use k/n with 1 <= k <= n, for example 1/4.");
        return new(k, n);
    }

    /// <summary>The routes of this shard, in the order they were given.</summary>
    public IReadOnlyList<string> Select(IEnumerable<string> routes) => Select(routes, BrowserEngine.Name);

    /// <summary>The routes of this shard as a run in <paramref name="engine"/> deals them.</summary>
    public IReadOnlyList<string> Select(IEnumerable<string> routes, string engine)
    {
        var all = routes.ToList();
        var seconds = new int[N];
        var mine = new HashSet<string>(StringComparer.Ordinal);
        foreach (var route in all.OrderByDescending(r => ScanSeconds.Of(r, engine)).ThenBy(r => r, StringComparer.Ordinal))
        {
            var least = Array.IndexOf(seconds, seconds.Min());
            seconds[least] += ScanSeconds.Of(route, engine);
            if (least == K - 1) mine.Add(route);
        }
        return all.Where(mine.Contains).ToList();
    }
}
