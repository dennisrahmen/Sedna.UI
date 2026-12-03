using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// No part of a workflow diagram — a step, a fork, a loop — is zero-sized after the page has loaded,
/// however often it is loaded: a part let go as out of view before the browser had drawn it has no
/// size to keep and folded to nothing for good, on about a third of loads in WebKit.
/// </summary>
/// <remarks>
/// <c>content-visibility</c> is used for three things: the workflow's parts out of view (here), a
/// Mochi out of view (its own size is set, and is held below), and a disclosure's content kept visible
/// while it is searched.
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
public class WorkflowStepsTests(CatalogueAppFixture app)
{
    private const string Collapsed = """
        async () => {
          for (let i = 0; i < 6; i++) await new Promise(r => requestAnimationFrame(r));
          const out = [];
          for (const el of document.querySelectorAll('.workflow > li, .workflow-node')) {
            if (!el.getClientRects().length && getComputedStyle(el).display === 'none') continue;
            const r = el.getBoundingClientRect();
            if (r.width === 0 || r.height === 0) out.push(el.tagName.toLowerCase() + '.' + el.className.split(' ')[0] + ' ' + r.width + 'x' + r.height + (el.hasAttribute('data-workflow-away') ? ' away' : ''));
          }
          return out;
        }
        """;

    [Theory]
    [InlineData("/workflow")]
    [InlineData("/workflow-run")]
    public async Task No_part_of_a_diagram_is_zero_sized_on_any_of_many_loads(string route)
    {
        if (app.NoBrowser) return;
        var failures = new List<string>();
        for (var load = 1; load <= 12; load++)
        {
            var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
            try
            {
                var page = await context.NewPageAsync();
                await app.GotoInteractiveAsync(page, route);
                await Js.Settle(page);
                var collapsed = await page.EvaluateAsync<string[]>(Collapsed);
                if (collapsed.Length > 0) failures.Add($"load {load}: {string.Join(", ", collapsed.Take(4))}");
            }
            finally { await context.CloseAsync(); }
        }
        Assert.True(failures.Count == 0, $"{route}:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    [Theory]
    [InlineData("/workflow", 1280)]
    [InlineData("/workflow", 390)]
    [InlineData("/workflow-run", 1280)]
    [InlineData("/workflow-run", 390)]
    public async Task An_idle_diagram_does_not_change_size_or_mark_its_parts(string route, int width)
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            // Once the page has settled nothing moves: no diagram changes size, and no part of one is marked.
            var moves = await page.EvaluateAsync<int>("""
                async () => {
                  const frames = async n => { for (let i = 0; i < n; i++) await new Promise(r => requestAnimationFrame(r)); };
                  await frames(90);
                  let n = 0;
                  const marks = new MutationObserver(records => { n += records.length; });
                  marks.observe(document.documentElement, { attributes: true, subtree: true, attributeFilter: ['data-workflow-away'] });
                  const sizes = new ResizeObserver(() => { n++; });
                  document.querySelectorAll('.workflow').forEach(d => sizes.observe(d));
                  await frames(2); n = 0;
                  await frames(90);
                  sizes.disconnect();
                  return n + marks.takeRecords().length;
                }
                """);
            Assert.True(moves == 0, $"{route} at {width}px: an idle page changed {moves} times.");
        }
        finally { await context.CloseAsync(); }
    }

    [Fact]
    public async Task A_mochi_that_has_left_the_view_keeps_its_size()
    {
        if (app.NoBrowser) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, "/mochi");
            await Js.Settle(page);
            var zero = await page.EvaluateAsync<string[]>("""
                async () => {
                  window.scrollTo(0, document.body.scrollHeight);
                  for (let i = 0; i < 6; i++) await new Promise(r => requestAnimationFrame(r));
                  return [...document.querySelectorAll('.mochi[data-mochi-away]')].filter(m => m.getBoundingClientRect().width === 0 || m.getBoundingClientRect().height === 0).map(m => m.className);
                }
                """);
            Assert.True(zero.Length == 0, $"An away Mochi has no size: {string.Join(", ", zero)}");
        }
        finally { await context.CloseAsync(); }
    }
}
