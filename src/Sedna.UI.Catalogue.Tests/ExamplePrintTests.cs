using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Components.Docs;
using Sedna.UI.Catalogue.Mcp.Markup;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>The part of an example that is printed: short enough to read, and whole markup of its own.</summary>
public class ExamplePrintTests
{
    [Fact]
    public void A_cut_is_printed_as_its_comment_and_rendered_in_full()
    {
        const string source = "<ul>\n    <li>1</li>\n    <!-- cut: one row for each other order -->\n    <li>2</li>\n    <li>3</li>\n    <!-- /cut -->\n</ul>";

        Assert.Equal("<ul>\n    <li>1</li>\n    <!-- one row for each other order -->\n</ul>", ExampleSource.Print(source, "Test"));
        Assert.Equal("    a();\n    // the other calls\n    d();",
            ExampleSource.Print("    a();\n    // cut: the other calls\n    b();\n    c();\n    // /cut\n    d();", "Test"));
        Assert.Equal("<p>No cut</p>", ExampleSource.Print("<p>No cut</p>", "Test"));
    }

    [Theory]
    [InlineData("<!-- cut: a row -->\n<li>1</li>")]
    [InlineData("<li>1</li>\n<!-- /cut -->")]
    [InlineData("    // cut: the other calls\n    b();")]
    [InlineData("    b();\n    // /cut")]
    [InlineData("<!-- cut: a -->\n<!-- cut: b -->\n<li>1</li>\n<!-- /cut -->\n<!-- /cut -->")]
    public void A_cut_without_its_other_end_is_an_error(string source) =>
        Assert.Throws<InvalidOperationException>(() => ExampleSource.Print(source, "Test"));

    [Fact]
    public void What_is_left_of_a_cut_example_is_whole_markup()
    {
        // A cut that takes a start tag and leaves its end tag is copied as broken markup.
        var problems =
            from file in ExampleFiles.With(".razor")
            where file.Source.Contains("cut: ", StringComparison.Ordinal)
            from fault in MarkupReader.Read(Printed(file.Path, file.Source)).Faults
            select $"{file.Path}:{fault.Line}: {fault.Message}";

        ExampleFiles.AssertNone(problems, "The printed text has tags that do not match. A cut holds whole elements:");
    }

    internal static string Printed(string path, string source) =>
        ExampleSource.Print(Regex.Replace(source, "\r\n", "\n"), path);
}
