using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// A name and the line under it are one block wherever they stand: in the topbar's user widget,
/// beside the brand's logo, in a list row, whether its lines may wrap or not.
/// </summary>
public class NameLockupTests : ScriptTestBase
{
    private const string Lockups = """
        <div class="user-widget"><button class="user-trigger" type="button"><span class="user-info" data-lockup="topbar"><span class="user-name">Alex Fischer</span><span class="user-email">alex@example.com</span></span></button></div>
        <a class="brand" href="#"><span class="brand-text" data-lockup="brand"><strong>Northwind</strong><span class="brand-sub">v4.12.0</span></span></a>
        <ul class="list" role="list"><li><span class="list-row"><span class="list-main" data-lockup="row"><span class="list-title">Alex Fischer</span><span class="list-sub">alex@example.com</span></span></span></li></ul>
        <ul class="list" role="list"><li><span class="list-row"><span class="list-main" data-lockup="plain"><span class="list-title">src-db-14</span><span class="list-sub">Primary database</span></span></span></li></ul>
        <ul class="list" role="list" style="--list-lines: none"><li><span class="list-row"><span class="list-main" data-lockup="text"><span class="list-title">Open orders</span><span class="list-sub">Two of them are late</span></span></span></li></ul>
        """;

    // Baseline to baseline, read from a zero-size inline box at the start of each line.
    private const string Baselines = """
        () => Object.fromEntries([...document.querySelectorAll('[data-lockup]')].map(l => [l.dataset.lockup, [...l.children].map(line => {
          const probe = document.createElement('span'); probe.style.cssText = 'display:inline-block;inline-size:0;block-size:0'; line.prepend(probe);
          const y = probe.getBoundingClientRect().bottom; probe.remove(); return y; }).reduce((a, b) => b - a)]))
        """;

    [BrowserFact]
    public async Task A_name_and_the_line_under_it_are_as_close_everywhere()
    {
        var (page, _) = await OpenStyled(Lockups);
        var gaps = await page.EvaluateAsync<Dictionary<string, double>>(Baselines);
        // About five pixels from the name's baseline to the capitals under it, which are seven to nine high by the font.
        foreach (var (name, gap) in gaps) Assert.True(gap is >= 10.5 and <= 16, $"{name}: {gap:0.0}px from baseline to baseline.");
        Assert.InRange(gaps["brand"], gaps["topbar"] - 2, gaps["topbar"] + 2);
        Assert.InRange(gaps["row"], gaps["topbar"] - 2, gaps["topbar"] + 3);
        Assert.Equal(gaps["row"], gaps["plain"], 0.5);
        Assert.InRange(gaps["text"], gaps["row"] - 2, gaps["row"] + 2);
    }

    // The ink of the two lines, from the first's capitals to the second's baseline, against the middle of what stands beside it.
    private const string Offsets = """
        () => Object.fromEntries([...document.querySelectorAll('[data-pair]')].map(k => {
          const ink = e => { const p = document.createElement('span'); p.style.cssText = 'display:inline-block;inline-size:0;block-size:0'; e.append(p);
            const y = p.getBoundingClientRect().bottom; p.style.blockSize = '1cap'; const c = p.getBoundingClientRect().height; p.remove(); return [y - c, y]; };
          const i = k.querySelector('[data-i]').getBoundingClientRect(), a = ink(k.querySelector('[data-n]')), b = ink(k.querySelector('[data-s]'));
          return [k.dataset.pair, (a[0] + b[1]) / 2 - (i.top + i.bottom) / 2]; }))
        """;

