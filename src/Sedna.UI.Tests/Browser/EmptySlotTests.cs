using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A leading or trailing slot an app renders with nothing in it takes no room: what stands around
/// it is where it would be without the slot, its margin and the row's gap included.
/// </summary>
public class EmptySlotTests : ScriptTestBase
{
    /// <summary>Slots left out of the shared list, and why each needs no rule there.</summary>
    private static readonly Dictionary<string, string> Exempt = new(StringComparer.Ordinal)
    {
        ["transfer-actions"] = "the column between two lists, which keeps them apart",
        ["spotlight-tip-actions"] = "built by the script, always with its buttons",
        ["output-actions"] = "laid over the line, so it takes no room",
        ["workflow-node-meta"] = "a cell of the node's own grid",
        ["graph-tip-meta"] = "a line of text built by the script",
        ["lightbox-meta"] = "a line of text built by the script",
        ["chat-meta"] = "in an agent's message it holds the height of the mark beside it",
        ["choice-meta"] = "a line of text with no space of its own",
    };

    [Fact]
    public void Every_leading_and_trailing_slot_is_in_the_shared_list_or_exempt()
    {
        var css = Assets.StripComments(Assets.Css);
        var slots = Regex.Matches(css, @"\.(?<c>(?!ql-)[a-z][a-z0-9-]*-(?:actions|lead|right|meta|filters))(?![\w-])")
            .Select(m => m.Groups["c"].Value).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("card-head-lead", slots);

        var part = Assets.StripComments(File.ReadAllText(Path.Combine(Assets.ProjectDir, "css-parts", "69-empty-slots.css")));
        var hidden = Regex.Match(part, @"(?<l>(\.[a-z][a-z0-9-]+:empty,?\s*)+)\{").Groups["l"].Value;
        var listed = Regex.Matches(hidden, @"\.([a-z][a-z0-9-]+)").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        var missing = slots.Where(s => !listed.Contains(s) && !Exempt.ContainsKey(s)).Order(StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "Slots neither in 69-empty-slots.css nor exempt with a reason: " + string.Join(", ", missing));
        var stale = Exempt.Keys.Where(s => !slots.Contains(s) || listed.Contains(s)).ToList();
        Assert.True(stale.Count == 0, "Exempt slots that are gone or listed: " + string.Join(", ", stale));
        // A second list, so a misspelt name is not a rule that never matches.
        var css2 = Regex.Replace(css, @"\.[a-z][a-z0-9-]+:empty,?", "");
        var unknown = listed.Where(c => !Regex.IsMatch(css2, $@"\.{Regex.Escape(c)}(?![\w-])")).ToList();
        Assert.True(unknown.Count == 0, "69-empty-slots.css names classes nothing else declares: " + string.Join(", ", unknown));
    }

