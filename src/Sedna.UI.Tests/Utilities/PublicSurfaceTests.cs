using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Utilities;

/// <summary>What holds for every public C# member: its documentation, and which calls can be cancelled.</summary>
public class PublicSurfaceTests
{
    private static readonly Type[] Services = [typeof(ISednaUi), typeof(ISednaSettings), typeof(ISednaOverlays), typeof(ISednaGraphs), typeof(ISednaEditors)];

    private static readonly Lazy<Dictionary<string, XElement>> Documentation = new(() =>
        XDocument.Load(Path.ChangeExtension(typeof(ISednaUi).Assembly.Location, ".xml"))
            .Descendants("member").ToDictionary(m => (string)m.Attribute("name")!, StringComparer.Ordinal));

    /// <summary>
    /// Every call that takes a <see cref="CancellationToken"/>, and what it waits for. A call that is given
    /// one, even the default, has no limit any more, so a short call takes none.
    /// </summary>
    private static readonly Dictionary<string, string> Waits = new(StringComparer.Ordinal)
    {
        ["ISednaUi.ShowModalAsync"] = "a person",
        ["ISednaUi.OpenMarkdownFileAsync"] = "a file",
        ["ISednaUi.RequestNotifyAsync"] = "a person",
        ["ISednaOverlays.ShowAsync"] = "a person",
        ["ISednaGraphs.SetDataAsync"] = "a layout",
        ["ISednaGraphs.FilterAsync"] = "a layout",
        ["ISednaGraphs.SearchAsync"] = "a layout",
        ["ISednaGraphs.FocusAsync"] = "a layout",
        ["ISednaGraphs.LayoutAsync"] = "a layout",
        ["ISednaGraphs.CollapseAsync"] = "a layout",
        ["ISednaGraphs.ExpandAsync"] = "a layout",
        ["ISednaGraphs.ReloadAsync"] = "records from the app",
        ["ISednaGraphs.ExportAsync"] = "a picture",
        ["ISednaGraphs.DownloadAsync"] = "a picture",
        ["ISednaEditors.OpenFileAsync"] = "a file",
    };

    [Fact]
    public void A_call_takes_a_token_exactly_when_it_waits_for_a_person_or_for_work_of_any_length()
    {
        var takes = Services.SelectMany(s => s.GetMethods())
            .Where(m => m.GetParameters().Any(p => p.ParameterType == typeof(CancellationToken)))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}").Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(Waits.Keys.Order(StringComparer.Ordinal), takes);
    }

    [Fact]
    public void Every_parameter_of_a_public_method_is_documented()
    {
        var missing = new List<string>();
        foreach (var type in typeof(ISednaUi).Assembly.GetExportedTypes())
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                // A record's own members, an override and a method the framework calls have no reader.
                if (method.IsSpecialName || method.GetBaseDefinition() != method || method.GetParameters().Length == 0
                    || method.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute))) continue;
                var id = Regex.Escape($"M:{type.FullName}.{method.Name}") + @"(``\d+)?\(";
                var written = Documentation.Value.Where(d => Regex.IsMatch(d.Key, "^" + id)).Select(d => d.Value).ToList();
                if (written.Any(w => w.Element("inheritdoc") is not null)) continue;
                if (written.Count == 0)
                {
                    missing.Add($"{type.Name}.{method.Name}: no documentation");
                    continue;
                }
                foreach (var parameter in method.GetParameters().Where(p => written.All(w => w.Elements("param").All(e => (string?)e.Attribute("name") != p.Name))))
                    missing.Add($"{type.Name}.{method.Name}: {parameter.Name}");
            }
        }
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing.Distinct()));
    }

    /// <summary>
    /// The markup in a code block is copied into a component, where a double quote inside a double-quoted
    /// attribute ends it and the page does not compile.
    /// </summary>
    [Fact]
    public void Markup_in_the_documentation_is_quoted_so_that_it_compiles()
    {
        var problems = new List<string>();
        // What the regular expression generator writes about a pattern is no markup.
        foreach (var (name, member) in Documentation.Value.Where(d => !d.Value.Value.Contains("Pattern:", StringComparison.Ordinal)))
        {
            foreach (var code in member.Descendants("code").Select(c => c.Value).Where(c => c.Contains('<', StringComparison.Ordinal)))
            {
                foreach (Match tag in Regex.Matches(code, @"<[a-zA-Z][\w-]*"))
                {
                    var at = tag.Index + tag.Length;
                    while (Regex.Match(code[at..], @"^\s+[@\w:-]+(?:=(?:""(?:@[\w.]*\((?>[^()]+|\((?<d>)|\)(?<-d>))*(?(d)(?!))\)|[^""])*""|'[^']*'|[^\s""'>]+))?") is { Success: true } attribute)
                        at += attribute.Length;
                    if (!Regex.IsMatch(code[at..], @"^\s*/?>"))
                        problems.Add($"{name}: {code[tag.Index..].Split('\n')[0].Trim()}");
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Every_id_the_library_writes_starts_with_sedna()
    {
        // An id is the page's: a plain one takes the place of an app's heading or field.
        var foreign = Directory.GetFiles(Path.Combine(Assets.ProjectDir, "StateArt"), "*.svg")
            .Concat(Directory.GetFiles(Path.Combine(Assets.ProjectDir, "Components"), "*.razor"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\sid=""([^""]*)""").Select(m => $"{Path.GetFileName(f)}: {m.Groups[1].Value}"))
            .Where(i => !i.Contains(": sedna-", StringComparison.Ordinal)).ToList();

        foreach (var file in Directory.GetDirectories(Assets.ProjectDir, "*-parts").SelectMany(d => Directory.GetFiles(d, "*.js")))
        {
            // An id made from the id of an element of the app's, `list.id + '-3'`, is that element's namesake.
            var script = Regex.Replace(File.ReadAllText(file), @"/\*.*?\*/|//[^\n]*", "", RegexOptions.Singleline);
            foreach (Match m in Regex.Matches(script, @"(?:\b\w+(?:\.\w+)*\.id\s*=\s*|setAttribute\('id',\s*)(['`])(?<id>[^'`]+)\1"))
                if (!m.Groups["id"].Value.StartsWith("sedna-", StringComparison.Ordinal) && !m.Groups["id"].Value.StartsWith("${", StringComparison.Ordinal))
                    foreign.Add($"{Path.GetFileName(file)}: {m.Groups["id"].Value}");
        }
        Assert.True(foreign.Count == 0, string.Join(Environment.NewLine, foreign));
    }
}
