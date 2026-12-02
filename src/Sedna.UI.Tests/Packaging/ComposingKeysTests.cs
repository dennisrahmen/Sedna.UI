using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// A keydown handler whose target can be a text field asks <c>ui._.composing(e)</c> (the editor's own
/// <c>composing(ev)</c>) before it acts, because the press that confirms or cancels an input-method
/// composition is not the reader's command.
/// </summary>
/// <remarks>
/// Every keydown registration in every parts directory is either a caller of the helper or on the list
/// below, each with the reason a composition can never reach it. A new handler fails here until it is
/// one or the other.
/// </remarks>
public class ComposingKeysTests
{
    private static readonly Regex Registration = new(
        @"(?:addEventListener\(\s*|\bon\(\s*[\w.]+\s*,\s*)'keydown'\s*,\s*(?<handler>[\w.]+)?",
        RegexOptions.Compiled);

    /// <summary>File, registration text and the first line of the handler, with why no text field's composition reaches it. A handler is told from another of the same text by that line.</summary>
    private static readonly Dictionary<string, string> NotText = new()
    {
        ["00-core.js::document.addEventListener('keydown', function () { guards.forEach(function (g) { g.cancel(); }); }, true); >> document.addEventListener('pointerup', function () { guards.forEach(function (g) { g.lift(); }); }, true);"] = "only disarms a click guard",
        ["20-tips.js::document.addEventListener('keydown', function (e) { >> if (e.key !== 'Escape' || !tipEl || !tipEl.classList.contains('sedna-tip--visible')) return;"] = "hides a hint on Escape and edits nothing",
        ["21-readonly.js::document.addEventListener('keydown', function (e) { >> var t = e.target;"] = "a read-only field has no composition",
        ["22-listbox.js::document.addEventListener('keydown', function (e) { >> var box = e.target && e.target.matches && e.target.matches('.listbox[role=\"listbox\"]') ? e.target : null;"] = "the target is a listbox, which is not a text field",
        ["22-popover.js::document.addEventListener('keydown', function () { held = null; }, true); >> /* The trigger says whether its panel is open, however the panel was closed:"] = "only clears a flag",
        ["26-drag.js::document.addEventListener('keydown', function (e) { >> // Alt, Ctrl and Meta with an arrow are the browser's and the system's, not a move."] = "runs while a handle, which is not a text field, carries an item",
        ["23-tabs.js::document.addEventListener('keydown', function (e) { >> if (e.altKey || e.ctrlKey || e.metaKey) return;"] = "the target is a tab",
        ["26-resize.js::document.addEventListener('keydown', function (e) { >> var el = e.target instanceof Element ? e.target : null;"] = "the target is a resize grip or the cell it sits in",
        ["27-workflow.js::canvas.addEventListener('keydown', readerInput); >> canvas.addEventListener('wheel', readerInput, { passive: true });"] = "only stamps the time of the last reader input",
        ["23-colour.js::document.addEventListener('keydown', onKeyDown); >> var area = e.target.closest && e.target.closest('[data-color-area]');"] = "the target is the colour area, which is not a text field",
        ["53-menu.js::menu.addEventListener('keydown', onKey); >> // A chord with Alt, Ctrl or Meta is the browser's, as in every list of this library."] = "the graph's menu holds buttons",
        ["53-menu.js::document.addEventListener('keydown', onEscape); >> window.addEventListener('scroll', onScroll, true);"] = "closes the graph's menu, which holds no text field",
        ["70-graph.js::on(el, 'keydown', e => { if (!['Shift', 'Control', 'Alt', 'Meta'].includes(e.key)) pointed(false); }); >> on(el, 'focusout', e => { if (!el.contains(e.relatedTarget)) pointed(false); });"] = "notes that the keyboard is in use",
        ["52-keyboard.js::el.addEventListener('keydown', onKey); >> if (e.target !== el || e.altKey || e.ctrlKey || e.metaKey) return;"] = "the target is the graph's canvas",
        ["60-chart.js::el.addEventListener('keydown', c.listeners.key); >> el.addEventListener('focus', c.listeners.focus);"] = "the target is the chart's one tab stop",
        ["30-toolbar.js::on(e.toolbar, 'keydown', ev => { >> const list = buttons();"] = "the target is a toolbar button",
        ["55-media-bar.js::on(bar, 'keydown', ev => { >> const list = barControls(e);"] = "the target is a media control",
        ["22-menu.js::document.addEventListener('keydown', function (e) { >> if (e.key !== 'Tab' || e.defaultPrevented) return;"] = "Tab only compares where focus went",
        ["22-menu.js::document.addEventListener('keydown', function (e) { >> // A chord with Alt, Ctrl or Meta is the browser's; the typeahead below says so too."] = "the target is a menu item",
    };

