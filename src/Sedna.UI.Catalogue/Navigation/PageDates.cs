using System.Text.Json;

namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// The day each page last changed, by route, as <c>yyyy-MM-dd</c>: the sitemap's
/// <c>lastmod</c> and the structured data's <c>dateModified</c>.
/// </summary>
/// <remarks>
/// Written by <c>build/page-dates.sh</c> from git history — the last commit that touched the
/// page's <c>.razor</c> or one of its examples — and embedded when the file is there. Never
/// committed: the history dates it, as the tags date the class history. The image build
/// generates it; a build without it (a test run, a fresh clone) gives no dates rather than
/// wrong ones, because a search engine stops trusting a sitemap's dates once one is wrong.
/// </remarks>
internal static class PageDates
{
    public const string ResourceSuffix = "page-dates.json";

    private static readonly Lazy<IReadOnlyDictionary<string, string>> Loaded = new(Load);

    public static IReadOnlyDictionary<string, string> Embedded => Loaded.Value;

    public static IReadOnlyDictionary<string, string> Parse(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];

    private static IReadOnlyDictionary<string, string> Load()
    {
        var assembly = typeof(PageDates).Assembly;
        var name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(ResourceSuffix, StringComparison.Ordinal));
        if (name is null)
            return new Dictionary<string, string>();

        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }
}
