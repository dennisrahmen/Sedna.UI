namespace Sedna.UI.Tests.TestSupport;

/// <summary>The source files of the test projects, for the guards that read them.</summary>
internal static class TestSources
{
    public static readonly string[] Projects = ["Sedna.UI.Tests", "Sedna.UI.Catalogue.Tests"];

    public static IEnumerable<string> All() => Projects.SelectMany(In);

    /// <summary>One project's files, build output left out; none when the project is not there.</summary>
    public static IEnumerable<string> In(string project)
    {
        var dir = Path.Combine(Assets.RepoRoot, "src", project);
        return Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
                .Where(f => !Path.GetRelativePath(dir, f).Split(Path.DirectorySeparatorChar).Any(s => s is "bin" or "obj"))
            : [];
    }
}