    private static IEnumerable<(string File, int Line, string Text, string Body, string Sig)> Handlers()
    {
        foreach (var dir in Directory.EnumerateDirectories(Assets.ProjectDir, "*-parts"))
        foreach (var file in Directory.EnumerateFiles(dir, "*.js"))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal) || line.TrimStart().StartsWith("*", StringComparison.Ordinal)) continue;
                var m = Registration.Match(line);
                if (!m.Success || line.Contains("removeEventListener", StringComparison.Ordinal)) continue;

                var start = i;
                var name = m.Groups["handler"].Value;
                if (name.Length > 0 && name != "function" && !name.Contains('.', StringComparison.Ordinal))
                {
                    var def = Array.FindIndex(lines, l => Regex.IsMatch(l, @"function\s+" + Regex.Escape(name) + @"\s*\("));
                    if (def >= 0) start = def;
                }
                var body = string.Join('\n', lines[start..Math.Min(lines.Length, start + 9)]);
                var first = lines.Skip(start + 1).Take(3).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
                yield return (Path.GetFileName(file), i + 1, line.Trim(), body, $"{Path.GetFileName(file)}::{line.Trim()} >> {first}");
            }
        }
    }

    [Fact]
    public void Every_keydown_handler_asks_whether_an_input_method_is_composing_or_is_listed_as_never_reached_by_one()
    {
        var all = Handlers().ToList();
        Assert.True(all.Count > 20, "The scan found too few keydown handlers to be looking at the right files.");

        var offenders = all
            .Where(h => !Regex.IsMatch(h.Body, @"\bcomposing\(") && !NotText.ContainsKey(h.Sig))
            .Select(h => $"{h.File}:{h.Line}: {h.Text}");
        Assert.True(!offenders.Any(),
            "A keydown handler that a text field's composition can reach does not call composing():\n" + string.Join('\n', offenders));
    }

    [Fact]
    public void The_list_names_only_handlers_that_exist()
    {
        var present = Handlers().Select(h => h.Sig).ToHashSet();
        var stale = NotText.Keys.Where(k => !present.Contains(k));
        Assert.True(!stale.Any(), "Listed as never reached by a composition, but no longer a keydown handler:\n" + string.Join('\n', stale));
    }

    [Fact]
    public void No_handler_reads_keyCode_229_or_isComposing_beside_the_helper()
    {
        var offenders = new List<string>();
        foreach (var dir in Directory.EnumerateDirectories(Assets.ProjectDir, "*-parts"))
        foreach (var file in Directory.EnumerateFiles(dir, "*.js"))
        {
            var name = Path.GetFileName(file);
            if (name is "00-core.js" or "10-markup.js" or "20-value.js") continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (Regex.IsMatch(lines[i], @"\.isComposing|\.keyCode\s*===?\s*229") && !lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal))
                    offenders.Add($"{name}:{i + 1}: {lines[i].Trim()}");
            }
        }
        // An input event carries no key code: the one `input` handler that reads isComposing is the ghost text's.
        Assert.True(offenders.All(o => o.StartsWith("23-ghost.js", StringComparison.Ordinal)),
            "Reads the composing flag itself instead of the one helper:\n" + string.Join('\n', offenders));
    }
}
