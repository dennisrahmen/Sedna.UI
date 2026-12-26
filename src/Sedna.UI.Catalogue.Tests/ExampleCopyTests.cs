using System.Globalization;
using System.Text.RegularExpressions;
using Sedna.UI.Catalogue.Mcp.Markup;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// What an example carries into the app that copies it: no layout of the demo's, one way to write each part,
/// and what a screen reader and a phone need. One test per rule over every example file.
/// </summary>
public class ExampleCopyTests
{
    private static readonly List<(string Path, string Source, MarkupDocument Markup)> Examples =
        [.. ExampleFiles.Markup().Select(f => (f.Path, f.Source, MarkupReader.Read(f.Source)))];

    private static IEnumerable<(string At, MarkupElement Element)> Elements() =>
        from example in Examples
        from element in example.Markup.Elements
        select ($"{example.Path}:{element.Line}: {element.Describe()}", element);

    private static bool Has(MarkupElement element, string name) => element.Classes.Contains(name);

    private static bool Inside(MarkupElement element, Func<MarkupElement, bool> what) => element.Ancestors().Any(what);

    [Fact]
    public void An_inline_style_holds_only_what_comes_from_data()
    {
        // A place in a grid, a share of a bar and the name that ties a panel to its anchor are values of the
        // record on screen, and a spotlight stands where the app measured the control it points at. A width, a height or a margin of the demo's is a parameter of CatExample.
        var problems =
            from item in Elements()
            let style = item.Element["style"]
            where !string.IsNullOrWhiteSpace(style)
            from declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            let property = declaration.Split(':')[0].Trim()
            where !property.StartsWith("--", StringComparison.Ordinal) && !property.StartsWith('@')
            where property is not ("grid-column" or "grid-row" or "grid-area" or "anchor-name" or "position-anchor")
            where !(property == "width" && Has(item.Element, "progress-bar"))
            where !(property is "top" or "left" or "inset-inline-end" or "width" or "height" or "border-radius"
                && Has(item.Element, "spotlight-hole"))
            where !(property is "top" or "left" or "inset-inline-end" && Has(item.Element, "spotlight-tip"))
            select $"{item.At}: {declaration}";

        ExampleFiles.AssertNone(problems,
            "Whoever copies the example copies this too. Use a class or the component's own custom property; "
            + "a width, height or room that only the demo needs is a parameter of CatExample (Width, Height, Room, Static):");
    }

    [Fact]
    public void A_layout_with_a_sidebar_answers_to_a_narrow_window()
    {
        var problems =
            from example in Examples
            where !example.Path.EndsWith("CollapsedRail.razor", StringComparison.Ordinal)
            let sidebars = example.Markup.Elements.Where(e => Has(e, "sidebar")).ToList()
            from layout in example.Markup.Elements.Where(e => Has(e, "layout"))
            where sidebars.Exists(s => s.Ancestors().Contains(layout))
                && !Has(layout, "layout--responsive") && !Has(layout, "layout--bottombar") && !Has(layout, "layout--flow")
            select $"{example.Path}:{layout.Line}: {layout.Describe()}";

        ExampleFiles.AssertNone(problems, "On a phone the sidebar takes most of the window. Add layout--responsive:");
    }

    [Fact]
    public void A_button_that_closes_a_dialog_says_what_it_returns()
    {
        // A submit button without a value leaves the dialog's returnValue as the last one set it, so a dialog
        // saved once and then closed with its X reports "save" again.
        var problems =
            from item in Elements()
            where item.Element.Name == "button" && !item.Element.Open
                && item.Element["type"] is null or "submit" && !item.Element.Attributes.ContainsKey("value")
                && !item.Element.Attributes.Keys.Any(k => k.StartsWith("@onclick", StringComparison.Ordinal))
                && Inside(item.Element, e => e.Name == "form" && e["method"] == "dialog")
                && !Inside(item.Element, e => Has(e, "lightbox"))
            where item.Element.Name == "button"
            select item.At;

        ExampleFiles.AssertNone(problems, "A button of a form method=\"dialog\" has a value (\"cancel\" for the X), or is a type=\"button\":");
    }