    // SLOT stands where the slot goes; the measured parts are marked data-m.
    private static readonly Dictionary<string, (string Slot, string Markup)> Fixtures = new(StringComparer.Ordinal)
    {
        ["card lead"] = ("card-head-lead", """<div class="card"><div class="card-head">SLOT<h3 data-m>Open orders</h3><div class="card-head-right" data-m><button class="btn btn--sm">Refresh</button></div></div></div>"""),
        ["card trailing"] = ("card-head-right", """<div class="card"><div class="card-head" data-m><h3 data-m>Open orders</h3>SLOT</div></div>"""),
        ["card tabs"] = ("card-head-right", """<div class="card"><div class="card-head card-head--tabs" data-m><div class="tabs" role="tablist" data-m><button class="tab" role="tab" aria-selected="true"><span>Open</span></button></div>SLOT</div></div>"""),
        ["page head"] = ("page-head-actions", """<div class="page-head"><div class="page-head-text" data-m><h1>Orders</h1></div>SLOT</div>"""),
        ["toolbar filters"] = ("toolbar-filters", """<div class="toolbar" data-m>SLOT<div class="toolbar-actions" data-m><span>12 shown</span><button class="btn">Export</button></div></div>"""),
        ["toolbar actions"] = ("toolbar-actions", """<div class="toolbar" data-m><div class="toolbar-filters" data-m><input class="form-input toolbar-input toolbar-input--grow"></div>SLOT</div>"""),
        ["page banner"] = ("page-banner-actions", """<div class="page-banner" data-m><div class="page-banner-body" data-m><span>Exports pause on Saturday.</span></div>SLOT</div>"""),
        ["page banner body"] = ("page-banner-actions", """<div class="page-banner" data-m><div class="page-banner-body" data-m><span>Exports pause on Saturday.</span>SLOT</div></div>"""),
        ["toast"] = ("toast-actions", """<div class="toast" data-m><div class="toast-body" data-m><strong>Saved</strong>SLOT</div></div>"""),
        ["form actions"] = ("form-actions", """<div data-m><div class="form-field">x</div>SLOT</div>"""),
        ["list meta"] = ("list-meta", """<ul class="list"><li><a class="list-row" href="#"><span class="list-main" data-m><span class="list-title">Alex Fischer</span></span>SLOT</a></li></ul>"""),
        ["artifact"] = ("artifact-actions", """<div class="artifact"><div class="artifact-head" data-m><div class="artifact-head-text" data-m><h3 class="artifact-title">Dispatch plan</h3></div>SLOT</div></div>"""),
        ["inbox item"] = ("inbox-item-actions", """<ul class="inbox-list"><li class="inbox-item" data-m><div class="inbox-item-main"><span class="inbox-item-title" data-m>Order held</span>SLOT</div></li></ul>"""),
        ["file"] = ("file-item-actions", """<ul class="file-list"><li class="file-item" data-m><span class="file-item-name" data-m>pod.pdf</span>SLOT</li></ul>"""),
    };

    // The slots whose own margin or padding goes even when a framework left whitespace in them.
    private static readonly string[] KeepsNothingForWhitespace =
        ["card lead", "card trailing", "page banner", "toast", "form actions"];

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var name in Fixtures.Keys)
        {
            data.Add(name, "");
            data.Add(name, "<!--!--><!-- none -->");
        }
        foreach (var name in KeepsNothingForWhitespace) data.Add(name, "\n    <!--!-->\n  ");
        return data;
    }

    private const string Measure = """
        () => [...document.querySelectorAll('#a [data-m], #b [data-m]')].map(e => {
            const r = e.getBoundingClientRect(), o = e.closest('#a, #b').getBoundingClientRect();
            return [r.left - o.left, r.top - o.top, r.width, r.height].map(n => n.toFixed(1)).join(' ');
        })
        """;

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task An_empty_slot_moves_nothing(string name, string content)
    {
        if (NoBrowser) return;
        var (slot, markup) = Fixtures[name];
        string Box(string id, string fill) => $"""<div id="{id}" style="width:600px">{markup.Replace("SLOT", fill, StringComparison.Ordinal)}</div>""";
        var (page, errors) = await OpenStyled(Box("a", "") + Box("b", $"""<div class="{slot}">{content}</div>"""));

        var all = await page.EvaluateAsync<string[]>(Measure);
        var half = all.Length / 2;
        Assert.True(half > 0);
        Assert.Equal(all[..half], all[half..]);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task A_filled_lead_keeps_its_gap_to_the_title_and_between_its_items(string dir)
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div dir="{dir}" style="width:600px"><div class="card"><div class="card-head">
              <span class="card-head-lead"><i id="one" style="width:16px">a</i><i id="two" style="width:16px">b</i></span><h3 id="title">Open orders</h3>
            </div></div></div>
            """);
        var gaps = await page.EvaluateAsync<double[]>("""
            () => {
                const box = id => document.getElementById(id).getBoundingClientRect();
                const gap = (a, b) => Math.max(b.left - a.right, a.left - b.right);
                const px = v => { const p = document.createElement('div'); p.style.cssText = 'position:absolute;width:' + v; document.body.append(p); const w = p.offsetWidth; p.remove(); return w; };
                return [gap(box('one'), box('two')) - px('var(--space-3)'), gap(box('two'), box('title')) - px('var(--space-4)')];
            }
            """);
        Assert.All(gaps, g => Assert.InRange(g, -0.1, 0.1));
    }
}
