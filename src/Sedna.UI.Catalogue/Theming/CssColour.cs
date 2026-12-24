using System.Globalization;
using System.Text;

namespace Sedna.UI.Catalogue.Theming;

/// <summary>A colour as sRGB-encoded channels from 0 to 1, with its alpha.</summary>
internal readonly record struct Rgba(double R, double G, double B, double A = 1)
{
    /// <summary>Whether nothing shows through it.</summary>
    public bool Opaque => A >= 0.999;

    /// <summary>The <c>#rrggbb</c> of its colour, alpha ignored.</summary>
    public string Hex => "#" + Byte(R) + Byte(G) + Byte(B);

    /// <summary>What it looks like painted over <paramref name="under"/>, as the browser composites it.</summary>
    public Rgba Over(Rgba under)
    {
        if (Opaque) return this with { A = 1 };
        var below = under.Opaque ? under : under with { A = 1 };
        return new Rgba(
            R * A + below.R * (1 - A),
            G * A + below.G * (1 - A),
            B * A + below.B * (1 - A));
    }

    /// <summary>A <c>#rgb</c>, <c>#rgba</c>, <c>#rrggbb</c> or <c>#rrggbbaa</c> colour.</summary>
    public static Rgba? FromHex(string hex)
    {
        var text = hex.Trim().TrimStart('#');
        if (text.Length is 3 or 4) text = string.Concat(text.Select(c => new string(c, 2)));
        if (text.Length is not (6 or 8) || !text.All(Uri.IsHexDigit)) return null;
        return new Rgba(Channel(0), Channel(2), Channel(4), text.Length == 8 ? Channel(6) : 1);

        double Channel(int at) =>
            int.Parse(text.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
    }

    // A channel that went through linear light and back can fall a hair under the byte it started
    // as, so the rounding is taken from a hair above.
    private static string Byte(double channel) =>
        ((int)Math.Round(Math.Clamp(channel, 0, 1) * 255 + 1e-7, MidpointRounding.AwayFromZero))
        .ToString("x2", CultureInfo.InvariantCulture);
}

/// <summary>
/// Evaluates the colour values the stylesheet's tokens hold, as the browser does: a hex colour,
/// <c>rgb()</c>, <c>color-mix(in srgb …)</c>, <c>color()</c> and <c>oklch()</c> with a relative
/// origin and channel arithmetic, and <c>var()</c> as the text substitution it is.
/// </summary>
/// <remarks>
/// A relative colour keeps its channels in linear light and out of gamut until it is painted, so a
/// colour is clamped to sRGB once, at the end, the way a browser paints it.
/// </remarks>
internal static class CssColour
{
    /// <summary>
    /// The characters one value may read while its <c>var()</c>s are substituted. The library's
    /// largest formula reads under a tenth of it.
    /// </summary>
    internal const int ExpansionBudget = 32 * 1024;

    /// <summary>How deep functions, and the arithmetic inside them, may nest.</summary>
    internal const int MaxDepth = 64;

    /// <summary>Every token that resolves to a colour, by name.</summary>
    public static Dictionary<string, Rgba> ResolveAll(IReadOnlyDictionary<string, string> raw)
    {
        var resolved = new Dictionary<string, Rgba>(StringComparer.Ordinal);
        foreach (var name in raw.Keys)
            if (Resolve("var(" + name + ")", raw) is { } colour)
                resolved[name] = colour;
        return resolved;
    }

    /// <summary>The colour of a value, with <c>var()</c> read from <paramref name="tokens"/>.</summary>
    public static Rgba? Resolve(string value, IReadOnlyDictionary<string, string> tokens)
    {
        try
        {
            var budget = ExpansionBudget;
            var text = Expand(value, tokens, 0, ref budget);
            return text is null ? null : Parse(text, 0) is { } lin ? lin.ToRgba() : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // ── var() ──────────────────────────────────────────────────────────────────────────────────

    // A custom property is a token stream, substituted where it is used: a helper token holds the
    // text of a formula, and only the colour it lands in gives r, g and b a meaning.
    private static string? Expand(string text, IReadOnlyDictionary<string, string> tokens, int depth, ref int budget)
    {
        // Charged per call as well as per character, so an empty substitution is not free.
        budget -= text.Length + 16;
        if (depth > 24 || budget < 0) return null;
        var result = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            // The opening parenthesis is an escape: build/api-inventory.sh reads source text and trips on it written out.
            var at = text.IndexOf("var\u0028", i, StringComparison.Ordinal);
            if (at < 0) { result.Append(text, i, text.Length - i); break; }
            result.Append(text, i, at - i);

            var close = Close(text, at + 3);
            var inner = text[(at + 4)..close];
            var comma = TopLevelComma(inner);
            var name = (comma < 0 ? inner : inner[..comma]).Trim();
            var fallback = comma < 0 ? null : inner[(comma + 1)..];

            string? substituted = tokens.TryGetValue(name, out var value) ? value : fallback;
            if (substituted is null) return null;
            var expanded = Expand(substituted.Trim(), tokens, depth + 1, ref budget);
            if (expanded is null) return null;
            result.Append(expanded);
            i = close + 1;
        }
        return result.ToString();
    }

    private static int Close(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')' && --depth == 0) return i;
        }
        throw new FormatException("Unbalanced parentheses.");
    }

    private static int TopLevelComma(string text)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')') depth--;
            else if (text[i] == ',' && depth == 0) return i;
        }
        return -1;
    }

    private static List<string> Words(string text)
    {
        var words = new List<string>();
        var depth = 0;
        var start = -1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '(') depth++;
            else if (c == ')') depth--;
            if (char.IsWhiteSpace(c) && depth == 0)
            {
                if (start >= 0) { words.Add(text[start..i]); start = -1; }
            }
            else if (c == '/' && depth == 0)
            {
                if (start >= 0) { words.Add(text[start..i]); start = -1; }
                words.Add("/");
            }
            else if (start < 0) start = i;
        }
        if (start >= 0) words.Add(text[start..]);
        return words;
    }

    private static List<string> Commas(string text)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')') depth--;
            else if (text[i] == ',' && depth == 0) { parts.Add(text[start..i]); start = i + 1; }
        }
        parts.Add(text[start..]);
        return parts;
    }

    // ── colours ────────────────────────────────────────────────────────────────────────────────

    // Linear-light sRGB, not clamped, with alpha.
    private readonly record struct Lin(double R, double G, double B, double A)
    {
        public static Lin FromEncoded(Rgba c) =>
            new(Srgb.Decode(c.R), Srgb.Decode(c.G), Srgb.Decode(c.B), c.A);

        public Rgba ToRgba() => new(Srgb.Encode(R), Srgb.Encode(G), Srgb.Encode(B), Math.Clamp(A, 0, 1));
    }

    private static Lin? Parse(string value, int depth)
    {
        if (depth > MaxDepth) return null;
        var text = value.Trim();
        if (text.Length == 0) return null;
        if (text[0] == '#') return Rgba.FromHex(text) is { } hex ? Lin.FromEncoded(hex) : null;

        switch (text.ToLowerInvariant())
        {
            case "transparent": return new Lin(0, 0, 0, 0);
            case "white": return new Lin(1, 1, 1, 1);
            case "black": return new Lin(0, 0, 0, 1);
        }

        var open = text.IndexOf('(', StringComparison.Ordinal);
        if (open <= 0 || text[^1] != ')') return null;
        var function = text[..open].Trim().ToLowerInvariant();
        var inner = text[(open + 1)..^1];

        return function switch
        {
            "rgb" or "rgba" => Rgb(inner),
            "color-mix" => Mix(Commas(inner), depth + 1),
            "color" => Color(Words(inner), depth + 1),
            "oklch" => OklchFunction(Words(inner), depth + 1),
            _ => null,
        };
    }

    private static Lin? Rgb(string inner)
    {
        var parts = inner.Replace("/", " ", StringComparison.Ordinal)
            .Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is not (3 or 4)) return null;

        var channels = new double[4];
        channels[3] = 1;
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            var isPercent = part.EndsWith('%');
            if (!double.TryParse(isPercent ? part[..^1] : part, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                return null;
            channels[i] = isPercent ? number / 100 : i == 3 ? number : number / 255;
        }

        return Lin.FromEncoded(new Rgba(channels[0], channels[1], channels[2], Math.Clamp(channels[3], 0, 1)));
    }

    // The CSS Color 5 rules for in srgb: a missing percentage is what the other leaves, the two are
    // normalised, and what falls short of 100% comes off the alpha. Interpolated in the encoded
    // channels, premultiplied by alpha.
    private static Lin? Mix(List<string> parts, int depth)
    {
        if (parts.Count != 3 || parts[0].Trim() != "in srgb") return null;
        var (first, pa) = Component(parts[1]);
        var (second, pb) = Component(parts[2]);
        if (first is not { } a || second is not { } b) return null;

        double p1, p2;
        if (pa is null && pb is null) (p1, p2) = (0.5, 0.5);
        else if (pa is null) (p2, p1) = (pb!.Value, 1 - pb.Value);
        else if (pb is null) (p1, p2) = (pa.Value, 1 - pa.Value);
        else (p1, p2) = (pa.Value, pb.Value);
        var sum = p1 + p2;
        if (sum <= 0) return null;
        var scale = Math.Min(sum, 1);
        (p1, p2) = (p1 / sum, p2 / sum);

        var one = a.ToRgba();
        var two = b.ToRgba();
        var alpha = one.A * p1 + two.A * p2;
        if (alpha <= 0) return new Lin(0, 0, 0, 0);
        return Lin.FromEncoded(new Rgba(
            (one.R * one.A * p1 + two.R * two.A * p2) / alpha,
            (one.G * one.A * p1 + two.G * two.A * p2) / alpha,
            (one.B * one.A * p1 + two.B * two.A * p2) / alpha,
            alpha * scale));

        (Lin? Colour, double? Share) Component(string part)
        {
            var words = part.Trim();
            var at = words.LastIndexOf(' ');
            if (at > 0 && words.EndsWith('%') && IsPercent(words[(at + 1)..], out var trailing))
                return (Parse(words[..at], depth), trailing);
            at = words.IndexOf(' ', StringComparison.Ordinal);
            if (at > 0 && IsPercent(words[..at], out var leading))
                return (Parse(words[(at + 1)..], depth), leading);
            return (Parse(words, depth), null);
        }

        static bool IsPercent(string text, out double share)
        {
            share = 0;
            if (!text.EndsWith('%')) return false;
            if (!double.TryParse(text[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return false;
            share = number / 100;
            return true;
        }
    }

    // color(srgb-linear r g b [/ a]) and color(from <origin> srgb-linear r g b [/ a]); srgb the same
    // in encoded channels.
    private static Lin? Color(List<string> words, int depth)
    {
        var relative = words.Count > 0 && words[0] == "from";
        var at = relative ? 2 : 0;
        if (words.Count < at + 4) return null;

        var space = words[at];
        if (space is not ("srgb-linear" or "srgb")) return null;
        var linear = space == "srgb-linear";

        Lin? origin = null;
        if (relative)
        {
            origin = Parse(words[1], depth);
            if (origin is null) return null;
        }

        var channels = new Dictionary<string, double>(StringComparer.Ordinal);
        double alphaIn = 1;
        if (origin is { } o)
        {
            if (linear) { channels["r"] = o.R; channels["g"] = o.G; channels["b"] = o.B; }
            else { channels["r"] = Srgb.Encode(o.R); channels["g"] = Srgb.Encode(o.G); channels["b"] = Srgb.Encode(o.B); }
            alphaIn = o.A;
            channels["alpha"] = alphaIn;
        }

        var r = Number(words[at + 1], channels);
        var g = Number(words[at + 2], channels);
        var b = Number(words[at + 3], channels);
        var alpha = words.Count > at + 5 && words[at + 4] == "/" ? Number(words[at + 5], channels) : alphaIn;

        return linear
            ? new Lin(r, g, b, alpha)
            : new Lin(Srgb.Decode(r), Srgb.Decode(g), Srgb.Decode(b), alpha);
    }

    // oklch(l c h [/ a]) and oklch(from <origin> l c h [/ a]).
    private static Lin? OklchFunction(List<string> words, int depth)
    {
        var relative = words.Count > 0 && words[0] == "from";
        var at = relative ? 2 : 0;
        if (words.Count < at + 3) return null;

        var channels = new Dictionary<string, double>(StringComparer.Ordinal);
        double alphaIn = 1;
        if (relative)
        {
            var origin = Parse(words[1], depth);
            if (origin is not { } o) return null;
            var (l0, c0, h0) = Srgb.OklchOf(o.R, o.G, o.B);
            channels["l"] = l0;
            channels["c"] = c0;
            channels["h"] = c0 < 1e-4 ? 0 : h0;
            alphaIn = o.A;
            channels["alpha"] = alphaIn;
        }

        var l = Number(words[at], channels);
        var c = Number(words[at + 1], channels);
        var h = Number(words[at + 2], channels);
        var alpha = words.Count > at + 4 && words[at + 3] == "/" ? Number(words[at + 4], channels) : alphaIn;

        var (r, g, b) = Srgb.LinearOf(l, Math.Max(0, c), h);
        return new Lin(r, g, b, alpha);
    }

    // ── channel arithmetic ─────────────────────────────────────────────────────────────────────

    private static double Number(string text, IReadOnlyDictionary<string, double> names) =>
        new Calc(text, names).Value();

    // calc(), min(), max(), clamp() and round(), over numbers and the channel keywords.
    private sealed class Calc(string text, IReadOnlyDictionary<string, double> names)
    {
        private int _at;
        private int _depth;

        public double Value()
        {
            var value = Sum();
            Skip();
            if (_at != text.Length) throw new FormatException($"Cannot read \"{text}\" at {_at}.");
            return value;
        }

        private void Skip()
        {
            while (_at < text.Length && char.IsWhiteSpace(text[_at])) _at++;
        }

        private double Sum()
        {
            var value = Product();
            while (true)
            {
                Skip();
                if (_at < text.Length && text[_at] == '+') { _at++; value += Product(); }
                else if (_at < text.Length && text[_at] == '-') { _at++; value -= Product(); }
                else return value;
            }
        }

        private double Product()
        {
            var value = Factor();
            while (true)
            {
                Skip();
                if (_at < text.Length && text[_at] == '*') { _at++; value *= Factor(); }
                else if (_at < text.Length && text[_at] == '/') { _at++; value /= Factor(); }
                else return value;
            }
        }

        // Every nesting — a bracket, a function's argument, a sign — passes through here.
        private double Factor()
        {
            if (++_depth > MaxDepth) throw new FormatException("Nested too deeply.");
            var value = Nested();
            _depth--;
            return value;
        }

        private double Nested()
        {
            Skip();
            if (_at >= text.Length) throw new FormatException("Unexpected end.");
            var c = text[_at];
            if (c == '-') { _at++; return -Factor(); }
            if (c == '+') { _at++; return Factor(); }
            if (c == '(') { _at++; var inner = Sum(); Expect(')'); return inner; }
            if (char.IsDigit(c) || c == '.') return Literal();

            var start = _at;
            while (_at < text.Length && (char.IsLetter(text[_at]) || text[_at] == '-')) _at++;
            var name = text[start.._at].ToLowerInvariant();
            if (name.Length == 0) throw new FormatException($"Cannot read \"{text}\" at {_at}.");

            Skip();
            if (_at < text.Length && text[_at] == '(')
            {
                _at++;
                var arguments = new List<double> { Sum() };
                Skip();
                while (_at < text.Length && text[_at] == ',') { _at++; arguments.Add(Sum()); Skip(); }
                Expect(')');
                return Function(name, arguments);
            }

            return name == "none" ? 0
                : names.TryGetValue(name, out var known) ? known
                : throw new FormatException($"Unknown name {name}.");
        }

        private double Literal()
        {
            var start = _at;
            while (_at < text.Length && (char.IsDigit(text[_at]) || text[_at] == '.')) _at++;
            if (_at < text.Length && (text[_at] == 'e' || text[_at] == 'E')
                && _at + 1 < text.Length && (char.IsDigit(text[_at + 1]) || text[_at + 1] is '-' or '+'))
            {
                _at += 2;
                while (_at < text.Length && char.IsDigit(text[_at])) _at++;
            }
            return double.Parse(text[start.._at], CultureInfo.InvariantCulture);
        }

        private void Expect(char c)
        {
            Skip();
            if (_at >= text.Length || text[_at] != c) throw new FormatException($"Expected {c} in \"{text}\".");
            _at++;
        }

        private static double Function(string name, List<double> a) => name switch
        {
            "calc" when a.Count == 1 => a[0],
            "min" => a.Min(),
            "max" => a.Max(),
            "pow" when a.Count == 2 => Math.Pow(a[0], a[1]),
            "clamp" when a.Count == 3 => Math.Max(a[0], Math.Min(a[1], a[2])),
            "round" when a.Count == 1 => Math.Round(a[0], MidpointRounding.ToPositiveInfinity),
            "round" when a.Count == 2 => Math.Round(a[0] / a[1], MidpointRounding.ToPositiveInfinity) * a[1],
            _ => throw new FormatException($"Unknown function {name}."),
        };
    }
}

/// <summary>The colour-space arithmetic the interpreter needs: sRGB and OKLCH against linear light.</summary>
internal static class Srgb
{
    public static double Decode(double channel) =>
        channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    public static double Encode(double linear)
    {
        var c = Math.Clamp(linear, 0, 1);
        return c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;
    }

    public static (double L, double C, double H) OklchOf(double rl, double gl, double bl)
    {
        var l = Math.Cbrt(0.4122214708 * rl + 0.5363325363 * gl + 0.0514459929 * bl);
        var m = Math.Cbrt(0.2119034982 * rl + 0.6806995451 * gl + 0.1073969566 * bl);
        var s = Math.Cbrt(0.0883024619 * rl + 0.2817188376 * gl + 0.6299787005 * bl);
        var a = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s;
        var b = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
        var h = Math.Atan2(b, a) * (180 / Math.PI);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, Math.Sqrt(a * a + b * b), h < 0 ? h + 360 : h);
    }

    public static (double R, double G, double B) LinearOf(double l, double c, double h)
    {
        var hRad = h * (Math.PI / 180);
        var a = c * Math.Cos(hRad);
        var b = c * Math.Sin(hRad);
        var l_ = l + 0.3963377774 * a + 0.2158037573 * b;
        var m_ = l - 0.1055613458 * a - 0.0638541728 * b;
        var s_ = l - 0.0894841775 * a - 1.2914855480 * b;
        var lc = l_ * l_ * l_;
        var mc = m_ * m_ * m_;
        var sc = s_ * s_ * s_;
        return (4.0767416621 * lc - 3.3077115913 * mc + 0.2309699292 * sc,
                -1.2684380046 * lc + 2.6097574011 * mc - 0.3413193965 * sc,
                -0.0041960863 * lc - 0.7034186147 * mc + 1.7076147010 * sc);
    }
}