    [Fact]
    public void A_menu_has_no_menu_role()
    {
        // The role promises arrow keys between items that are no tab stops of their own; every item of a .menu
        // is one. The menu of a graph is the exception, and docs/surfaces.md says why.
        var problems =
            from item in Elements()
            where item.Element["role"] is "menu" or "menuitem" or "menuitemcheckbox" or "menuitemradio"
                && !Has(item.Element, "graph-menu") && !Inside(item.Element, e => Has(e, "graph-menu"))
            select item.At;

        ExampleFiles.AssertNone(problems, "Leave the role out: a .menu is a group of buttons and links:");
    }

    [Fact]
    public void An_icon_needs_no_aria_hidden()
    {
        var problems =
            from item in Elements()
            where item.Element.Attributes.ContainsKey("aria-hidden")
                && item.Element.Classes.Any(c => c.StartsWith("ri-", StringComparison.Ordinal))
            select item.At;

        ExampleFiles.AssertNone(problems, "The icon font is silent by itself, so the attribute says nothing and half the examples lack it. Take it off:");
    }

    [Fact]
    public void A_weekday_fits_its_date()
    {
        var problems = new List<string>();
        foreach (var (path, source, _) in Examples)
        {
            var text = Regex.Replace(source, "&(?:nbsp|#160);", " ");
            foreach (Match m in Regex.Matches(text, $@"\b(?<day>{Days})\b,? (?<number>\d{{1,2}}) (?<month>{Months})\b(?: (?<year>20\d\d))?"))
                if (DateOf(m) is not { } date || !Fits(date, m.Groups["day"].Value))
                    problems.Add($"{path}:{Line(text, m.Index)}: {m.Value}");
        }

        ExampleFiles.AssertNone(problems, $"The day of the week and the date do not belong together (without a year it is {Year}):");
    }

    [Fact]
    public void A_calendar_is_named_after_the_days_it_shows()
    {
        var problems = new List<string>();
        foreach (var (path, source, _) in Examples)
        {
            var names = Regex.Matches(source, $@"<\w+ class=""cal-[^""]*""[^>]*aria-label=""(?<name>[^""]*?(?<month>{Months}) (?<year>20\d\d))[^""]*""[^>]*>");
            for (var i = 0; i < names.Count; i++)
            {
                var name = names[i];
                var end = i + 1 < names.Count ? names[i + 1].Index : source.Length;
                var body = source[(name.Index + name.Length)..end];
                // The head of a column, "Mon" or "Mon 14", and the cells of a month that are not another month's.
                var heads = Regex.Matches(body, $@"class=""cal-weekday(?:\s[^""]*)?""[^>]*>(?:\s|<[^>]+>)*(?<day>{Days})\b(?=(?:\s|<[^>]+>)*(?<number>\d{{1,2}})?)").ToList();
                if (heads.Count == 0) continue;
                var cells = Regex.Matches(body, @"<\w+ class=""(?<classes>cal-day(?:\s[^""]*)?)""[^>]*>(?:\s|<[^>]+>)*(?<number>\d{1,2})?").ToList();
                var at = heads[0].Groups["number"].Success ? 0
                    : cells.FindIndex(c => c.Groups["number"].Success && !c.Groups["classes"].Value.Contains("cal-day--outside", StringComparison.Ordinal));
                if (at < 0) continue;

                var number = heads[0].Groups["number"].Success ? heads[0].Groups["number"].Value : cells[at].Groups["number"].Value;
                var weekday = heads[at % heads.Count].Groups["day"].Value;
                var date = Date(int.Parse(name.Groups["year"].Value, CultureInfo.InvariantCulture),
                    MonthOf(name.Groups["month"].Value), int.Parse(number, CultureInfo.InvariantCulture));
                if (date is null || !Fits(date.Value, weekday))
                    problems.Add($"{path}:{Line(source, name.Index)}: \"{name.Groups["name"].Value}\" shows {weekday} {number}");
            }
        }

        ExampleFiles.AssertNone(problems, "A screen reader says the calendar's name, and it is not the month of the days under it:");
    }

