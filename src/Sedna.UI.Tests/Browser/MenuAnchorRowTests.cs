using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A menu's trigger sits in its row exactly where a plain button beside it sits. The
/// <c>.menu-anchor</c> around it keeps its trigger's size so that its panel stays under the
/// trigger, and is otherwise aligned by the row like any other control — an anchor that set
/// its own alignment stood at the top of every head and toolbar that centres its controls,
/// which a row taller than the trigger shows: a tabbed card head is the strip's height.
/// </summary>
public class MenuAnchorRowTests : ScriptTestBase
{
    private const string Trigger = """
        <div class="menu-anchor"><button class="btn btn--sm btn--ghost btn--icon" type="button" data-menu-toggle aria-expanded="false" aria-label="Choose columns" data-probe="menu"><i class="ri-layout-column-line"></i></button><div class="menu" hidden><button class="menu-item" type="button">Reset columns</button></div></div>
        """;

    private const string Plain = """
        <button class="btn btn--sm btn--ghost btn--icon" type="button" aria-label="Refresh" data-probe="plain"><i class="ri-refresh-line"></i></button>
        """;

    /// <summary>
    /// The row classes a head or a toolbar is made of, read from the stylesheet: every class
    /// named for a head, a header, a foot, a toolbar, a bar or a group of actions or tools whose
    /// own rule lays a flex row out with its controls centred. A new one is measured without
    /// being listed.
    /// </summary>
    private static IReadOnlyList<string> CentringRows()
    {
        var css = Assets.StripComments(File.ReadAllText(Assets.Readable("Sedna.UI.css")));
        var rows = new SortedSet<string>(StringComparer.Ordinal);
        foreach (Match rule in Regex.Matches(css, @"([^{}]+)\{([^{}]*)\}"))
        {
            var body = rule.Groups[2].Value;
            if (!Regex.IsMatch(body, @"(^|[;\s])display:\s*(inline-)?flex\s*[;}]?") ||
                !Regex.IsMatch(body, @"(^|[;\s])align-items:\s*center\b") ||
                Regex.IsMatch(body, @"flex-direction:\s*column")) continue;
            foreach (var selector in rule.Groups[1].Value.Split(','))
            {
                var s = selector.Trim();
                var m = Regex.Match(s, @"^\.([a-z][a-z0-9-]*-(head|header|foot|footer|toolbar|bar|actions|tools|right))$");
                if (m.Success || Regex.IsMatch(s, @"^\.toolbar(-[a-z]+)?$"))
                    rows.Add(s.TrimStart('.'));
            }
        }
        return rows.ToList();
    }

    [Fact]
    public void The_rows_are_found()
    {
        var rows = CentringRows();
        Assert.Contains("card-head-right", rows);
        Assert.Contains("toolbar-actions", rows);
        Assert.Contains("page-head-actions", rows);
    }

    [Fact]
    public async Task A_menu_trigger_is_centred_like_a_plain_button_in_every_centring_row()
    {
        if (NoBrowser) return;
        var rows = CentringRows();
        // Each row is drawn taller than its controls, so a trigger set at the row's start
        // and one on its centre are told apart.
        var fixture = string.Join("\n", rows.Select(r =>
            $"""<div class="{r}" data-row="{r}" style="min-block-size: 64px; inline-size: 480px">{Plain}{Trigger}</div>"""));
        var (page, errors) = await OpenStyled($"<div style=\"display: block\">{fixture}</div>");
        await Js.Frames(page);

        var measured = JsonSerializer.Deserialize<Dictionary<string, double[]>>(await page.EvaluateAsync<string>("""
            () => JSON.stringify(Object.fromEntries([...document.querySelectorAll('[data-row]')].map(row => {
                const mid = el => { const r = el.getBoundingClientRect(); return (r.top + r.bottom) / 2; };
                const plain = row.querySelector('[data-probe="plain"]'), menu = row.querySelector('[data-probe="menu"]');
                const shown = plain.getClientRects().length > 0 && menu.getClientRects().length > 0
                    && getComputedStyle(row).display.includes('flex');
                return [row.dataset.row, shown ? [mid(plain), mid(menu), row.getBoundingClientRect().height] : [0, 0, 0]];
            })))
            """))!;

        var off = measured
            .Where(kv => kv.Value[2] > 0 && Math.Abs(kv.Value[0] - kv.Value[1]) > 0.5)
            .Select(kv => $".{kv.Key}: button centre {kv.Value[0]:0.0}, menu trigger centre {kv.Value[1]:0.0}")
            .ToList();
        Assert.True(off.Count == 0, "A menu trigger stands off the line a plain button sits on:\n" + string.Join("\n", off));
        Assert.True(measured.Count(kv => kv.Value[2] > 0) >= 3, "Too few rows were drawn to measure anything.");
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("compact")]
    [InlineData("touch")]
    public async Task A_menu_in_a_tabbed_card_head_is_centred_on_the_head(string? density)
    {
        if (NoBrowser) return;
        var (page, errors) = await OpenStyled($$"""
            <div style="width: 520px"><div class="card"><div class="card-head card-head--tabs" id="head">
              <div class="tabs" role="tablist" data-tabs aria-label="Orders">
                <button class="tab" role="tab" aria-selected="true" type="button">Open</button>
                <button class="tab" role="tab" aria-selected="false" type="button" tabindex="-1">Done</button>
              </div>
              <div class="card-head-right">{{Plain}}{{Trigger}}</div>
            </div></div></div>
            """);
        if (density is not null) await Js.Run(page, "d => document.documentElement.setAttribute('data-density', d)", density);
        await Js.Frames(page);

        var r = await page.EvaluateAsync<double[]>("""
            () => {
                const mid = el => { const r = el.getBoundingClientRect(); return (r.top + r.bottom) / 2; };
                const head = document.querySelector('#head .card-head-right');
                return [mid(head), mid(document.querySelector('[data-probe="plain"]')), mid(document.querySelector('[data-probe="menu"]'))];
            }
            """);
        Assert.True(Math.Abs(r[1] - r[2]) <= 0.5, $"The menu trigger's centre is {r[2]:0.0}, the plain button's {r[1]:0.0} ({density ?? "comfortable"}).");
        Assert.True(Math.Abs(r[0] - r[2]) <= 0.5, $"The menu trigger's centre is {r[2]:0.0}, the head's {r[0]:0.0} ({density ?? "comfortable"}).");
        Assert.Empty(errors);
    }

    // The anchor keeps its trigger's width in a column, so the panel opens under the
    // trigger rather than at the column's far edge.
    [Fact]
    public async Task An_anchor_in_a_column_is_as_wide_as_its_trigger()
    {
        if (NoBrowser) return;
        var (page, _) = await OpenStyled($"""
            <div style="display: flex; flex-direction: column; width: 480px">{Trigger}</div>
            <div style="display: grid; width: 480px">{Trigger}</div>
            """);
        var widths = await page.EvaluateAsync<double[]>("""
            () => [...document.querySelectorAll('.menu-anchor')].flatMap(a =>
                [a.getBoundingClientRect().width, a.querySelector('button').getBoundingClientRect().width])
            """);
        Assert.Equal(widths[1], widths[0], 0.5);
        Assert.Equal(widths[3], widths[2], 0.5);
    }
}
