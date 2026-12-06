using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Glyph ink read as the pixels that differ between a picture and the same picture with the text made
/// transparent: what stands behind the text, and what colour it is, does not matter.
/// </summary>
public class InkDifferenceTests
{
    private const int S = Ink.Scale;
    private static readonly (int, int, int) Text = (15, 23, 42);
    private static readonly (int, int, int) Cyan = (89, 195, 255);

    // A 30 x 30 px picture: a 16 x 16 px chip of `chip` colour on a `ground` page, and a 6 x 8 px glyph
    // of the text colour whose rows are [top, top + 8) px, drawn only in the picture with text.
    private static Ink.Png Picture((int, int, int) ground, (int, int, int) chip, double glyphTop, bool glyph) =>
        Ink.Png.FromPixels(30 * S, 30 * S, (x, y) =>
        {
            double px = x / (double)S, py = y / (double)S;
            if (glyph && px >= 12 && px < 18 && py >= glyphTop && py < glyphTop + 8) return Text;
            return px >= 7 && px < 23 && py >= 7 && py < 23 ? chip : ground;
        });

    [Fact]
    public void A_ground_the_colour_of_the_text_hides_the_glyph_from_a_ground_threshold_and_not_from_the_difference()
    {
        // A glyph that is centred in the chip (rows 11..19), over a chip, on a ground of the text's own colour.
        var with = Picture(Text, Cyan, 11, true);
        var without = Picture(Text, Cyan, 11, false);

        // The ground is the majority colour of the measured box, the text's own colour: it reads as the
        // background, the glyph as nothing, and what is left is the chip's edge against it.
        var old = Ink.Paint(with, 0, 0, 3, 3, 24, 24);
        Assert.True(old is null || Math.Abs(old[0] - 11) > 0.5 || Math.Abs(old[1] - 19) > 0.5, $"The threshold read {(old is null ? "nothing" : string.Join("..", old))}: the glyph's own extent.");

        var diff = Ink.Paint(with, 0, 0, 3, 3, 24, 24, without: without);
        Assert.NotNull(diff);
        Assert.Equal(11, diff![0], 0.1);
        Assert.Equal(19, diff[1], 0.1);
        Assert.Equal(15, Ink.Centre(diff), 0.1);
    }

    [Fact]
    public void A_cut_out_that_is_the_same_in_both_pictures_is_not_ink()
    {
        // A ring cut out of the chip (the ground showing through) is in both pictures: it cancels out.
        Ink.Png Pic(bool glyph) => Ink.Png.FromPixels(30 * S, 30 * S, (x, y) =>
        {
            double px = x / (double)S, py = y / (double)S;
            if (glyph && px >= 12 && px < 18 && py >= 11 && py < 19) return Text;
            if (px >= 7 && px < 11 && py >= 7 && py < 23) return Text; // the cut-out: ground colour, same in both
            return px >= 7 && px < 23 && py >= 7 && py < 23 ? Cyan : Text;
        });
        var diff = Ink.Paint(Pic(true), 0, 0, 3, 3, 24, 24, without: Pic(false));
        Assert.NotNull(diff);
        Assert.Equal(15, Ink.Centre(diff!), 0.1);
        Assert.Null(Ink.Paint(Pic(false), 0, 0, 3, 3, 24, 24, without: Pic(false)));
    }
}
