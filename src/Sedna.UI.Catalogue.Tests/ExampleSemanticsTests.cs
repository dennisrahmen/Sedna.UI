using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The semantics an example's markup has to carry for the person who pastes it: a name only where a role takes one,
/// a named dialog, a switch that says it is one, table headers with a scope, headings that step down one level at
/// a time, and states that are words as well as marks. One test per rule over every example file, so a rule that
/// fails names every offender at once. The rules are in <c>docs/accessibility.md</c>.
/// </summary>
public class ExampleSemanticsTests
{
    /// <summary>Elements whose role the script writes when it finds them, so the markup need not.</summary>
    private static readonly Regex ScriptGivesTheRole = new(
        @"\sdata-(graph|chart|qr|signature-pad|search-list|editor-mention|editor-slash)\b", RegexOptions.Compiled);

    [Fact]
    public void A_picture_says_its_size_and_one_in_a_closed_container_waits_to_be_asked_for()
    {
        // Without width and height the page moves when the picture arrives; a picture inside a dialog, a
        // popover or a hidden block is not on screen until it is opened, so it loads only then. A picture the
        // app draws at run time (`src="@…"`) has no size to write.
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match m in Regex.Matches(source, @"<img\b[^>]*>"))
            {
                var tag = m.Value;
                if (Regex.IsMatch(tag, @"\ssrc=""@")) continue;
                if (!Regex.IsMatch(tag, @"\swidth=") || !Regex.IsMatch(tag, @"\sheight="))
                    problems.Add($"{path}: {ExampleFiles.Short(tag)} has no width and height");

                var before = source[..m.Index];
                var closed = before.LastIndexOf("<dialog", StringComparison.Ordinal) > before.LastIndexOf("</dialog>", StringComparison.Ordinal)
                    || Regex.IsMatch(before[Math.Max(0, before.LastIndexOf('<', Math.Max(0, before.Length - 1)))..], @"^<[^>]*\s(?:popover|hidden)\b[^>]*$");
                if (closed && !tag.Contains("loading=\"lazy\"", StringComparison.Ordinal))
                    problems.Add($"{path}: {ExampleFiles.Short(tag)} sits in a closed container and is not loading=\"lazy\"");
            }

