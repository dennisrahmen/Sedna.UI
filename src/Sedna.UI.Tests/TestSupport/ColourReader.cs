using Microsoft.Playwright;

namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// The one reader of a computed colour. An engine serialises a colour worked out from a main
/// colour as <c>rgb()</c>, <c>color(srgb …)</c>, <c>color(srgb-linear …)</c>, <c>oklab()</c> or
/// <c>oklch()</c>, and which of them differs between engines and between platforms, so a test never
/// matches the text itself: it asks this reader, in the page, for the 8-bit sRGB the colour paints.
/// </summary>
/// <remarks>
/// <para>
/// In the page it is <c>sednaColour</c>: <c>rgba(css)</c> gives <c>[r, g, b, a]</c> with the channels
/// as 0 to 255 integers and the alpha as 0 to 1; <c>rgb(css)</c> the first three; <c>luminance(rgb)</c>
/// the WCAG relative luminance and <c>ratio(a, b)</c> the contrast ratio of two colours; <c>find(text)</c>
/// and <c>strip(text)</c> the colours a value such as a box shadow holds, and the value without them. A fixture made
/// with <c>ScriptTestBase.Open</c> has it from its first script; any other page takes
/// <see cref="Install"/>.
/// </para>
/// <para>
/// A colour the engine has already worked out is read from its text exactly, alpha included: painted
/// through a canvas a translucent one loses a step to premultiplied alpha. Any other notation — a
/// keyword, a system colour, a hex, <c>hsl()</c>, <c>lab()</c> — is painted over a canvas and read back.
/// <c>ColourReaderGuardTests</c> fails on a test that reads a computed colour another way.
/// </para>
/// </remarks>
internal static class ColourReader
{
    /// <summary>The reader as a script that defines <c>window.sednaColour</c>.</summary>
    public const string Script = """
        window.sednaColour = window.sednaColour || (() => {
            const pad = v => Math.max(0, Math.min(255, Math.round(v)));
            const encode = v => { v = Math.max(0, Math.min(1, v)); return v <= 0.0031308 ? 12.92 * v : 1.055 * Math.pow(v, 1 / 2.4) - 0.055; };
            const number = (s, scale) => s.endsWith('%') ? parseFloat(s) / 100 * scale : (s === 'none' ? 0 : parseFloat(s));
            const alphaOf = s => s === undefined ? 1 : Math.max(0, Math.min(1, number(s.trim(), 1)));
            const split = body => {
                const [colour, alpha] = body.split('/');
                return [colour.trim().split(/[\s,]+/).filter(Boolean), alpha];
            };
            const fromOklab = (l, a, b) => {
                const lp = Math.pow(l + 0.3963377774 * a + 0.2158037573 * b, 3);
                const mp = Math.pow(l - 0.1055613458 * a - 0.0638541728 * b, 3);
                const sp = Math.pow(l - 0.0894841775 * a - 1.2914855480 * b, 3);
                return [encode(4.0767416621 * lp - 3.3077115913 * mp + 0.2309699292 * sp),
                        encode(-1.2684380046 * lp + 2.6097574011 * mp - 0.3413193965 * sp),
                        encode(-0.0041960863 * lp - 0.7034186147 * mp + 1.7076147010 * sp)];
            };
            const canvas = (() => {
                const k = document.createElement('canvas'); k.width = k.height = 1;
                return k.getContext('2d', { willReadFrequently: true });
            })();
            const paint = css => {
                canvas.clearRect(0, 0, 1, 1);
                canvas.fillStyle = '#000';
                canvas.fillStyle = css;
                canvas.fillRect(0, 0, 1, 1);
                const d = canvas.getImageData(0, 0, 1, 1).data;
                return [d[0], d[1], d[2], d[3] / 255];
            };
            const rgba = css => {
                const text = String(css).trim().toLowerCase();
                const m = /^(rgba?|color|oklab|oklch)\((.*)\)$/.exec(text);
                if (text === 'transparent') return [0, 0, 0, 0];
                if (!m) return paint(text);
                const [parts, alpha] = split(m[2]);
                if (m[1] === 'rgb' || m[1] === 'rgba') {
                    return [...parts.slice(0, 3).map(p => pad(number(p, 255))), alphaOf(alpha !== undefined ? alpha : parts[3])];
                }
                if (m[1] === 'color') {
                    const space = parts.shift();
                    const n = parts.slice(0, 3).map(p => number(p, 1));
                    if (space === 'srgb') return [...n.map(v => pad(v * 255)), alphaOf(alpha)];
                    if (space === 'srgb-linear') return [...n.map(v => pad(encode(v) * 255)), alphaOf(alpha)];
                    return paint(text);
                }
                const l = number(parts[0], 1), second = number(parts[1], 0.4), third = number(parts[2], m[1] === 'oklch' ? 360 : 0.4);
                const [a, b] = m[1] === 'oklch'
                    ? [second * Math.cos(third * Math.PI / 180), second * Math.sin(third * Math.PI / 180)]
                    : [second, third];
                return [...fromOklab(l, a, b).map(v => pad(v * 255)), alphaOf(alpha)];
            };
            const luminance = ([r, g, b]) => [r, g, b].map(v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); })
                .reduce((s, v, i) => s + v * [0.2126, 0.7152, 0.0722][i], 0);
            const ratio = (a, b) => {
                const x = luminance(rgba(a)), y = luminance(rgba(b));
                return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
            };
            const functional = /(?:rgba?|color|oklab|oklch|hsla?|lab|lch)\([^)]*\)/gi;
            return {
                rgba, luminance, ratio,
                rgb: css => rgba(css).slice(0, 3),
                // The colours a value holds — a box shadow's, a gradient's — and the value without them.
                find: text => String(text).match(functional) || [],
                strip: text => String(text).replace(functional, ''),
                isFunction: text => /^(?:rgba?|color|oklab|oklch|hsla?|lab|lch)\(/i.test(String(text).trim()),
            };
        })();
        """;

    /// <summary>Gives a page the reader: from its next document on, and in the one it shows now.</summary>
    public static async Task Install(IPage page)
    {
        await page.AddInitScriptAsync(Script);
        await page.EvaluateAsync<bool>($"() => {{ {Script} return true; }}");
    }

    /// <summary>The 8-bit sRGB and the alpha (0 to 1) of a colour as the page reads it.</summary>
    public static async Task<double[]> Rgba(IPage page, string css) =>
        await page.EvaluateAsync<double[]>("css => sednaColour.rgba(css)", css);

    /// <summary>The alpha, 0 to 1, of a computed colour as the page reads it: 0 is no paint at all, however the engine wrote it.</summary>
    public static async Task<double> Alpha(IPage page, string css) =>
        await page.EvaluateAsync<double>("css => sednaColour.rgba(css)[3]", css);

    /// <summary>Every colour a computed value such as a box shadow holds, as <c>rgb(r, g, b)</c> with its alpha, as the page reads them.</summary>
    public static async Task<string[]> Colours(IPage page, string value) =>
        await page.EvaluateAsync<string[]>("v => sednaColour.find(v).map(c => { const [r, g, b, a] = sednaColour.rgba(c); return a === 1 ? `rgb(${r}, ${g}, ${b})` : `rgba(${r}, ${g}, ${b}, ${a})`; })", value);

    /// <summary>The 8-bit sRGB of a colour as <c>rgb(r, g, b)</c>, as the page reads it.</summary>
    public static async Task<string> Rgb(IPage page, string css) =>
        await page.EvaluateAsync<string>("css => { const [r, g, b] = sednaColour.rgb(css); return `rgb(${r}, ${g}, ${b})`; }", css);
}
