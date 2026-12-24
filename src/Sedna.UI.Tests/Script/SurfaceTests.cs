using System.Text.Json;
using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;
using Microsoft.Playwright;

namespace Sedna.UI.Tests;

/// <summary>
/// The public surface itself. Removing or renaming a member is a Major change, and several apps call in.
/// </summary>
public class SurfaceTests : ScriptTestBase
{
    [Fact]
    public async Task The_public_surface_is_exactly_what_is_documented()
    {
        if (NoBrowser) return;
        // Removing or renaming any of these is a Major change: consuming apps call in.
        // A new member is minor, so an addition must NOT fail here — only a
        // disappearance does. `_` is deliberately excluded: it is documented as
        // private and may change in a patch.
        var page = await Open("<div></div>");

        var missing = await page.EvaluateAsync<string[]>("""
            () => [
                'configure', 'settings', 'tips', 'toast', 'modal', 'menu', 'tabs',
                'palette', 'search', 'md', 'spotlight', 'copyText', 'openTab', 'scrollTo',
                'viewportWidth', 'timeZone', 'getItem', 'setItem', 'requestNotify', 'notify', 'ping',
                'watchSettings', 'unwatchSettings', 'surfaces', 'graph', 'chart', 'editor', 'qr'
            ].filter(k => window.sednaUi[k] === undefined)
            """);

        Assert.True(missing.Length == 0,
            "These documented members of sednaUi are gone. Removing or renaming one is a Major "
            + $"change, and docs/architecture.md lists it: {string.Join(", ", missing)}");

        // The sub-objects are contracts too, not just present-ness.
        var shape = await page.EvaluateAsync<string[]>("""
            () => {
                const u = window.sednaUi, bad = [];
                const need = {
                    settings: ['load', 'save', 'apply', 'onChange'],
                    menu: ['closeAll'],
                    tabs: ['select'],
                    modal: ['show', 'close', 'idle'],
                    toast: ['show', 'dismiss', 'replace'],
                    palette: ['register', 'open', 'close', 'rank'],
                    search: ['register', 'rank', 'close'],
                    md: ['init', 'apply', 'render'],
                    surfaces: ['release'],
                    spotlight: ['at', 'tipAt', 'follow', 'lock', 'unlock'],
                };
                for (const k in need)
                    for (const fn of need[k])
                        if (typeof u[k]?.[fn] !== 'function') bad.push(k + '.' + fn);
                return bad;
            }
            """);

        Assert.True(shape.Length == 0, "Missing functions on sednaUi: " + string.Join(", ", shape));
    }

    /// <summary>What an app may call on a member is in that member's row of the table, not only the member.</summary>
    [Fact]
    public async Task Every_function_of_a_member_is_named_in_its_row_of_the_architecture_table()
    {
        if (NoBrowser) return;
        var page = await Open("<div></div>");
        var functions = await page.EvaluateAsync<string[]>("""
            () => Object.keys(sednaUi).filter(k => k !== '_' && sednaUi[k] && /object|function/.test(typeof sednaUi[k]))
                .flatMap(k => Object.keys(sednaUi[k]).filter(f => f[0] !== '_' && typeof sednaUi[k][f] === 'function').map(f => k + '.' + f))
            """);
        Assert.NotEmpty(functions);
        // `release` is the Blazor initializer's call, not the app's.
        functions = functions.Where(f => !f.EndsWith(".release", StringComparison.Ordinal)).ToArray();

        var rows = File.ReadLines(Path.Combine(Assets.RepoRoot, "docs", "architecture.md")).Where(l => l.StartsWith('|')).ToList();
        var missing = functions.Where(f =>
        {
            var (member, function) = (f.Split('.')[0], f.Split('.')[1]);
            return !rows.Any(r => Regex.IsMatch(r.Split('|')[1], $"`{member}[`(]") && Regex.IsMatch(r, $@"(?<![A-Za-z]){function}(?![A-Za-z])"));
        }).ToList();
        Assert.True(missing.Count == 0, "These functions are not in their member's row in docs/architecture.md: " + string.Join(", ", missing));
    }

    // ── toast ───────────────────────────────────────────────────────────────
}
