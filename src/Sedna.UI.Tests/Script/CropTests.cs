using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Script;

/// <summary>
/// The picture crop against <c>docs/crop.md</c>: the area is posted in the picture's own pixels whatever its size on
/// screen, the pointer, the keys and the app's buttons change it, it keeps its shape and stays in the picture, a
/// value from outside is shown, and a locked field cannot be changed.
/// </summary>
public class CropTests : ScriptTestBase
{
    private const string Picture = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='1000' height='500'/%3E";

    /// <summary>A picture 1000 by 500, shown 500 by 250.</summary>
    private async Task<IPage> OpenCrop(string attributes = "", string field = "", string dir = "ltr")
    {
        var (page, _) = await OpenStyled($$"""
            <form id="f" dir="{{dir}}" style="width:500px;margin:40px">
              <div class="form-crop" id="c" data-crop data-crop-eager {{attributes}}>
                <div class="form-crop-stage" data-crop-stage>
                  <img id="img" width="1000" height="500" alt="A picture" src="{{Picture}}">
                  <div class="form-crop-frame" id="frame" data-crop-frame aria-label="Kept part"></div>
                </div>
                <input type="hidden" name="area" id="v" data-crop-value {{field}}>
                <div class="form-crop-actions">
                  <button type="button" id="larger" data-crop-action="larger">+</button>
                  <button type="button" id="smaller" data-crop-action="smaller">-</button>
                  <button type="button" id="left" data-crop-action="left">left</button>
                  <button type="button" id="reset" data-crop-action="reset">reset</button>
                </div>
                <p id="say" role="status" data-crop-announce="{width} by {height} at {x}, {y}"></p>
              </div>
            </form>
            <script>
              window.__events = [];
              for (const type of ['input', 'change']) document.addEventListener(type, e => __events.push(type + ':' + e.target.id));
            </script>
            """);
        await page.WaitForFunctionAsync("() => document.getElementById('c').dataset.cropState === 'ready'");
        return page;
    }

    private static async Task<int[]> Area(IPage page) =>
        (await page.EvaluateAsync<string>("() => new FormData(document.getElementById('f')).get('area') ?? document.getElementById('v').value"))
            .Split(',').Select(n => int.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    private static Task<string[]> Events(IPage page) => page.EvaluateAsync<string[]>("() => window.__events.splice(0)");

    /// <summary>Drags from a point of the frame, as fractions of it, by pixels of the screen.</summary>
    private static async Task Drag(IPage page, double fx, double fy, float dx, float dy)
    {
        var box = (await page.Locator("#frame").BoundingBoxAsync())!;
        var x = (float)(box.X + (box.Width * fx));
        var y = (float)(box.Y + (box.Height * fy));
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + dx, y + dy, new() { Steps = 4 });
        await page.Mouse.UpAsync();
    }

    // Whole arrays: with a collection expression Assert.Equal would take spans, which an await cannot hold.
    private static void Same<T>(T[] expected, T[] actual) => Assert.Equal<T[]>(expected, actual);

    private static void Near(int[] expected, int[] actual)
    {
        Assert.Equal(4, actual.Length);
        for (var i = 0; i < 4; i++) Assert.True(Math.Abs(expected[i] - actual[i]) <= 3, $"Expected {string.Join(",", expected)}, got {string.Join(",", actual)}.");
    }

    [BrowserFact]
    public async Task A_page_without_a_crop_never_downloads_the_module()
    {
        var page = await Open("<main><p>No picture here.</p></main>");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Assert.DoesNotContain(Requests, r => r.Url.Contains("Sedna.UI.crop.js", StringComparison.Ordinal));
    }

    [BrowserTheory]
    [InlineData("", new[] { 0, 0, 1000, 500 })]
    [InlineData("data-crop-ratio='1'", new[] { 250, 0, 500, 500 })]
    [InlineData("data-crop-ratio='16/9'", new[] { 56, 0, 889, 500 })]
    [InlineData("data-crop-ratio='4:1'", new[] { 0, 125, 1000, 250 })]
    public async Task It_starts_with_the_largest_area_of_the_shape_and_posts_it(string attributes, int[] expected)
    {
        var page = await OpenCrop(attributes);

        Same(expected, await Area(page));
        Same(["input:v", "change:v"], await Events(page));
        // Its width and height attributes and the page's limits together must not squeeze it.
        Same([500d, 250d], await page.EvaluateAsync<double[]>("() => { const r = document.getElementById('img').getBoundingClientRect(); return [r.width, r.height]; }"));
    }

