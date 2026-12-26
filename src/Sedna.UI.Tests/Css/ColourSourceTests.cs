using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// A component paints with a role, never with a palette step or a main colour: a role is what a theme, a
/// variant, a colour-vision setting and a contrast mode move, and a step or a main stays where it is.
/// </summary>
public class ColourSourceTests
{
    private static readonly Regex Palette = new(
        @"var\(\s*--(?:(?:slate|coral|orbit|sky|navy|green|amber|crimson|violet|cyan|orange|teal|indigo)-\d+|base|brand|accent|info|go|warn|danger|secret|indigo|lum|spare|ink|(?:lift|sink|vivid)-[a-z0-9]+)(?:-in)?\s*[,)]",
        RegexOptions.Compiled);

    /// <summary>A QR code's and a barcode's ink are colours of their own, read from a ramp so a code stays dark on every theme.</summary>
    private static readonly string[] Exceptions = ["62-qr.css", "62-barcode.css"];

    [Fact]
    public void No_component_part_reads_a_palette_step_or_a_main_colour()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            // 00 to 04 are the palette and the tokens: where a role is worked out from a step.
            if (name.Length < 2 || string.CompareOrdinal(name[..2], "05") < 0 || Exceptions.Contains(name)) continue;

            var css = Assets.StripComments(File.ReadAllText(file));
            foreach (Match m in Palette.Matches(css))
                offenders.Add($"{name}: {m.Value}");
        }

        Assert.True(offenders.Count == 0,
            "A component part reads the palette directly. Use a role (01-tokens.css), or add one:\n  " + string.Join("\n  ", offenders.Distinct()));
    }

    private static readonly Regex Solid = new(@"var\(\s*--(?:go|warn|danger|info)-solid\s*\)", RegexOptions.Compiled);
    private static readonly Regex Rule = new(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);
    private static readonly Regex Edge = new(@"(?:border|outline)[a-z-]*\s*:[^;]*var\(\s*--(?!(?:go|warn|danger|info)-solid)", RegexOptions.Compiled);

    /// <summary>
    /// A family's filled step carries a label and can be darker than a surface it sits on, so it is drawn only
    /// under its own ink, or with an edge of another colour round it. A dot, a bar, a ring or a series reads the
    /// family's mark role, which is held to 3:1 on the surfaces.
    /// </summary>
    [Fact]
    public void A_family_solid_is_drawn_only_under_its_ink_or_with_an_edge()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Assets.ProjectDir, "css-parts"), "*.css").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (string.CompareOrdinal(name[..2], "05") < 0 || name.StartsWith("69-tone", StringComparison.Ordinal) || name.StartsWith("71-", StringComparison.Ordinal)) continue;

            foreach (Match rule in Rule.Matches(Assets.StripComments(File.ReadAllText(file))))
            {
                var body = rule.Groups["body"].Value;
                if (!Solid.IsMatch(body) || body.Contains("on-solid", StringComparison.Ordinal) || Edge.IsMatch(body)) continue;
                offenders.Add($"{name}: {Assets.Squash(rule.Groups["selector"].Value)}");
            }
        }

        Assert.True(offenders.Count == 0,
            "A family solid is drawn as a mark. Use the family's mark role (--go-mark and the others):\n  " + string.Join("\n  ", offenders));
    }
}
