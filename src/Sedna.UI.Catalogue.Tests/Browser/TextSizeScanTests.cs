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
/// the finding. The checks are over the text nodes and icon glyphs the page shows, and over each overlay opened alone: a text whose box
/// reaches past an ancestor that hides overflow (a truncation with an ellipsis or a line clamp
/// is meant and passed over), a text that leaves the button, badge or card drawn round it without being clipped, two texts of unrelated elements whose boxes cross, and an element
/// past the viewport's edge that no scroller of its own contains.
/// </para>
/// <para>
/// A calendar event is as tall as it is long, so only a first line cut by it is judged. Left out because the box is cut by design: a clamped code block hides the lines past its clamp and carries its copy and expand controls over the code, and a ribbon or a
/// count badge is drawn over the corner of what it marks, and a sticky save bar and a spotlight's tip are drawn over the page, toasts stack over one another, a sticky or fixed part is drawn over what scrolls under it, a guard is drawn over what it guards, the jump-to-new pill floats over a conversation, a workflow's label sits on its wire, and a count badge hangs off the corner of its host.
/// </para>
/// <para>
/// The window is 80 rem wide at every size, so the layout is the one 1280 pixels give at 16
/// pixels, and again 24.4 rem wide, the layout of a phone. Overlays — a modal, a popover, a dropdown menu, a combo panel, a toast — are opened one at a
/// time and measured as the page is.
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
            const cls = typeof el.className === 'string' ? el.className.split(/\s+/).filter(c => c && !c.includes('--')).join('.') : '';
            return el.tagName.toLowerCase() + (cls ? '.' + cls : '');
          };
          const capCtx = document.createElement('canvas').getContext('2d');
          const hidesOverflow = v => v === 'hidden' || v === 'clip';
          const painted = cs => sednaColour.rgba(cs.backgroundColor)[3] > 0 ||
            ['Top', 'Right', 'Bottom', 'Left'].some(s => parseFloat(cs['border' + s + 'Width']) > 0 && cs['border' + s + 'Style'] !== 'none');
          // A sticky or fixed part — a table's head, a bar, a pill — is drawn over what scrolls under it.
          const stuck = el => { for (let a = el; a && a !== document.documentElement; a = a.parentElement) { const p = getComputedStyle(a).position; if (p === 'sticky' || p === 'fixed') return true; } return false; };
          // What is on the page now, in `where` (the page or the overlay that is open).
          const measure = (where, found, skip, within) => {
            const items = [];
            const range = document.createRange();
            const hiddenAway = el => {
              if (el.closest('script, style, template, [hidden], .visually-hidden, canvas')) return true;
              if (!el.getClientRects().length || getComputedStyle(el).visibility === 'hidden') return true;
              // Hidden by clipping to nothing, as a chart's data table is until print.
              for (let a = el; a && a !== document.body; a = a.parentElement) if (getComputedStyle(a).clipPath.startsWith('inset(50%')) return true;
              // A closed disclosure's content is not on the page: only its summary is.
              if (!el.closest('summary')) for (let a = el.parentElement; a && a !== document.body; a = a.parentElement) if (a.matches('details:not([open])')) return true;
              return false;
            };
            // One box of text or of a glyph: cut to what scrolls or hides round it, and judged against it.
            const judge = (el, r, label, slack, glyph) => {
              let vis = { left: r.left, right: r.right, top: r.top, bottom: r.bottom };
              let box = null;
              for (let a = el; a && a !== document.documentElement; a = a.parentElement) {
                const cs = getComputedStyle(a);
                const x = hidesOverflow(cs.overflowX), y = hidesOverflow(cs.overflowY);
                const ar = a.getBoundingClientRect();
                // An ellipsis cuts the end of a line, the inline axis only; a line clamp cuts the lines after the
                // last one, the block axis only. Nothing else a box hides is meant to be hidden.
                const meantInline = cs.textOverflow === 'ellipsis' || a.matches('.visually-hidden, .code-block pre, pre.code-block');
                const meantBlock = (cs.webkitLineClamp !== 'none' && cs.webkitLineClamp !== '') || a.matches('.visually-hidden, .code-block pre, pre.code-block');
                // A calendar event is as tall as it is long and shows what fits: what it must show is its first
                // line, so only a first line cut by its block is a finding, and the sideways slack is one value.
                const event = a.matches('.cal-block');
                const across = x && !meantInline && (vis.right > ar.right + (event ? 3 : 1.5) || vis.left < ar.left - (event ? 3 : 1.5));
                const down = y && !meantBlock && (vis.bottom > ar.bottom + slack || vis.top < ar.top - slack) &&
                    (!event || vis.top < ar.top + (parseFloat(cs.lineHeight) || 20));
                if ((ar.width || ar.height) && (across || down))
                  found.add(where + 'clipped: ' + label + ' by ' + name(a));
                // The nearest box that is drawn round the text — a button, a badge, a card — which the text
                // must stay inside even where nothing clips it.
                if (!box && a !== el && painted(cs) && cs.display !== 'contents' && !cs.display.startsWith('inline')) box = { a, ar, cs };
                if (cs.overflowX !== 'visible') { vis.left = Math.max(vis.left, ar.left); vis.right = Math.min(vis.right, ar.right); }
                if (cs.overflowY !== 'visible') { vis.top = Math.max(vis.top, ar.top); vis.bottom = Math.min(vis.bottom, ar.bottom); }
              }
              if (box && !glyph && !el.closest('.count-badge, .bottombar-count') && box.cs.overflowX === 'visible' && box.cs.overflowY === 'visible' && (box.ar.width && box.ar.height) &&
                  (vis.right > box.ar.right + 1.5 || vis.left < box.ar.left - 1.5 || vis.bottom > box.ar.bottom + slack || vis.top < box.ar.top - slack))
                found.add(where + 'spills: ' + label + ' out of ' + name(box.a));
              return vis;
            };
            const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
            for (let node = walker.nextNode(); node; node = walker.nextNode()) {
              const text = node.data.trim();
              if (!text) continue;
              const el = node.parentElement;
              if (!el || hiddenAway(el) || skip?.has(el) || (within && !within.contains(el))) continue;
              range.selectNodeContents(node);
              const label = name(el) + '|' + text.slice(0, 24);
              // A trimmed line (text-box: trim-both) is drawn inside its line box: what is not ink at its ends is
              // what the font's capital letters leave of the box, measured, not guessed.
              const own = getComputedStyle(el);
              const trimmed = own.textBoxTrim && own.textBoxTrim !== 'none';
              if (trimmed) { capCtx.font = own.fontStyle + ' ' + own.fontWeight + ' ' + own.fontSize + ' ' + own.fontFamily; }
              const cap = trimmed ? capCtx.measureText('H').actualBoundingBoxAscent : 0;
              // One box per line of the text: a wrapped phrase is not one rectangle.
              for (const r of range.getClientRects()) {
                if (r.width < 1 || r.height < 1) continue;
                const slack = trimmed ? Math.max(1.5, (r.height - cap) / 2) : 1.5;
                const vis = judge(el, r, label, slack, false);
                if (vis.right - vis.left >= 1 && vis.bottom - vis.top >= 1) items.push({ el, r: { ...vis, width: vis.right - vis.left, height: vis.bottom - vis.top }, label });
              }
            }
            // An icon is a glyph drawn from the font on a pseudo-element: it has no text node.
            for (const el of document.body.querySelectorAll('i[class*="ri-"]')) {
              if (hiddenAway(el) || skip?.has(el) || (within && !within.contains(el))) continue;
              const r = el.getBoundingClientRect();
              if (r.width < 1 || r.height < 1) continue;
              judge(el, r, name(el), 1.5, true);
            }
            items.sort((p, q) => p.r.top - q.r.top);
            for (let i = 0; i < items.length; i++) {
              const p = items[i];
              for (let j = i + 1; j < items.length && items[j].r.top < p.r.bottom - 2; j++) {
                const q = items[j];
                if (p.el === q.el || p.el.contains(q.el) || q.el.contains(p.el)) continue;
                if ((p.el.closest('pre') && q.el.closest('.code-block')) || (q.el.closest('pre') && p.el.closest('.code-block'))) continue;
                if (p.el.closest('.toast') && q.el.closest('.toast')) continue;
                if (stuck(p.el) || stuck(q.el)) continue;
                if (p.el.closest('.ribbon, .count-badge, .form-actions--save-bar, .spotlight-tip, .guard, .chat-jump, .workflow-label') || q.el.closest('.ribbon, .count-badge, .form-actions--save-bar, .spotlight-tip, .guard, .chat-jump, .workflow-label')) continue;
                const ix = Math.min(p.r.right, q.r.right) - Math.max(p.r.left, q.r.left);
                const iy = Math.min(p.r.bottom, q.r.bottom) - Math.max(p.r.top, q.r.top);
                // Two pixels at 16, and as much of a larger size: a pair set close is as close at every size.
                const near = parseFloat(getComputedStyle(document.documentElement).fontSize) / 8;
                if (ix > near && iy > near) found.add(where + 'overlap: ' + [p.label, q.label].sort().join(' / '));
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
                found.add(where + 'sideways: ' + name(el) + ' ends ' + Math.round(r.right - root.clientWidth) + 'px past the viewport');
                n++;
              }
              if (n === 0) found.add(where + 'sideways: the page scrolls sideways');
            }
          };
          // The page, then each overlay the app can open: a modal, a popover, a dropdown menu, a combo
          // panel, a toast. Each is opened alone, measured and closed.
          const everything = async () => {
            const found = new Set();
            measure('', found);
            // What an overlay shows is what is new on the page: the page under it is not its to overlap.
            const onPage = new Set();
            for (const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT); w.nextNode();) if (w.currentNode.parentElement) onPage.add(w.currentNode.parentElement);
            for (const i of document.body.querySelectorAll('i[class*="ri-"]')) onPage.add(i);
            // A dialog or a popover is one element; a menu, a combo panel and a toast are what appeared.
            const one = async (where, open, close, within) => {
              try { open(); } catch { return; }
              await frames();
              measure(where + ': ', found, onPage, within);
              try { close(); } catch { /* already closed */ }
              await frames();
            };
            for (const d of document.querySelectorAll('dialog:not([open])')) await one('dialog ' + name(d) + '#' + d.id, () => d.showModal(), () => d.close(), d);
            for (const p of document.querySelectorAll('[popover]:not(dialog)')) await one('popover ' + name(p) + '#' + p.id, () => p.showPopover(), () => p.hidePopover(), p);
            for (const t of document.querySelectorAll('[data-menu-toggle], [aria-haspopup="menu"], [aria-haspopup="true"]')) {
              if (!t.getClientRects().length || t.disabled) continue;
              await one('menu of ' + name(t), () => t.click(), () => window.sednaUi?.menu?.closeAll?.());
            }
            for (const c of document.querySelectorAll('input[role="combobox"], .form-combo input')) {
              if (!c.getClientRects().length || c.disabled || c.readOnly) continue;
              await one('combo ' + name(c), () => { c.focus(); c.click(); }, () => c.blur());
            }
            if (window.sednaUi?.toast) {
              const templates = [...document.querySelectorAll('template[id]')].filter(t => t.content.querySelector('.toast'));
              const ids = [];
              await one('toast', () => {
                ids.push(window.sednaUi.toast('A message that runs on for a few words, to read at any text size', { timeout: 0 }).id);
                for (const t of templates) try { window.sednaUi.toast.present(t.id, {}, { timeout: 0 }); } catch { /* wants data */ }
              }, () => window.sednaUi.toast.dismissAll?.());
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
            document.getAnimations().forEach(a => { if (a.timeline === document.timeline && a.effect?.getComputedTiming().endTime !== Infinity) a.finish(); });
            await frames();
            result[size] = [...(await everything())];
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
            // The size is the page's from its first moment, as an app's own stylesheet makes it: what the
            // scripts measure while the page loads is measured at that size.
            await page.RouteAsync("**/*", async route =>
            {
                if (route.Request.ResourceType != "document") { await route.ContinueAsync(); return; }
                var response = await route.FetchAsync();
                var html = await response.TextAsync();
                var at = html.IndexOf("<html", StringComparison.Ordinal);
                if (at >= 0) html = html.Insert(at + 5, $" style=\"font-size:{sizes[0]}px\"");
                await route.FulfillAsync(new() { Response = response, Body = html });
            });
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            return await page.EvaluateAsync<Dictionary<string, string[]>>(Scan, sizes);
        }
        finally { await context.CloseAsync(); }
    }

    [BrowserTheory]
    [MemberData(nameof(Pages))]
    public async Task No_text_is_clipped_overlapped_or_pushed_past_the_viewport_at_larger_root_sizes(string route)
    {
        if (route.Length == 0) return;
        var problems = new List<string>();
        // A desktop window and a phone's, each 80 and 24.4 rem wide at every size.
        foreach (var (width, height, kind) in new[] { (1280, 900, "desktop"), (390, 844, "phone") })
        {
            var known = new HashSet<string>((await MeasureAsync(route, width, height, [16]))["16"]);
            foreach (var size in Sizes.Skip(1))
            {
                // The window grows with the size, so it is as many rem wide every time as it is at 16
                // pixels, and what is found is what the units do to the layout. A window of 1280 pixels
                // holds less at a larger size, and a table that does not fit a narrow card is the
                // reader's narrow window, which the responsive scans cover.
                var found = await MeasureAsync(route, width * size / 16, height * size / 16, [size]);
                problems.AddRange(found[size.ToString()].Where(p => !known.Contains(p)).Select(p => $"{kind}, {size}px root: {p}"));
            }
        }
        Assert.True(problems.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }
}