    [Fact]
    public void A_control_with_only_an_icon_has_a_name()
    {
        var problems =
            from item in Elements()
            where item.Element.Name is "button" or "a" && !item.Element.HasContent && !item.Element.Open
                && !Inside(item.Element, e => e.Name == "template")   // The script fills it in.
                && !(item.Element["aria-hidden"] is "true" && item.Element["tabindex"] is "-1")   // For a pointer alone.
                && string.IsNullOrWhiteSpace(item.Element["aria-label"]) && string.IsNullOrWhiteSpace(item.Element["aria-labelledby"])
            select item.At;

        ExampleFiles.AssertNone(problems, "Nothing says what this does. Give it an aria-label:");
    }

    [Fact]
    public void A_page_link_that_leads_nowhere_keeps_its_name()
    {
        var problems =
            from item in Elements()
            where Has(item.Element, "page-link") && !item.Element.HasContent && string.IsNullOrWhiteSpace(item.Element["aria-label"])
                || Has(item.Element, "page-link") && item.Element.Attributes.ContainsKey("aria-disabled") && item.Element["role"] is null && item.Element.Name == "span"
            select item.At;

        ExampleFiles.AssertNone(problems, "A span has no role: write role=\"link\" aria-disabled=\"true\", and an aria-label where only an icon is shown:");
    }

    [Fact]
    public void A_rejected_field_names_its_message()
    {
        var problems = new List<string>();
        foreach (var (path, _, markup) in Examples)
            foreach (var field in markup.Elements.Where(e => e["aria-invalid"] == "true"))
            {
                if (field["type"] == "hidden") continue;   // The control that shows it is the one that is read out.
                var takes = field.Name is "input" or "select" or "textarea" || field["role"] is not null || field.Name == "fieldset" || field.IsComponent;
                var names = field["aria-describedby"] ?? field["aria-errormessage"] ?? field.Ancestors()
                    .Where(a => a["role"] is "group" or "radiogroup" || a.Name == "fieldset").Select(a => a["aria-describedby"]).FirstOrDefault(d => d is not null);
                if (!takes) problems.Add($"{path}:{field.Line}: {field.Describe()} has no role that can be invalid; put it on the control");
                else if (string.IsNullOrWhiteSpace(names)) problems.Add($"{path}:{field.Line}: {field.Describe()}");
            }

        ExampleFiles.AssertNone(problems,
            "The red edge says that something is wrong and not what. Point aria-describedby of the field, or of its group, at the message:");
    }

    [Fact]
    public void A_buttons_modifiers_are_in_one_order()
    {
        // Search and replace in an app finds the button only when it is written one way.
        var problems =
            from item in Elements()
            where Has(item.Element, "btn")
            let modifiers = item.Element.Words.Where(w => !w.Dynamic && !w.InExpression && w.Text.StartsWith("btn--", StringComparison.Ordinal))
                .Select(w => w.Text["btn--".Length..]).ToList()
            where !modifiers.Select(Rank).SequenceEqual(modifiers.Select(Rank).Order())
            select $"{item.At}";

        ExampleFiles.AssertNone(problems, "Write the tone, then solid, outline or ghost, then icon, pill or fill, then the size:");

        static int Rank(string modifier) => modifier switch
        {
            "brand" or "go" or "warn" or "danger" or "info" or "secret" => 0,
            "solid" or "outline" or "ghost" => 1,
            "sm" or "lg" => 3,
            _ => 2,
        };
    }

    [Fact]
    public void A_select_has_one_base_class()
    {
        var problems =
            from item in Elements()
            where Has(item.Element, "form-select") && item.Element.Classes.Any(c => c.StartsWith("form-input", StringComparison.Ordinal))
            select item.At;

        ExampleFiles.AssertNone(problems, "form-select brings the field with it, its sizes too (form-select--sm). Leave form-input out:");
    }

