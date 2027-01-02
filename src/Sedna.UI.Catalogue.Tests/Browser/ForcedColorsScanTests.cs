using Microsoft.Playwright;
using Xunit.Abstractions;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Nothing an example draws is lost when the system forces its own colours: every word and every
/// icon (measured by its own pixels, at 3:1) is still legible against what is behind it, and every mark that stood on its own is still
/// painted, in a dark palette and a light one.
/// </summary>
/// <remarks>
/// <para>
/// Measured on the paint, from screenshots, because the computed colours say nothing about it: the
/// mode flattens every fill to Canvas while keeping the system colour a label names, so a label can
/// compute to a colour and be painted on a fill of the same one. Each word's own pixels are read
/// against the colour most of its box has, and each leaf mark's against its surroundings, once in
/// the page's own palette and once in forced colours.
/// </para>
/// <para>
/// Only a loss is reported: text that was legible and no longer is — under 4.5:1, or 3:1 when it is
/// large — and a mark that was told from its surroundings and no longer is. What was already not
/// legible without the mode is not this scan's to judge. Text over a picture, a disabled control,
/// anything faded, and anything covered or clipped at the moment it is read are passed over.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class ForcedColorsScanTests(CatalogueAppFixture app, ITestOutputHelper output)
{
    /// <summary>
    /// Every scanned page in each palette. A palette is a test of its own, because CI stops a run in which no
    /// test ends for five minutes and the page with the most to measure takes minutes in one.
    /// </summary>
    public static TheoryData<string, ColorScheme> Pages()
    {
        var data = new TheoryData<string, ColorScheme>();
        foreach (string route in RoutedPages.ScannedAsTheoryData())
            foreach (var scheme in new[] { ColorScheme.Dark, ColorScheme.Light })
                data.Add(route, scheme);
        return data;
    }

    private const int Scale = 2;

    /// <summary>Where in the page an item is, for the message: x and y of its first rectangle.</summary>
    private static string At(Seen seen, int k) => seen.Rects[k].Length > 0 && seen.Rects[k][0].Length > 1 ? $" at ({seen.Rects[k][0][0]:0}, {seen.Rects[k][0][1] + seen.Y:0})" : "";

    private sealed record Seen(double Y, bool[] Clear, double[][][] Rects, double[][][] Holes);

    /// <summary>Everything the example regions draw that can be measured: each word's rects and each leaf mark's box.</summary>
    private const string Collect = """
        () => {
          const root = document.querySelector('.cat-main') ?? document.body;
          const regions = [...root.querySelectorAll('.ex-demo')];
          const inRegion = el => regions.some(r => r.contains(el));
          const skip = el => el.closest('script, style, template, select, textarea, [hidden], svg, [inert], .ex-code, pre.ex-pre, [data-sedna-toasts], .visually-hidden, [disabled], [aria-disabled="true"], :disabled, img, video, canvas, picture')
            || el.querySelector?.('img, video, canvas, picture');
          const vis = el => el.checkVisibility({ checkOpacity: false, checkVisibilityCSS: true });
          const cls = el => el.tagName.toLowerCase() + [...el.classList].filter(c => !/^(ri-|sedna-|ex-|cat-)/.test(c)).map(c => '.' + c).join('');
          const label = el => {
            const ex = el.closest('[id]');
            return cls(el) + (ex && ex !== el ? ' in #' + ex.id : '');
          };
          const opacity = el => { let o = 1; for (let e = el; e && e !== document.documentElement; e = e.parentElement) o *= parseFloat(getComputedStyle(e).opacity); return o; };
          const items = [];
          const nodes = [];
          const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
          for (let n; (n = walker.nextNode());) {
            if (!n.nodeValue.trim()) continue;
            const p = n.parentElement;
            if (!p || !inRegion(p) || skip(p) || !vis(p) || opacity(p) < 1) continue;
            nodes.push({ kind: 'text', node: n, el: p });
          }
          for (const el of root.querySelectorAll('.ex-demo *')) {
            if (el.childElementCount > 0 || el.textContent.trim() !== '' || skip(el) || !vis(el) || opacity(el) < 1) continue;
            const r = el.getBoundingClientRect();
            if (r.width < 6 || r.height < 6) continue;
            // An icon is a glyph its pseudo-element draws: measured as a mark, by its own pixels against its surroundings.
            if (el.tagName === 'I') { nodes.push({ kind: 'icon', node: null, el }); continue; }
            const c = getComputedStyle(el);
            const alpha = v => v ? sednaColour.rgba(v)[3] : 0;
            const paints = alpha(c.backgroundColor) > 0 || c.backgroundImage !== 'none'
              || ['Top', 'Right', 'Bottom', 'Left'].some(s => parseFloat(c['border' + s + 'Width']) > 0 && c['border' + s + 'Style'] !== 'none' && alpha(c['border' + s + 'Color']) > 0);
            if (!paints || c.backgroundImage.includes('url(')) continue;
            nodes.push({ kind: 'mark', node: null, el });
          }
          window.__fcNodes = nodes;
          return nodes.map((x, k) => {
            const c = getComputedStyle(x.el);
            return { k, kind: x.kind, label: label(x.el), fontSize: parseFloat(c.fontSize), weight: parseInt(c.fontWeight) || 400 };
          });
        }
        """;

    /// <summary>Where each collected item is now, and whether it is wholly in the viewport with nothing over it.</summary>
    private const string Read = """
        () => {
          const points = [[0.5, 0.5], [0.2, 0.2], [0.8, 0.2], [0.2, 0.8], [0.8, 0.8]];
          const unclipped = (el, r) => {
            for (let e = el.parentElement; e && e !== document.body; e = e.parentElement) {
              const cs = getComputedStyle(e);
              if (cs.overflowX === 'visible' && cs.overflowY === 'visible') continue;
              const c = e.getBoundingClientRect();
              const top = c.top + e.clientTop, left = c.left + e.clientLeft;
              if (r.top < top - 0.5 || r.bottom > top + e.clientHeight + 0.5 || r.left < left - 0.5 || r.right > left + e.clientWidth + 0.5) return false;
            }
            return true;
          };
          const rects = [], holes = [], clear = [];
          for (const x of window.__fcNodes) {
            const el = x.el;
            if (!el.isConnected || !el.checkVisibility({ checkVisibilityCSS: true })) { rects.push([]); holes.push([]); clear.push(false); continue; }
            const er = el.getBoundingClientRect();
            const cs = getComputedStyle(el);
            const mine = [];
            const hole = [];
            if (x.kind === 'text') {
              const rg = document.createRange();
              rg.selectNodeContents(x.node);
              const inline = cs.display === 'inline';
              const bl = parseFloat(cs.borderLeftWidth) || 0, bt = parseFloat(cs.borderTopWidth) || 0, br = parseFloat(cs.borderRightWidth) || 0, bb = parseFloat(cs.borderBottomWidth) || 0;
              for (const r of rg.getClientRects()) {
                let x0 = r.left, y0 = r.top, x1 = r.right, y1 = r.bottom;
                if (!inline) { x0 = Math.max(x0, er.left + bl); y0 = Math.max(y0, er.top + bt); x1 = Math.min(x1, er.right - br); y1 = Math.min(y1, er.bottom - bb); }
                const h = y1 - y0; y0 += h * 0.2; y1 -= h * 0.2; x0 += 1; x1 -= 1;
                if (x1 - x0 < 3 || y1 - y0 < 3) continue;
                mine.push([x0, y0, x1 - x0, y1 - y0]);
                if (mine.length >= 5) break;
              }
            } else if (x.kind === 'icon') {
              mine.push([er.left + er.width * 0.15, er.top + er.height * 0.15, er.width * 0.7, er.height * 0.7]);
            } else {
              mine.push([er.left - 2, er.top - 2, er.width + 4, er.height + 4]);
            }
            const first = mine[0];
            const ok = first && er.top >= 0 && er.bottom <= innerHeight && er.left >= 0 && er.right <= innerWidth && unclipped(el, er)
              && points.every(([fx, fy]) => { const hit = document.elementFromPoint(er.left + er.width * fx, er.top + er.height * fy); return !!hit && (el.contains(hit) || hit.contains(el)); });
            rects.push(mine); holes.push(hole); clear.push(!!ok);
          }
          return { y: scrollY, clear, rects, holes };
        }
        """;

    [BrowserTheory(Needs = Capability.ForcedColors)]
    [MemberData(nameof(Pages))]
    public async Task Nothing_an_example_draws_is_lost_in_forced_colours(string route, ColorScheme scheme)
    {
        if (route.Length == 0) return;
        var problems = new List<string>();
        var measured = 0;
        var context = await app.Browser!.NewContextAsync(new()
        {
            DeviceScaleFactor = Scale,
            ViewportSize = new() { Width = 1280, Height = 900 },
            ReducedMotion = ReducedMotion.Reduce,
            ColorScheme = scheme,
            // The scan adds a style of its own, which the page's policy would refuse.
            BypassCSP = true,
        });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            // A scroll shadow lies over what is at the edge of the window in one band and not in the next, so none is drawn.
            await page.AddStyleTagAsync(new() { Content = "*, *::before, *::after { --scroll-shade: transparent !important; transition: none !important; animation-play-state: paused !important; caret-color: transparent !important; } html { scrollbar-width: none !important; }" });
            // The data-variant is the page's own; the system's palette follows colour scheme.
            await Js.Run(page, "v => document.documentElement.setAttribute('data-variant', v)", scheme == ColorScheme.Dark ? "dark" : "light");
            await Js.Settle(page);

            var items = System.Text.Json.JsonSerializer.Deserialize<List<Collected>>(
                await page.EvaluateAsync<string>("async () => JSON.stringify(await (" + Collect + ")())"),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
            if (items.Count == 0) return;

            // The page scrolls in `.page`, not in the window: bands go down that, and what they leave is brought to the middle.
            await PageScroll.Install(page);
            var maxScroll = await PageScroll.Max(page);
            var viewport = page.ViewportSize!.Height;
            var done = new HashSet<int>();
            var scan = new List<string>();
            async Task Band()
            {
                await Js.Frames(page);
                await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
                await Js.Frames(page);
                var baseSeen = await ReadAsync(page);
                var baseShot = Ink.Png.Decode(await page.ScreenshotAsync());
                await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
                await Js.Frames(page);
                var forcedSeen = await ReadAsync(page);
                var forcedShot = Ink.Png.Decode(await page.ScreenshotAsync());

                foreach (var item in items)
                {
                    if (done.Contains(item.K) || !baseSeen.Clear[item.K] || !forcedSeen.Clear[item.K]) continue;
                    // The same place in both: a layout that moved between the pictures is not compared.
                    if (!Same(baseSeen.Rects[item.K], forcedSeen.Rects[item.K])) continue;
                    done.Add(item.K);
                    var before = Measure(baseShot, baseSeen.Rects[item.K], item.Kind == "text");
                    var after = Measure(forcedShot, forcedSeen.Rects[item.K], item.Kind == "text");
                    if (before is null || after is null) continue;
                    measured++;
                    if (item.Kind == "text")
                    {
                        var large = item.FontSize >= 24 || (item.FontSize >= 18.66 && item.Weight >= 700);
                        var floor = large ? 3.0 : 4.5;
                        if (before.Ratio >= floor && after.Ratio < floor)
                            scan.Add($"{item.Label}: its text is {after.Ratio:0.0}:1 in forced colours, {before.Ratio:0.0}:1 without ({after.Ink} on {after.Ground}){At(forcedSeen, item.K)}");
                    }
                    else if (item.Kind == "icon")
                    {
                        // A graphic needs 3:1 against what it stands on.
                        if (before.Ratio >= 3.0 && after.Ratio < 3.0)
                            scan.Add($"{item.Label}: an icon at {after.Ratio:0.0}:1 in forced colours, {before.Ratio:0.0}:1 without ({after.Ink} on {after.Ground}){At(forcedSeen, item.K)}");
                    }
                    else if (before.Ratio >= 1.25 && after.Ratio < 1.1)
                        scan.Add($"{item.Label}: a mark that stood out at {before.Ratio:0.0}:1 is painted as its surroundings in forced colours{At(forcedSeen, item.K)}");
                }

            }

            for (double top = 0; ; top += viewport - 200)
            {
                await PageScroll.To(page, top);
                await Band();
                if (await page.EvaluateAsync<double>("() => window.sednaPage.pos()") >= maxScroll - 1) break;
            }
            // What the bands never showed whole and uncovered — inside a scroller of its own, say — is brought to the middle of the
            // window and measured there; one that still cannot be is named, so every item collected is measured or accounted for.
            var unshown = new List<string>();
            foreach (var item in items.Where(i => !done.Contains(i.K)).ToList())
            {
                if (done.Contains(item.K)) continue;
                await Js.Run(page, "k => window.__fcNodes[k].el.scrollIntoView({ block: 'center', inline: 'center' })", item.K);
                await Js.Frames(page);
                // Not wholly there and uncovered even in the middle of the window: named, with no pictures taken.
                if (!(await ReadAsync(page)).Clear[item.K]) { unshown.Add(item.Label); continue; }
                await Band();
                if (!done.Contains(item.K)) unshown.Add(item.Label);
            }
            if (items.Count != items.Count(i => done.Contains(i.K)) + unshown.Count)
                scan.Add($"{items.Count - items.Count(i => done.Contains(i.K)) - unshown.Count} of {items.Count} items were neither measured nor named as never shown");
            if (unshown.Count > 0) output.WriteLine($"{route}: never shown whole: {string.Join(" | ", unshown.Take(3))}");
            problems.AddRange(scan.Select(p => $"{(scheme == ColorScheme.Dark ? "dark" : "light")}: {p}"));
        }
        finally { await context.CloseAsync(); }

        output.WriteLine($"{route} {scheme}: {measured} measured, {problems.Count} lost");
        Assert.True(problems.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems.Distinct())}");
    }

    private sealed record Collected(int K, string Kind, string Label, double FontSize, int Weight);

    private sealed record Measured(double Ratio, string Ink, string Ground);

    private static async Task<Seen> ReadAsync(IPage page)
    {
        var json = await page.EvaluateAsync<string>("() => JSON.stringify((" + Read + ")())");
        var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        var clear = root.GetProperty("clear").EnumerateArray().Select(c => c.GetBoolean()).ToArray();
        double[][][] Rects(string name) => [.. root.GetProperty(name).EnumerateArray()
            .Select(list => list.EnumerateArray().Select(r => r.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray())];
        return new(root.GetProperty("y").GetDouble(), clear, Rects("rects"), Rects("holes"));
    }

    private static bool Same(double[][] a, double[][] b) =>
        a.Length == b.Length && a.Zip(b).All(p => p.First.Zip(p.Second).All(v => Math.Abs(v.First - v.Second) < 1.5));

    /// <summary>
    /// The colour most of the rects' pixels are, and the most contrasting of the colours that make up more than
    /// a fraction of them: the ground and the ink, and how far apart.
    /// </summary>
    private static Measured? Measure(Ink.Png image, double[][] rects, bool text)
    {
        var counts = new Dictionary<int, int>();
        var n = 0;
        foreach (var r in rects)
        {
            int x0 = Math.Max(0, (int)Math.Round(r[0] * Scale)), y0 = Math.Max(0, (int)Math.Round(r[1] * Scale));
            int x1 = Math.Min(image.Width, (int)Math.Round((r[0] + r[2]) * Scale)), y1 = Math.Min(image.Height, (int)Math.Round((r[1] + r[3]) * Scale));
            for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++)
                {
                    var (cr, cg, cb) = image.Pixel(x, y);
                    var key = (cr << 16) | (cg << 8) | cb;
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                    n++;
                }
        }
        if (n < 4) return null;
        var ground = counts.MaxBy(c => c.Value).Key;
        var floor = (int)Math.Ceiling(Math.Max(3, n * (text ? 0.006 : 0.004)));
        // The ink is as contrasting as the floor-th most contrasting pixel is: at least that many pixels are drawn that far from the
        // ground. A count of exact colours would not find a thin glyph at a small size, which is drawn in many greys of one stroke.
        var ordered = counts.Where(c => c.Key != ground).Select(c => (Colour: c.Key, Ratio: Ratio(c.Key, ground), c.Value))
            .OrderByDescending(c => c.Ratio).ToList();
        var ink = ground;
        var best = 1.0;
        var seen = 0;
        foreach (var (colour, ratio, count) in ordered)
        {
            seen += count;
            if (seen < floor) continue;
            if (ratio > best) { best = ratio; ink = colour; }
            break;
        }
        return new(best, $"#{ink:x6}", $"#{ground:x6}");
    }

    private static double Ratio(int a, int b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);

        static double Luminance(int c)
        {
            static double F(int v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * F((c >> 16) & 255) + 0.7152 * F((c >> 8) & 255) + 0.0722 * F(c & 255);
        }
    }
}
