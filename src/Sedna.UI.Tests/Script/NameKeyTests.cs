using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// An id, a language or a label named like a member every object has — <c>constructor</c>,
/// <c>toString</c>, <c>__proto__</c> — is one nobody has used yet.
/// </summary>
/// <remarks>
/// Every table the script keys by something an app or its data names is a table with no
/// prototype, so a lookup answers only for what was put in it. The scan at the foot finds the
/// next table made as a plain object.
/// </remarks>
public class NameKeyTests : ScriptTestBase
{
    private static readonly string[] Names = ["constructor", "toString", "valueOf", "hasOwnProperty", "__proto__", "prototype"];

    [Fact]
    public async Task A_toast_id_named_like_an_object_member_is_a_toast_that_is_not_there()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>");

        var answers = await page.EvaluateAsync<string[]>("""
            async names => {
                const out = [];
                for (const name of names) {
                    out.push(String(sednaUi.toast.dismiss(name)));
                    out.push(String(await sednaUi.toast.result(name)));
                    const id = sednaUi.toast.replace(name, 'Done', { timeout: 0 });
                    out.push(id !== name && document.querySelectorAll('.toast').length > 0 ? 'new' : 'wrong:' + id);
                }
                return out;
            }
            """, Names);

        Assert.All(answers.Where((_, i) => i % 3 == 0), a => Assert.Equal("false", a));
        Assert.All(answers.Where((_, i) => i % 3 == 1), a => Assert.Equal("null", a));
        Assert.All(answers.Where((_, i) => i % 3 == 2), a => Assert.Equal("new", a));
    }

    [Fact]
    public async Task A_language_named_like_an_object_member_still_renders_a_relative_time()
    {
        if (NoBrowser) return;
        var page = await Open("""
            <div lang="constructor"><time id="t" datetime="2020-01-01T00:00:00Z" data-relative data-years="{n} years ago">long ago</time></div>
            <div lang="__proto__"><time id="u" datetime="2020-01-01T00:00:00Z" data-relative data-years="{n} years ago">long ago</time></div>
            """);

        await page.WaitForFunctionAsync("() => /years ago/.test(document.getElementById('t').textContent) && /years ago/.test(document.getElementById('u').textContent)");
    }

    [Fact]
    public async Task A_panel_named_like_an_object_member_is_a_panel()
    {
        if (NoBrowser) return;
        var page = await Open("<p>x</p>");

        var ids = await page.EvaluateAsync<string[]>("""
            names => sednaUi.panels.arrange(names.map((id, i) => ({ id, x: 0, y: i, w: 1, h: 1 })), 2).map(p => p.id)
            """, Names);

        Assert.Equal(Names.Order(StringComparer.Ordinal), ids.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void No_table_the_script_keys_by_a_name_is_made_as_a_plain_object()
    {
        // The tables that hold what an app or its data names — a toast's id, a panel's id, a
        // language, a reference label, a field — are made with no prototype. A table made as {}
        // answers "constructor" with a function.
        var named = new (string File, string Declaration)[]
        {
            ("js-parts/51-toast.js", "var live = Object.create(null);"),
            ("js-parts/51-toast.js", "var ended = Object.create(null);"),
            ("js-parts/51-toast.js", "var slots = Object.create(null)"),
            ("js-parts/29-time.js", "var formats = Object.create(null);"),
            ("js-parts/26-panels.js", "seen = Object.create(null)"),
            ("js-parts/31-markdown-render.js", "refs: Object.create(null)"),
            ("graph-parts/42-filter.js", "const out = Object.create(null);"),
        };
        foreach (var (file, declaration) in named)
            Assert.Contains(declaration, File.ReadAllText(Path.Combine(Assets.ProjectDir, file.Replace('/', Path.DirectorySeparatorChar))), StringComparison.Ordinal);
    }
}
