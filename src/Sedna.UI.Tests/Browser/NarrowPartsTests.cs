using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Browser;

/// <summary>Parts that keep to a small place: compact steps, a wrapping drag item, the sheet on a stage.</summary>
public class NarrowPartsTests : ScriptTestBase
{
    [BrowserFact]
    public async Task Compact_steps_stay_on_one_row_and_show_the_current_name()
    {
        var (page, _) = await OpenStyled("""
            <div style="width: 22rem"><ol role="list" class="steps steps--compact">
            <li data-state="done">Address</li><li data-state="done">Items</li><li aria-current="step">Delivery window</li><li>Payment</li><li>Confirmation</li></ol></div>
            """);
        var row = await page.EvaluateAsync<double[]>("""
            () => { const list = document.querySelector('.steps'), steps = [...list.children], current = steps[2];
              const range = document.createRange(); range.selectNodeContents(current);
              const name = range.getBoundingClientRect(), box = current.getBoundingClientRect();
              return [Math.max(...steps.map(s => s.getBoundingClientRect().top)) - Math.min(...steps.map(s => s.getBoundingClientRect().top)),
                list.scrollWidth - list.clientWidth, name.right - box.right, steps[0].getBoundingClientRect().width]; }
            """);
        Assert.InRange(row[0], 0, 6);
        Assert.InRange(row[1], 0, 0);
        Assert.InRange(row[2], -400, 1);
        Assert.InRange(row[3], 27, 29);
    }

    [BrowserFact]
    public async Task A_wrapping_drag_item_gives_its_label_the_second_line()
    {
        var (page, _) = await OpenStyled("""
            <ul role="list" class="drag-list" data-drag-zone="z" style="width: 12rem"><li class="drag-item drag-item--wrap" data-drag-item="a">
            <button class="drag-handle" type="button" data-drag-handle aria-label="Move">m</button><span class="badge">2</span>
            <span class="drag-item-label">Cable reels for the north depot</span>
            <button class="btn btn--ghost btn--icon btn--sm" type="button" aria-label="Remove">x</button></li></ul>
            """);
        var at = await page.EvaluateAsync<double[]>("""
            () => { const r = s => document.querySelector(s).getBoundingClientRect(), item = r('.drag-item');
              return [r('.drag-item-label').top - r('.btn').bottom, r('.drag-item-label').top - r('.drag-handle').bottom,
                item.right - r('.btn').right, item.width - r('.drag-item-label').width, r('.drag-item-label').bottom - item.bottom]; }
            """);
        Assert.True(at[0] >= 0 && at[1] >= 0, $"The label is {at[0]}px under the button and {at[1]}px under the handle.");
        Assert.InRange(at[2], 0, 14);
        Assert.InRange(at[3], 0, 28);
        Assert.InRange(at[4], -40, 0);
    }

    [BrowserTheory]
    [InlineData("22rem")]
    [InlineData("50rem")]
    public async Task A_sheet_folds_and_leaves_the_stage_usable(string width)
    {
        var (page, _) = await OpenStyled($"""
            <div class="stage-area" style="width: {width}"><canvas></canvas>
            <details class="stage-sheet disclosure" open><summary><span>Layers</span></summary><div class="stage-sheet-body"><p style="height: 900px">Long</p></div></details></div>
            """);
        var sheet = await page.EvaluateAsync<double[]>("""
            () => { const a = document.querySelector('.stage-area').getBoundingClientRect(), s = document.querySelector('.stage-sheet').getBoundingClientRect(), c = document.querySelector('canvas').getBoundingClientRect();
              return [s.top - a.top, a.bottom - s.bottom, c.height - a.height, document.elementFromPoint(a.left + 20, a.top + 20).tagName === 'CANVAS' ? 1 : 0]; }
            """);
        Assert.True(sheet[0] > 0 && sheet[1] >= 0, $"The sheet leaves {sheet[0]}px above and {sheet[1]}px below.");
        Assert.Equal(0, sheet[2]);
        Assert.Equal(1, sheet[3]);
        await page.ClickAsync("summary");
        Assert.InRange(await page.EvaluateAsync<double>("document.querySelector('.stage-sheet').getBoundingClientRect().height"), 30, 60);
    }
}
