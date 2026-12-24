using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>What the examples teach about a table and the figures in it.</summary>
public class ExampleTableTests
{
    [Fact]
    public void Every_table_of_records_has_a_name()
    {
        var unnamed = from file in ExampleFiles.Markup()
                      from Match m in Regex.Matches(file.Source, @"<table class=""table[ ""][^>]*>(?<caption>\s*<caption)?")
                      where !m.Groups["caption"].Success && !m.Value.Contains("aria-label", StringComparison.Ordinal)
                      select $"{file.Path}: {ExampleFiles.Short(m.Value)}";
        ExampleFiles.AssertNone(unnamed, "A table needs an aria-label, an aria-labelledby or a caption: a screen reader lists tables by name.");
    }

    [Fact]
    public void Thousands_are_set_apart_by_a_comma()
    {
        // A phone number is grouped by spaces, and says so with its type or its country code.
        var spaced = from file in ExampleFiles.With(".razor")
                     from Match m in Regex.Matches(file.Source, @">(?<text>[^<>{}]*?(?<![\d+ ])\d{1,3} \d{3}(?![\d]| \d)[^<>{}]*)<")
                     where !m.Value.Contains('+', StringComparison.Ordinal)
                     select $"{file.Path}: {m.Groups["text"].Value.Trim()}";
        ExampleFiles.AssertNone(spaced, "The examples write 1,240 and not 1 240: one library, one way to group digits.");
    }
}
