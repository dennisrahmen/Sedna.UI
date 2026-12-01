using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What an example's form markup has to carry for the person who pastes it: buttons that do not submit by
/// accident, forms that post with names, a summary that can take focus, hints that stay out of a name, and a
/// name and a dialog on every picker. One test per rule over every example file, so a rule that fails names
/// every offender at once.
/// </summary>
public class ExampleFormRulesTests
{
    private static IEnumerable<(string Path, string Source)> Examples() =>
        Directory.EnumerateFiles(CatalogueAssets.ExamplesDir, "*", SearchOption.AllDirectories)
            .Where(p => p.EndsWith(".razor", StringComparison.Ordinal) || p.EndsWith(".html", StringComparison.Ordinal))
            .Select(p => (Path.GetRelativePath(CatalogueAssets.ExamplesDir, p), File.ReadAllText(p)));

    private static IEnumerable<(string Path, string Source)> Live() =>
        Examples().Where(e => e.Path.EndsWith(".razor", StringComparison.Ordinal));

    private static void AssertNone(IEnumerable<string> problems, string rule)
    {
        var list = problems.ToList();
        Assert.True(list.Count == 0, $"{rule}\n\n{string.Join("\n", list)}");
    }

    private static string Short(string tag) => Regex.Replace(tag, @"\s+", " ").Trim() is { Length: > 110 } s ? s[..110] + "…" : Regex.Replace(tag, @"\s+", " ").Trim();

    private static bool InDialogForm(string source, int at)
    {
        var form = source.LastIndexOf("<form", at, StringComparison.Ordinal);
        var close = source.LastIndexOf("</form>", at, StringComparison.Ordinal);
        if (form < 0 || form < close) return false;
        var open = source[form..(source.IndexOf('>', form) + 1)];
        return open.Contains("method=\"dialog\"", StringComparison.Ordinal);
    }

