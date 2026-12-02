using Sedna.UI.Catalogue.Tests.TestSupport;
namespace Sedna.UI.Catalogue.Tests;
[Collection(CatalogueAppCollection.Name)]
public class TmpLayoutTests(CatalogueAppFixture app)
{
    [Fact]
    public async Task Dump()
    {
        var outPath = Environment.GetEnvironmentVariable("LAYOUT_OUT");
        if (app.NoBrowser || outPath is null) return;
        var baseCss = Environment.GetEnvironmentVariable("LAYOUT_BASE_CSS");
        var sb = new System.Text.StringBuilder("{");
        var routes = new[] { "/", "/button", "/form", "/table", "/card", "/menu", "/calendar", "/chat", "/frame", "/toolbar", "/modal", "/tabs", "/form-text", "/badge", "/workflow", "/stat", "/list", "/nav", "/drawer", "/page-recipes" };
        foreach (var route in routes)
        {
            var context = await app.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
            var page = await context.NewPageAsync();
            if (baseCss is not null)
                await page.RouteAsync("**/css/Sedna.UI.css*", r => r.FulfillAsync(new() { Body = File.ReadAllText(baseCss), ContentType = "text/css" }));
            await app.GotoInteractiveAsync(page, route);
            await Js.Settle(page);
            var json = await page.EvaluateAsync<string>("""
              () => JSON.stringify([...document.body.querySelectorAll('*')].map(e => { const r = e.getBoundingClientRect(); return [e.tagName.toLowerCase() + (typeof e.className === 'string' && e.className ? '.' + e.className.split(/\s+/)[0] : ''), Math.round(r.x*2)/2, Math.round(r.y*2)/2, Math.round(r.width*2)/2, Math.round(r.height*2)/2]; }))
            """);
            if (sb.Length > 1) sb.Append(',');
            sb.Append('"' + route + "\":" + json);
            await context.CloseAsync();
        }
        sb.Append('}');
        File.WriteAllText(outPath, sb.ToString());
    }
}
