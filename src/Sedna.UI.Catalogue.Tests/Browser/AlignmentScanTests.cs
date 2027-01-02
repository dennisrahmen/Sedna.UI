using System.Drawing;
using Microsoft.Playwright;
using Xunit.Abstractions;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// Everything the catalogue shows sits on its centre line: in every row that centres its
/// items, each item is painted on one line, and a box that holds one line of text paints it
/// in its middle — on every page, in every density and in both directions.
/// </summary>
/// <remarks>
/// <para>
/// Measured on the paint, read from screenshots at four device pixels per CSS pixel, because
/// the boxes can all be centred while what is drawn in them is not: a glyph sits where its
/// font puts it inside its line, an icon font and a text font differently.
/// </para>
/// <para>
/// Before measuring, every letter on the page is drawn as a capital H and every icon as a
/// filled circle. A word's own shape — a descender, a lowercase line — and an icon's own
/// drawing are what the designer chose; the line they are set on is what the library
/// chooses, and that is what this holds.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
public class AlignmentScanTests(CatalogueAppFixture app, ITestOutputHelper output)
{
    /// <summary>
    /// How far from its centre line a drawing may land: a pixel. Both engines trim a line to
    /// its font's cap height rounded to a pixel and draw the glyph at the exact one, place a
    /// table cell's content on a whole pixel, and set a line of text on a whole pixel where its
    /// box falls between pixels — Chromium always, WebKit on Linux and in some layouts on
    /// Apple's platforms — so a word can land up to a pixel from where the rules put it.
    /// </summary>
    private static double Tolerance => 1.0 + Measured;

    /// <summary>What the measurement itself is good to: a sixteenth of a pixel.</summary>
    private const double Measured = 1.0 / 16;

    /// <summary>
    /// The variants one page is measured in: its density and its direction. Chromium measures all six. WebKit measures each density
    /// once, the direction alternating, because a picture of a page is its dearest step there and a direction does not change where a
    /// line sits in its box: the stylesheet's direction rules are measured in every density by Chromium, and each direction is still
    /// measured by WebKit.
    /// </summary>
    private static readonly (string Density, string Dir)[] VariantList = BrowserEngine.IsWebKit
        ? [("comfortable", "ltr"), ("compact", "rtl"), ("touch", "ltr")]
        : [.. from dir in new[] { "ltr", "rtl" } from density in new[] { "comfortable", "compact", "touch" } select (density, dir)];

    /// <summary>
    /// One case per page, so each lasts seconds and a failure names its page: the whole
    /// catalogue in one case outran the test host's hang timeout on a slow runner. The page is
    /// loaded once and measured in every variant, set on it in turn.
    /// </summary>
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private sealed record Box(string Kind, string Label, double X, double Y, double W, double H, int K, int[]? Fg = null, double[]? Line = null)
    {
        /// <summary>The same box where its element stands now, <paramref name="dy"/> lower.</summary>
        public Box Shifted(double dy, double dx = 0) => this with { X = X + dx, Y = Y + dy, Line = Line is [var t, var b] ? [t + dy, b + dy] : null };
    }
    private sealed record Row(string Path, double Centre, Box[] Items);
    private sealed record Scan(Row[] Rows, Box[] Boxes, string[] Bare, string[] Silent, double MaxScroll, string Fight);

    /// <summary>How often a page moved while it was measured and was measured again, over the run.</summary>
    private static int _remeasured;

    private static void CountMeasuredAgain() => Interlocked.Increment(ref _remeasured);

