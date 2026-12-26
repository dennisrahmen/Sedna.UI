using System.Globalization;
using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;
using ZXing;
using ZXing.Common;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// The barcode as a scanner meets it: a screenshot of the page, read back by ZXing, a decoder the encoder's
/// author did not write.
/// </summary>
public class BarcodeTests : ScriptTestBase
{
    private async Task<IPage> OpenBarcodes(string body)
    {
        var page = await Open($"<main style=\"padding:20px;background:#fff\">{body}</main>", head: StylesheetTag);
        await page.WaitForFunctionAsync("() => [...document.querySelectorAll('[data-barcode]')].every(b => b.dataset.barcodeState)");
        return page;
    }

    private static string Barcode(string id, string text, string type = "code128", string attributes = "") =>
        $"<span class=\"barcode\" id=\"{id}\" data-barcode-eager data-barcode-type=\"{type}\" data-barcode=\"{System.Net.WebUtility.HtmlEncode(text)}\" aria-label=\"Code\" {attributes}></span>";

    /// <summary>What a scanner reads from the element as it is on the page, with the format it recognised.</summary>
    private static async Task<(string? Text, BarcodeFormat? Format)> Scan(IPage page, string id)
    {
        var shot = Convert.ToBase64String(await page.Locator("#" + id).ScreenshotAsync());
        var pixels = await page.EvaluateAsync<string>("""
            async shot => {
                const image = new Image();
                image.src = 'data:image/png;base64,' + shot;
                await image.decode();
                const canvas = document.createElement('canvas');
                canvas.width = image.naturalWidth; canvas.height = image.naturalHeight;
                const context = canvas.getContext('2d');
                context.drawImage(image, 0, 0);
                const data = context.getImageData(0, 0, canvas.width, canvas.height).data;
                let binary = '';
                for (let i = 0; i < data.length; i += 0x8000) binary += String.fromCharCode.apply(null, data.subarray(i, i + 0x8000));
                return canvas.width + ',' + canvas.height + ',' + btoa(binary);
            }
            """, shot);
        var parts = pixels.Split(',');
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = false,
            Options = new DecodingOptions { PossibleFormats = [BarcodeFormat.CODE_128, BarcodeFormat.EAN_13, BarcodeFormat.EAN_8], TryHarder = true },
        };
        var result = reader.Decode(new RGBLuminanceSource(Convert.FromBase64String(parts[2]),
            int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture), RGBLuminanceSource.BitmapFormat.RGBA32));
        return (result?.Text, result?.BarcodeFormat);
    }

    [BrowserFact]
    public async Task Every_character_and_every_pair_of_digits_scans_back()
    {
        var printable = string.Concat(Enumerable.Range(32, 95).Select(i => (char)i));
        var texts = printable.Chunk(12).Select(c => new string(c))
            .Concat(Enumerable.Range(0, 100).Select(i => i.ToString("00", CultureInfo.InvariantCulture)).Chunk(10).Select(pairs => string.Concat(pairs)))
            .Concat(["PK-2026-004711", "a1", "7", "12345", "AB\tCD", "ab\tcd", "abc\u0001\u0002XYZ", "x123456y", "Straight99"])
            .ToArray();
        // Set from the script: a parser would normalise a control character in the markup.
        var page = await OpenBarcodes(string.Join(' ', texts.Select((_, i) => Barcode("b" + i, "0"))));
        await Js.Run(page, "texts => texts.forEach((t, i) => document.getElementById('b' + i).setAttribute('data-barcode', t))", texts);

        for (var i = 0; i < texts.Length; i++)
        {
            await page.WaitForFunctionAsync($"() => document.getElementById('b{i}').dataset.barcodeState === 'ready'");
            var (text, format) = await Scan(page, "b" + i);
            Assert.Equal(texts[i], text);
            Assert.Equal(BarcodeFormat.CODE_128, format);
        }
    }

    [BrowserTheory]
    [InlineData("00471100", 79)]         // start, four pairs, check, stop
    [InlineData("PK-7", 79)]             // start, four letters, check, stop
    [InlineData("A1234567890", 112)]     // start, A, to pairs, five pairs, check, stop
    public async Task Digits_go_in_pairs_where_that_is_shorter(string text, int modules)
    {
        var page = await OpenBarcodes(Barcode("b", text));

        Assert.Equal(modules, await page.EvaluateAsync<int>("() => document.querySelector('#b svg').viewBox.baseVal.width"));
        Assert.Equal(text, (await Scan(page, "b")).Text);
    }

    [BrowserFact]
    public async Task An_ean_scans_back_whatever_its_first_digit_and_works_out_its_check_digit()
    {
        var numbers = Enumerable.Range(0, 10).Select(i => i + "12345678901"[..11]).ToArray();
        var page = await OpenBarcodes(string.Join(' ', numbers.Select((n, i) => Barcode("b" + i, n, "ean")))
            + Barcode("short", "9638507", "ean") + Barcode("spaced", "4 006381-333931", "ean"));

        for (var i = 0; i < numbers.Length; i++)
        {
            var (text, format) = await Scan(page, "b" + i);
            Assert.Equal(BarcodeFormat.EAN_13, format);
            Assert.Equal(13, text!.Length);
            Assert.StartsWith(numbers[i], text, StringComparison.Ordinal);
        }
        Assert.Equal(("96385074", (BarcodeFormat?)BarcodeFormat.EAN_8), await Scan(page, "short"));
        Assert.Equal(("4006381333931", (BarcodeFormat?)BarcodeFormat.EAN_13), await Scan(page, "spaced"));
    }

    [BrowserTheory]
    [InlineData("4006381333932", "ean", "invalid")]
    [InlineData("12345", "ean", "invalid")]
    [InlineData("Straße", "code128", "invalid")]
    [InlineData("4711", "code39", "invalid")]
    [InlineData("", "code128", "empty")]
    public async Task A_text_the_type_does_not_hold_draws_nothing_and_says_so(string text, string type, string state)
    {
        var page = await OpenBarcodes(Barcode("b", text, type));

        Assert.Equal(state, await page.GetAttributeAsync("#b", "data-barcode-state"));
        Assert.Equal("", await page.EvaluateAsync<string>("() => document.querySelector('#b path').getAttribute('d')"));
        Assert.Equal("img", await page.GetAttributeAsync("#b", "role"));
    }

    [BrowserFact]
    public async Task A_change_draws_again_and_an_app_that_writes_the_style_does_not_lose_the_width()
    {
        var page = await OpenBarcodes(Barcode("b", "ONE"));
        await Js.Run(page, "() => document.getElementById('b').setAttribute('data-barcode', 'ANOTHER ONE')");
        await page.WaitForFunctionAsync("() => document.querySelector('#b svg').viewBox.baseVal.width > 100");
        await Js.Run(page, "() => document.getElementById('b').setAttribute('style', '--barcode-height: 30px')");
        await page.WaitForFunctionAsync("() => document.getElementById('b').style.getPropertyValue('--barcode-modules') !== ''");

        Assert.Equal("ANOTHER ONE", (await Scan(page, "b")).Text);
    }

    [BrowserTheory]
    [InlineData("ltr", "dark", "")]
    [InlineData("rtl", "light", "")]
    [InlineData("ltr", "light", "--barcode-module: 1px")]
    [InlineData("ltr", "light", "max-inline-size: 180px")]
    public async Task It_scans_right_to_left_in_the_dark_small_and_in_a_narrow_place(string dir, string variant, string style)
    {
        var page = await OpenBarcodes($"<div dir=\"{dir}\">{Barcode("b", "PK-4711", attributes: $"style=\"{style}\"")}</div>");
        await Js.Run(page, $"() => document.documentElement.dataset.variant = '{variant}'");

        Assert.Equal("PK-4711", (await Scan(page, "b")).Text);
    }
}
