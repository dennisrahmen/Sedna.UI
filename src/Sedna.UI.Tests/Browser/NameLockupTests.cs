using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// A name and the line under it are one block wherever they stand: in the topbar's user widget,
/// beside the brand's logo, in a row that names a person. A row whose lines may wrap keeps the
/// room its text needs.
/// </summary>
public class NameLockupTests : ScriptTestBase
{
    private const string Lockups = """
        <div class="user-widget"><button class="user-trigger" type="button"><span class="user-info" data-lockup="topbar"><span class="user-name">Alex Gyger</span><span class="user-email">alex@example.com</span></span></button></div>
        <a class="brand" href="#"><span class="brand-text" data-lockup="brand"><strong>Northwind</strong><span class="brand-sub">v4.12.0</span></span></a>
        <ul class="list" role="list"><li><span class="list-row"><span class="list-main list-main--name" data-lockup="row"><span class="list-title">Alex Gyger</span><span class="list-sub">alex@example.com</span></span></span></li></ul>
        <ul class="list" role="list"><li><span class="list-row"><span class="list-main" data-lockup="text"><span class="list-title">Open orders</span><span class="list-sub">Two of them are late</span></span></span></li></ul>
        """;

    // Baseline to baseline, read from a zero-size inline box at the end of each line.
    private const string Baselines = """
        () => Object.fromEntries([...document.querySelectorAll('[data-lockup]')].map(l => [l.dataset.lockup, [...l.children].map(line => {
          const probe = document.createElement('span'); probe.style.cssText = 'display:inline-block;inline-size:0;block-size:0'; line.append(probe);
          const y = probe.getBoundingClientRect().bottom; probe.remove(); return y; }).reduce((a, b) => b - a)]))
        """;

    [BrowserFact]
    public async Task A_name_and_the_line_under_it_are_as_close_everywhere()
    {
        var (page, _) = await OpenStyled(Lockups);
        var gaps = await page.EvaluateAsync<Dictionary<string, double>>(Baselines);
        Assert.InRange(gaps["brand"], gaps["topbar"] - 2, gaps["topbar"] + 2);
        Assert.InRange(gaps["row"], gaps["topbar"] - 2, gaps["topbar"] + 3);
        Assert.True(gaps["text"] > gaps["row"] + 2, $"A row of text is {gaps["text"]}px between its lines, a name {gaps["row"]}px.");
    }
}
