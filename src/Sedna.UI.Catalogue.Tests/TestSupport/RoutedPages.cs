using System.Reflection;
using Microsoft.AspNetCore.Components;
using Sedna.UI.Catalogue.Navigation;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// Every route the app actually serves, read from the <c>[Route]</c> attributes
/// the Razor compiler emits.
/// </summary>
/// <remarks>
/// Reflection rather than a text scan. The static catalogue's navigation test
/// string-searched <c>catalogue.js</c> for <c>const CAT_PAGES</c> and regexed the
/// hrefs out; this asks the compiler instead, so a misspelled route is a build
/// error long before it is a test failure.
/// </remarks>
internal static class RoutedPages
{
    public static IReadOnlyList<string> All { get; } =
        typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t))
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>())
            .Select(a => a.Template)
            // The not-found and the error page are routed so the middleware can reach them,
            // and are no catalogue pages — NotFoundTests and ServerErrorTests cover them.
            .Where(t => t is not (CataloguePages.NotFoundRoute or CataloguePages.ErrorRoute))
            // Nor are the legal pages, which exist only where the deployment names its operator — LegalPagesTests.
            .Where(t => !SiteOperator.Routes.Contains(t))
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// The routes this run's scans walk: all of them, or the share <c>SEDNA_UI_SHARD</c> names.
    /// Only the tests tagged <see cref="ScanKind"/> read this; every other test keeps <see cref="All"/>.
    /// </summary>
    public static IReadOnlyList<string> Scanned => Shard.Current.Select(All);

    /// <summary>
    /// A theory row per scanned route. A shard that holds none yields one empty route, which a
    /// test returns on at once: a theory with no data fails in xunit, and an empty shard is not a
    /// failure — <c>ShardTests</c> proves nothing fell out of every shard.
    /// </summary>
    public static TheoryData<string> ScannedAsTheoryData()
    {
        Assert.NotEmpty(All);
        var data = new TheoryData<string>();
        foreach (var route in Scanned) data.Add(route);
        if (Scanned.Count == 0) data.Add("");
        return data;
    }
}