        ExampleFiles.AssertNone(problems, "Give every <img> width and height, and loading=\"lazy\" where it starts out closed or hidden:");
    }

    [Fact]
    public void A_name_sits_only_on_an_element_whose_role_takes_one()
    {
        // A div, span or paragraph has no role that takes a name, so an aria-label on one is dropped and an
        // audit names it. A hidden menu panel is filled by a script that gives it a listbox role.
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match m in Regex.Matches(source, @"<(?:div|span|p|i|b|em|strong|small|code)\b[^>]*>"))
            {
                var tag = m.Value;
                if (!Regex.IsMatch(tag, @"\saria-label(?:ledby)?=") || Regex.IsMatch(tag, @"\srole=")) continue;
                if (ScriptGivesTheRole.IsMatch(tag)) continue;
                if (Regex.IsMatch(tag, @"class=""[^""]*\bmenu\b") && tag.Contains(" hidden", StringComparison.Ordinal)) continue;
                problems.Add($"{path}: {ExampleFiles.Short(tag)}");
            }

        ExampleFiles.AssertNone(problems, "An aria-label on an element with no role is not read. Give it group, img or dialog:");
    }

    /// <summary>Markup written about in a comment — an HTML comment or a line of // — is prose, not a tag.</summary>
    private static string WithoutComments(string source) =>
        Regex.Replace(Regex.Replace(source, @"<!--.*?-->", " ", RegexOptions.Singleline), @"^\s*//.*$", " ", RegexOptions.Multiline);

    [Fact]
    public void A_scroller_a_keyboard_reader_reaches_is_a_group()
    {
        // One role for it everywhere — the carousel's track and a .sedna-scroll alike — so the docs say one thing.
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match m in Regex.Matches(source, @"<div\b[^>]*\stabindex=""0""[^>]*>"))
                if (Regex.IsMatch(m.Value, @"class=""[^""]*\b(?:sedna-scroll|carousel-track)\b") && !m.Value.Contains("role=\"group\"", StringComparison.Ordinal))
                    problems.Add($"{path}: {ExampleFiles.Short(m.Value)}");

        ExampleFiles.AssertNone(problems, "A focusable .sedna-scroll or .carousel-track is role=\"group\" with a name:");
    }

    [Fact]
    public void A_dialog_has_a_name()
    {
        var problems = new List<string>();
        foreach (var (path, raw) in ExampleFiles.With(".razor", ".html", ".txt"))
            foreach (Match m in Regex.Matches(WithoutComments(raw), @"<dialog\b[^>]*>"))
                if (!Regex.IsMatch(m.Value, @"\saria-label(?:ledby)?="))
                    problems.Add($"{path}: {ExampleFiles.Short(m.Value)}");

        ExampleFiles.AssertNone(problems, "A <dialog> is named by its heading (aria-labelledby) or an aria-label:");
    }

    [Fact]
    public void Nothing_claims_a_popup_role_a_panel_does_not_have()
    {
        // aria-haspopup names a role: menu, listbox, tree, grid or dialog. A .menu panel has no role, so a
        // trigger that says "menu" or "true" promises one it does not have.
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.With(".razor", ".html", ".txt"))
            foreach (Match m in Regex.Matches(source, @"aria-haspopup=""(?:menu|true)"""))
                problems.Add($"{path}: {m.Value}");

        ExampleFiles.AssertNone(problems, "Take aria-haspopup off the trigger; aria-expanded says what it does:");
    }

    [Fact]
    public void A_side_area_beside_the_content_has_a_name()
    {
        // The sidebar is the one that needs none: with a second landmark of the kind on the page, that one is told
        // apart by its name.
        var found = 0;
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match m in Regex.Matches(source, @"<aside\b[^>]*>"))
            {
                found++;
                if (!Regex.IsMatch(m.Value, @"\bclass=""sidebar\b") && !Regex.IsMatch(m.Value, @"\saria-label(ledby)?="))
                    problems.Add($"{path}: {m.Value}");
            }
        Assert.True(found > 5, "The examples have no side areas any more.");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void A_switch_says_it_is_one()
    {
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match label in Regex.Matches(source, @"<label\b[^>]*class=""[^""]*\bswitch\b[^""]*""[^>]*>"))
            {
                var input = Regex.Match(source[label.Index..Math.Min(source.Length, label.Index + 400)], @"<input\b[^>]*>");
                if (input.Success && !input.Value.Contains("role=\"switch\"", StringComparison.Ordinal))
                    problems.Add($"{path}: {ExampleFiles.Short(input.Value)}");
            }

        ExampleFiles.AssertNone(problems, "The checkbox in a .switch carries role=\"switch\":");
    }

    [Fact]
    public void A_table_header_says_which_cells_it_heads()
    {
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match m in Regex.Matches(source, @"<th\b[^>]*>"))
                if (!Regex.IsMatch(m.Value, @"\s(?:scope|role)="))
                    problems.Add($"{path}: {ExampleFiles.Short(m.Value)}");

        ExampleFiles.AssertNone(problems, "A <th> carries scope=\"col\", \"row\", \"colgroup\" or \"rowgroup\":");
    }

    [Fact]
    public void Headings_in_an_example_step_down_one_level_at_a_time()
    {
        // A modal or a drawer is its own context and titles itself with an h3 by the library's own markup, so a
        // heading inside one is not part of the page's outline.
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
        {
            var page = Regex.Replace(source, @"<dialog\b.*?</dialog>|<div class=""(?:drawer|modal-backdrop)\b.*?</div>\s*</div>\s*</div>", " ", RegexOptions.Singleline);
            var levels = Regex.Matches(page, @"<h([1-6])\b").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            for (var i = 1; i < levels.Count; i++)
                if (levels[i] > levels[i - 1] + 1)
                    problems.Add($"{path}: h{levels[i - 1]} is followed by h{levels[i]}");
        }

        ExampleFiles.AssertNone(problems, "A heading is at most one level below the one before it. A card's title in a page recipe is an <h2>:");
    }

    [Fact]
    public void The_current_item_is_aria_current_and_never_a_data_state()
    {
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.With(".razor", ".html", ".txt"))
            if (Regex.IsMatch(source, @"data-state=""current"""))
                problems.Add(path);

        ExampleFiles.AssertNone(problems, "The current step, plan item or timeline entry is aria-current=\"step\"; data-state holds done, warn, failed and skipped:");
    }

    [Fact]
    public void A_finished_step_is_text_as_well_as_a_mark()
    {
        // The marker of a done, failed, skipped or warned step is a filled circle or an icon, which a screen
        // reader does not read. The state is a .visually-hidden word in the item; the current step is
        // aria-current. A graph record's state is its data-meta, in the graph's own words.
        var problems = new List<string>();
        foreach (var (path, source) in ExampleFiles.Markup())
            foreach (Match m in Regex.Matches(source, @"<li\b[^>]*\sdata-state=""(?<state>done|failed|skipped|warn)""[^>]*>"))
            {
                if (m.Value.Contains("data-node", StringComparison.Ordinal)) continue;
                var inWorkflow = Regex.IsMatch(source[Math.Max(0, m.Index - 400)..m.Index], @"<ol[^>]*class=""[^""]*\bworkflow");
                if (inWorkflow || !Regex.IsMatch(path, @"^(AgentChat|AgentSteps|Collections|FormFlow|PageRecipes|Timeline)/")) continue;

                var state = m.Groups["state"].Value;
                var after = source[(m.Index + m.Length)..Math.Min(source.Length, m.Index + m.Length + 120)];
                if (!after.TrimStart().StartsWith("<span class=\"visually-hidden\"", StringComparison.Ordinal))
                    problems.Add($"{path}: {ExampleFiles.Short(m.Value)} says {state} with a mark only");
            }

        ExampleFiles.AssertNone(problems, "Add <span class=\"visually-hidden\">Completed: </span> (or Failed, Skipped) first in the item, and aria-current on the current step:");
    }
}
