using System.Text.Json;
using Sedna.UI.Catalogue.Guide;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests.TestSupport;

/// <summary>
/// <c>docs/design-guide/</c> as it is on disk — what the guide tests hold to their rules, and
/// what the app embeds.
/// </summary>
internal static class GuideFiles
{
    public static string Dir { get; } = Path.Combine(Assets.RepoRoot, "docs", "design-guide");

    public static string PrinciplesPath => Path.Combine(Dir, "principles.md");

    public static string Principles => Normalise(File.ReadAllText(PrinciplesPath));

    /// <summary>Each components file, as (file name, text).</summary>
    public static IReadOnlyList<(string FileName, string Json)> Components { get; } = Files("components");

    /// <summary>Each goals file, as (file name, text).</summary>
    public static IReadOnlyList<(string FileName, string Json)> GoalFiles { get; } = Files("goals");

    /// <summary>The guide built from the files on disk, by the app's own parser.</summary>
    public static DesignGuide Guide => DesignGuide.From(Principles, Components, GoalFiles);

    /// <summary>
    /// The pages that document no component, and why. They have no entry, and no goal
    /// answers with one. Every other registered page has exactly one entry.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Exempt { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["/"] = "The landing page shows the library; it documents no component.",
        ["/getting-started"] = "Installing the package and wiring the host page.",
        ["/design-guide"] = "The guide itself.",
        ["/principles"] = "The guide's principles, which apply to every page.",
        ["/concepts"] = "The rules an app writes its CSS against, which principles.md links to.",
        ["/compared"] = "How the library compares with component libraries; it documents no component.",
        ["/tokens"] = "The token reference, read from the stylesheet.",
        ["/branding"] = "The mark, the palette and the theming decisions.",
        ["/theme-builder"] = "A tool for writing a brand.css, not a part of a page.",
        ["/mcp-server"] = "This site's MCP server.",
        ["/script"] = "The script's and the C# API reference.",
        ["/changes"] = "What each release changed.",

        ["/tooling"] = "The app's build tooling.",
    };

    /// <summary>The group a registered route belongs to, or null.</summary>
    public static string? GroupOf(string route) =>
        CataloguePages.All.FirstOrDefault(p => p.Route == route)?.Group;

    private static List<(string, string)> Files(string kind)
    {
        var dir = Path.Combine(Dir, kind);
        return Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal)
                .Select(p => (Path.GetFileName(p), Normalise(File.ReadAllText(p)))).ToList()
            : [];
    }

    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