    [Fact]
    public void A_log_and_a_segmented_choice_carry_the_same_attributes_everywhere()
    {
        var problems =
            (from item in Elements()
             where item.Element["role"] == "log" && !item.Element.Attributes.ContainsKey("aria-live")
             select $"{item.At}: add aria-live=\"polite\"")
            .Concat(
                from example in Examples
                from segmented in example.Markup.Elements.Where(e => Has(e, "segmented"))
                let radios = example.Markup.Elements.Any(e => e["type"] == "radio" && e.Ancestors().Contains(segmented))
                let named = segmented.Attributes.ContainsKey("aria-label") || segmented.Attributes.ContainsKey("aria-labelledby")
                where !named || segmented["role"] != (radios ? "radiogroup" : "group") && segmented["role"] != "toolbar"
                    && !(segmented["role"] == "tablist" && !radios)
                select $"{example.Path}:{segmented.Line}: {segmented.Describe()}: {(named ? $"role=\"{(radios ? "radiogroup" : "group")}\"" : "it has no name")}");

        ExampleFiles.AssertNone(problems, "Radio buttons are a named radiogroup, buttons a named group, and a log is announced:");
    }

    [Fact]
    public void A_name_is_not_said_twice()
    {
        var problems =
            from item in Elements()
            let name = item.Element["aria-label"]
            where !string.IsNullOrWhiteSpace(name) && !name.StartsWith('@') && Inside(item.Element, e => e["aria-label"] == name)
            select $"{item.At}: {name}";

        ExampleFiles.AssertNone(problems, "The element around it has the same name, so a screen reader says it twice. Name the outer one after what it does (\"Open orders, columns\"):");
    }

    [Fact]
    public void Buttons_beside_each_other_in_a_list_say_which_row_they_act_on()
    {
        var problems =
            from example in Examples
            let markup = example.Markup.Elements
            from rows in markup.Where(e => e.Name is "ul" or "ol" or "tbody")
            let names = from button in markup
                        where button.Name == "button" && button.Attributes.ContainsKey("aria-label")
                        let row = button.Ancestors().FirstOrDefault(a => a.Name is "li" or "tr")
                        where row is not null && row.Parent == rows && !button["aria-label"]!.StartsWith('@')
                        select (Row: row, Name: button["aria-label"]!)
            from same in names.GroupBy(n => n.Name)
            where same.Select(s => s.Row).Distinct().Count() > 1
            select $"{example.Path}:{rows.Line}: \"{same.Key}\" in {same.Select(s => s.Row).Distinct().Count()} rows";

        ExampleFiles.AssertNone(problems, "Read out on its own, the button does not say what it acts on. Put the row's name into it (\"Move ORD-4209 up\"):");
    }

    [Fact]
    public void A_key_is_a_kbd_element()
    {
        var problems = from item in Elements() where Has(item.Element, "kbd") && item.Element.Name != "kbd" select item.At;
        ExampleFiles.AssertNone(problems, "A key is <kbd class=\"kbd\">:");
    }

    [Fact]
    public void An_action_has_the_icon_of_the_table()
    {
        var problems = new List<string>();
        foreach (var (path, source, _) in Examples)
            foreach (Match control in Regex.Matches(source, @"<(?<tag>button|a)\b(?<attributes>[^>]*)>(?<inner>.*?)</\k<tag>>", RegexOptions.Singleline))
            {
                var icon = Regex.Match(control.Groups["inner"].Value, @"<i class=""(?<icon>ri-[\w-]+)");
                if (!icon.Success || control.Value.Contains("card", StringComparison.Ordinal)) continue;
                var label = Regex.Replace(Regex.Replace(control.Groups["inner"].Value, "<[^>]+>", " "), @"\s+", " ").Trim();
                if (label.Length == 0) label = Regex.Match(control.Groups["attributes"].Value, @"aria-label=""(?<l>[^""]*)").Groups["l"].Value;

                foreach (var (words, icons) in Icons.Value)
                    if (words.Exists(w => label.StartsWith(w, StringComparison.Ordinal) && (label.Length == w.Length || !char.IsLetter(label[w.Length])))
                        && !icons.Contains(icon.Groups["icon"].Value))
                        problems.Add($"{path}:{Line(source, control.Index)}: \"{label}\" has {icon.Groups["icon"].Value}, not {icons[0]}");
            }

        ExampleFiles.AssertNone(problems, "One action has one icon. The table is in docs/design-guide/principles.md:");
    }

    [Fact]
    public void A_message_has_the_icon_of_its_severity()
    {
        var expected = new Dictionary<string, string> { ["warn"] = "ri-alert-line", ["danger"] = "ri-error-warning-line" };
        var problems =
            from example in Examples
            from Match m in Regex.Matches(example.Source,
                @"class=""(?:alert|toast|callout|page-banner|banner)(?: [^""]*?)?\b(?:alert|toast|callout|page-banner|banner)--(?<tone>warn|danger)\b[^""]*""[^>]*>\s*<i class=""(?<icon>ri-(?:alert|error-warning|close-circle|information|checkbox-circle)-(?:line|fill))")
            where m.Groups["icon"].Value != expected[m.Groups["tone"].Value]
            select $"{example.Path}:{Line(example.Source, m.Index)}: {m.Groups["tone"].Value} has {m.Groups["icon"].Value}, not {expected[m.Groups["tone"].Value]}";

        ExampleFiles.AssertNone(problems, "The same mark means one severity in every message:");
    }

    [Fact]
    public void Demo_data_is_written_one_way()
    {
        (string Pattern, string Say)[] rules =
        [
            (@">[^<>{}@]*\bemail\b[^<>{}]*<", "e-mail"),
            (@">[^<>{}]*\b\d{1,2} ?(?:am|pm)\b[^<>{}]*<", "the 24-hour clock: 14:00"),
            (@">[^<>{}]*€\s?\d[^<>{}]*<", "1,240.00 EUR"),
            (@">[^<>{}]*\b[Oo]rder \d{4,}[^<>{}]*<", "the number as the app shows it: ORD-4209"),
        ];
        var problems =
            from example in Examples
            from rule in rules
            from Match m in Regex.Matches(example.Source, rule.Pattern)
            select $"{example.Path}:{Line(example.Source, m.Index)}: {Regex.Replace(m.Value.Trim('<', '>'), @"\s+", " ").Trim()} (write {rule.Say})";

        ExampleFiles.AssertNone(problems, "The examples show one app, so they write a thing one way:");
    }

    [Fact]
    public void An_example_is_short_enough_to_copy()
    {
        // The live run is a whole small program: the diagrams, the script of events and the player behind
        // them. Its steps, choices and events are cut; a copy without the rest would not run.
        var problems =
            from example in Examples
            let length = ExamplePrintTests.Printed(example.Path, example.Source).Length
            where length > (example.Path.EndsWith("Interop/WorkflowLiveRun.razor", StringComparison.Ordinal) ? 16000 : 8000)
            orderby length descending
            select $"{example.Path}: {length} characters";

        ExampleFiles.AssertNone(problems,
            "The page prints all of it and an agent pays for every line. Put what only repeats between "
            + "<!-- cut: what is left out --> and <!-- /cut -->, in C# between // cut: and // /cut:");
    }

    [Fact]
    public void A_card_on_a_page_has_a_heading()
    {
        var problems =
            from example in Examples
            from head in example.Markup.Elements.Where(e => Has(e, "card-head"))
            where !head.Ancestors().Any(a => a.Name == "li")
                && !example.Markup.Elements.Any(e => e.Ancestors().Contains(head)
                    && (e.Name is "h1" or "h2" or "h3" or "h4" or "h5" or "nav" || Has(e, "tabs")))
                && !head.Ancestors().Any(a => a.Attributes.ContainsKey("aria-label") || a.Attributes.ContainsKey("aria-labelledby"))
            select $"{example.Path}:{head.Line}";

        ExampleFiles.AssertNone(problems,
            "Someone who moves by headings passes this card. Write its title as a heading of the level it stands on; "
            + "<strong> is for a card that repeats in a list (<li>):");
    }

    [Fact]
    public void A_person_has_one_avatar_colour()
    {
        // The colours are listed beside the names in src/Sedna.UI.Catalogue/CLAUDE.md.
        var colours = new Dictionary<string, string?> { ["AF"] = null, ["JW"] = null, ["PN"] = "viz-2", ["TF"] = "viz-4", ["RN"] = "viz-5" };
        var problems =
            from example in Examples
            from Match m in Regex.Matches(example.Source, @"<span class=""avatar(?<classes>[^""]*)""[^>]*>\s*(?<initials>[A-Z]{2})\s*<")
            where colours.ContainsKey(m.Groups["initials"].Value)
            let has = Regex.Match(m.Groups["classes"].Value, @"avatar--(?<colour>viz-\d)")
            let colour = has.Success ? has.Groups["colour"].Value : null
            where colour != colours[m.Groups["initials"].Value]
            select $"{example.Path}:{Line(example.Source, m.Index)}: {m.Groups["initials"].Value} has {colour ?? "no colour"}, not {colours[m.Groups["initials"].Value] ?? "none"}";

        ExampleFiles.AssertNone(problems, "A colour that changes from page to page tells nobody apart:");
    }

    [Fact]
    public void A_title_names_one_example()
    {
        var problems = PageTitles().GroupBy(t => t.Title, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => $"\"{g.Key}\": {string.Join(", ", g.Select(t => t.Page))}");

        ExampleFiles.AssertNone(problems, "A search result shows the title first. Put the part in it (\"Badge sizes\", not \"Sizes\"):");
    }

    private static IEnumerable<(string Page, string Title)> PageTitles() =>
        from file in Directory.EnumerateFiles(CatalogueAssets.PagesDir, "*.razor")
        from Match m in Regex.Matches(File.ReadAllText(file), @"<Cat(?:Example|Snippet)\b[^>]*?\bTitle=""(?<title>[^""]*)""")
        select (Path.GetFileNameWithoutExtension(file), m.Groups["title"].Value);

    // The table under "One icon for one action": the words a label begins with, and the icons they may have.
    private static readonly Lazy<List<(List<string> Words, List<string> Icons)>> Icons = new(() =>
    {
        var text = File.ReadAllText(Path.Combine(GuideFiles.Dir, "principles.md"));
        var section = text[text.IndexOf("### One icon for one action", StringComparison.Ordinal)..];
        var rows = section[..section.IndexOf("\n## ", StringComparison.Ordinal)].Split('\n')
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal)).Skip(1)
            .Select(l => l.Trim('|', ' ').Split('|'))
            .Select(c => (c[0].Split(',').Select(w => w.Trim()).ToList(),
                Regex.Matches(string.Concat(c.Skip(1)), "ri-[a-z0-9-]+").Select(m => m.Value).ToList()))
            .ToList();
        Assert.True(rows.Count > 5 && rows.TrueForAll(r => r.Item2.Count > 0), "The table of icons can no longer be read from principles.md.");
        return rows;
    });

    private const int Year = 2026;
    private const string Days = "Mon(?:day)?|Tue(?:sday)?|Wed(?:nesday)?|Thu(?:rsday)?|Fri(?:day)?|Sat(?:urday)?|Sun(?:day)?";
    private const string Months = "Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|June?|July?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?";

    private static DateOnly? DateOf(Match m) => Date(
        m.Groups["year"].Success ? int.Parse(m.Groups["year"].Value, CultureInfo.InvariantCulture) : Year,
        MonthOf(m.Groups["month"].Value), int.Parse(m.Groups["number"].Value, CultureInfo.InvariantCulture));

    private static int MonthOf(string name) =>
        1 + Array.FindIndex(CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames, m => m.Length > 0 && name.StartsWith(m, StringComparison.Ordinal));

    private static DateOnly? Date(int year, int month, int day) =>
        day >= 1 && day <= DateTime.DaysInMonth(year, month) ? new DateOnly(year, month, day) : null;

    private static bool Fits(DateOnly date, string day) => date.DayOfWeek.ToString().StartsWith(day[..3], StringComparison.Ordinal);

    private static int Line(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;
}
