using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// An app, or a reader, that sets a larger root font size gets every size that holds text with
/// it: on every catalogue page, at root sizes of 20, 24 and 32 pixels, no text is clipped by an
/// ancestor, no two texts overlap that did not at 16 pixels, and the page does not scroll
/// sideways that did not at 16.
/// </summary>
/// <remarks>
/// <para>
/// Measured against the same page at 16 pixels, not against zero: a badge drawn over a corner,
/// a carousel's next slide outside its track and a collapsed section are meant to overlap or be
/// out of sight, and they are the same at every size. What a larger root size must not add is
/// the finding. The three checks are over the text nodes the page shows: a text whose box
/// reaches past an ancestor that hides overflow (a truncation with an ellipsis or a line clamp
/// is meant and passed over), two texts of unrelated elements whose boxes cross, and an element
/// past the viewport's edge that no scroller of its own contains.
/// </para>
/// <para>
/// Left out because the box is cut by design: a calendar event block is as tall as the event is
/// long and shows what fits, a clamped code block hides the lines past its clamp and carries its copy and expand controls over the code, and a ribbon or a
/// count badge is drawn over the corner of what it marks, and a sticky save bar and a spotlight's tip are drawn over the page.
/// </para>
/// <para>
/// The window is 80 rem wide at every size, so the layout is the one 1280 pixels give at 16
/// pixels. Open overlays — a menu, a modal — are not on the page until the app opens them, and are not
/// measured here.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class TextSizeScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private static readonly int[] Sizes = [16, 20, 24, 32];

    private const string Scan = """
        async (sizes) => {
          const frames = () => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
          const name = el => {
            const cls = typeof el.className === 'string' ? el.className.split(/\s+/).filter(Boolean).join('.') : '';
            return el.tagName.toLowerCase() + (cls ? '.' + cls : '');
          };
          const hidesOverflow = v => v === 'hidden' || v === 'clip';
          const measure = () => {
            const found = new Set();
            const items = [];
            const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
            const range = document.createRange();
            for (let node = walker.nextNode(); node; node = walker.nextNode()) {
              const text = node.data.trim();
              if (!text) continue;
              const el = node.parentElement;
              if (!el || el.closest('script, style, template, [hidden], .visually-hidden, canvas')) continue;
              if (!el.getClientRects().length) continue;
              // Hidden by clipping to nothing, as a chart's data table is until print.
              let hiddenAway = false;
              for (let a = el; a && a !== document.body; a = a.parentElement) if (getComputedStyle(a).clipPath.startsWith('inset(50%')) { hiddenAway = true; break; }
              // A closed disclosure's content is not on the page: only its summary is.
              if (!hiddenAway && !el.closest('summary')) for (let a = el.parentElement; a && a !== document.body; a = a.parentElement) if (a.matches('details:not([open])')) { hiddenAway = true; break; }
              if (hiddenAway) continue;
              range.selectNodeContents(node);
              const label = name(el) + '|' + text.slice(0, 24);
              // A trimmed line (text-box: trim-both) is drawn inside its line box: the box's ends are not ink.
              const own = getComputedStyle(el);
              const slack = own.textBoxTrim && own.textBoxTrim !== 'none' ? parseFloat(own.fontSize) * 0.5 : 1.5;
              // One box per line of the text: a wrapped phrase is not one rectangle.
              for (const r of range.getClientRects()) {
              if (r.width < 1 || r.height < 1) continue;
              // What of the text can be seen: the box cut to every ancestor that scrolls or hides.
              let vis = { left: r.left, right: r.right, top: r.top, bottom: r.bottom };
              for (let a = el; a && a !== document.documentElement; a = a.parentElement) {
                const cs = getComputedStyle(a);
                const x = hidesOverflow(cs.overflowX), y = hidesOverflow(cs.overflowY);
                const ar = a.getBoundingClientRect();
                if ((x || y) && !(cs.textOverflow === 'ellipsis' || cs.webkitLineClamp !== 'none' || a.matches('.visually-hidden, .cal-block, .code-block pre, pre.code-block')) && (ar.width || ar.height) &&
                    ((x && (vis.right > ar.right + 1.5 || vis.left < ar.left - 1.5)) ||
                     (y && (vis.bottom > ar.bottom + slack || vis.top < ar.top - slack))))
                  found.add('clipped: ' + label + ' by ' + name(a));
                if (cs.overflowX !== 'visible' || cs.overflowY !== 'visible') {
                  const cr = ar;
                  if (cs.overflowX !== 'visible') { vis.left = Math.max(vis.left, cr.left); vis.right = Math.min(vis.right, cr.right); }
                  if (cs.overflowY !== 'visible') { vis.top = Math.max(vis.top, cr.top); vis.bottom = Math.min(vis.bottom, cr.bottom); }
                }
              }
              if (vis.right - vis.left >= 1 && vis.bottom - vis.top >= 1) items.push({ el, r: { ...vis, width: vis.right - vis.left, height: vis.bottom - vis.top }, label });
              }
            }
            items.sort((p, q) => p.r.top - q.r.top);
            for (let i = 0; i < items.length; i++) {
              const p = items[i];
              for (let j = i + 1; j < items.length && items[j].r.top < p.r.bottom - 2; j++) {
                const q = items[j];
                if (p.el === q.el || p.el.contains(q.el) || q.el.contains(p.el)) continue;
                if ((p.el.closest('pre') && q.el.closest('.code-block')) || (q.el.closest('pre') && p.el.closest('.code-block'))) continue;
                if (p.el.closest('.ribbon, .count-badge, .form-actions--save-bar, .spotlight-tip') || q.el.closest('.ribbon, .count-badge, .form-actions--save-bar, .spotlight-tip')) continue;
                const ix = Math.min(p.r.right, q.r.right) - Math.max(p.r.left, q.r.left);
                const iy = Math.min(p.r.bottom, q.r.bottom) - Math.max(p.r.top, q.r.top);
                if (ix > 2 && iy > 2) found.add('overlap: ' + [p.label, q.label].sort().join(' / '));
              }
            }
            const root = document.documentElement;
            if (root.scrollWidth > root.clientWidth + 1) {
              let n = 0;
              for (const el of document.body.querySelectorAll('*')) {
                if (n >= 5) break;
                const r = el.getBoundingClientRect();
                if (r.width === 0 || r.right <= root.clientWidth + 1) continue;
                let held = false;
                for (let a = el; a && a !== document.documentElement; a = a.parentElement) {
                  const cs = getComputedStyle(a);
                  if (cs.position === 'fixed' || (a !== el && a !== document.body && cs.overflowX !== 'visible')) { held = true; break; }
                }
                if (held) continue;
                found.add('sideways: ' + name(el) + ' ends ' + Math.round(r.right - root.clientWidth) + 'px past the viewport');
                n++;
              }
              if (n === 0) found.add('sideways: the page scrolls sideways');
            }
            return found;
          };
          // A media query's rem is the browser's own default size, which a page's html font-size does not
          // move. A reader who sets the browser's size moves it, so the queries are rewritten in pixels
          // at the size under test: the layout then follows the text as it does for that reader.
          const queries = [];
          const collect = list => { for (const r of list) {
            if (r instanceof CSSMediaRule) queries.push([r.media, r.media.mediaText]);
            if (r.cssRules) collect(r.cssRules);
          } };
          for (const sheet of document.styleSheets) { try { collect(sheet.cssRules); } catch { /* another origin */ } }
          const emulate = size => { for (const [media, text] of queries) {
            const next = text.replace(/([\d.]+)rem/g, (m, n) => (parseFloat(n) * size) + 'px');
            if (next !== media.mediaText) media.mediaText = next;
          } };
          const result = {};
          for (const size of sizes) {
            document.documentElement.style.fontSize = size + 'px';
            emulate(size);
            document.getAnimations().forEach(a => { if (a.effect?.getComputedTiming().endTime !== Infinity) a.finish(); });
            await frames();
            const found = measure();
            result[size] = [...found];
          }
          return result;
        }
        """;

    private async Task<Dictionary<string, string[]>> MeasureAsync(string route, int width, int height, int[] sizes)
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            return await page.EvaluateAsync<Dictionary<string, string[]>>(Scan, sizes);
        }
        finally { await context.CloseAsync(); }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task No_text_is_clipped_overlapped_or_pushed_past_the_viewport_at_larger_root_sizes(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var problems = new List<string>();
        var known = new HashSet<string>((await MeasureAsync(route, 1280, 900, [16]))["16"]);
        foreach (var size in Sizes.Skip(1))
        {
            // The window grows with the size, so it is 80 rem wide every time: the same layout as at
            // 16 pixels in 1280, and what is found is what the units do to it. A window of 1280 pixels
            // holds less at a larger size, and a table that does not fit a narrow card is the reader's
            // narrow window, which the responsive scans cover.
            var found = await MeasureAsync(route, 1280 * size / 16, 900 * size / 16, [size]);
            problems.AddRange(found[size.ToString()].Where(p => !known.Contains(p)).Select(p => $"{size}px root: {p}"));
        }
        Assert.True(problems.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }
}