    /// <summary>
    /// Text that something puts back whenever it differs from its value, as a slider's readout is, is
    /// drawn and put back without end. The scan stops drawing it and names it, within seconds, rather
    /// than leaving the page's script busy for ever.
    /// </summary>
    [BrowserFact]
    public async Task Text_that_is_put_back_as_fast_as_it_is_drawn_is_named_and_does_not_hang_the_scan()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 }, BypassCSP = true });
        try
        {
            var page = await context.NewPageAsync();
            await Open(page, "/badge");
            await Js.Run(page, """
                () => {
                  const el = document.createElement('p');
                  el.id = 'alignment-fight';
                  el.textContent = '85';
                  document.body.prepend(el);
                  new MutationObserver(() => { if (el.textContent !== '85') el.textContent = '85'; })
                    .observe(document.documentElement, { childList: true, subtree: true, characterData: true });
                }
                """);
            await PageScroll.Install(page);
            var run = page.EvaluateAsync<string>(Scanner, new { density = "comfortable", dir = "ltr" });
            string json;
            try { json = await run.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (TimeoutException) { throw Xunit.Sdk.FailException.ForFailure("the scan did not return: the page is still busy with text put back as it is drawn"); }
            var scan = System.Text.Json.JsonSerializer.Deserialize<Scan>(json,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
            Assert.Equal("p.", scan.Fight);
        }
        finally { await context.CloseAsync(); }
    }

    /// <summary>
    /// A paragraph in many pieces of text — a label Razor writes in parts — is drawn once when the scan
    /// starts, which is a pass and not a fight: only text put back round after round is reported.
    /// </summary>
    [BrowserFact]
    public async Task A_still_paragraph_of_many_pieces_of_text_is_not_a_fight()
    {
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 }, BypassCSP = true });
        try
        {
            var page = await context.NewPageAsync();
            await Open(page, "/badge");
            // Comments between the pieces keep them apart: the scan joins neighbouring text.
            await Js.Run(page, """
                () => {
                  const el = document.createElement('p');
                  for (let i = 0; i < 60; i++) { el.append(document.createTextNode('piece ' + i + ' ')); el.append(document.createComment('')); }
                  document.body.prepend(el);
                }
                """);
            await PageScroll.Install(page);
            var scan = System.Text.Json.JsonSerializer.Deserialize<Scan>(
                await page.EvaluateAsync<string>(Scanner, new { density = "comfortable", dir = "ltr" }),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
            Assert.Equal("", scan.Fight);
        }
        finally { await context.CloseAsync(); }
    }

    // The trait is the scan's alone: the self-tests beside it walk no page list, so they run once with the
    // catalogue's other tests and not again in every shard.
    [BrowserTheory]
    [Trait(ScanKind.Name, ScanKind.Scan)]
    [MemberData(nameof(Pages))]
    public async Task Every_row_and_every_box_paints_on_its_centre_line(string route)
    {
        if (route.Length == 0) return;
        var problems = await Walk(route, null, null);
        var report = string.Join(Environment.NewLine, problems);
        Assert.True(problems.Count == 0, $"{problems.Count} off their centre line:{Environment.NewLine}{report}");
    }

    /// <summary>
    /// A badge's text put about 1.5px below its middle is little and past the tolerance: such badges are findings, as those far off are.
    /// </summary>
    [BrowserFact]
    public async Task A_badge_one_and_a_half_pixels_low_is_reported()
    {
        var seen = new Dictionary<string, List<string>>();
        // Chromium draws text on a whole pixel, so badges that all stand at the same fraction of one are all a pixel low or all two, and
        // which it is depends on the platform's font. Each stands at an eighth of a pixel of its own, so what is drawn is spread over the
        // pixel around 1.4, and some of them are past the tolerance on every platform.
        var spread = Fixture.Replace(".map(e => e.cloneNode(true))",
            ".map((e, i) => { const c = e.cloneNode(true); c.style.position = 'relative'; c.style.top = i / 8 + 'px'; return c; })", StringComparison.Ordinal);
        Assert.NotEqual(Fixture, spread);
        var problems = await Walk("/badge", Shift.Replace("2.8", "1.4", StringComparison.Ordinal), seen, Badge, spread, variants: 2);
        var found = problems.Count(p => p.Contains("from the middle of its box", StringComparison.Ordinal) || p.Contains("from the row's centre line", StringComparison.Ordinal));
        Assert.True(found >= 5, $"only {found} findings for badges about 1.5px low.");
    }

    /// <summary>
    /// The mutation that proves the scan reports every box and not some: the text of every badge on the page is
    /// put 2.8px below its middle, and each badge the scan collected is a finding, in each variant. Boxes
    /// that a neighbour or an ancestor's painting made look right or wrong in the page as it stands are
    /// judged alone, one box at a time, and only that box.
    /// </summary>
    [BrowserFact]
    public async Task A_badge_whose_text_stands_below_its_middle_is_reported_every_time()
    {
        var seen = new Dictionary<string, List<string>>();
        var problems = await Walk("/badge", Shift, seen, Badge, Fixture, variants: 2);
        Assert.NotEmpty(seen);
        foreach (var (variant, labels) in seen)
        {
            Assert.True(labels.Count >= 5, $"[{variant}] only {labels.Count} badges were collected: the scan has stopped finding them.");
            var lines = problems.Where(p => p.StartsWith($"[{variant}] ", StringComparison.Ordinal) && p.Contains("from the middle of its box", StringComparison.Ordinal)).ToList();
            var missing = labels.GroupBy(l => l).SelectMany(g => Enumerable.Repeat(g.Key, Math.Max(0, g.Count() - lines.Count(p => p.Contains($" {g.Key}: ", StringComparison.Ordinal))))).ToList();
            Assert.True(missing.Count == 0, $"[{variant}] {labels.Count - missing.Count} of {labels.Count} badges were reported; not reported:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
        }
    }

    /// <summary>
    /// The page cut down to what the self-test is about: eight of its text-only badges in one row. Scanning and measuring the whole page
    /// in every variant proves nothing more about whether a badge that stands low is reported, and costs minutes in WebKit.
    /// </summary>
    private const string Fixture = """
        () => {
          const badges = [...document.querySelectorAll('#main .badge')].filter(e => !e.children.length && e.textContent.trim()).slice(0, 8).map(e => e.cloneNode(true));
          const row = document.createElement('div');
          row.className = 'sedna-row';
          row.append(...badges);
          document.querySelector('#main').replaceChildren(row);
        }
        """;

    /// <summary>A badge that is only text: the segment of its path that names it, however its modifiers are spelled.</summary>
    private static readonly System.Text.RegularExpressions.Regex Badge = new(@"(^|\s)(span|button|a)\.badge(\.[\w-]+)*$", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Every badge that is only text gets 2.8px more padding above it and as much less margin below, so its box is the same size and place and its text stands 2.8px lower in it.</summary>
    private const string Shift = """
        () => {
          for (const e of document.querySelectorAll('.badge')) {
            if (e.children.length) continue;
            const cs = getComputedStyle(e);
            e.style.setProperty('padding-top', (parseFloat(cs.paddingTop) + 2.8) + 'px', 'important');
            e.style.setProperty('margin-bottom', (parseFloat(cs.marginBottom) - 2.8) + 'px', 'important');
          }
        }
        """;

    /// <summary>
    /// A label painted transparent is named and not measured only where `aria-busy="true"` makes it so, on purpose.
    /// Anywhere else it is a finding, and text a busy element does paint is measured like any other.
    /// </summary>
    [BrowserFact]
    public async Task The_busy_rule_hides_nothing_that_a_page_could_get_wrong()
    {
        const string transparent = """
            () => {
              const host = document.createElement('div');
              host.innerHTML = '<div class="sedna-row" style="display:flex; align-items:center; gap:8px; padding:8px"><span style="-webkit-text-fill-color: transparent">Hidden</span><span class="badge">Beside</span></div>';
              document.querySelector('#main').prepend(host);
            }
            """;
        var problems = await Walk("/badge", null, null, null, $"() => {{ ({Fixture})(); ({transparent})(); }}", variants: 1);
        Assert.Contains(problems, p => p.Contains("paints nothing", StringComparison.Ordinal));

        const string painted = """
            () => {
              const host = document.createElement('div');
              host.innerHTML = '<button class="btn" type="button" aria-busy="true"><span style="-webkit-text-fill-color: currentcolor; margin-top:14px">Painted</span><i class="ri-send-plane-line" style="-webkit-text-fill-color: currentcolor"></i></button>';
              document.querySelector('#main').prepend(host);
            }
            """;
        problems = await Walk("/badge", null, null, null, $"() => {{ ({Fixture})(); ({painted})(); }}", variants: 1);
        Assert.Contains(problems, p => p.Contains("from the row's centre line", StringComparison.Ordinal) && p.Contains("button.btn", StringComparison.Ordinal));
    }

    /// <summary>A badge that moves half a pixel further down in every frame, from its first load on or in its first load alone.</summary>
    private static string Moving(string when) => $$"""
        () => {
          const loads = Number(sessionStorage.getItem('alignment-loads') || 0) + 1;
          sessionStorage.setItem('alignment-loads', loads);
          if (!({{when}})) return;
          const badge = document.querySelector('#main .badge');
          badge.style.position = 'relative';
          let down = 0;
          const step = () => { badge.style.top = (down += 0.5) + 'px'; requestAnimationFrame(step); };
          step();
        }
        """;

    /// <summary>A page that moves while it is measured is loaded and measured again, and what is reported is the page as it then stands.</summary>
    [BrowserFact]
    public async Task A_page_that_moves_while_it_is_measured_is_measured_again()
    {
        var before = _remeasured;
        var problems = await Walk("/badge", Moving("loads === 1"), null, null, Fixture, variants: 1);
        Assert.Equal(before + 1, _remeasured);
        Assert.DoesNotContain(problems, p => p.Contains("kept moving", StringComparison.Ordinal));
    }

    /// <summary>A page that never stands still is a finding that names what moved, and not an error in the scan.</summary>
    [BrowserFact]
    public async Task A_page_that_never_stands_still_is_reported_with_what_moved()
    {
        var problem = Assert.Single(await Walk("/badge", Moving("true"), null, null, Fixture, variants: 1));
        Assert.Contains("the page kept moving while it was measured", problem, StringComparison.Ordinal);
        Assert.Contains("badge", problem, StringComparison.Ordinal);
    }

    /// <summary>A page that gets shorter after it was read — a chart that draws into less room — ends where it ends, with something on it that is never shown whole.</summary>
    [BrowserFact]
    public async Task A_page_that_gets_shorter_while_it_is_measured_comes_to_an_end()
    {
        const string tall = """
            () => {
              const host = document.createElement('div');
              host.innerHTML = '<div style="height:6px; overflow:hidden"><span class="badge">Cut</span></div><div id="alignment-spacer" style="height:4000px"></div>';
              document.querySelector('#main').append(host);
            }
            """;
        var walk = Walk("/badge", "() => document.getElementById('alignment-spacer').remove()", null, null, $"() => {{ ({Fixture})(); ({tall})(); }}", variants: 1);
        try { await walk.WaitAsync(TimeSpan.FromSeconds(60)); }
        catch (TimeoutException) { throw Xunit.Sdk.FailException.ForFailure("the scan goes on down a page that has ended"); }
    }

    /// <summary>An item that grows about its middle after the page was read — a legend's key that takes on its pattern — moves no centre line.</summary>
    [BrowserFact]
    public async Task An_item_that_grows_about_its_middle_moves_no_centre_line()
    {
        const string row = """
            () => {
              const host = document.createElement('div');
              host.innerHTML = '<div class="alignment-grows" style="display:flex; align-items:center; gap:8px; height:40px"><span id="alignment-key" style="width:10px; height:10px; background:currentcolor"></span><span>Hardware</span></div>';
              document.querySelector('#main').prepend(host);
            }
            """;
        var problems = await Walk("/badge", "() => { const k = document.getElementById('alignment-key'); k.style.width = k.style.height = '18px'; }", null, null,
            $"() => {{ ({Fixture})(); ({row})(); }}", variants: 1);
        Assert.DoesNotContain(problems, p => p.Contains("alignment-grows", StringComparison.Ordinal));
    }

    /// <summary>A word on a hatch of its own hue is measured by its letters, not by the stripes behind them.</summary>
    [BrowserFact]
    public async Task A_word_on_a_hatch_of_its_own_colour_is_measured_by_its_letters()
    {
        const string row = """
            () => {
              const host = document.createElement('div');
              host.innerHTML = '<div class="alignment-hatch" style="display:flex; align-items:center; gap:8px; height:40px; background:repeating-linear-gradient(0deg, color-mix(in srgb, currentcolor 40%, transparent) 0 14px, transparent 14px 40px)"><span style="width:10px; height:10px; background:currentcolor"></span><span style="line-height:36px">Tentative</span></div>';
              document.querySelector('#main').prepend(host);
            }
            """;
        var problems = await Walk("/badge", null, null, null, $"() => {{ ({Fixture})(); ({row})(); }}", variants: 1);
        Assert.DoesNotContain(problems, p => p.Contains("alignment-hatch", StringComparison.Ordinal));
    }

    private async Task<List<string>> Walk(string route, string? mutate, Dictionary<string, List<string>>? seen, System.Text.RegularExpressions.Regex? match = null, string? before = null, int variants = int.MaxValue)
    {
        var context = await app.Browser!.NewContextAsync(new()
        {
            DeviceScaleFactor = Ink.Scale,
            ViewportSize = new() { Width = 1280, Height = 900 },
            ReducedMotion = ReducedMotion.Reduce,
            // The scan draws with a style element of its own, which the page's policy would refuse.
            BypassCSP = true,
        });
        var problems = new List<string>();
        var timing = new List<string>();
        try
        {
            var page = await context.NewPageAsync();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await Open(page, route);
            if (before is not null) await Js.Run(page, before);
            timing.Add($"load {clock.ElapsedMilliseconds}ms");
            var variantsDone = 0;
            foreach (var (density, dir) in VariantList.Take(variants))
            {
                // A page that moves while it is measured — a render that lands between reading
                // the positions and taking the picture — is loaded and measured again from the start.
                List<string>? found = null;
                string? moved = null;
                for (var attempt = 0; attempt < 3 && found is null; attempt++)
                {
                    // A mutated page is loaded again for each variant: the mutation is the page's, not the variant's.
                    if (attempt > 0 || (mutate is not null && variantsDone > 0))
                    {
                        if (attempt > 0) CountMeasuredAgain();
                        await Open(page, route);
                        if (before is not null) await Js.Run(page, before);
                                }
                    clock.Restart();
                    // Back at the top, as a fresh page is: the scan reads where things are from there.
                    await PageScroll.Install(page);
                    await Js.Run(page, "() => window.sednaPage.reset()");
                    var scan = System.Text.Json.JsonSerializer.Deserialize<Scan>(
                        await page.EvaluateAsync<string>(Scanner, new { density, dir }),
                        new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
                    if (scan.Fight.Length > 0)
                    {
                        found = [$"{route}: text is rewritten as fast as the scan draws it, by {scan.Fight}"];
                        break;
                    }
                    // After the scan has read where everything stands: a page that changes under the scan, so what is drawn is
                    // not where the scan recorded the box.
                    if (mutate is not null) await Js.Run(page, mutate);
                    await Js.Settle(page);
                    if (seen is not null) seen[$"{density} {dir}"] = scan.Boxes.Where(b => match!.IsMatch(b.Label)).Select(b => b.Label).ToList();
                    var scanned = clock.ElapsedMilliseconds;
                    var outcome = await Measure(page, scan, route);
                    (found, moved) = (outcome.Found, outcome.Moved);
                    // Every row and box collected was measured or is named with why it cannot be shown, so a scan that stops early fails.
                    // A measurement that stopped, because the page moved or a word was left on it, has no such count.
                    if (outcome.Unshown is { } unshown)
                    {
                        if (found is not null && outcome.Judged + unshown.Count != scan.Rows.Length + scan.Boxes.Length)
                            found.Add($"{route}: {scan.Rows.Length + scan.Boxes.Length - outcome.Judged - unshown.Count} of {scan.Rows.Length + scan.Boxes.Length} rows and boxes were neither measured nor named as never shown");
                        if (unshown.Count > 0) timing.Add($"{density}/{dir} never shown whole: {string.Join(" | ", unshown.Take(3))}");
                    }
                    timing.Add($"{density}/{dir} judged {outcome.Judged} of {scan.Rows.Length + scan.Boxes.Length}, alone {outcome.Alone} in {outcome.AloneMs}ms, scan {scanned}ms measure {clock.ElapsedMilliseconds - scanned}ms{(attempt > 0 ? $" (attempt {attempt + 1})" : "")}");
                    if (found is not null) found.InsertRange(0, scan.Bare.Select(b => $"{route} {b}: a bare word beside an element"));
                }

                variantsDone++;
                if (found is null) problems.Add($"{route}: the page kept moving while it was measured — {moved}");
                else problems.AddRange(found.Select(p => $"[{density} {dir}] {p}"));
            }
            await page.CloseAsync();
        }
        finally { await context.CloseAsync(); }

        output.WriteLine($"{route}: {string.Join("; ", timing)}; pages measured again so far: {_remeasured}");
        return problems;
    }

    /// <summary>
    /// The circuit is connected before the scan: its first render replaces what the server
    /// rendered, so a scan before it has its letters turned back from H into the page's words —
    /// descenders and all — under the centre lines it recorded for the H's. A heavy page
    /// connects late enough for that to land mid-scan. The fonts are awaited by the scan
    /// itself, and a layout that still moves is caught by the measurement.
    /// </summary>
    private Task Open(IPage page, string route) => app.GotoInteractiveAsync(page, route);

    /// <summary>
    /// Where every measured element stands now: whether it is wholly in the viewport with
    /// nothing over it, and how far it has moved from where the scan read it — a sticky
    /// element moves with the scroll, and is measured where it is.
    /// </summary>
    private sealed record Where(double Y, double[][] Items, string[] Words);

    /// <summary>What is not drawn as H, and not counted as a word: text the page's own script keeps equal to a value.</summary>
    private const string Left = "script, style, pre, code, textarea, svg, [data-range-value], time[data-relative], time[data-countdown]";

    private const string Band = $$"""
        withWords => {
          const nodes = window.__alignNodes, at = window.__alignAt, pinned = window.__alignPinned;
          // Any text that still has a letter of its own: the scan draws every one as an H, so one left is a measurement of a word.
          // Read after the picture only: the read before it is for where things stand, and walking every text node is its longest step.
          const words = [];
          const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          for (let n = withWords ? walker.nextNode() : null; n; n = walker.nextNode()) {
            if (n.parentElement && n.parentElement.closest('{{Left}}')) continue;
            if (/[^\sH]/.test(n.data)) words.push(n.data.trim().slice(0, 30) + ' in ' + n.parentElement?.tagName.toLowerCase() + '.' + (n.parentElement?.className || ''));
          }
          return JSON.stringify({ y: window.__alignPos(), words, items: nodes.map((n, k) => {
            const r = n.getBoundingClientRect(), down = r.top + window.__alignPos() - at[k];
            // Last, how far its middle has moved: what grows about its middle in a row stands where it stood.
            return [window.__alignClear(n) ? 1 : 0, down, pinned[k], r.left + scrollX - window.__alignAtX[k], down + (r.height - window.__alignAtH[k]) / 2];
          }) });
        }
        """;

    /// <summary>
    /// Measured a viewport at a time, scrolled down the page: the viewport stays the size a
    /// reader has, so nothing sized by it moves, and no picture is larger than one screen —
    /// a whole tall page at four pixels to the pixel is more than a loaded runner's WebKit
    /// holds. Each element is measured in the first band that shows all of it, uncovered.
    /// </summary>
    /// <summary>What was found, or what moved while it was being measured.</summary>
    private sealed record Outcome(List<string>? Found, string? Moved, int Judged = 0, List<string>? Unshown = null, int Alone = 0, long AloneMs = 0);

    /// <summary>
    /// Decoding a picture and reading the paint out of it is the longest step of a band, and
    /// takes the CPU and not the browser: it runs beside the browser's next band, and a few at
    /// a time, because a decoded screenshot is tens of megabytes.
    /// </summary>
    private static readonly SemaphoreSlim Decoding = new(Math.Max(1, Environment.ProcessorCount / 2));

    private static async Task<Outcome> Measure(IPage page, Scan scan, string route)
    {
        var rows = scan.Rows.ToList();
        var boxes = scan.Boxes.ToList();
        var viewport = page.ViewportSize!.Height;
        var width = page.ViewportSize!.Width;
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        // One job per band: what the band's picture says about the rows and boxes it shows.
        var bands = new List<Task<List<string>>>();
        var suspects = new System.Collections.Concurrent.ConcurrentBag<Box>();
        var isolated = false;
        // The rows that were off in the page as it stands, each word of them measured again by its letters alone.
        var doubtful = new System.Collections.Concurrent.ConcurrentBag<Row>();
        var lettersOnly = false;
        try
        {
            double lastOrigin = 0;
            double[] lastShift = [];
            double[][]? lastItem = null;
            var judged = 0;
            // One band: the page scrolled as the script says, and what it shows measured.
            async Task<Outcome?> Take(string scroll, object at)
            {
                await Js.Run(page, scroll, at);
                // Alone, the boxes the page isolated together, which share no pixel.
                int[] chosen = isolated ? await page.EvaluateAsync<int[]>("() => window.__alignChosen") : [];
                await Js.Frames(page);
                async Task<Where> Read(bool words = true) => System.Text.Json.JsonSerializer.Deserialize<Where>(await page.EvaluateAsync<string>(Band, words), options)!;
                // The part of the viewport that holds what can be measured in this band, to the
                // pixel so a clipped picture is the same pixels as the whole one: nothing else
                // is read, and a picture is decoded in proportion to its area.
                RectangleF ClipOf(Where w)
                {
                    double x0 = width, y0 = viewport, x1 = 0, y1 = 0;
                    foreach (var b in rows.SelectMany(r => r.Items).Concat(boxes).Where(b => w.Items[b.K][0] > 0 && (!isolated || chosen.Contains(b.K))))
                    {
                        var at = b.Shifted(w.Items[b.K][1], w.Items[b.K][3]);
                        (x0, y0, x1, y1) = (Math.Min(x0, at.X), Math.Min(y0, at.Y - w.Y), Math.Max(x1, at.X + at.W), Math.Max(y1, at.Y - w.Y + at.H));
                    }
                    x0 = Math.Max(0, Math.Floor(x0) - 4); y0 = Math.Max(0, Math.Floor(y0) - 4);
                    x1 = Math.Min(width, Math.Ceiling(x1) + 4); y1 = Math.Min(viewport, Math.Ceiling(y1) + 4);
                    return x1 > x0 && y1 > y0 ? new((float)x0, (float)y0, (float)(x1 - x0), (float)(y1 - y0)) : new(0, 0, width, viewport);
                }
                async Task<byte[]> Shoot(Where w)
                {
                    var c = ClipOf(w);
                    return await page.ScreenshotAsync(new() { Clip = new() { X = c.X, Y = c.Y, Width = c.Width, Height = c.Height } });
                }
                // Taken again while the page moves between reading where things are and the picture,
                // so what is measured is the page as it stays. A pinned element that moved is
                // measured in a later band: WebKit moves one pinned to the viewport's bottom while it
                // takes the picture.
                var before = await Read(false);
                // Nothing in this band is wholly shown and uncovered: there is no picture to take.
                if (!rows.SelectMany(r => r.Items).Concat(boxes).Any(b => before.Items[b.K][0] > 0))
                {
                    lastOrigin = before.Y;
                    return null;
                }
                var clip = ClipOf(before);
                var shot = await Shoot(before);
                var after = await Read();
                double[] shift = [];
                (double d, int k) moved = default;
                for (var take = 0; ; take++)
                {
                    shift = before.Items.Zip(after.Items, (b, a) => Math.Max(Math.Abs(b[1] - a[1]), Math.Abs(b[3] - a[3]))).ToArray();
                    moved = shift.Select((d, k) => (d, k)).Where(x => before.Items[x.k][2] < 0.5).DefaultIfEmpty().MaxBy(x => x.d);
                    if (moved.d <= 0.1) break;
                    if (take == 2)
                    {
                        var what = scan.Rows.SelectMany(r => r.Items).Concat(scan.Boxes).First(b => b.K == moved.k);
                        return new(null, $"{what.Label} moved {moved.d:0.00}px");
                    }
                    before = after;
                    clip = ClipOf(before);
                    shot = await Shoot(before);
                    after = await Read();
                }

                // Alone, the glyph ink is what differs from the same picture with the box's text transparent.
                byte[]? bareShot = null;
                if (isolated || lettersOnly)
                {
                    var clear = isolated ? chosen : rows.SelectMany(r => r.Items).Where(i => i.Kind == "text").Select(i => i.K).ToArray();
                    await Js.Run(page, "({ k, on }) => window.__alignNoFill(k, on)", new { k = clear, on = true });
                    try
                    {
                        // A picture taken in the frame of the change can still be the one before it: what is painted
                        // in it is a box that has not been drawn yet, and the difference is then the whole box.
                        await Js.Frames(page);
                        bareShot = await Shoot(before);
                    }
                    finally { await Js.Run(page, "({ k, on }) => window.__alignNoFill(k, on)", new { k = clear, on = false }); }
                }

                // The scan draws every letter as an H: a word left on the page is measured as the word it is.
                if (after.Words.Length > 0)
                    return new([$"{route}: text still has letters of its own while it is measured: {string.Join(" ; ", after.Words.Take(5))}"], null);

                lastShift = shift; lastItem = before.Items;
                bool Clear(Box b) => before.Items[b.K][0] > 0 && shift[b.K] <= 0.1;
                var origin = before.Y;
                lastOrigin = origin;
                var here = before;
                var bare = bareShot;
                var unsure = lettersOnly ? null : doubtful;
                var picked = rows.Where(r => r.Items.All(Clear)).ToList();
                rows.RemoveAll(picked.Contains);
                // Alone, only the box that was brought forward is judged: the others are hidden by the isolation, so their
                // ink is not what is drawn and a picture of them says nothing.
                var boxed = boxes.Where(b => Clear(b) && (!isolated || chosen.Contains(b.K))).ToList();
                boxes.RemoveAll(boxed.Contains);
                judged += picked.Count + boxed.Count;
                bands.Add(Task.Run(async () =>
                {
                    await Decoding.WaitAsync();
                    try { return Judge(Ink.Png.Decode(shot), bare is null ? null : Ink.Png.Decode(bare), clip.X, origin + clip.Y, here, picked, boxed, route, isolated, suspects, unsure); }
                    finally { Decoding.Release(); }
                }));
                return null;
            }

            // Down the scroller the page scrolls in, a viewport at a time.
            for (double top = 0; rows.Count > 0 || boxes.Count > 0; top += viewport - 300)
            {
                // A stretch of page with nothing left to measure in it is not scrolled to and not pictured: the band goes to the
                // first row or box still waiting, less what a page can move one while it settles.
                var waiting = rows.SelectMany(r => r.Items).Concat(boxes).Min(b => b.Y);
                if (waiting - 150 > top) top = Math.Min(waiting - 150, scan.MaxScroll);
                if (await Take("y => window.__alignScrollTo(y)", top) is { } bad) return bad;
                // The end the page had when it was read, or the one it has: a page that got shorter since does not reach the first.
                if (lastOrigin >= scan.MaxScroll - 1 || lastOrigin < top - 1) break;
            }
            // What the bands left: a row or box inside a scroller of its own, or one a band never showed whole.
            // Each is brought to the middle of the viewport and measured there, or named with why it cannot be.
            var unshown = new List<string>();
            var again = new List<Box>();
            async Task<Outcome?> Drain(string show)
            {
                while (rows.Count > 0 || boxes.Count > 0)
                {
                    var (label, k) = rows.Count > 0 ? (rows[0].Path, rows[0].Items[0].K) : (boxes[0].Label, boxes[0].K);
                    var left = rows.Count + boxes.Count;
                    // Alone, every box still waiting is offered with this one: those that stand clear of it in view are measured in its picture.
                    if (await Take(show, isolated && rows.Count == 0 ? boxes.Select(b => b.K).ToArray() : k) is { } bad) return bad;
                    if (rows.Count + boxes.Count == left)
                    {
                        // A box that is covered is measured alone below; a row, or a box that cannot be shown alone, is named.
                        if (!isolated && rows.Count == 0) again.Add(boxes[0]);
                        else unshown.Add($"{label}: {await page.EvaluateAsync<string>("k => window.__alignWhy(k)", rows.Count > 0 && lastItem is not null ? rows[0].Items.Select(i => i.K).FirstOrDefault(i => lastItem[i][0] < 0.5, k) : k)} [shift {(k < lastShift.Length ? lastShift[k] : -1):0.00} item {(lastItem is null ? "-" : string.Join(",", lastItem[k]))}]");
                        if (rows.Count > 0) rows.RemoveAt(0); else boxes.RemoveAt(0);
                    }
                }
                return null;
            }
            if (await Drain("k => window.__alignShow(k)") is { } stopped) return stopped;
            // A row that was off in the page as it stands is measured again against a picture without its words: what
            // is painted behind a word in nearly its own colour — a hatch — is no part of it. Off again is a finding.
            await Task.WhenAll(bands);
            var rowsAgain = doubtful.ToList();
            rows.AddRange(rowsAgain);
            lettersOnly = true;
            if (await Drain("k => window.__alignShow(k)") is { } stoppedRows) return stoppedRows;
            judged -= rowsAgain.Count;
            // The boxes that were off in the page as it stands, and those a neighbour covers, each alone: nothing over
            // it, nothing round it painting. A box off alone too is a finding.
            await Task.WhenAll(bands);
            isolated = true;
            var aloneClock = System.Diagnostics.Stopwatch.StartNew();
            var alone = suspects.DistinctBy(b => b.K).ToList();
            boxes.AddRange(alone.Concat(again).DistinctBy(b => b.K));
            if (await Drain("ks => window.__alignIsolate(ks)") is { } stoppedAlone) return stoppedAlone;
            await Js.Run(page, "() => window.__alignRestore()");
            // A box measured twice is one judged box, or one named.
            judged -= alone.Count;
            return new((await Task.WhenAll(bands)).SelectMany(p => p).ToList(), null, judged, unshown, alone.Count, aloneClock.ElapsedMilliseconds);
        }
        finally
        {
            // A band still being read is waited for, so none runs on after its test has ended.
            foreach (var band in bands) await Task.WhenAny(band);
        }
    }

    /// <summary>What one band's picture says: the rows whose items are off their centre line and the boxes whose text is off its middle.</summary>
    private static List<string> Judge(Ink.Png image, Ink.Png? without, double left, double top, Where at, List<Row> rows, List<Box> boxes, string route, bool isolated, System.Collections.Concurrent.ConcurrentBag<Box> suspects,
        System.Collections.Concurrent.ConcurrentBag<Row>? doubtful)
    {
        var problems = new List<string>();
        Box Now(Box b) => b.Shifted(at.Items[b.K][1], at.Items[b.K][3]);
        foreach (var row in rows)
        {
            var items = row.Items.Select(i => i.Kind == "box" ? i.Shifted(at.Items[i.K][4], at.Items[i.K][3]) : Now(i)).ToList();
            var centre = row.Centre + at.Items[row.Items[0].K][4];
            // A word and an icon are measured on what is drawn; anything else — an avatar, a
            // ring, a pill — on its box, since what it draws inside is its own design.
            var measured = items
                .Select(i => (Item: i, Ink: i.Kind == "box" ? [i.Y, i.Y + i.H] : Paint(image, i.Kind == "text" ? without : null, left, top, i)))
                .ToList();
            // An item with nothing painted has no centre: it is named, not left out of a row that is then judged without it.
            foreach (var (item, none) in measured.Where(m => m.Ink is null))
                problems.Add($"{route} {row.Path}: {item.Kind} {item.Label} paints nothing, so where it stands cannot be measured");
            var centres = measured
                .Where(m => m.Ink is not null)
                .Select(m => (m.Item, Centre: Ink.Centre(m.Ink!)))
                .ToList();
            if (centres.Count < 2) continue;
            var off = centres.Where(c => Math.Abs(c.Centre - centre) > Tolerance).ToList();
            if (off.Count > 0 && doubtful is not null) doubtful.Add(row);
            else if (off.Count > 0)
                problems.Add($"{route} {row.Path}: "
                    + string.Join(", ", off.Select(c => $"{c.Item.Kind} {c.Item.Label} {c.Centre - centre:+0.00;-0.00} at ({c.Item.X:0}, {c.Item.Y:0})"))
                    + " from the row's centre line");
        }

        foreach (var box in boxes)
        {
            var now = Now(box);
            var ink = Paint(image, without, left, top, now);
            if (ink is null)
            {
                // Nothing of its text is painted — text drawn in a transparent colour, or one clipped away — so it
                // has no centre to judge. In the page as it stands it is measured again alone, where it is a finding
                // if it is still not there: a box that is not measured is never counted as judged.
                if (!isolated) suspects.Add(box);
                else problems.Add($"{route} {box.Label}: nothing of its text is painted, so where it stands cannot be measured (box {now.Y:0.00}+{now.H:0.00}, fg {(now.Fg is null ? "-" : string.Join(",", now.Fg))})");
                continue;
            }
            var delta = Ink.Centre(ink) - (now.Y + now.H / 2);
            if (Math.Abs(delta) <= Tolerance) continue;
            // Off in the page as it stands: measured again alone, because what is drawn over or round the box — a
            // neighbour that overlaps it, a status dot on its corner — is ink of its own in the picture. Off alone too is a finding.
            if (!isolated) suspects.Add(box);
            else problems.Add($"{route} {box.Label}: its text is {delta:+0.00;-0.00}px from the middle of its box (box {now.Y:0.00}+{now.H:0.00}, line {(now.Line is [var l0, var l1] ? $"{l0:0.00}..{l1:0.00}" : "-")}, ink {string.Join(",", ink.Select(v => v.ToString("0.0")))}, fg {(now.Fg is null ? "-" : string.Join(",", now.Fg))})");
        }
        return problems;
    }

    /// <summary>
    /// What is drawn in an item: a pixel in from its top and bottom, where its own
    /// antialiased edge is, within its word's line, and across the middle three fifths of
    /// the word, clear of the curve of a rounded end — a pill's radius reaches further in
    /// than its padding — and counting only the word's own colour.
    /// </summary>
    private static double[]? Paint(Ink.Png image, Ink.Png? without, double left, double top, Box b)
    {
        // Within the word's own line, as layout placed it, and two pixels either side: what is
        // drawn there is the word, and the box's middle is still what it is measured against.
        var y0 = b.Y + 1;
        var y1 = b.Y + b.H - 1;
        if (b.Line is [var lt, var lb]) (y0, y1) = (Math.Max(y0, lt - 2), Math.Min(y1, lb + 2));
        return Ink.Paint(image, left, top, b.X + b.W * 0.2, y0, b.W * 0.6, y1 - y0,
            b.Fg is { Length: 3 } c ? (c[0], c[1], c[2]) : null, without: without);
    }

    /// <summary>
    /// Sets the variant, draws every letter as H and every icon as a circle, and returns the
    /// rows that centre their items and the boxes that hold one line of text, in page pixels.
    /// </summary>
    private const string Scanner = $$"""
        async ({ density, dir }) => {
          const root = document.documentElement;
          if (density === 'comfortable') root.removeAttribute('data-density'); else root.setAttribute('data-density', density);
          root.setAttribute('dir', dir);
          // The scan's own styles from an earlier variant on this page are replaced, not stacked.
          document.querySelectorAll('style[data-align-scan]').forEach(e => e.remove());
          const style = document.createElement('style');
          style.setAttribute('data-align-scan', '');
          // No scrollbar while the page is measured: WebKit takes its picture without one, and a
          // layout that fits what the width allows — a year of small months — reflows when it goes.
          // No underline: a link's rule is drawn under its letters and is not what is being centred.
          // No hover hint either: scrolling under a resting pointer hovers whatever passes under
          // it, and the hint it shows a moment later is drawn over what is being measured.
          style.textContent = '[class^="ri-"]::before, [class*=" ri-"]::before { content: "\\eb7c" !important; } *, *::before, *::after { caret-color: transparent !important; } [data-align-nofill], [data-align-nofill] *, [data-align-nofill]::before, [data-align-nofill] *::before, [data-align-nofill]::after, [data-align-nofill] *::after { -webkit-text-fill-color: transparent !important; } * { scrollbar-width: none !important; text-decoration: none !important; } .sedna-tip { display: none !important; }';
          document.head.appendChild(style);
          // Every letter is drawn as an H, from here until the measurement ends: a page that renders its text again — a
          // virtual list that takes the density's row height, Blazor's first round trip — brings the words back, and
          // the observer draws what is added or changed as it arrives.
          // A slider's readout and a relative time are written by the library from their value each time it differs, so they are left as they are.
          const skipped = n => n.parentElement && n.parentElement.closest('{{Left}}');
          // Text that something rewrites as often as it is drawn is a fight the scan would never end: the observer stops and
          // the page is reported with the element that fights, instead of the measurement waiting for it for ever.
          const drawnAt = new WeakMap();
          window.__alignFight = '';
          // `redrawn` is given only by the observer: the owners whose text it drew again in this round. The first pass over the page counts nothing.
          const drawText = (n, redrawn) => {
            if (skipped(n)) return 0;
            const drawn = n.data.replace(/\S/g, 'H');
            if (drawn === n.data) return 0;
            if (redrawn) redrawn.add(n.parentElement);
            n.data = drawn;
            return 1;
          };
          const drawTree = (root, redrawn) => {
            let changed = 0;
            if (root.nodeType === Node.TEXT_NODE) return drawText(root, redrawn);
            const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
            for (let n = walker.nextNode(); n; n = walker.nextNode()) changed += drawText(n, redrawn);
            return changed;
          };
          const draw = () => {
            let changed = drawTree(document.body);
            for (const input of document.querySelectorAll('input:not([type]), input[type="text"], input[type="search"], input[type="email"], input[type="number"], input[type="url"], input[type="tel"], input[type="password"]')) {
              if (input.value && /[^\sH]/.test(input.value)) { input.value = input.value.replace(/\S/g, 'H'); changed++; }
              if (input.placeholder && /[^\sH]/.test(input.placeholder)) { input.placeholder = input.placeholder.replace(/\S/g, 'H'); changed++; }
            }
            return changed;
          };
          if (window.__alignObserver) window.__alignObserver.disconnect();
          window.__alignObserver = new MutationObserver(records => {
            const redrawn = new Set();
            for (const r of records) {
              if (r.type === 'characterData') drawText(r.target, redrawn);
              else for (const added of r.addedNodes) if (added.nodeType === Node.ELEMENT_NODE || added.nodeType === Node.TEXT_NODE) drawTree(added, redrawn);
            }
            // One render that brings back many pieces of text is one round; text put back round after round is a fight.
            for (const owner of redrawn) {
              const rounds = (drawnAt.get(owner) || 0) + 1;
              drawnAt.set(owner, rounds);
              if (rounds > 50) {
                window.__alignObserver.disconnect();
                window.__alignFight = owner.tagName.toLowerCase() + '.' + owner.className;
                return;
              }
            }
          });
          window.__alignObserver.observe(document.body, { childList: true, characterData: true, subtree: true });
          draw();
          // A label Razor writes in pieces — `v@(Version) · main` — is one word on screen.
          document.body.normalize();
          await document.fonts.ready;
          await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
          // A colour a transition is still moving to is read where it has got to, and the picture then shows where it arrived: every
          // running transition and finite animation is finished before a colour is read.
          document.getAnimations().forEach(a => { if (a.timeline === document.timeline && a.effect?.getComputedTiming().endTime !== Infinity) a.finish(); });
          await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
          draw();
          document.body.normalize();

          // The element the page scrolls in, as every scan finds it: bands scroll it and read positions in its own coordinates.
          const scroller = window.sednaPage.el();
          window.__alignPos = () => scroller.scrollTop;
          window.__alignScrollTo = y => { scroller.scrollTop = y; };
          // A control that shows itself only while focused — a skip link — is shown by focusing it, as a keyboard reader does; the focus leaves with the next item.
          window.__alignShow = k => {
            const n = window.__alignNodes[k];
            if (document.activeElement && document.activeElement !== document.body) document.activeElement.blur();
            n.scrollIntoView({ block: 'center', inline: 'center' });
            if (!window.__alignClear(n) && n.tabIndex >= 0) n.focus({ preventScroll: true });
          };
          // The middle and four points near the corners: something over only part of an item —
          // a figure hanging over a row, a sticky bar over a scrolled one — still changes what is
          // drawn there.
          const points = [[0.5, 0.5], [0.2, 0.2], [0.8, 0.2], [0.2, 0.8], [0.8, 0.8]];
          // Wholly inside every scroller around it: a row cut by a scroller's edge a few pixels
          // from its bottom still passes the five points, and its picture is a cut one.
          const unclipped = (n, r) => {
            for (let e = n.parentElement; e && e !== document.body; e = e.parentElement) {
              const cs = getComputedStyle(e);
              if (cs.overflowX === 'visible' && cs.overflowY === 'visible') continue;
              const c = e.getBoundingClientRect();
              const top = c.top + e.clientTop, left = c.left + e.clientLeft;
              if (r.top < top - 0.5 || r.bottom > top + e.clientHeight + 0.5) return false;
              // A line is centred on the vertical; a word cut short at the side by its own pill — a title longer than the
              // space it has — is still shown by the half of it that is there.
              const seen = Math.min(r.right, left + e.clientWidth) - Math.max(r.left, left);
              if (seen < r.width * 0.5 - 0.5) return false;
            }
            return true;
          };
          window.__alignClear = n => {
            const r = n.getBoundingClientRect();
            const inView = r.top >= 0 && r.bottom <= innerHeight && r.left >= 0 && r.right <= innerWidth && unclipped(n, r);
            return inView && points.every(([fx, fy]) => {
              const hit = document.elementFromPoint(r.left + r.width * fx, r.top + r.height * fy);
              return !!hit && (n.contains(hit) || hit.contains(n));
            });
          };
          // One box alone: what paints over it, and what paints round it from an ancestor — a status dot on the corner of
          // a wrapper — is hidden while the box itself stays drawn. Layout does not move; the next call puts it all back.
          window.__alignHidden = [];
          window.__alignMasked = [];
          window.__alignRestore = () => {
            for (const [e, v] of window.__alignHidden.reverse()) e.style.visibility = v;
            window.__alignHidden = [];
            for (const [e, v] of window.__alignMasked) e.style.maskImage = v;
            window.__alignMasked = [];
          };
          // The first of `ks` is brought to the middle and isolated; so is every other that is wholly in view there and clear of
          // each one chosen before it — boxes that share no pixel cannot be ink of each other's, so one picture of them
          // together says what a picture of each alone would. The chosen are kept in `__alignChosen`.
          window.__alignChosen = [];
          window.__alignIsolate = ks => {
            window.__alignRestore();
            window.__alignShow(ks[0]);
            const pad = 6, chosen = [], taken = [];
            for (const k of ks) {
              const n = window.__alignNodes[k], r = n.getBoundingClientRect();
              if (chosen.length > 0) {
                const inView = r.top >= 0 && r.bottom <= innerHeight && r.left >= 0 && r.right <= innerWidth && unclipped(n, r);
                if (!inView || taken.some(t => r.left < t.right + pad && r.right > t.left - pad && r.top < t.bottom + pad && r.bottom > t.top - pad)) continue;
              }
              chosen.push(k);
              taken.push(r);
            }
            const hide = e => { window.__alignHidden.push([e, e.style.visibility]); e.style.visibility = 'hidden'; };
            for (const k of chosen) {
              const n = window.__alignNodes[k];
              for (let e = n.parentElement; e && e !== document.body; e = e.parentElement) hide(e);
              const r = n.getBoundingClientRect();
              for (const [fx, fy] of points)
                for (const e of document.elementsFromPoint(r.left + r.width * fx, r.top + r.height * fy)) {
                  if (e === n || n.contains(e)) break;
                  hide(e);
                }
            }
            // After every hiding, so a box that stands inside another's ancestor stays drawn.
            for (const k of chosen) {
              const n = window.__alignNodes[k];
              window.__alignHidden.push([n, n.style.visibility]);
              n.style.visibility = 'visible';
              // A hole a neighbour is cut out of it with — an avatar behind another — is that neighbour's mark on it: alone, the
              // box is whole, and so is its glyph.
              window.__alignMasked.push([n, n.style.maskImage]);
              n.style.maskImage = 'none';
            }
            window.__alignChosen = chosen;
          };
          // The box's own text made transparent, descendants included, backgrounds, borders and cut-outs untouched: the
          // difference between this picture and the one before it is the glyph ink, whatever stands behind it.
          window.__alignNoFill = (ks, on) => {
            for (const k of ks) {
              const n = window.__alignNodes[k];
              if (on) n.setAttribute('data-align-nofill', ''); else n.removeAttribute('data-align-nofill');
            }
          };
          // Why an element that was brought to the middle of the window is still not wholly there and uncovered.
          window.__alignWhy = k => {
            const n = window.__alignNodes[k], r = n.getBoundingClientRect();
            if (r.height > scroller.clientHeight || r.width > innerWidth) return 'larger than the window it is shown in';
            if (!unclipped(n, r)) {
              for (let e = n.parentElement; e && e !== document.body; e = e.parentElement) {
                const cs = getComputedStyle(e);
                if (cs.overflowX === 'visible' && cs.overflowY === 'visible') continue;
                const c = e.getBoundingClientRect(), top = c.top + e.clientTop, left = c.left + e.clientLeft;
                const over = [top - r.top, r.bottom - (top + e.clientHeight), left - r.left, r.right - (left + e.clientWidth)];
                if (over.some(v => v > 0.5) && (over[0] > 0.5 || over[1] > 0.5 || Math.min(r.right, left + e.clientWidth) - Math.max(r.left, left) < r.width * 0.5 - 0.5)) return 'clipped by ' + e.tagName.toLowerCase() + '.' + e.className + ' (top/bottom/left/right overshoot ' + over.map(v => v.toFixed(1)) + ')';
              }
              return 'clipped by a scroller or an edge around it';
            }
            if (r.top < 0 || r.bottom > innerHeight || r.left < 0 || r.right > innerWidth) return 'outside the window';
            for (const [fx, fy] of points) {
              const hit = document.elementFromPoint(r.left + r.width * fx, r.top + r.height * fy);
              if (!hit || !(n.contains(hit) || hit.contains(n))) return 'covered by ' + (hit ? hit.tagName.toLowerCase() + '.' + hit.className : 'nothing');
            }
            return 'moving while it is measured';
          };
          const sy = window.__alignPos(), sx = window.scrollX;
          // The colour a word is drawn in, as [r, g, b], when it is a plain opaque one.
          // A colour worked out from a main colour computes as color() or oklch(), not rgb(): the one reader gives the 8-bit sRGB it paints.
          const ink = el => { const [r, g, b, a] = sednaColour.rgba(getComputedStyle(el).color); return a === 1 ? [r, g, b] : null; };
          const box = (r, kind, label, node) => { const b = { kind, label, x: r.left + sx, y: r.top + sy, w: r.width, h: r.height,
            fg: kind === 'text' || kind === 'bare' || kind === 'box' && node && !node.children?.length ? ink(node) : null };
            Object.defineProperty(b, 'node', { value: node, enumerable: false });
            // Where its element stood when this record was made — not when the pass ended: a page that settles while the pass
            // runs moves what it has not yet recorded, and a record read against a later position would be off by that.
            const nr = node.getBoundingClientRect();
            Object.defineProperty(b, 'stood', { value: [nr.top + sy, nr.left + sx, nr.height], enumerable: false }); return b; };
          const name = el => el.tagName.toLowerCase() + (el.classList.length ? '.' + [...el.classList].join('.') : '');
          const path = el => {
            const parts = [];
            for (let e = el; e && e !== document.body && parts.length < 3; e = e.parentElement)
              if (e === el || e.classList.length) parts.unshift(name(e));
            const anchor = el.closest('[id]');
            return (anchor ? '#' + anchor.id + ' ' : '') + parts.join(' > ');
          };
          const visible = el => {
            // What a closed <details> holds has a box and is not drawn.
            if (!el.getClientRects().length || !el.checkVisibility()) return false;
            const cs = getComputedStyle(el);
            return cs.visibility !== 'hidden' && cs.opacity !== '0';
          };
          const isIcon = el => [...el.classList].some(c => c.startsWith('ri-'));
          const painted = cs => sednaColour.rgba(cs.backgroundColor)[3] > 0
            || ['Top', 'Bottom'].some(s => parseFloat(cs['border' + s + 'Width']) > 0 && sednaColour.rgba(cs['border' + s + 'Color'])[3] > 0);
          const oneLine = n => {
            const r = document.createRange(); r.selectNodeContents(n);
            const rects = [...r.getClientRects()].filter(x => x.width > 0);
            if (!rects.length) return null;
            const top = Math.min(...rects.map(x => x.top)), bottom = Math.max(...rects.map(x => x.bottom));
            return rects.every(x => Math.abs(x.top - rects[0].top) < 1) ? r.getBoundingClientRect() : null;
          };

          // A button whose action is running paints its label and icon transparent on purpose, under the ring it draws over them
          // (`aria-busy`, in 33-buttons.css): their words are not drawn, so there is nothing to measure. They are named in the result,
          // and the ring, which is drawn, is the button's own.
          const silent = [];
          const byDesign = el => {
            if (!el.closest('[aria-busy="true"]')) return false;
            if (sednaColour.rgba(getComputedStyle(el).webkitTextFillColor)[3] !== 0) return false;
            silent.push(path(el));
            return true;
          };
          const rows = [], boxes = [], bare = [];
          for (const el of document.body.querySelectorAll('*')) {
            if (el.closest('pre, svg, script, style, template, .cat-code')) continue;
            const cs = getComputedStyle(el);
            if (!visible(el)) continue;
            const flexRow = cs.display.includes('flex') && cs.flexDirection.startsWith('row') && cs.flexWrap === 'nowrap';

            if (flexRow && cs.alignItems === 'center') {
              const items = [];
              let skip = false;
              for (const n of el.childNodes) {
                if (n.nodeType === Node.TEXT_NODE) {
                  if (!n.data.trim()) continue;
                  const r = oneLine(n);
                  if (!r) { skip = true; break; }
                  if (byDesign(n.parentElement)) continue;
                  const it = box(r, 'bare', '"' + n.data.trim().length + 'ch"', n.parentElement);
                  it.line = [r.top + sy, r.bottom + sy];
                  items.push(it);
                } else if (n.nodeType === Node.ELEMENT_NODE) {
                  if (!visible(n)) continue;
                  const c = getComputedStyle(n);
                  if (c.position === 'absolute' || c.position === 'fixed') continue;
                  if (c.alignSelf !== 'auto' && c.alignSelf !== 'center' && c.alignSelf !== 'normal') continue;
                  if (byDesign(n)) continue;
                  // An item the stylesheet moves off the line by a relative inset is set there on
                  // purpose — a rating's figure sits on the stars' weight, below their middle — and
                  // its own test measures where it goes.
                  if (c.position === 'relative' && (parseFloat(c.top) || 0) !== 0) continue;
                  const r = n.getBoundingClientRect();
                  if (r.width < 1 || r.height < 1) continue;
                  const textOnly = !n.children.length && n.textContent.trim();
                  const line = textOnly ? oneLine(n) : null;
                  if (textOnly && !line) { skip = true; break; }
                  // A word is measured across its own width, so a separator or a marker its
                  // element draws beside it is not taken for it.
                  // Within its own box: a word cut short with an ellipsis runs past it, invisibly.
                  const l = line ? Math.max(line.left, r.left) : 0, rr = line ? Math.min(line.right, r.right) : 0;
                  // Inside its border, so a painted item's own edge is not taken for its word.
                  const ibt = parseFloat(c.borderTopWidth) || 0, ibb = parseFloat(c.borderBottomWidth) || 0;
                  const across = line && rr - l >= 1
                    ? { left: l, top: r.top + ibt, width: rr - l, height: r.height - ibt - ibb }
                    : r;
                  // A painted circle with letters in it, an avatar, stands on the line by its box: beside the curve the
                  // ground shows, which may be the letters' own colour. Its letters are measured in it, with the boxes below.
                  const circle = painted(c) && Math.abs(r.width - r.height) < 1 && parseFloat(c.borderTopLeftRadius) >= (c.borderTopLeftRadius.endsWith('%') ? 50 : r.height / 2 - 0.5);
                  const it = box(circle ? r : across, isIcon(n) ? 'icon' : textOnly && !circle ? 'text' : 'box', name(n), n);
                  if (line && !circle) it.line = [line.top + sy, line.bottom + sy];
                  items.push(it);
                }
              }
              // A painted row is seen as the area inside its borders — a border on one side is a
              // divider or an indicator, not part of the field — so its items belong in the
              // middle of that, padding and all; an unpainted one only where it puts its content.
              const rb = el.getBoundingClientRect();
              const bt = parseFloat(cs.borderTopWidth), bb = parseFloat(cs.borderBottomWidth);
              const centre = painted(cs) ? rb.top + sy + (bt + rb.height - bb) / 2
                : rb.top + sy + (bt + parseFloat(cs.paddingTop) + rb.height - bb - parseFloat(cs.paddingBottom)) / 2;
              if (!skip && items.length >= 2 && items.some(i => i.kind !== 'box')) rows.push({ path: path(el), centre, items });
              // A word that is the row's own text node beside an element cannot be trimmed to
              // its capitals, so it is never on the line: the label is an element.
              if (!skip && items.length >= 2 && items.some(i => i.kind === 'bare'))
                bare.push(path(el) + ' — ' + items.map(i => i.kind === 'bare' ? 'text ' + i.label : i.label).join(', '));
            }

            // A painted box that holds one line of text and nothing else; a box with an icon or
            // a label in it is a row, and measured as one.
            // Inline, a box is drawn around its font's ascent and descent on purpose: it is a
            // tint on running text, and running text has descenders. <code> is that tint
            // wherever it stands.
            if (painted(cs) && cs.display !== 'inline' && el.tagName !== 'CODE' && !isIcon(el) && el.textContent.trim() && !(el.closest('[aria-busy="true"]') && byDesign(el))
                && el.children.length === 0
                && !['INPUT', 'SELECT', 'TEXTAREA', 'IMG', 'svg'].includes(el.tagName)) {
              const r = document.createRange(); r.selectNodeContents(el);
              const rects = [...r.getClientRects()].filter(x => x.width > 0 && x.height > 0);
              const b = el.getBoundingClientRect();
              const mid = rects.length ? (Math.min(...rects.map(x => x.top)) + Math.max(...rects.map(x => x.bottom))) / 2 : 0;
              // Only a box whose layout centres its line: one whose text sits at the top of a
              // taller box is not claiming to be centred.
              if (rects.length && rects.every(x => Math.abs(x.top + x.height / 2 - (rects[0].top + rects[0].height / 2)) < 2)
                  && Math.abs(mid - (b.top + b.height / 2)) < 1.5) {
                const bt = parseFloat(cs.borderTopWidth), bb = parseFloat(cs.borderBottomWidth);
                const bl = parseFloat(cs.borderLeftWidth), br = parseFloat(cs.borderRightWidth);
                const inner = { left: b.left + bl, top: b.top + bt, width: b.width - bl - br, height: b.height - bt - bb };
                // Measured across the text's own width only, so nothing else the box draws — an
                // indicator, a stripe — is taken for it.
                const left = Math.max(inner.left, Math.min(...rects.map(x => x.left)));
                const right = Math.min(inner.left + inner.width, Math.max(...rects.map(x => x.right)));
                if (inner.height >= 4 && right - left >= 2)
                {
                  const it = box({ left, top: inner.top, width: right - left, height: inner.height }, 'box', path(el), el);
                  it.line = [Math.min(...rects.map(x => x.top)) + sy, Math.max(...rects.map(x => x.bottom)) + sy];
                  boxes.push(it);
                }
              }
            }
          }
          // Everything is hit-testable while the page is measured: a drawing that ignores the
          // pointer — a decoration over the page — covers what is under it all the same.
          const hittable = document.createElement('style');
          hittable.setAttribute('data-align-scan', '');
          hittable.textContent = '*, *::before, *::after { pointer-events: auto !important; }';
          document.head.appendChild(hittable);
          // Every measured element by number, with where it stood, for each band to read again.
          const all = [...rows.flatMap(r => r.items), ...boxes];
          all.forEach((it, k) => { it.k = k; });
          window.__alignNodes = all.map(it => it.node);
          window.__alignAt = all.map(it => it.stood[0]);
          window.__alignAtX = all.map(it => it.stood[1]);
          window.__alignAtH = all.map(it => it.stood[2]);
          // Pinned — sticky or fixed, or inside something that is: placed by the viewport, so
          // it moves with the scroll, and WebKit moves one pinned to the viewport's bottom while
          // it takes a picture.
          window.__alignPinned = all.map(it => {
            for (let e = it.node; e && e !== document.body; e = e.parentElement) {
              const p = getComputedStyle(e).position;
              if (p === 'sticky' || p === 'fixed') return 1;
            }
            return 0;
          });
          return JSON.stringify({ rows, boxes, bare, silent, maxScroll: scroller.scrollHeight - scroller.clientHeight, fight: window.__alignFight });
        }
        """;
}
