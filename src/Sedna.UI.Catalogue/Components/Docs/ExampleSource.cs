using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Sedna.UI.Catalogue.Components.Docs;

/// <summary>
/// Reads an example's own source text out of the assembly.
/// </summary>
/// <remarks>
/// <para>
/// This is what makes a demo and the code block beside it the same bytes. The
/// <c>.razor</c> file under <c>Examples/</c> is compiled into a component
/// <i>and</i> embedded as a resource, so the page renders the component and prints
/// the file — there is no second copy of the markup to drift.
/// </para>
/// <para>
/// The manifest name is <c>$(RootNamespace)</c> plus the relative path with
/// separators replaced by dots, which is exactly how the Razor SDK derives the
/// component's namespace. <c>typeof(Examples.Badge.Semantic).FullName + ".razor"</c>
/// is therefore the resource name — but the two are computed by different code
/// paths from the same inputs, so a folder name that is not a valid C# identifier
/// desynchronises them. That failure is a blank code block, not a build error,
/// which is why <c>ExampleRenderTests</c> asserts no rendered block is empty.
/// </para>
/// </remarks>
internal static class ExampleSource
{
    private static readonly Assembly Assembly = typeof(ExampleSource).Assembly;

    // Read once: the assembly builds the whole list again each time it is asked.
    private static readonly string[] Resources =
        [.. Assembly.GetManifestResourceNames().Where(n => n.Contains(".Examples.", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);

    /// <summary>The source of a live example, keyed by its component type.</summary>
    public static string For(Type example)
    {
        ArgumentNullException.ThrowIfNull(example);
        return Read(example.FullName + ".razor");
    }

    /// <summary>
    /// The source of a code-only snippet, by its path under <c>Examples/</c> —
    /// for example <c>"Index/HostPage.html"</c>.
    /// </summary>
    /// <remarks>
    /// Matched by suffix rather than by a hard-coded namespace prefix, so the one
    /// place <c>RootNamespace</c> is written stays the csproj.
    /// </remarks>
    public static string For(string relative)
    {
        ArgumentNullException.ThrowIfNull(relative);

        var suffix = ".Examples." + relative.Replace('/', '.');
        var name = Array.Find(Resources, n => n.EndsWith(suffix, StringComparison.Ordinal));

        return name is null ? throw Missing(suffix) : Read(name);
    }

    /// <summary>Every embedded example source, keyed by manifest name.</summary>
    /// <remarks>Used by the MCP index and by the guard tests.</remarks>
    public static IReadOnlyList<string> Names => Resources;

    private static string Read(string resource) => Cache.GetOrAdd(resource, static name =>
    {
        using var stream = Assembly.GetManifestResourceStream(name) ?? throw Missing(name);
        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);

        // Normalised here as well as in .gitattributes: the printed snippet must
        // not differ by the machine that built it.
        return Print(reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd(), name);
    });

    /// <summary>
    /// The text a page prints and an agent is given: the file, with each part between
    /// <c>&lt;!-- cut: … --&gt;</c> and <c>&lt;!-- /cut --&gt;</c> shortened to a comment that says
    /// what stands there. For more of the same, such as the other rows of a year. In C# the same is
    /// written <c>// cut: …</c> and <c>// /cut</c>.
    /// </summary>
    internal static string Print(string source, string name)
    {
        var printed = CodeCut.Replace(Cut.Replace(source, "${indent}<!-- ${what} -->\n"), "${indent}// ${what}\n");
        return Marker.IsMatch(printed)
            ? throw new InvalidOperationException($"{name}: a cut begins with <!-- cut: what is left out --> and ends with <!-- /cut -->, or in C# with // cut: and // /cut, each on a line of its own.")
            : printed;
    }

    private static readonly Regex Cut = new(
        @"^(?<indent>[ ]*)<!-- cut: (?<what>[^\n]+?) -->\n(?:(?!^[ ]*<!-- cut:).*\n)*?[ ]*<!-- /cut -->(?:\n|\z)",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex CodeCut = new(
        @"^(?<indent>[ ]*)// cut: (?<what>[^\n]+)\n(?:(?!^[ ]*// cut:).*\n)*?[ ]*// /cut(?:\n|\z)",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex Marker = new(
        @"<!-- cut:|<!-- /cut -->|^[ ]*// /?cut\b(?::|$)", RegexOptions.Compiled | RegexOptions.Multiline);

    private static InvalidOperationException Missing(string name) =>
        new($"""
             No embedded example source matching "{name}".

             Either the EmbeddedResource glob in Sedna.UI.Catalogue.csproj does not cover the
             file, or a folder under Examples/ is not a valid C# identifier — MSBuild and the Razor
             SDK mangle those differently, so the manifest name and the component namespace stop
             agreeing.

             Embedded: {string.Join(", ", Assembly.GetManifestResourceNames())}
             """);
}
