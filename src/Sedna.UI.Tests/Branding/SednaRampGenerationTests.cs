namespace Sedna.UI.Tests;

/// <summary>
/// <see cref="SednaRamp.FromMain"/>: every step has the relative luminance its table row gives it,
/// for every hue — which is what lets a role read a step by the contrast it has to clear — and a
/// main colour is used as it is wherever it already clears that.
/// </summary>
public class SednaRampGenerationTests
{
    /// <summary>One 8-bit rounding of a channel moves luminance by far less than this.</summary>
    private const double Rounding = 0.003;

    public static IEnumerable<object[]> Mains()
    {
        var random = new Random(20261202);
        for (var i = 0; i < 400; i++)
            yield return [$"#{random.Next(0x1000000):x6}"];
        foreach (var edge in new[] { "#000000", "#ffffff", "#ff0000", "#00ff00", "#0000ff", "#ffff00", "#00ffff", "#ff00ff", "#808080" })
            yield return [edge];
    }

    [Theory]
    [MemberData(nameof(Mains))]
    public void Every_step_holds_its_luminance_for_every_hue(string main)
    {
        var ramp = SednaRamp.FromMain(main);
        var own = Oklch.RelativeLuminance(main);

        foreach (var (step, floor) in SednaRamp.LightSteps)
            Assert.True(Oklch.RelativeLuminance(ramp[step]) >= Math.Min(floor, own) - Rounding,
                $"{main} step {step} = {ramp[step]} is darker than the table's {floor} and than the colour itself.");

        foreach (var (step, ceiling) in SednaRamp.DarkSteps)
            Assert.True(Oklch.RelativeLuminance(ramp[step]) <= Math.Max(ceiling, 0) + Rounding,
                $"{main} step {step} = {ramp[step]} is lighter than the table's {ceiling}.");
    }

    [Theory]
    [MemberData(nameof(Mains))]
    public void The_steps_run_from_light_to_dark(string main)
    {
        var ramp = SednaRamp.FromMain(main);
        var luminance = SednaRamp.StandardSteps.Select(s => Oklch.RelativeLuminance(ramp[s])).ToList();

        for (var i = 1; i < luminance.Count; i++)
            Assert.True(luminance[i] <= luminance[i - 1] + Rounding,
                $"{main}: step {SednaRamp.StandardSteps[i]} ({ramp[SednaRamp.StandardSteps[i]]}) is lighter than step {SednaRamp.StandardSteps[i - 1]} ({ramp[SednaRamp.StandardSteps[i - 1]]}).");
    }

    [Theory]
    [MemberData(nameof(Mains))]
    public void White_reads_on_the_filled_step_at_AA_for_every_hue(string main)
    {
        var ramp = SednaRamp.FromMain(main);

        Assert.True(Oklch.Contrast("#ffffff", ramp[600]) >= 4.5,
            $"{main} step 600 = {ramp[600]} carries white at {Oklch.Contrast("#ffffff", ramp[600]):0.00}:1.");
    }

    [Theory]
    [InlineData("#ff6b4a", 500)] // Sedna Red, docs/BRANDING.md §1.4
    [InlineData("#59c3ff", 400)] // Orbit Blue, §1.4
    [InlineData("#59c3ff", 500)]
    public void A_main_colour_that_already_clears_a_lifted_step_is_that_step(string main, int step)
    {
        Assert.Equal(main, SednaRamp.FromMain(main)[step]);
    }

    [Fact]
    public void A_main_colour_already_darker_than_a_darkened_step_is_that_step()
    {
        Assert.Equal("#102040", SednaRamp.FromMain("#102040")[600]);
    }

    [Fact]
    public void Sednas_filled_brand_step_stays_close_to_the_hand_solved_one()
    {
        // Sedna's own coral-600 was solved by hand before the ramps were worked out from the
        // main colour; the worked-out one is allowed to differ, and by how little is the claim.
        var (l, c, h) = Oklch.FromHex(SednaRamp.FromMain("#ff6b4a")[600]);
        var (l0, c0, h0) = Oklch.FromHex("#d73f1a");

        Assert.InRange(Math.Abs(l - l0), 0, 0.03);
        Assert.InRange(Math.Abs(c - c0), 0, 0.03);
        Assert.InRange(Math.Abs(h - h0), 0, 4);
    }
}
