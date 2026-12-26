using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>
/// <c>.bottombar--labels</c> names every item under its icon, alone and beside each treatment: five fit a
/// phone, a long one is cut, and the current item is laid out as the others are.
/// </summary>
public class BottombarLabelsTests : ScriptTestBase
{
    private static string Item(string label, bool current = false, string count = "") => $"""
        <a class="bottombar-item" href="#"{(current ? " aria-current='page'" : "")}><span class="bottombar-icon"><i class="ri-inbox-line"></i>{count}</span><span class="bottombar-label">{label}</span></a>
        """;

    private sealed class Cell
    {
        public double Width { get; set; }
        public double IconBottom { get; set; }
        public double LabelTop { get; set; }
        public double LabelWidth { get; set; }
        public double LabelBottom { get; set; }
        public double Bottom { get; set; }
        public double CountRight { get; set; }
        public double CountTop { get; set; }
        public double IconTop { get; set; }
        public bool Cut { get; set; }
    }

    [BrowserTheory]
    [InlineData("", 16)]
    [InlineData("bottombar--card", 16)]
    [InlineData("bottombar--tint", 16)]
    [InlineData("bottombar--card", 24)]
    public async Task Every_label_stands_under_its_icon(string treatment, int root)
    {
        const string count = """<span class="bottombar-count">3</span>""";
        var (page, _) = await OpenStyled($"""
            <nav class="bottombar bottombar--labels {treatment}" id="bar" aria-label="Main"><div class="bottombar-items">
              {Item("Orders", true, count)}{Item("Pick", false, count)}{Item("Stock")}{Item("Warehouse transfers")}{Item("Account")}
            </div></nav>
            """);
        await page.SetViewportSizeAsync(375, 700);
        await Js.Run(page, "px => { document.documentElement.style.fontSize = px + 'px'; }", root);
        await Js.Settle(page);
        var cells = await page.EvaluateAsync<Cell[]>("""
            () => [...document.querySelectorAll('.bottombar-item')].map(e => {
              const box = q => e.querySelector(q)?.getBoundingClientRect(), i = box('.bottombar-icon'), l = box('.bottombar-label'), c = box('.bottombar-count');
              const r = e.getBoundingClientRect(), label = e.querySelector('.bottombar-label');
              return { width: r.width, bottom: r.bottom, iconTop: i.top, iconBottom: i.bottom, labelTop: l.top, labelBottom: l.bottom, labelWidth: l.width,
                       countRight: c?.right ?? 0, countTop: c?.top ?? 0, cut: label.scrollWidth > label.clientWidth };
            })
            """);
        Assert.Equal(5, cells.Length);
        foreach (var c in cells)
        {
            Assert.Equal(cells[0].Width, c.Width, 1.0);
            Assert.Equal(cells[0].LabelTop, c.LabelTop, 0.5);
            Assert.True(c.LabelTop >= c.IconBottom - 0.5, $"The label starts at {c.LabelTop}, the icon ends at {c.IconBottom}.");
            Assert.True(c.LabelBottom <= c.Bottom + 0.5, $"The label ends at {c.LabelBottom}, under the item's {c.Bottom}.");
            Assert.InRange(c.LabelWidth, 8, c.Width);
        }
        Assert.True(cells[3].Cut, "A label too long for its item is not cut.");
        // The current item's count rides its icon as the next one's does.
        Assert.Equal(cells[1].CountTop - cells[1].IconTop, cells[0].CountTop - cells[0].IconTop, 0.5);
        Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > innerWidth"));
    }
}
