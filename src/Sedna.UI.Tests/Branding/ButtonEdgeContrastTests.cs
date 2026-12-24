using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Branding;

/// <summary>
/// A filled primary button's boundary clears 3:1 against every surface it sits on, in every palette
/// and built-in theme — through its fill or through its edge.
/// </summary>
/// <remarks>
/// <c>--brand</c> is solved for white text on it, which is a different question from where the
/// button ends: in the dark variant it measured 2.93:1 against <c>--card-bg</c>, under the 3:1 WCAG
/// 1.4.11 asks of a control's boundary. The label was fine; the button's shape was not. So the
/// border is <c>--brand-edge</c>, the display strength, and this measures whichever of fill and edge
/// stands out more — a boundary is visible if either does.
/// </remarks>
public class ButtonEdgeContrastTests
{
    private const double Floor = 3.0;

    private static readonly string[] Grounds = ["--bg", "--card-bg", "--bg-elevated", "--surface-raised-2", "--surface-raised-3"];

    [Fact]
    public void A_solid_button_draws_its_border_in_its_tones_edge_role_in_every_state()
    {
        var css = Assets.StripComments(Assets.Css);
        var rule = Regex.Match(css, @"(?<![-\w])\.btn\.btn--solid\s*\{(?<body>[^{}]*)\}");
        Assert.True(rule.Success, ".btn.btn--solid is not declared.");
        Assert.Matches(@"border-color\s*:\s*var\(\s*--tone-solid-edge", rule.Groups["body"].Value);

        // Hover and active darken the fill, which moves it further from a dark card; the edge has
        // to stay where it is, so neither state may set a border colour of its own.
        foreach (var state in new[] { "hover", "active" })
        {
            var body = Regex.Match(css, $@"\.btn\.btn--solid:{state}\s*\{{(?<body>[^{{}}]*)\}}");
            Assert.True(body.Success, $".btn.btn--solid:{state} is not declared.");
            Assert.DoesNotContain("border-color", body.Groups["body"].Value, StringComparison.Ordinal);
        }

        Assert.Equal("--brand-edge", Tones.Carriers()["brand"]["solid-edge"]);
    }

    [Fact]
    public void Every_solid_buttons_boundary_clears_3_to_1()
    {
        // Tone, theme and palette are all named in each failure, so one test over the whole
        // matrix reports every miss at once; a result per cell added nothing a message does not say.
        var cells = (from tone in Tones.Families()["btn"]
                     from row in TintedTextContrastTests.ThemesAndPalettes()
                     select (tone, theme: (SednaTheme)row[0], palette: (string)row[1])).ToList();
        Assert.NotEmpty(cells);

        var problems = new List<string>();
        foreach (var (tone, theme, palette) in cells)
        {
            var tokens = Tokens.Resolved(palette, theme.Palette);
            var carrier = Tones.Carriers()[tone];
            var failures = new List<string>();

            foreach (var ground in Grounds)
            {
                var fill = Tokens.Contrast(tokens, carrier["solid"], ground);
                var edge = Tokens.Contrast(tokens, carrier["solid-edge"], ground);
                if (Math.Max(fill, edge) < Floor)
                    failures.Add($"on {ground}: fill {carrier["solid"]} {fill:0.00}:1, edge {carrier["solid-edge"]} {edge:0.00}:1");
            }

            if (failures.Count > 0)
                problems.Add($".btn--{tone}.btn--solid, \"{theme.Name}\", {palette}: the boundary is under {Floor}:1.\n  "
                    + string.Join("\n  ", failures));
        }

        Assert.True(problems.Count == 0,
            string.Join("\n", problems)
            + "\nGive the tone an edge token a step away from the fill, as --brand-edge does; never lighten the fill, which carries white text.");
    }
}
