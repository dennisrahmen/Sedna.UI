using System.Globalization;
using Deque.AxeCore.Commons;
using Microsoft.Playwright;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Every text on every page holds its contrast, dark and light, each with the colour-blind palette
/// and with high contrast.
/// </summary>
/// <remarks>
/// <para>
/// axe-core's own rule, made to look at the whole page. It passes over what is outside the
/// viewport's scroller, so the viewport is as tall as the page; it gives up on text over a
/// gradient, so the scrollers' shadows, which lie at their edges, are taken off; and it reports
/// an error of its own as merely incomplete, which fails here.
/// </para>
/// <para>
/// What it still cannot judge — text over a picture, a covered cell — it lists as incomplete. The
/// share of the page's text it did judge is held to <see cref="Judged"/>, so a change that hides
/// the page from it is a failure rather than a pass. Text in a disabled control, text for a
/// screen reader alone, text scrolled out of its box and an SVG's text are not counted: axe judges
/// none of them.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class ContrastScanTests(CatalogueAppFixture app)
{
    /// <summary>The least share of a page's text that has to be judged. The page with the most text over a gradient of its own is some way above it.</summary>
    private const double Judged = 0.8;

    /// <summary>The bad colour pairs a page shows on purpose, as the thing it explains.</summary>
    private const string ShownBadPage = "/theme-builder", ShownBad = ".cat-pair-sample";

    private sealed record Mode(string Variant, bool ColourBlind, bool HighContrast)
    {
        public override string ToString() => Variant + (ColourBlind ? ", colour-blind" : "") + (HighContrast ? ", high contrast" : "");
    }

    private static readonly Mode[] Modes =
        [.. from variant in new[] { "dark", "light" } from cvd in new[] { false, true } from more in new[] { false, true } select new Mode(variant, cvd, more)];

    // Properties, not a primary constructor: Playwright makes the object before it fills it.
    private sealed record Failure
    {
        public string Target { get; init; } = "";
        public string Text { get; init; } = "";
        public string Ink { get; init; } = "";
        public string Fill { get; init; } = "";
        public double Ratio { get; init; }
        public string Needed { get; init; } = "";
    }

    private sealed record Result
    {
        public string[] Errors { get; init; } = [];
        public Failure[] Failures { get; init; } = [];
        public int Texts { get; init; }
        public int Judged { get; init; }
        public string[] Unjudged { get; init; } = [];
    }

    /// <summary>Whether every surface with text of its own has started: its module writes a state on the element, and until then a locked pad looks like an open one.</summary>
    private const string SurfacesStarted = """
        () => ['signature', 'crop', 'editor', 'qr', 'barcode', 'json-view', 'gantt', 'chart', 'graph'].every(name => [...document.querySelectorAll(`[data-${name}]`)]
          .every(el => { const state = el.getAttribute(`data-${name}-state`); return state && (state !== 'loading' || name === 'graph'); }))
        """;

    /// <summary>Makes the page hold still and lets axe see all of it: no transition, and no shadow at a scroller's edge.</summary>
    private const string Prepare = """
        () => {
          const sheet = new CSSStyleSheet();
          sheet.replaceSync('*, *::before, *::after { transition: none !important; }');
          document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
          for (const el of document.querySelectorAll('*'))
            if (getComputedStyle(el).animationName.includes('sedna-scroll-edge')) el.style.setProperty('background-image', 'none', 'important');
        }
        """;

    private const string Scan = """
        async ({ variant, colourBlind, highContrast, exempt }) => {
          const root = document.documentElement;
          root.setAttribute('data-variant', variant);
          if (colourBlind) root.setAttribute('data-cvd', '1'); else root.removeAttribute('data-cvd');
          if (highContrast) root.setAttribute('data-contrast', 'more'); else root.removeAttribute('data-contrast');
          await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));

          // A single character is text here: a count, a day of the month.
          const options = { ...axe._audit.checks['color-contrast'].options, ignoreLength: true };
          const result = await axe.run({ include: document, exclude: [exempt] },
            { runOnly: { type: 'rule', values: ['color-contrast'] }, checks: { 'color-contrast': { options } }, elementRef: true, iframes: false });

          const name = el => el.tagName.toLowerCase() + [...el.classList].map(c => '.' + c).join('');
          const judged = new Set([...result.passes, ...result.violations].flatMap(r => r.nodes).map(n => n.element));

          const shown = (el, box) => {
            const x = box.left + box.width / 2, y = box.top + box.height / 2;
            for (let e = el; e && e !== document.body; e = e.parentElement) {
              const style = getComputedStyle(e);
              // Hidden from sight and kept for a screen reader, as a chart's table is.
              if (style.clipPath.startsWith('inset(50%')) return false;
              if (style.overflowX === 'visible' && style.overflowY === 'visible') continue;
              const r = e.getBoundingClientRect();
              if (x < r.left || x > r.right || y < r.top || y > r.bottom) return false;
            }
            return true;
          };
          const texts = new Set();
          const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          for (let n; (n = walker.nextNode());) {
            const el = n.parentElement;
            if (!n.nodeValue.trim() || texts.has(el) || !el.checkVisibility({ opacityProperty: true, visibilityProperty: true })) continue;
            if (el.closest(`script, style, svg, .visually-hidden, .skip-link, [inert], :disabled, [aria-disabled="true"], ${exempt}`)) continue;
            const range = document.createRange();
            range.selectNodeContents(n);
            const box = range.getBoundingClientRect();
            if (box.width >= 2 && box.height >= 2 && shown(el, box)) texts.add(el);
          }
          const missed = [...texts].filter(el => !judged.has(el));

          return {
            errors: result.incomplete.filter(r => r.error).map(r => r.error.message),
            failures: result.violations.flatMap(r => r.nodes).map(n => {
              const d = n.any[0].data;
              return { target: n.target.join(' '), text: n.element.textContent.trim().slice(0, 40), ink: d.fgColor, fill: d.bgColor, ratio: d.contrastRatio, needed: d.expectedContrastRatio };
            }),
            texts: texts.size,
            judged: texts.size - missed.length,
            unjudged: missed.slice(0, 10).map(name),
          };
        }
        """;

    [BrowserTheory]
    [MemberData(nameof(RoutedPages.ScannedAsTheoryData), MemberType = typeof(RoutedPages))]
    public async Task Every_text_holds_its_contrast_in_every_theme(string route)
    {
        if (route.Length == 0) return;
        var context = await app.Browser.NewContextAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);

            // As tall as the page: the frame's scroller, and what is around it.
            var height = await page.EvaluateAsync<int>("() => { const s = document.querySelector('.page') ?? document.scrollingElement; return Math.ceil(s.scrollHeight + innerHeight - s.clientHeight); }");
            await page.SetViewportSizeAsync(1280, height);
            await page.WaitForFunctionAsync(SurfacesStarted);
            await Js.Run(page, Prepare);
            await page.EvaluateAsync<object?>($"() => {{ {new BundledAxeScriptProvider().GetScript()}\n }}");

            if (route == ShownBadPage) Assert.NotEqual(0, await page.Locator(ShownBad).CountAsync());

            var problems = new List<string>();
            var failures = new List<(Failure Failure, Mode Mode)>();
            foreach (var mode in Modes)
            {
                var result = await page.EvaluateAsync<Result>(Scan,
                    new { variant = mode.Variant, colourBlind = mode.ColourBlind, highContrast = mode.HighContrast, exempt = ShownBad });
                problems.AddRange(result.Errors.Select(e => $"{mode}: the scan itself failed: {e}"));
                if (result.Judged < Judged * result.Texts || result.Texts == 0)
                    problems.Add($"{mode}: only {result.Judged} of {result.Texts} texts could be judged; not {string.Join(", ", result.Unjudged)}");
                failures.AddRange(result.Failures.Select(f => (f, mode)));
            }

            problems.AddRange(failures
                .GroupBy(f => f.Failure, f => f.Mode)
                .Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Key.Target} \"{g.Key.Text}\": {g.Key.Ink} on {g.Key.Fill} is {g.Key.Ratio}:1, not {g.Key.Needed} ({string.Join("; ", g)})")));
            Assert.True(problems.Count == 0, $"{route}:\n  " + string.Join("\n  ", problems));
        }
        finally { await context.CloseAsync(); }
    }
}
