namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// Whether the focused element is clear of every box that sticks or is fixed: no part of it, top,
/// middle or foot, is painted over by one that does not hold it. Partly covered counts, so a reach
/// that is too short by half is found.
/// </summary>
public static class FocusReach
{
    /// <summary>A script returning an empty string, or what covers the focused element.</summary>
    public const string Covered = """
        () => {
          const el = document.activeElement;
          if (!el || el === document.body) return '';
          const r = el.getBoundingClientRect();
          if (r.width === 0 || r.height === 0 || !el.checkVisibility({ checkVisibilityCSS: true })) return '';
          const scroller = document.getElementById('scroller');
          const clip = scroller ? scroller.getBoundingClientRect() : { top: 0, bottom: innerHeight };
          const top = Math.max(0, clip.top), bottom = Math.min(innerHeight, clip.bottom);
          // An element taller than half the room cannot clear both edges.
          if (r.height > (bottom - top) / 2) return '';
          const name = e => e.tagName.toLowerCase() + ([...e.classList].filter(c => !/^(ri-|sedna-|ex-|cat-)/.test(c)).map(c => '.' + c).join(''));
          const over = e => { for (let p = e; p && p !== document.documentElement; p = p.parentElement) { const s = getComputedStyle(p).position; if (s === 'sticky' || s === 'fixed') return p; } return null; };
          const x = Math.min(Math.max(r.left, 0) + Math.min(r.width / 2, 8), innerWidth - 1);
          // Two pixels in from each edge: a part that overlaps by a sub-pixel of a fractional layout is not a cover.
          for (const y of [r.top + 2, (r.top + r.bottom) / 2, r.bottom - 2]) {
            if (y < top || y > bottom) continue;
            const hit = document.elementFromPoint(x, y);
            if (!hit || el === hit || el.contains(hit) || hit.contains(el)) continue;
            const cover = over(hit);
            if (cover && !cover.contains(el)) return name(el) + (el.id ? '#' + el.id : '') + ' is under ' + name(cover) + ' at ' + Math.round(y - r.top) + 'px of its ' + Math.round(r.height);
          }
          return '';
        }
        """;
}