    [BrowserTheory]
    [InlineData(16)]
    [InlineData(28)]
    [InlineData(40)]
    [InlineData(64)]
    public async Task Two_lines_stand_on_the_middle_of_the_avatar_beside_them_at_every_size(int size)
    {
        var box = $"style=\"flex:none;width:{size}px;height:{size}px\"";
        var (page, _) = await OpenStyled($"""
            <ul class="list" role="list"><li data-pair="list"><span class="list-row"><span class="avatar" data-i {box}>A</span><span class="list-main"><span class="list-title" data-n>Alex Fischer</span><span class="list-sub" data-s>alex.fischer@example.com</span></span></span></li></ul>
            <a class="brand" href="#" data-pair="brand"><span class="brand-logo" data-i {box}></span><span class="brand-text"><strong data-n>Northwind</strong><span class="brand-sub" data-s>v4.12.0</span></span></a>
            <div class="form-combo-panel" style="display:block;position:static"><div class="form-combo-option" data-pair="combo"><span data-i {box}></span><span class="form-combo-option-text"><span data-n>Model</span><span class="form-combo-option-note" data-s>Fast</span></span></div></div>
            """);
        foreach (var (name, off) in await page.EvaluateAsync<Dictionary<string, double>>(Offsets))
            Assert.True(Math.Abs(off) <= 1.05, $"{name}: the two lines stand {off:0.0}px off the middle of a {size}px box.");
    }

    /// <summary>A line that hides its overflow still holds the tail of a g.</summary>
    [BrowserFact]
    public async Task No_line_cuts_the_tails_of_its_letters()
    {
        var (page, _) = await OpenStyled(Lockups);
        var room = await page.EvaluateAsync<Dictionary<string, double>>("""
            () => Object.fromEntries([...document.querySelectorAll('.list-title, .list-sub, .user-email')].map((e, i) => {
              const p = document.createElement('span'); p.style.cssText = 'display:inline-block;inline-size:0;block-size:0';
              e.textContent = 'g'; e.append(p); const y = p.getBoundingClientRect().bottom; p.remove();
              return [i + ' ' + e.className, (e.getBoundingClientRect().bottom - y) / parseFloat(getComputedStyle(e).fontSize)]; }))
            """);
        Assert.NotEmpty(room);
        foreach (var (name, em) in room) Assert.True(em >= 0.24, $"{name}: {em:0.00}em under the baseline, and a g needs 0.24em.");
    }

    [BrowserFact]
    public async Task In_a_list_that_wraps_a_tall_avatar_keeps_short_lines_on_its_middle()
    {
        var (page, _) = await OpenStyled("""
            <ul class="list" role="list" style="--list-lines: none"><li data-pair="list"><span class="list-row"><span class="avatar" data-i style="flex:none;width:72px;height:72px">A</span><span class="list-main"><span class="list-title" data-n>Alex Fischer</span><span class="list-sub" data-s>Dispatch</span></span></span></li></ul>
            """);
        Assert.InRange((await page.EvaluateAsync<Dictionary<string, double>>(Offsets))["list"], -2, 2);
    }

    /// <summary>A line cut after the first hides the second whole: not the dots of its capitals under the first.</summary>
    [BrowserFact]
    public async Task Nothing_of_a_line_that_is_cut_off_shows()
    {
        var (page, _) = await OpenStyled("""
            <ul class="list" role="list" style="width:160px"><li><span class="list-row"><span class="list-main">
              <span class="list-title" id="title">aaaaaaaa aaaaaaa ÄÖÜÄÖÜÄÖÜ ÄÖÜÄÖÜÄÖÜ</span><span class="list-sub" id="sub">aaaaaaaa aaaaaaaaa ÄÖÜÄÖÜÄÖÜ ÄÖÜÄÖÜÄÖÜ</span>
            </span></span></li></ul>
            """);
        var shown = await page.EvaluateAsync<double[]>("""
            () => ['title', 'sub'].map(id => {
              const el = document.getElementById(id);
              const cs = getComputedStyle(el);
              // Where the second line's box begins, against where the element stops showing anything.
              return el.getBoundingClientRect().bottom - (el.getBoundingClientRect().top + parseFloat(cs.lineHeight));
            })
            """);
        Assert.All(shown, over => Assert.InRange(over, -0.5, 0.5));
    }
}
