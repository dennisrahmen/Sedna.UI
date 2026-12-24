namespace Sedna.UI.Tests.Branding;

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

    /// <summary>
    /// Saturated colours round the whole wheel, and colours a brand book is likely to hold: the ones
    /// whose smallest channel is near zero, where a careless darkening empties it and turns the hue.
    /// </summary>
    public static IEnumerable<object[]> SaturatedMains()
    {
        foreach (var brand in new[]
                 {
                     "#ec2427", "#e30613", "#d0021b", "#ff8800", "#f59e0b", "#ff9500", "#ffcc00", "#22c55e", "#00a651",
                     "#009fe3", "#0057ff", "#2f6fed", "#7a00ff", "#e6007e", "#ff6b4a", "#59c3ff",
                 })
            yield return [brand];
        for (var hue = 0; hue < 360; hue += 10)
            foreach (var (saturation, value) in new[] { (1.0, 1.0), (0.9, 0.95), (0.8, 0.9), (0.7, 1.0) })
                yield return [FromHsv(hue, saturation, value)];
    }

    /// <summary>
    /// The step white reads on, and every step below it, is the main colour darkened, not another
    /// colour. The bound is what the push is allowed: Sedna Red, the least saturated colour that takes the
    /// whole of it, moves by just under four degrees.
    /// </summary>
    [Theory]
    [MemberData(nameof(SaturatedMains))]
    public void A_darkened_step_carries_white_and_keeps_the_hue(string main)
    {
        var colour = Oklch.LinearOf(main);
        var hue = Oklch.FromHex(main).H;

        foreach (var (step, ceiling) in SednaRamp.DarkSteps)
        {
            var (r, g, b) = SednaRamp.Darken(colour, ceiling);
            var shift = HueShift(hue, Oklch.FromLinear(r, g, b).H);
            var hex = SednaRamp.FromMain(main)[step];

            Assert.True(Oklch.Contrast("#ffffff", hex) >= 4.5, $"{main} step {step} = {hex} carries white at {Oklch.Contrast("#ffffff", hex):0.00}:1.");
            Assert.True(shift <= 4.3, $"{main} step {step} = {hex} is {shift:0.0} degrees off the main colour's hue.");
        }
    }

    /// <summary>A red just short of carrying white: its fill is a slightly darker red of the same hue, with its green and blue still in it.</summary>
    [Theory]
    [InlineData("#ec2427")]
    [InlineData("#e30613")]
    [InlineData("#ff8800")]
    [InlineData("#22c55e")]
    [InlineData("#f59e0b")]
    [InlineData("#e6007e")]
    public void A_saturated_colour_is_only_darkened(string main)
    {
        var (r, g, b) = Oklch.LinearOf(main);

        foreach (var (step, ceiling) in SednaRamp.DarkSteps)
        {
            var dark = SednaRamp.Darken((r, g, b), ceiling);
            var shift = HueShift(Oklch.FromHex(main).H, Oklch.FromLinear(dark.R, dark.G, dark.B).H);

            Assert.True(shift <= 0.5, $"{main} step {step} = {SednaRamp.FromMain(main)[step]} is {shift:0.0} degrees off the main colour's hue.");
            foreach (var (from, to) in new[] { (r, dark.R), (g, dark.G), (b, dark.B) })
                Assert.True(from <= 0 || to > 0, $"{main} step {step} = {SednaRamp.FromMain(main)[step]} lost a channel the main colour has.");
        }
    }

    /// <summary>
    /// A lightened step is the main colour mixed with white, and no channel is clipped on the way: the
    /// differences between the channels keep their proportions, which is the hue in linear light.
    /// </summary>
    [Theory]
    [MemberData(nameof(SaturatedMains))]
    public void A_lightened_step_is_the_main_colour_mixed_with_white(string main)
    {
        var (r, g, b) = Oklch.LinearOf(main);

        foreach (var (step, floor) in SednaRamp.LightSteps)
        {
            var light = SednaRamp.Lift((r, g, b), floor);

            Assert.All(new[] { light.R, light.G, light.B }, c => Assert.InRange(c, 0, 1 + 1e-9));
            Assert.True(Math.Abs((light.R - light.G) * (g - b) - (light.G - light.B) * (r - g)) < 1e-9,
                $"{main} step {step} = {SednaRamp.FromMain(main)[step]} is not the main colour mixed with white.");
        }
    }

    private static double HueShift(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    private static string FromHsv(double hue, double saturation, double value)
    {
        double Channel(double n)
        {
            var k = (n + hue / 60) % 6;
            return value - value * saturation * Math.Max(0, Math.Min(k, Math.Min(4 - k, 1)));
        }

        return string.Concat("#", Byte(Channel(5)), Byte(Channel(3)), Byte(Channel(1)));
        static string Byte(double c) => ((int)Math.Round(c * 255)).ToString("x2", System.Globalization.CultureInfo.InvariantCulture);
    }
}
