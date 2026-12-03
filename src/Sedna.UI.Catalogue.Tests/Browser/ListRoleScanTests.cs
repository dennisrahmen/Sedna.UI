using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// A list an example draws without bullets says it is a list: <c>role="list"</c>.
/// </summary>
/// <remarks>
/// <para>
/// Safari with VoiceOver drops the list semantics of a <c>&lt;ul&gt;</c> or <c>&lt;ol&gt;</c> whose
/// <c>list-style</c> is <c>none</c>, so "list, 5 items" and the position of each item are never
/// announced. Every list the library styles that way is such a list, and the role puts the
/// semantics back; a list that keeps its bullets or numbers needs none.
/// </para>
/// <para>
/// Computed, not read from the markup: which lists lose their markers is decided by the
/// stylesheet, and a class or a parent rule can do it to a list that names no class at all.
/// </para>
/// </remarks>
[Collection(CatalogueAppCollection.Name)]
[Trait(ScanKind.Name, ScanKind.Scan)]
public class ListRoleScanTests(CatalogueAppFixture app)
{
    public static TheoryData<string> Pages() => RoutedPages.ScannedAsTheoryData();

    private const string Scan = """
        () => {
          const out = [];
          for (const el of document.querySelectorAll('.ex-demo ul, .ex-demo ol')) {
            // A role of its own (tree, menu, list) is the author's choice of semantics.
            if (el.hasAttribute('role')) continue;
            if (getComputedStyle(el).listStyleType !== 'none') continue;
            const id = el.closest('[id]')?.id;
            out.push(el.tagName.toLowerCase() + (el.className ? '.' + [...el.classList].join('.') : '') + (id ? ' in #' + id : ''));
          }
          return [...new Set(out)];
        }
        """;

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task A_list_without_markers_carries_the_list_role(string route)
    {
        if (app.NoBrowser || route.Length == 0) return;
        var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        try
        {
            var page = await context.NewPageAsync();
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            var problems = await page.EvaluateAsync<string[]>(Scan);

            Assert.True(problems.Length == 0,
                $"{route}: a list drawn without bullets or numbers needs role=\"list\" (Safari drops its list semantics otherwise):{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
        }
        finally { await context.CloseAsync(); }
    }
}
