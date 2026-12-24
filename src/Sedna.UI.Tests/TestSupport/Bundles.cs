namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// The generated files and the directories of parts they are made from, found on disk: a new
/// <c>*-parts/</c> directory is held to every rule about them without being listed anywhere.
/// </summary>
internal static class Bundles
{
    /// <summary>One directory of parts and the file it becomes, <c>Sedna.UI.graph.js</c> for <c>graph-parts/</c>.</summary>
    public sealed record Bundle(string Parts, string Name, string Pattern, string Generator)
    {
        /// <summary>The commented copy.</summary>
        public string Readable => Assets.Readable(Name);

        /// <summary>The copy a page loads.</summary>
        public string Served => Path.Combine(Assets.WwwrootDir, Pattern[2..], Name);
    }

    public static IReadOnlyList<Bundle> All { get; } = Directory.GetDirectories(Assets.ProjectDir, "*-parts")
        .Select(d => Path.GetFileName(d))
        .Order(StringComparer.Ordinal)
        .Select(parts => parts switch
        {
            "css-parts" => new Bundle(parts, "Sedna.UI.css", "*.css", "build/bundle-css.sh"),
            "js-parts" => new Bundle(parts, "Sedna.UI.js", "*.js", "build/bundle-js.sh"),
            _ => new Bundle(parts, $"Sedna.UI.{parts[..^"-parts".Length]}.js", "*.js", "build/bundle-js.sh"),
        })
        .ToList();

    public static IReadOnlyList<Bundle> Scripts { get; } = All.Where(b => b.Pattern == "*.js").ToList();

    public static Bundle Of(string parts) => All.Single(b => b.Parts == parts);

    /// <summary>Every parts directory, for a theory.</summary>
    public static TheoryData<string> Directories => new(All.Select(b => b.Parts));
}
