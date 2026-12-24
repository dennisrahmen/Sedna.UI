namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// About how many seconds the page scans spend on a route in CI, both engines added, which is what
/// <see cref="Shard"/> evens out.
/// </summary>
/// <remarks>
/// Read from the test times in the logs of a run of <c>main.yml</c>. Only the pages well above the
/// rest are listed. A number that is out of date, or a route that is gone, makes the shards less even
/// and changes nothing about what is scanned.
/// </remarks>
internal static class ScanSeconds
{
    /// <summary>A page that is not listed: the average of those.</summary>
    private const int Usual = 65;

    private static readonly Dictionary<string, int> Long = new(StringComparer.Ordinal)
    {
        ["/graph-gallery"] = 370, ["/graph-exploring"] = 370, ["/chat"] = 360, ["/page-recipes"] = 330, ["/mochi"] = 320,
        ["/graph-layouts"] = 260, ["/graph"] = 260, ["/graph-plugins"] = 250, ["/graph-blazor"] = 240, ["/table"] = 240,
        ["/table-large"] = 220, ["/workflow"] = 220, ["/calendar"] = 220, ["/editor"] = 210, ["/card"] = 170, ["/modal"] = 160,
        ["/drag-drop"] = 160, ["/theme-builder"] = 160, ["/calendar-agenda"] = 160, ["/logs"] = 150, ["/table-editing"] = 150,
        ["/list"] = 140, ["/avatar"] = 140, ["/utility-scroll"] = 140, ["/structure"] = 140, ["/markdown"] = 140,
        ["/form-combo"] = 130, ["/form-select"] = 130, ["/chart"] = 130, ["/toolbar"] = 130, ["/files"] = 120, ["/topbar"] = 120,
        ["/bottombar"] = 120, ["/page-navigation"] = 120, ["/form-saving"] = 120, ["/bars"] = 120, ["/table-columns"] = 120,
        ["/form-check-list"] = 110, ["/form-text"] = 110, ["/workflow-run"] = 110, ["/button"] = 110, ["/grid"] = 110,
        ["/common-pages"] = 110, ["/form"] = 100, ["/media"] = 100, ["/spotlight"] = 100,
    };

    public static int Of(string route) => Long.GetValueOrDefault(route, Usual);
}
