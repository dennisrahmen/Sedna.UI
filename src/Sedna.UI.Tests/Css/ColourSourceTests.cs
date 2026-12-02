using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A component paints with a role, never with a palette step or a main colour: a role is what a theme, a
/// variant, a colour-vision setting and a contrast mode move, and a step or a main stays where it is.
/// </summary>
public class ColourSourceTests
{
    private static readonly Regex Palette = new(
        @"var\(\s*--(?:(?:slate|coral|orbit|sky|navy|green|amber|crimson|violet|cyan|orange|teal|indigo)-\d+|base|brand|accent|info|go|warn|danger|secret|indigo|lum|ink|(?:lift|sink|vivid)-[a-z0-9]+)\s*\)",
        RegexOptions.Compiled);

    /// <summary>The QR code's ink is a colour of its own, read from a ramp so a code stays dark on every theme.</summary>
    private const string Exception = "62-qr.css";

    [Fact]
    public void No_component_part_reads_a_palette_step_or_a_main_colour()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            // 00 to 04 are the palette and the tokens: where a role is worked out from a step.
            if (name.Length < 2 || string.CompareOrdinal(name[..2], "05") < 0 || name == Exception) continue;

            var css = Assets.StripComments(File.ReadAllText(file));
            foreach (Match m in Palette.Matches(css))
                offenders.Add($"{name}: {m.Value}");
        }

        Assert.True(offenders.Count == 0,
            "A component part reads the palette directly. Use a role (01-tokens.css), or add one:\n  " + string.Join("\n  ", offenders.Distinct()));
    }
}