    [Fact]
    public void A_button_says_its_type_unless_it_sits_in_a_dialog_form()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Examples())
            foreach (Match m in Regex.Matches(source, @"<button\b[^>]*>"))
                if (!m.Value.Contains("type=", StringComparison.Ordinal) && !InDialogForm(source, m.Index))
                    problems.Add($"{path}: {Short(m.Value)}");

        AssertNone(problems, "A <button> with no type submits the form it lands in, so a reader who pastes the example into one gets a submit nobody wrote. Add type=\"button\" to:");
    }

    [Fact]
    public void A_form_has_a_method_and_its_controls_have_names_unless_a_component_handles_it()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Examples())
            foreach (Match f in Regex.Matches(source, @"<form\b([^>]*)>"))
            {
                var attrs = f.Groups[1].Value;
                if (attrs.Contains("method=", StringComparison.Ordinal)) { problems.AddRange(Unnamed(path, source, f)); continue; }
                var handled = attrs.Contains("@onsubmit", StringComparison.Ordinal)
                    || attrs.Contains("chat-composer", StringComparison.Ordinal)
                    || attrs.Contains("chat-bubble--editing", StringComparison.Ordinal);
                if (!handled) problems.Add($"{path}: <form{Short(attrs)}> has no method");
            }

        AssertNone(problems, "Without a method a form posts as a GET and puts every field in the address; without names it posts nothing. A form an example shows carries method=\"post\" (or \"get\" for a search) and a name on each control. Fix:");
    }

    private static IEnumerable<string> Unnamed(string path, string source, Match form)
    {
        var end = source.IndexOf("</form>", form.Index, StringComparison.Ordinal);
        if (end < 0 || form.Groups[1].Value.Contains("method=\"dialog\"", StringComparison.Ordinal)) yield break;
        foreach (Match c in Regex.Matches(source[form.Index..end], @"<(input|select|textarea)\b([^>]*?)/?>"))
        {
            var a = c.Groups[2].Value;
            var type = Regex.Match(a, "type=\"([^\"]+)\"") is { Success: true } t ? t.Groups[1].Value : "text";
            if (a.Contains("name=", StringComparison.Ordinal) || type is "button" or "submit" or "reset" or "image") continue;
            if (a.Contains("form-combo-input", StringComparison.Ordinal) || a.Contains("cell-editor", StringComparison.Ordinal)
                || a.Contains("data-menu-filter", StringComparison.Ordinal) || a.Contains("data-search", StringComparison.Ordinal)
                || a.Contains("data-transfer-from", StringComparison.Ordinal)) continue;   // a staging list posts nothing
            yield return $"{path}: {Short(c.Value)} has no name";
        }
    }

    [Fact]
    public void An_alert_that_links_to_fields_can_take_focus()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
            foreach (Match m in Regex.Matches(source, @"<div class=""alert[^""]*""([^>]*)>(?<body>.*?)</div>\s*(?=<)", RegexOptions.Singleline))
                if (Regex.IsMatch(m.Groups["body"].Value, @"<a href=""#[^""]+""") && !m.Groups[1].Value.Contains("tabindex=\"-1\"", StringComparison.Ordinal))
                    problems.Add($"{path}: {Short(m.Value[..Math.Min(m.Value.Length, 120)])}");

        AssertNone(problems, "A validation summary is shown with the page, not changed, so it is not announced reliably; focus is. It carries tabindex=\"-1\" so the app can move focus to it. Add it to:");
    }

    [Fact]
    public void A_label_that_says_required_is_matched_by_the_attribute_on_its_control()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
            foreach (Match l in Regex.Matches(source, @"<label[^>]*form-label--required[^>]*\bfor=""([^""]+)"""))
            {
                var control = Regex.Match(source, @"<(input|select|textarea)\b[^>]*\bid=""" + Regex.Escape(l.Groups[1].Value) + @"""[^>]*>");
                if (control.Success && !Regex.IsMatch(control.Value, @"\brequired\b"))
                    problems.Add($"{path}: #{l.Groups[1].Value}");
            }

        AssertNone(problems, "The * on a required label is decoration; the control carries required. Add it to:");
    }

    [Fact]
    public void A_choice_hint_inside_a_label_is_described_not_named()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
            foreach (Match l in Regex.Matches(source, @"<label\b[^>]*>.*?</label>", RegexOptions.Singleline))
                if (l.Value.Contains("choice-hint", StringComparison.Ordinal))
                {
                    var input = Regex.Match(l.Value, @"<input\b[^>]*>").Value;
                    if (!input.Contains("aria-labelledby=", StringComparison.Ordinal) || !input.Contains("aria-describedby=", StringComparison.Ordinal))
                        problems.Add($"{path}: {Short(input)}");
                }

        AssertNone(problems, "Inside a <label> a .choice-hint becomes part of the control's name. The control names its label's own text with aria-labelledby and the hint with aria-describedby:");
    }

    [Fact]
    public void A_revealed_password_field_and_an_api_token_field_are_not_corrected_or_remembered()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
        {
            foreach (Match b in Regex.Matches(source, @"<button\b[^>]*\bdata-reveal\b[^>]*aria-controls=""([^""]+)""[^>]*>"))
            {
                var field = Regex.Match(source, @"<input\b[^>]*\bid=""" + Regex.Escape(b.Groups[1].Value) + @"""[^>]*>").Value;
                if (field.Length == 0) continue;
                foreach (var need in new[] { "autocapitalize=\"none\"", "spellcheck=\"false\"" })
                    if (!field.Contains(need, StringComparison.Ordinal)) problems.Add($"{path}: #{b.Groups[1].Value} lacks {need}");
            }
            foreach (Match p in Regex.Matches(source, @"<input\b[^>]*type=""password""[^>]*>"))
                if (!p.Value.Contains("autocomplete=", StringComparison.Ordinal)) problems.Add($"{path}: {Short(p.Value)} has no autocomplete");
        }

        AssertNone(problems, "A revealed password is text for a moment: capitalising and correcting it must be off, and a password field says what it is for (current-password, new-password) or off for a token:");
    }

    [Fact]
    public void An_output_that_follows_a_range_is_not_a_live_region()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
            foreach (Match o in Regex.Matches(source, @"<output\b[^>]*>"))
                if (!o.Value.Contains("aria-live=\"off\"", StringComparison.Ordinal)) problems.Add($"{path}: {Short(o.Value)}");

        AssertNone(problems, "An <output> is an implicit live region and is rewritten on every input, so it is read beside the slider's own value. aria-live=\"off\" on:");
    }

    [Fact]
    public void A_ghost_field_has_the_live_region_that_says_its_suggestion()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
            if (source.Contains("data-suggestion", StringComparison.Ordinal) && !source.Contains("data-ghost-live", StringComparison.Ordinal))
                problems.Add(path);

        AssertNone(problems, "The suggestion is drawn in an aria-hidden mirror: without a [data-ghost-live] region Tab inserts text nobody heard. Add one to:");
    }

    [Fact]
    public void A_status_in_the_actions_row_is_a_status()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Examples())
            foreach (Match s in Regex.Matches(source, @"<p class=""form-actions-status""[^>]*>"))
                if (!s.Value.Contains("role=\"status\"", StringComparison.Ordinal)) problems.Add($"{path}: {s.Value}");

        AssertNone(problems, "The words that say work is unsaved are a status message:");
    }

    [Fact]
    public void A_date_picker_is_a_named_dialog_and_the_button_that_opens_it_says_which_date()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
        {
            foreach (Match d in Regex.Matches(source, @"<div class=""popover datepicker""[^>]*>"))
            {
                if (!d.Value.Contains("role=\"dialog\"", StringComparison.Ordinal) || !Regex.IsMatch(d.Value, @"aria-label(ledby)?="))
                    problems.Add($"{path}: {Short(d.Value)} is not a named dialog");
                var id = Regex.Match(d.Value, @"\bid=""([^""]+)""").Groups[1].Value;
                var trigger = Regex.Match(source, @"<button\b[^>]*popovertarget=""" + Regex.Escape(id) + @"""(?![^>]*popovertargetaction)[^>]*>");
                if (trigger.Success && !Regex.IsMatch(trigger.Value, @"aria-label(ledby)?="))
                    problems.Add($"{path}: the button for #{id} is named by its value alone");
            }
        }

        AssertNone(problems, "A date picker is a dialog with a name, and its button is named by the field's label and its value (aria-labelledby), because a date alone does not say which date:");
    }

    [Fact]
    public void A_popover_that_holds_form_controls_is_a_named_dialog()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
        {
            var lines = source.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (!Regex.IsMatch(lines[i], @"<div class=""popover[^""]*""[^>]*\bpopover\b")) continue;
                var indent = lines[i].Length - lines[i].TrimStart().Length;
                var body = new List<string>();
                for (var j = i + 1; j < Math.Min(lines.Length, i + 90); j++)
                {
                    if (lines[j].TrimStart().StartsWith("</div>", StringComparison.Ordinal) && lines[j].Length - lines[j].TrimStart().Length == indent) break;
                    body.Add(lines[j]);
                }
                var holds = Regex.IsMatch(string.Join('\n', body), @"<input|<select|<textarea|form-check|aria-pressed|role=""listbox""");
                if (holds && (!lines[i].Contains("role=\"dialog\"", StringComparison.Ordinal) || !Regex.IsMatch(lines[i], @"aria-label(ledby)?=")))
                    problems.Add($"{path}:{i + 1}: {Short(lines[i])}");
            }
        }

        AssertNone(problems, "A popover with controls in it is a dialog, and a dialog has a name:");
    }

    [Fact]
    public void Only_the_header_search_and_a_page_of_results_are_search_landmarks()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Examples())
        {
            foreach (Match m in Regex.Matches(source, @"role=""search"""))
                problems.Add($"{path}: role=\"search\" — use <search>");
            foreach (Match m in Regex.Matches(source, @"<search\b[^>]*>"))
            {
                var ok = path is "Search\\HeaderSearch.razor" or "Search/HeaderSearch.razor" or "Search\\AnchoredSearch.html" or "Search/AnchoredSearch.html"
                    or "Mochi\\Controls.razor" or "Mochi/Controls.razor" or "Topbar\\UserMenu.razor" or "Topbar/UserMenu.razor"
                    or "PageRecipes\\SearchResults.razor" or "PageRecipes/SearchResults.razor";
                if (!ok) problems.Add($"{path}: {m.Value}");
            }
        }

        AssertNone(problems, "A <search> landmark is for the header search and a page of search results; a table filter or a toolbar search is not one:");
    }

    [Fact]
    public void A_search_field_says_what_its_enter_key_does()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Examples())
            foreach (Match i in Regex.Matches(source, @"<input\b[^>]*type=""search""[^>]*>"))
                if (!i.Value.Contains("enterkeyhint=\"search\"", StringComparison.Ordinal)) problems.Add($"{path}: {Short(i.Value)}");

        AssertNone(problems, "A phone labels its return key from enterkeyhint; a search field says search:");
    }

    [Fact]
    public void A_calendar_view_is_a_named_group()
    {
        var problems = new List<string>();
        foreach (var (path, source) in Live())
            foreach (Match v in Regex.Matches(source, @"<div class=""cal-(?:month|week|timeline|year|agenda)(?:\s[^""]*)?""[^>]*>"))
                if (!v.Value.Contains("cal-month--mini", StringComparison.Ordinal)
                    && (!v.Value.Contains("role=\"group\"", StringComparison.Ordinal) || !Regex.IsMatch(v.Value, @"aria-label(ledby)?=")))
                    problems.Add($"{path}: {Short(v.Value)}");

        AssertNone(problems, "A month, a week, a timeline, a year and an agenda are each a group the reader can be told the name of:");
    }
}
