using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The parameters of <c>CatExample</c> that shape the demo's frame. Each draws with a class of
/// <c>catalogue.css</c>, so a value without its class would change nothing and nobody would see why.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
public class ExampleFrameTests
{
    private static readonly string Component = File.ReadAllText(
        Path.Combine(CatalogueAssets.AppDir, "Components", "Docs", "CatExample.razor"));

    private static readonly string Css = Assets.StripComments(File.ReadAllText(CatalogueAssets.CatalogueCssPath));

    [Fact]
    public void Every_value_a_frame_parameter_accepts_has_its_class()
    {
        var names = Regex.Matches(Component, @"Named\(nameof\(\w+\), \w+, (?<values>[^)]+)\)")
            .SelectMany(m => Regex.Matches(m.Groups["values"].Value, "\"(?<v>[a-z]+)\""))
            .Select(m => $"ex-demo--{m.Groups["v"].Value}").ToList();
        var spaces = Regex.Matches(Regex.Match(Component, "rem is (?<v>[0-9 or]+)").Groups["v"].Value, "[0-9]+")
            .SelectMany(m => new[] { $"ex-demo--room-{m.Value}", $"ex-demo--room-above-{m.Value}" }).ToList();

        Assert.True(names.Count >= 8 && spaces.Count >= 12, "The scan no longer reads the values from CatExample.razor.");

        ExampleFiles.AssertNone(
            names.Concat(spaces).Append("ex-demo--static").Where(c => !Regex.IsMatch(Css, $@"\.{c}\b(?!-)")),
            "CatExample writes these classes and catalogue.css has no rule for them:");
    }

    [Fact]
    public void Every_page_gives_a_frame_parameter_a_value_it_accepts()
    {
        var pages = Directory.EnumerateFiles(CatalogueAssets.PagesDir, "*.razor");
        var problems =
            from page in pages
            from Match use in Regex.Matches(File.ReadAllText(page), "<CatExample\\b[^>]*>")
            from Match given in Regex.Matches(use.Value, "\\b(?<name>Width|Height|Room|RoomAbove)=\"(?<value>[^\"]*)\"")
            let name = given.Groups["name"].Value
            let css = name switch
            {
                "Room" => "ex-demo--room-",
                "RoomAbove" => "ex-demo--room-above-",
                _ => "ex-demo--",
            } + given.Groups["value"].Value
            where !Regex.IsMatch(Css, $@"\.{Regex.Escape(css)}\b(?!-)")
            select $"{Path.GetFileName(page)}: {given.Value}";

        ExampleFiles.AssertNone(problems, "A frame parameter has a value CatExample does not know. The page would not render:");
    }
}