    [BrowserTheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Dragging_moves_it_in_the_pictures_pixels_and_no_further_than_its_edge(string dir)
    {
        var page = await OpenCrop(field: "value='200,100,400,200'", dir: dir);
        await Events(page);

        await Drag(page, 0.5, 0.5, 50, 25);
        Near([300, 150, 400, 200], await Area(page));
        Same(["input:v", "change:v"], await Events(page));
        Assert.Matches("^400 by 200 at 30", await page.Locator("#say").TextContentAsync());

        await Drag(page, 0.5, 0.5, 600, -400);
        Same([600, 0, 400, 200], await Area(page));
    }

    [BrowserFact]
    public async Task A_handle_resizes_it_and_the_corner_across_stays()
    {
        var page = await OpenCrop(field: "value='200,100,400,200'");
        await Drag(page, 1, 1, 50, 50);
        Near([200, 100, 500, 300], await Area(page));
        await Drag(page, 0, 0.5, 50, 40);
        Near([300, 100, 400, 300], await Area(page));

        // Pulled past the far corner, it stops at the smallest that can still be held.
        await Drag(page, 1, 1, -400, -200);
        var small = await Area(page);
        Same([300, 100], small[..2]);
        Assert.InRange(small[2], 110, 114);
        Assert.InRange(small[3], 110, 114);
    }

    [BrowserFact]
    public async Task A_fixed_shape_is_kept_to_the_pixel_and_has_corner_handles_only()
    {
        var page = await OpenCrop("data-crop-ratio='1' data-crop-min='200'");
        Assert.Equal(4, await page.EvaluateAsync<int>("() => [...document.querySelectorAll('.form-crop-handle')].filter(h => h.getClientRects().length).length"));

        await Drag(page, 1, 1, -63, -20);
        var a = await Area(page);
        Assert.Equal(a[2], a[3]);
        Assert.InRange(a[2], 370, 380);

        await Drag(page, 1, 1, -400, -400);
        Same([200, 200], (await Area(page))[2..]);
    }

    [BrowserFact]
    public async Task The_keys_move_and_resize_it_and_a_held_key_is_one_change()
    {
        var page = await OpenCrop(field: "value='200,100,400,200'");
        await page.FocusAsync("#frame");
        await Events(page);

        await page.Keyboard.DownAsync("ArrowRight");
        await page.Keyboard.DownAsync("ArrowRight");
        await page.Keyboard.DownAsync("ArrowRight");
        await page.Keyboard.UpAsync("ArrowRight");
        Same([230, 100, 400, 200], await Area(page));
        Assert.Equal(["input:v", "input:v", "input:v", "change:v"], await Events(page));

        await page.Keyboard.PressAsync("Shift+ArrowDown");
        Same([230, 100, 400, 210], await Area(page));
        await page.Keyboard.PressAsync("-");
        Same([240, 110, 380, 190], await Area(page));
    }

    [BrowserFact]
    public async Task The_apps_buttons_do_the_same_and_start_again()
    {
        var page = await OpenCrop("data-crop-ratio='1'", "value='300,100,200,200'");
        await page.ClickAsync("#larger");
        Same([290, 90, 220, 220], await Area(page));
        await page.ClickAsync("#left");
        Same([280, 90, 220, 220], await Area(page));
        Assert.Equal("220 by 220 at 280, 90", await page.Locator("#say").TextContentAsync());
        await page.ClickAsync("#reset");
        Same([250, 0, 500, 500], await Area(page));
    }

    [BrowserFact]
    public async Task A_value_from_outside_is_shown_inside_the_picture_and_nonsense_is_the_largest_area()
    {
        var page = await OpenCrop();
        async Task<double[]> Shown() => await page.EvaluateAsync<double[]>("() => { const i = document.getElementById('img').getBoundingClientRect(), f = document.getElementById('frame').getBoundingClientRect(); return [f.left - i.left, f.top - i.top, f.width, f.height].map(Math.round); }");

        await Js.Run(page, "() => { document.getElementById('v').value = '100,50,300,200'; }");
        Same([50, 25, 150, 100], await Shown());
        await Js.Run(page, "() => { document.getElementById('v').value = '900,450,300,200'; }");
        Same([350, 150, 150, 100], await Shown());
        await Js.Run(page, "() => { document.getElementById('v').value = 'x'; }");
        Same([0, 0, 500, 250], await Shown());
    }

    [BrowserFact]
    public async Task Another_shape_or_another_picture_is_followed()
    {
        var page = await OpenCrop(field: "value='200,100,400,200'");
        await Js.Run(page, "() => document.getElementById('c').setAttribute('data-crop-ratio', '1')");
        await page.WaitForFunctionAsync("() => { const a = document.getElementById('v').value.split(','); return a[2] === a[3]; }");

        await Js.Run(page, "() => { document.getElementById('img').src = \"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='300' height='400'/%3E\"; }");
        await page.WaitForFunctionAsync("() => document.getElementById('v').value === '0,50,300,300'");
    }

    [BrowserTheory]
    [InlineData("readonly")]
    [InlineData("disabled")]
    public async Task A_locked_field_shows_the_area_and_cannot_be_changed(string attribute)
    {
        var page = await OpenCrop(field: "value='200,100,400,200' " + attribute);
        await Drag(page, 0.5, 0.5, 50, 25);
        await page.FocusAsync("#frame");
        await page.Keyboard.PressAsync("ArrowRight");

        Same([200, 100, 400, 200], await Area(page));
        Assert.True(await page.Locator("#larger").IsDisabledAsync());
        Assert.Equal("true", await page.GetAttributeAsync("#frame", "aria-disabled"));

        await Js.Run(page, "a => document.getElementById('v').removeAttribute(a)", attribute);
        await page.WaitForFunctionAsync("() => !document.getElementById('larger').disabled");
        await page.Keyboard.PressAsync("ArrowRight");
        Same([210, 100, 400, 200], await Area(page));
    }

    [BrowserFact]
    public async Task A_picture_that_cannot_be_loaded_has_no_frame()
    {
        var page = await OpenCrop();
        await Js.Run(page, "() => { document.getElementById('img').src = 'data:image/png;base64,AAAA'; }");
        await page.WaitForFunctionAsync("() => document.getElementById('c').dataset.cropState === 'error'");

        Assert.False(await page.Locator("#frame").IsVisibleAsync());
    }
}
