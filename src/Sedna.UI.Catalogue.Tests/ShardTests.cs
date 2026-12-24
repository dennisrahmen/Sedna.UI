using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The shards of the page scans together are exactly the catalogue. No browser: this is what
/// stops a route from silently falling out of every CI job.
/// </summary>
public class ShardTests
{
    public static TheoryData<int, string> Counts()
    {
        var data = new TheoryData<int, string>();
        foreach (var engine in BrowserEngine.All)
            foreach (var n in new[] { 1, 2, 3, 4, 5, 7, 8, 16, 500 })
                data.Add(n, engine);
        return data;
    }

    [Theory]
    [MemberData(nameof(Counts))]
    public void The_shards_are_disjoint_and_together_every_routed_page(int n, string engine)
    {
        var all = RoutedPages.All;
        Assert.NotEmpty(all);

        var shards = Enumerable.Range(1, n).Select(k => new Shard(k, n).Select(all, engine)).ToList();

        Assert.Equal(all.Count, shards.Sum(s => s.Count));
        Assert.Equal(all.Count, shards.SelectMany(s => s).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all, shards.SelectMany(s => s).OrderBy(r => r, StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void The_shares_do_not_depend_on_the_order_the_routes_come_in()
    {
        var all = RoutedPages.All;
        for (var k = 1; k <= 12; k++)
            Assert.Equal(new Shard(k, 12).Select(all), new Shard(k, 12).Select(all.Reverse()).Reverse());
    }

    [Theory]
    [InlineData(4, "chromium")]
    [InlineData(12, "chromium")]
    [InlineData(4, "webkit")]
    [InlineData(10, "webkit")]
    public void No_shard_takes_much_longer_than_the_average(int n, string engine)
    {
        var seconds = Enumerable.Range(1, n)
            .Select(k => new Shard(k, n).Select(RoutedPages.All, engine).Sum(r => ScanSeconds.Of(r, engine))).ToList();
        Assert.InRange(seconds.Max(), 0, seconds.Average() * 1.15);
    }

    [Theory]
    [InlineData(null, 1, 1)]
    [InlineData("", 1, 1)]
    [InlineData("1/1", 1, 1)]
    [InlineData("1/4", 1, 4)]
    [InlineData("4/4", 4, 4)]
    public void A_shard_is_read_from_k_over_n(string? value, int k, int n) =>
        Assert.Equal(new Shard(k, n), Shard.Parse(value));

    [Theory]
    [InlineData("0/4")]
    [InlineData("5/4")]
    [InlineData("1/0")]
    [InlineData("-1/4")]
    [InlineData("1/-4")]
    [InlineData("1")]
    [InlineData("1/")]
    [InlineData("/4")]
    [InlineData("a/b")]
    [InlineData("1/2/3")]
    [InlineData(" 1/4")]
    [InlineData("1.5/4")]
    public void A_value_that_names_no_shard_throws_so_a_typo_cannot_run_nothing(string value) =>
        Assert.Throws<InvalidOperationException>(() => Shard.Parse(value));

    [Fact]
    public void A_shard_with_no_route_is_legal_and_runs_nothing()
    {
        // 500 shards over fewer routes: most are empty, and the union test above shows nothing was lost.
        var empty = Enumerable.Range(1, 500).First(k => new Shard(k, 500).Select(RoutedPages.All).Count == 0);
        Assert.Empty(new Shard(empty, 500).Select(RoutedPages.All));
    }
}
