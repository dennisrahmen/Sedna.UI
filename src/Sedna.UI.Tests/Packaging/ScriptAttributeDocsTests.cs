using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Every <c>data-*</c> attribute the scripts read from the app's markup is documented — in a
/// catalogue page or example, or in <c>docs/</c> — so a hook an app can use is never one it can
/// only find by reading the script.
/// </summary>
/// <remarks>
/// An attribute the script writes itself is its own state, not a hook, and is left out. The
/// served bundles are read, which have no comments, so an example in a comment is not counted
/// as a use.
/// </remarks>
public class ScriptAttributeDocsTests
{
    /// <summary>
    /// Attributes in the code that are neither the app's hooks nor written by name: the graph
    /// engine's own canvas layers, and marks the script writes through a constant.
    /// </summary>
    private static readonly HashSet<string> NotHooks = new(StringComparer.Ordinal)
    {
        "data-id",              // cytoscape's own canvas layers
        "data-sedna-closing",   // 42-modal-exit.js, through HELD
        "data-sedna-inert",     // 21-dependent.js, through MARK
    };

    [Fact]
    public void Every_attribute_the_scripts_read_from_the_app_is_documented()
    {
        var code = string.Concat(new[] { "Sedna.UI.js", "Sedna.UI.graph.js", "Sedna.UI.editor.js", "Sedna.UI.chart.js", "Sedna.UI.signature.js", "Sedna.UI.qr.js" }
            .Select(f => File.ReadAllText(Path.Combine(Assets.WwwrootDir, "js", f))));

        // A name followed by a hyphen is a prefix the script builds names from, 'data-app-' + name.
        var used = Regex.Matches(code, @"data-[a-z]+(?:-[a-z]+)*(?![a-z-])").Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        var written = Regex.Matches(code, @"(?:setAttribute|removeAttribute|toggleAttribute)\(\s*['""](?<a>data-[a-z-]+)['""]")
            .Select(m => m.Groups["a"].Value).ToHashSet(StringComparer.Ordinal);
        var hooks = used.Except(written).Except(NotHooks).ToList();
        Assert.NotEmpty(hooks);

        var docs = string.Concat(
            new[] { Path.Combine(Assets.RepoRoot, "docs") }
                .SelectMany(d => Directory.EnumerateFiles(d, "*.md", SearchOption.AllDirectories))
                .Concat(Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "Examples"), "*", SearchOption.AllDirectories))
                .Concat(Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "Components", "Pages"), "*.razor"))
                .Select(File.ReadAllText));

        var missing = hooks.Where(a => !Regex.IsMatch(docs, Regex.Escape(a) + @"(?![a-z-])")).Order(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0,
            "The scripts read these attributes from the app's markup and no catalogue page, example or doc names them: "
            + string.Join(", ", missing));
    }
}

/// <summary>
/// The C# documentation names what the script takes: every settings key, and every event the
/// library registers.
/// </summary>
public class InteropDocsTests
{
    private static string Interop(string file) => File.ReadAllText(Path.Combine(Assets.ProjectDir, "Interop", file));

    [Fact]
    public void Every_settings_key_the_script_loads_is_documented_on_SaveSettingAsync()
    {
        var script = File.ReadAllText(Path.Combine(Assets.ProjectDir, "js-parts", "10-settings.js"));
        var load = script[script.IndexOf("load: function", StringComparison.Ordinal)..script.IndexOf("save: function", StringComparison.Ordinal)];
        var keys = Regex.Matches(load, @"^\s+(?<k>[a-z]+):\s", RegexOptions.Multiline).Select(m => m.Groups["k"].Value)
            .Where(k => k != "load").ToHashSet(StringComparer.Ordinal);
        Assert.Contains("theme", keys);

        var source = Interop("ISednaUi.cs");
        var end = source.IndexOf("Task SaveSettingAsync(", StringComparison.Ordinal);
        var doc = source[source.LastIndexOf("/// <summary>", end, StringComparison.Ordinal)..end];
        var key = Regex.Match(doc, @"<param name=""key"">(.*?)</param>", RegexOptions.Singleline).Value;
        var value = Regex.Match(doc, @"<param name=""value"">(.*?)</param>", RegexOptions.Singleline).Value;

        Assert.All(keys, k => Assert.Contains($"<c>{k}</c>", key, StringComparison.Ordinal));
        Assert.All(keys, k => Assert.Contains($"<c>{k}</c> takes", Regex.Replace(value, @"\s*///\s*", " "), StringComparison.Ordinal));
    }

    [Fact]
    public void Every_registered_event_is_named_in_the_EventHandlers_summary()
    {
        var source = Interop("EventHandlers.cs");
        var registered = Regex.Matches(source, @"\[EventHandler\(""(?<e>[a-z-]+)""").Select(m => m.Groups["e"].Value).ToList();
        Assert.NotEmpty(registered);

        // "-open" after "@onsedna-graph-select" is short for "@onsedna-graph-open".
        var named = new HashSet<string>(StringComparer.Ordinal);
        var family = "";
        foreach (Match m in Regex.Matches(source[..source.IndexOf("</summary>", StringComparison.Ordinal)], @"<c>(?:@(?<full>onsedna-[a-z-]+)|(?<short>-[a-z-]+))</c>"))
        {
            if (m.Groups["full"].Success)
            {
                named.Add(m.Groups["full"].Value);
                family = m.Groups["full"].Value[..m.Groups["full"].Value.LastIndexOf('-')];
            }
            else
            {
                named.Add(family + m.Groups["short"].Value);
            }
        }

        Assert.Equal(registered.Order(StringComparer.Ordinal), named.Order(StringComparer.Ordinal));
    }
}

/// <summary>
/// Every member the script puts on <c>sednaUi</c> has a row in the JavaScript table of
/// <c>docs/architecture.md</c>, which is where an app finds what it may call.
/// </summary>
public class ScriptMemberDocsTests
{
    [Fact]
    public void Every_public_script_member_has_a_row_in_the_architecture_table()
    {
        var parts = Directory.GetFiles(Path.Combine(Assets.ProjectDir, "js-parts"), "*.js");
        var members = parts
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"^\s*ui\.(?<m>[a-zA-Z]+)\s*=", RegexOptions.Multiline))
            .Select(m => m.Groups["m"].Value)
            .Where(m => m != "_")
            .ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(members);

        var doc = File.ReadAllText(Path.Combine(Assets.RepoRoot, "docs", "architecture.md"));
        var missing = members.Where(m => !Regex.IsMatch(doc, $@"^\|[^|\n]*`{m}[`(.]", RegexOptions.Multiline)).Order(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0,
            "These sednaUi members have no row in docs/architecture.md's JavaScript table: " + string.Join(", ", missing));
    }
}
