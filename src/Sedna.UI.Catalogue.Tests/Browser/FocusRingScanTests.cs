using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Every control an example shows rings when the keyboard reaches it, and the ring is whole: it
/// lies inside every box the library clips with, in the normal palette and in forced colours.
/// </summary>
/// <remarks>
/// <para>
/// A control that fills a strip, a row or a scroller has nowhere outside itself to draw a ring: the
/// strip's own overflow cuts it to a bar at the sides it touches. Each control is focused in turn
/// and the ring it draws — an outline, or a ring-shaped shadow — is compared with the padding box of
/// every ancestor that clips. Only an ancestor with a class of the library's is held to it: a
/// scroller an app writes with <c>sedna-scroll-*</c> utilities or an inline style is the app's to
/// pad.
/// </para>
/// <para>
/// In forced colours the same pass asks that something rings: an outline of two pixels or the
/// browser's own, on the control or the box round it or the part inside it. A selected item whose
/// selected outline hides the focus one is found here.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class FocusRingScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Scan = """
        (forced) => {
          const root = document.querySelector('.cat-main') ?? document.body;
          const sel = 'a[href], button:not([disabled]), input:not([type=hidden]):not([disabled]), select:not([disabled]), textarea:not([disabled]), summary, [tabindex]:not([tabindex="-1"]), [contenteditable="true"]';
          const els = [...root.querySelectorAll(sel)]
            .filter(e => e.checkVisibility({ checkVisibilityCSS: true }) && !e.closest('[inert], [hidden], template, .visually-hidden, .ex-code, pre.ex-pre, [data-sedna-toasts]'))
            .slice(0, 600);
          const name = e => e.tagName.toLowerCase() + ([...e.classList].filter(c => !/^(ri-|sedna-|ex-|cat-)/.test(c)).map(c => '.' + c).join(''));
          const snap = e => { const c = getComputedStyle(e); return c.outlineStyle + '|' + c.outlineWidth + '|' + c.outlineOffset + '|' + c.boxShadow; };
          const bearersOf = e => {
            const a = [e];
            let p = e.parentElement;
            for (let i = 0; i < 4 && p && p !== root; i++, p = p.parentElement) a.push(p);
            for (const d of e.querySelectorAll(':scope > *, :scope > * > *')) a.push(d);
            return a;
          };
          const extent = c => {
            let any = false, ext = 0;
            if (c.outlineStyle !== 'none' && parseFloat(c.outlineWidth) > 0) { any = true; ext = Math.max(ext, parseFloat(c.outlineOffset) + parseFloat(c.outlineWidth)); }
            if (c.boxShadow !== 'none') {
              for (const sh of c.boxShadow.split(/,(?![^(]*\))/)) {
                if (/inset/.test(sh)) continue;
                const n = (sh.replace(/rgba?\([^)]*\)|color\([^)]*\)/g, '').match(/-?[\d.]+px/g) || []).map(parseFloat);
                if (n.length >= 4 && n[0] === 0 && n[1] === 0 && n[2] === 0 && n[3] > 0) { any = true; ext = Math.max(ext, n[3]); }
              }
            }
            return { any, ext };
          };
          const isRing = c => c.outlineStyle === 'auto' || (c.outlineStyle !== 'none' && parseFloat(c.outlineWidth) >= 2);
          const out = [];
          for (const el of els) {
            const bearers = bearersOf(el);
            const before = bearers.map(snap);
            el.scrollIntoView({ block: 'center', inline: 'center' });
            try { el.focus({ preventScroll: true }); } catch { /* not focusable here */ }
            if (document.activeElement !== el) continue;
            const after = bearers.map(snap);
            const changed = bearers.filter((b, i) => before[i] !== after[i]);
            const key = name(el) + (el.id ? '#' + el.id : '');
            if (forced) {
              const rings = changed.some(b => isRing(getComputedStyle(b)))
                || bearers.some(b => isRing(getComputedStyle(b, '::after')) || isRing(getComputedStyle(b, '::before')));
              if (!rings) out.push(key + ': nothing rings in forced colours (' + before[0] + ' => ' + after[0] + ')');
            }
            for (const b of changed) {
              const r = extent(getComputedStyle(b));
              if (!r.any) continue;
              const rect = b.getBoundingClientRect();
              const ring = { l: rect.left - r.ext, t: rect.top - r.ext, r: rect.right + r.ext, b: rect.bottom + r.ext };
              for (let p = b.parentElement; p && p !== document.documentElement; p = p.parentElement) {
                if (![...p.classList].some(c => !/^(sedna-|ex-|cat-)/.test(c)) || /overflow/.test(p.getAttribute('style') || '')) continue;
                const c = getComputedStyle(p);
                const clipX = c.overflowX !== 'visible' || /paint|strict|content/.test(c.contain);
                const clipY = c.overflowY !== 'visible' || /paint|strict|content/.test(c.contain);
                if (!clipX && !clipY) continue;
                const pr = p.getBoundingClientRect();
                const box = { l: pr.left + p.clientLeft, t: pr.top + p.clientTop, r: pr.left + p.clientLeft + p.clientWidth, b: pr.top + p.clientTop + p.clientHeight };
                // Only a control that sits wholly inside the box: one that is cut anyway is the box's to scroll.
                if (!(rect.left >= box.l - 0.5 && rect.right <= box.r + 0.5 && rect.top >= box.t - 0.5 && rect.bottom <= box.b + 0.5)) continue;
                const sides = [];
                if (clipX && ring.l < box.l - 0.75) sides.push('start ' + (box.l - ring.l).toFixed(1));
                if (clipX && ring.r > box.r + 0.75) sides.push('end ' + (ring.r - box.r).toFixed(1));
                if (clipY && ring.t < box.t - 0.75) sides.push('top ' + (box.t - ring.t).toFixed(1));
                if (clipY && ring.b > box.b + 0.75) sides.push('bottom ' + (ring.b - box.b).toFixed(1));
                if (sides.length) { out.push(key + ': its ring (' + name(b) + ') is cut by ' + name(p) + ' at ' + sides.join(', ')); break; }
              }
            }
            el.blur();
          }
          return [...new Set(out)];
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Every_control_rings_and_no_ring_is_cut_by_the_box_it_sits_in(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var problems = new List<string>();
        foreach (var forced in BrowserEngine.EmulatesForcedColors ? new[] { false, true } : [false])
        {
            var context = await app.Browser!.NewContextAsync(new()
            {
                ViewportSize = new() { Width = 1280, Height = 900 },
                ReducedMotion = ReducedMotion.Reduce,
                ForcedColors = forced ? ForcedColors.Active : ForcedColors.None,
            });
            try
            {
                var page = await context.NewPageAsync();
                await app.GotoInteractiveAsync(page, route);
                await Js.Settle(page);
                // A key first, so the script's focus is the keyboard's: :focus-visible matches after one.
                await page.Keyboard.PressAsync("Shift");
                problems.AddRange((await page.EvaluateAsync<string[]>(Scan, forced)).Select(p => $"{(forced ? "forced colours" : "normal")}: {p}"));
            }
            finally { await context.CloseAsync(); }
        }

        Assert.True(problems.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, problems.Distinct())}");
    }
}
