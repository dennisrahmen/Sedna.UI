using System.Globalization;

namespace Sedna.UI.Catalogue.Theming;

/// <summary>WCAG contrast and OKLCH hue of a colour.</summary>
internal static class Colour
{
    public static double Contrast(string a, string b) =>
        Contrast(Rgba.FromHex(a) ?? throw new ArgumentException($"\"{a}\" is not a hex colour.", nameof(a)),
            Rgba.FromHex(b) ?? throw new ArgumentException($"\"{b}\" is not a hex colour.", nameof(b)));

    /// <summary>The WCAG 2.1 contrast ratio of two opaque colours, from 1 to 21.</summary>
    public static double Contrast(Rgba a, Rgba b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    public static double Luminance(string hex) => Luminance(Rgba.FromHex(hex)!.Value);

    public static double Luminance(Rgba colour)
    {
        var (r, g, b) = Linear(colour);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    /// <summary>The OKLCH hue in degrees, or null for a colour too grey to have one.</summary>
    public static double? Hue(string hex) => Hue(Rgba.FromHex(hex)!.Value);

    public static double? Hue(Rgba colour)
    {
        var (_, labA, labB) = Oklab(colour);
        if (Math.Sqrt(labA * labA + labB * labB) < 0.03) return null;
        var degrees = Math.Atan2(labB, labA) * (180 / Math.PI);
        return degrees < 0 ? degrees + 360 : degrees;
    }

    /// <summary>How far apart two colours look: the distance in OKLab, times 100.</summary>
    public static double Distance(Rgba a, Rgba b)
    {
        var (l1, a1, b1) = Oklab(a);
        var (l2, a2, b2) = Oklab(b);
        return 100 * Math.Sqrt((l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2));
    }

    private static (double L, double A, double B) Oklab(Rgba colour)
    {
        var (r, g, b) = Linear(colour);
        var l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        var m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        var s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    public static double HueDistance(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    private static (double R, double G, double B) Linear(Rgba colour)
    {
        static double Channel(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return (Channel(colour.R), Channel(colour.G), Channel(colour.B));
    }
}

/// <summary>
/// Reads a token's CSS value as a colour, following <c>var()</c> through the other tokens —
/// the forms the stylesheet's own tokens are written in: a hex, <c>rgb()</c>,
/// <c>transparent</c>, <c>var()</c> and <c>color-mix(in srgb, …)</c>.
/// </summary>
/// <remarks>
/// Anything else — a keyword the browser decides, <c>currentColor</c>, another colour space —
/// reads as no colour, and a check on it says it could not be measured rather than guess.
/// </remarks>
