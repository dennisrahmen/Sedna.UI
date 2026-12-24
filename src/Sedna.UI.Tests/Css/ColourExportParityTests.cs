using System.Text.Json;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// The DTCG export works the stylesheet's relative-colour formulas out in Python, so a design tool gets a
/// colour value and not a formula it cannot read; the C# solver and the interpreter the catalogue and the tests
/// use work them out too. The three agree.
/// </summary>
public class ColourExportParityTests
{
    private static IEnumerable<(string Name, JsonElement Token)> Tokens(JsonElement group)
    {
        foreach (var property in group.EnumerateObject())
        {
            if (property.Name.StartsWith('$') || property.Value.ValueKind != JsonValueKind.Object) continue;
            if (property.Value.TryGetProperty("$value", out _)) yield return (property.Name, property.Value);
            else foreach (var inner in Tokens(property.Value)) yield return inner;
        }
    }

    [Fact]
    public void The_export_holds_every_ramp_step_as_the_colour_the_solver_works_out()
    {
        var path = Path.Combine(Assets.ProjectDir, "wwwroot", "tokens", "Sedna.UI.tokens.dtcg.json");
        using var export = JsonDocument.Parse(File.ReadAllText(path));
        var exported = Tokens(export.RootElement).ToDictionary(t => t.Name, t => t.Token, StringComparer.Ordinal);
        var mismatches = new List<string>();

        foreach (var (family, ramp) in SednaTheme.Sedna.Palette.Ramps())
            foreach (var step in ramp.Steps)
            {
                var name = $"{family}-{step}";
                if (!exported.TryGetValue(name, out var token) || token.GetProperty("$type").GetString() != "color")
                {
                    mismatches.Add($"{name}: not a colour in the export");
                    continue;
                }
                var hex = token.GetProperty("$value").GetProperty("hex").GetString()!;
                var a = Channels(hex);
                var b = Channels(ramp[step]);
                if (a.Zip(b).Any(p => Math.Abs(p.First - p.Second) > 1))
                    mismatches.Add($"{name}: export {hex}, solver {ramp[step]}");
            }

        Assert.True(mismatches.Count == 0, string.Join("\n", mismatches.Take(20)));
        Assert.True(exported["on-solid"].GetProperty("$type").GetString() == "color", "--on-solid is not a colour in the export.");
    }

    private static int[] Channels(string hex) =>
        [Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16)];
}
