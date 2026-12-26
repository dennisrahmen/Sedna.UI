using System.Collections.Frozen;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Sedna.UI.Catalogue.Mcp.Markup;

namespace Sedna.UI.Catalogue.Mcp;

/// <summary>
/// <c>check_markup</c>: what an agent runs over the markup it wrote before it hands a page over.
/// </summary>
/// <remarks>
/// <para>
/// An answer of <c>ok</c> means that something was checked and nothing is wrong. Markup in which
/// nothing could be checked is not ok, and says why. What the tool cannot know — a class written at
/// render time, a parent that may be in another file — is reported as that and never as an error.
/// </para>
/// <para>
/// The structure rules come from the examples (<see cref="MarkupRules"/>), so they cannot ask for
/// something the catalogue does not do itself.
/// </para>
/// <para>Read-only like every tool here. <b>There must never be a tool that writes.</b></para>
/// </remarks>
[McpServerToolType]
internal sealed class MarkupTools(CatalogueIndex index, VersionEnvelope versions, MarkupRules rules)
{
    /// <summary>How many of one kind an answer describes; the names of the rest follow in one list.</summary>
    private const int Described = 40;

    private const int MaxPossible = 12;

    private static readonly Regex VariableUse = new(@"var\(\s*(--[a-zA-Z][\w-]*)", RegexOptions.Compiled);
    private static readonly Regex VariableDeclaration = new(@"(--[a-zA-Z][\w-]*)\s*:", RegexOptions.NonBacktracking);
    private static readonly Regex StyleClass = new(@"\.(-?[a-zA-Z][\w-]*)", RegexOptions.Compiled);
    private static readonly Regex LiteralColor = new(@"(?:^|;)\s*[a-z][a-z-]*\s*:[^;]*?(#[0-9a-fA-F]{3,8}\b|\b(?:rgb|hsl|oklch)a?\()", RegexOptions.Compiled);
    private static readonly Regex NamedColor = new(
        @"(?:^|;)\s*(?:color|background|background-color|border(?:-[a-z]+)*|outline|outline-color|fill|stroke)\s*:(?:[^;(]*\s)?(?<name>white|black|red|green|blue|yellow|orange|purple|pink|brown|gray|grey|silver|navy|teal|maroon|olive|lime|aqua|cyan|magenta|gold|crimson|tomato)\s*(?:;|$|\s)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Component libraries' tags, and the names an agent invents for a class-only library.
    private static readonly Regex OtherLibrary = new(@"^(?:Mud|Radzen|Sf|Fluent|Telerik|Matx?|Bit|Blazorise|Ant)[A-Z]\w*$", RegexOptions.Compiled);
    private static readonly FrozenSet<string> Invented =
        "DataTable DataGrid Card AppShell Badge Button Modal Dialog Tabs Tab Toast Alert Avatar Drawer Dropdown Menu Accordion Table TextField TextInput Select Switch Tooltip Popover Chip Spinner ProgressBar Pagination Breadcrumb Breadcrumbs Sidebar Navbar"
            .Split(' ').ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> References = "popovertarget commandfor aria-controls aria-labelledby aria-describedby for list form"
        .Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    [McpServerTool(Name = "check_markup", Title = "Check markup", ReadOnly = true, Destructive = false, Idempotent = true,
        OpenWorld = false)]
    [McpMeta("anthropic/alwaysLoad", true)]
    [Description("""
        Check HTML or Razor you wrote before you hand it over. Lists classes, icons and tokens the
        library does not have, with the nearest real one; old names of every kind (class, token,
        attribute, id, member) with what to write now; classes newer than installedVersion; a part outside its parent, a variant without its base
        class, a class or role on the wrong element, a control without a name, an element that is never
        closed, an id used twice. ok is true only when something was checked and nothing is wrong.
        """)]
    public object CheckMarkup(
        [Description("The HTML or Razor markup of one page or component, up to 64 KB.")]
        [MaxLength(McpLimits.Markup)] string markup,
        [Description(McpInstructions.InstalledVersion)]
        [MaxLength(McpLimits.Short)] string? installedVersion = null,
        [Description("Your app's own class prefix, e.g. \"myapp\". Its classes are listed under appClasses and are not errors.")]
        [MaxLength(McpLimits.Short)] string? appPrefix = null)
    {
        if (string.IsNullOrWhiteSpace(markup))
            throw new McpException("markup is required: the HTML or Razor markup to check.");

        // Validated before anything is compared against it.
        versions.For(installedVersion);
        var prefix = appPrefix?.Trim().TrimStart('.').TrimEnd('-');
        bool IsApps(string name) => !string.IsNullOrEmpty(prefix) && name.StartsWith(prefix + "-", StringComparison.Ordinal);

        var document = MarkupReader.Read(markup);
        var findings = new Findings();
        // Every kind of old name, read as the class check of an app's build reads it.
        var old = Renames.In(markup, installedVersion, versions);
        var names = Classes(document, findings, installedVersion, old.Classes, IsApps);
        var drawings = Renames.MissingStateArt(document);
        foreach (var fault in document.Faults)
        {
            if (fault.Certain) findings.Problem(fault.Rule, fault.Line, null, fault.Message);
            else findings.Warning(fault.Rule, fault.Line, null, fault.Message);
        }

        Structure(document, findings);
        Styles(document, findings, IsApps);

        string? note = null;
        if (document.Elements.Count == 0)
            note = "No element was found, so nothing was checked. Pass the page's HTML or Razor markup.";
        else if (names.Checked == 0 && findings.NotLibrary.Count == 0)
            note = "No class was found, so nothing was checked against the library. Pass markup with its class attributes.";
        else if (names.Unknown.Count > 0)
            note = "A class under unknown is a typo of a library class or your app's own. Give appPrefix to have your app's own classes left out.";

        var nothing = names.Checked == 0 || document.Elements.Count == 0;
        return new
        {
            ok = !nothing && names.Unknown.Count + old.Renamed.Count + names.NotInstalled.Count + names.UnknownIcons.Count + drawings.Count
                + findings.Problems.Count + findings.NotLibrary.Count == 0,
            meta = versions.For(installedVersion, names.Known),
            checkedClasses = names.Checked,
            libraryClasses = names.Known.Count,
            unknown = Some(names.Unknown),
            moreUnknown = Rest(names.UnknownNames),
            renamed = Some([.. old.Renamed]),
            moreRenamed = Rest([.. old.Renamed.Select(r => r.Name)]),
            unknownIcons = Some(names.UnknownIcons),
            unknownStateArt = drawings.Count == 0 ? null : new
            {
                ids = drawings.Take(Described).Select(id => new { name = "#" + id, nearest = NearestDrawing(id) }),
                shipped = SednaStateArt.Ids.Select(id => "#" + id),
                note = "A <use> of an id that is not on the page draws nothing. One of your app's own drawings is right "
                       + "when the page holds its <symbol>; it is not in the markup passed here.",
            },
            problems = Some(findings.Problems),
            moreProblems = More(findings.Problems.Count - Described),
            warnings = Some(findings.Warnings),
            notLibrary = Some(findings.NotLibrary),
            notInInstalledVersion = Some(names.NotInstalled),
            changesOnUpgrade = Some([.. old.Later]),
            toCheck = Some([.. old.Check]),
            appClasses = names.Apps.Count == 0 ? null : names.Apps,
            dynamicClasses = Some(names.Dynamic),
            note,
        };
    }

    // An empty list is left out of the answer: ok says that there is nothing to fix.
    private static List<object>? Some(List<object> all) => all.Count == 0 ? null : all.Take(Described).ToList();

    private static List<string>? Rest(List<string> names) => names.Count <= Described ? null : names.Skip(Described).ToList();

    private static int? More(int count) => count > 0 ? count : null;

    private sealed class Findings
    {
        public List<object> Problems { get; } = [];
        public List<object> Warnings { get; } = [];
        public List<object> NotLibrary { get; } = [];
        private readonly HashSet<string> _said = new(StringComparer.Ordinal);

        public void Problem(string rule, int line, string? element, string message)
        {
            if (_said.Add(rule + element + message)) Problems.Add(new { rule, line, element, message });
        }

        public void Warning(string rule, int line, string? element, string message)
        {
            if (_said.Add(rule + element + message)) Warnings.Add(new { rule, line, element, message });
        }
    }

    private sealed class Names
    {
        public int Checked;
        public List<(string Name, string? Since)> Known { get; } = [];
        public List<object> Unknown { get; } = [];
        public List<string> UnknownNames { get; } = [];
        public List<object> UnknownIcons { get; } = [];
        public List<object> NotInstalled { get; } = [];
        public List<object> Dynamic { get; } = [];
        public List<string> Apps { get; } = [];
    }

    // ── The names ───────────────────────────────────────────────────────────

    private Names Classes(MarkupDocument document, Findings findings, string? installedVersion, IReadOnlySet<string> old, Func<string, bool> isApps)
    {
        var names = new Names();
        // How often, on which line first, and whether only inside an expression.
        var used = new SortedDictionary<string, (int Count, int Line, bool InExpression)>(StringComparer.Ordinal);
        var dynamic = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var element in document.Elements)
        {
            if (element.IsComponent && (OtherLibrary.IsMatch(element.Name) || Invented.Contains(element.Name)))
                findings.NotLibrary.Add(new
                {
                    name = element.Name,
                    line = element.Line,
                    note = "Sedna.UI has no such component: a page is HTML with library classes. Search for the part to get its markup.",
                });

            foreach (var word in element.Words)
            {
                if (word.Dynamic)
                {
                    dynamic.Add(word.Text);
                    Bounded(dynamic.Count);
                    continue;
                }

                // A literal in an expression may be anything. One that begins like a library class is one.
                if (word.InExpression && !index.Declares(word.Text) && !index.Icons.Contains(word.Text)
                    && !rules.LooksLikeLibrary(word.Text) && !old.Contains(word.Text)) continue;

                used[word.Text] = used.TryGetValue(word.Text, out var seen)
                    ? (seen.Count + 1, seen.Line, seen.InExpression && word.InExpression)
                    : (1, element.Line, word.InExpression);
                Bounded(used.Count);
            }
        }

        foreach (var (written, (count, line, inExpression)) in used)
        {
            bool? within = inExpression ? true : null;
            var name = written.TrimStart('.');
            if (name.StartsWith("ri-", StringComparison.Ordinal))
            {
                names.Checked++;
                if (!index.Icons.Contains(name))
                    names.UnknownIcons.Add(new { name, line, nearest = names.UnknownIcons.Count < Described ? IconNames.Nearest(name, index) : null, inExpression = within });
                continue;
            }

            if (index.Declares(name) && written[0] != '.')
            {
                names.Checked++;
                var since = versions.SinceClass(name);
                names.Known.Add(("." + name, since));
                if (installedVersion is not null && (since is null || VersionEnvelope.Compare(since, installedVersion) > 0))
                    names.NotInstalled.Add(new { name = "." + name, line, since = since ?? "unreleased" });
                continue;
            }

            if (isApps(name))
            {
                names.Apps.Add(name);
                continue;
            }

            names.Checked++;
            // Said under renamed or changesOnUpgrade, with what to write now.
            if (old.Contains(name)) continue;

            names.UnknownNames.Add("." + name);
            names.Unknown.Add(new
            {
                name = "." + name,
                line,
                count,
                // A nearest name costs a comparison against every class, so only those an answer describes get one.
                nearest = names.Unknown.Count < Described ? Nearest(name) : null,
                inExpression = within,
                note = written[0] == '.' ? "Written with a dot, which a class attribute does not take." : null,
            });
        }

        foreach (var expression in dynamic) Expression(expression, names);
        return names;

        static void Bounded(int distinct)
        {
            if (distinct > McpLimits.MarkupClasses)
                throw new McpException(
                    $"markup uses more than {McpLimits.MarkupClasses} distinct classes, which is more than one page or component holds. "
                    + "Check one component at a time.");
        }
    }

    /// <summary>The shipped drawing an id most likely means: the one it shares a word with, or else the nearest by letters.</summary>
    private static string? NearestDrawing(string id)
    {
        const string Prefix = "sedna-state-";
        var word = id.StartsWith(Prefix, StringComparison.Ordinal) ? id[Prefix.Length..] : id;
        var near = SednaStateArt.Ids.FirstOrDefault(s => s[Prefix.Length..].Split('-').Intersect(word.Split('-')).Any())
                   ?? SearchText.Nearest(word, SednaStateArt.Ids.Select(s => s[Prefix.Length..])).Select(n => Prefix + n).FirstOrDefault();
        return near is null ? null : "#" + near;
    }

    private IEnumerable<string>? Nearest(string name)
    {
        var near = index.Declares(name) ? [name] : SearchText.Nearest(name, index.Classes.Select(c => c.Name));
        return near.Count == 0 ? null : near.Select(n => "." + n);
    }

    /// <summary>A word that is only whole at render time: what it can become, from the letters it begins with.</summary>
    private void Expression(string expression, Names names)
    {
        var fixedPart = expression[..expression.AsSpan().IndexOfAny('@', '{', '(')];
        if (fixedPart.Length < 3 || !fixedPart.Contains('-', StringComparison.Ordinal))
        {
            names.Dynamic.Add(new { expression });
            return;
        }

        var from = fixedPart.StartsWith("ri-", StringComparison.Ordinal) ? index.IconNames : index.Classes.Select(c => c.Name);
        var possible = from.Where(c => c.StartsWith(fixedPart, StringComparison.Ordinal) && c.Length > fixedPart.Length).ToList();
        if (possible.Count == 0 && rules.LooksLikeLibrary(fixedPart))
        {
            names.Checked++;
            names.UnknownNames.Add("." + fixedPart);
            names.Unknown.Add(new { name = "." + fixedPart + "…", inExpression = true, note = $"No library class begins with {fixedPart}, whatever {expression} becomes." });
            return;
        }

        if (possible.Count > 0) names.Checked++;
        names.Dynamic.Add(new
        {
            expression,
            possible = possible.Count == 0 ? null : possible.Take(MaxPossible).Select(p => "." + p),
            morePossible = More(possible.Count - MaxPossible),
        });
    }

    // ── The structure ───────────────────────────────────────────────────────

    private void Structure(MarkupDocument document, Findings findings)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var labelled = new HashSet<string>(StringComparer.Ordinal);
        var idsAreKnown = true;
        foreach (var element in document.Elements)
        {
            if (element["id"] is { } id)
            {
                if (id.AsSpan().ContainsAny('@', '{')) idsAreKnown = false;
                ids.Add(id);
            }

            // A component may write any id.
            if (element.IsComponent) idsAreKnown = false;
            if (element["for"] is { Length: > 0 } label) labelled.Add(label);
        }

        Twice(document, findings);
        Menus(document, findings);
        foreach (var element in document.Elements)
        {
            if (element.IsComponent) continue;
            Family(element, findings);
            Accessible(element, labelled, findings);

            foreach (var (name, value) in element.Attributes)
            {
                var isDynamic = value.Contains('@', StringComparison.Ordinal);
                if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) && name.Length > 4 && value.Length > 0 && name.All(char.IsAsciiLetter))
                    findings.Warning("inline-handler", element.Line, element.Describe(),
                        $"{name} is inline script, which the Content Security Policy blocks. Use Blazor's @{name.ToLowerInvariant()} or a data attribute of the library.");
                else if (name.StartsWith("data-", StringComparison.Ordinal) && !isDynamic && value.Length > 0
                         && rules.UnknownValue(element, name, value) is { } known)
                    findings.Problem("unknown-value", element.Line, element.Describe(),
                        $"{name}=\"{value}\" does nothing here. The values are: {string.Join(", ", known)}.");
                else if (References.Contains(name) && !isDynamic && idsAreKnown)
                    foreach (var id in value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(id => !ids.Contains(id)))
                        findings.Warning("dangling-id", element.Line, element.Describe(),
                            $"{name}=\"{id}\" names an id that is not in this markup. Right when it is in another file.");
            }
        }
    }

    /// <summary>An id two elements have. In two blocks of Razor, only one of them may ever be on the page.</summary>
    private static void Twice(MarkupDocument document, Findings findings)
    {
        var first = new Dictionary<string, MarkupElement>(StringComparer.Ordinal);
        foreach (var element in document.Elements)
        {
            if (element.IsComponent || element.InTemplate || element["id"] is not { Length: > 0 } id || id.AsSpan().ContainsAny('@', '{')) continue;
            if (first.TryAdd(id, element)) continue;
            var other = first[id];
            var message = $"id=\"{id}\" is on line {other.Line} too. An id names one element: a label, a dialog or a link finds the first.";
            if (other.Block == element.Block && !element.Loose) findings.Problem("duplicate-id", element.Line, element.Describe(), message);
            else findings.Warning("duplicate-id", element.Line, element.Describe(), message + " Right when only one of the two is ever on the page.");
        }
    }

    /// <summary>
    /// A button that opens a menu, and the menu it opens: the script looks for the nearest
    /// <c>.menu-anchor</c> or <c>.user-widget</c> around the button and for the <c>.menu</c> in it.
    /// Without either, a press does nothing and says nothing.
    /// </summary>
    private static void Menus(MarkupDocument document, Findings findings)
    {
        static bool Holds(MarkupElement e) => e.Classes.Contains("menu-anchor") || e.Classes.Contains("user-widget");

        // What stands in a component may be the menu, so its holder has one as far as can be seen.
        var filled = document.Elements.Where(e => e.Classes.Contains("menu") || e.IsComponent)
            .Select(e => e.Ancestors().FirstOrDefault(Holds)).OfType<MarkupElement>().ToHashSet();

        foreach (var element in document.Elements.Where(e => !e.IsComponent && e["data-menu-toggle"] is not null))
        {
            var holder = element.Ancestors().FirstOrDefault(Holds);
            if (holder is null)
            {
                const string Message = "data-menu-toggle opens the .menu beside it in a .menu-anchor or a .user-widget. Put the button and the menu in one.";
                if (element.Parent is null || element.BelowUnknown) findings.Warning("menu-holder", element.Line, element.Describe(), Message + " Right when that is in another file.");
                else findings.Problem("menu-holder", element.Line, element.Describe(), Message);
            }
            else if (holder.Classes.Contains("menu-anchor") && (holder.Classes.Contains("user-widget") || holder.Ancestors().Any(a => a.Classes.Contains("user-widget"))))
                findings.Problem("menu-holder", element.Line, element.Describe(), "The .user-widget places the menu itself. Take the .menu-anchor out.");
            else if (!filled.Contains(holder))
                findings.Problem("menu-holder", element.Line, element.Describe(), $"The {(holder.Classes.Contains("menu-anchor") ? ".menu-anchor" : ".user-widget")} around it has no .menu to open.");
        }
    }

    private void Family(MarkupElement element, Findings findings)
    {
        foreach (var name in element.Classes.Where(index.Declares))
        {
            if (rules.MissingBase(name, element) is { } block)
            {
                if (element.HasDynamicClasses && element.Words.Any(w => w.Dynamic && w.Text[0] == '@'))
                    findings.Warning("missing-base", element.Line, element.Describe(), $".{name} is a variant of .{block}, which has to be there too, unless the expression writes it.");
                else
                    findings.Problem("missing-base", element.Line, element.Describe(), $".{name} is a variant of .{block} and does nothing alone: write class=\"{block} {name}\".");
            }

            if (rules.WrongPlace(name, element) is var (expected, actual, sure))
            {
                var inside = string.Join(" or ", expected.Select(e => "." + e));
                var message = actual is null
                    ? $".{name} belongs inside {inside}."
                    : $".{name} is inside .{actual}; the examples have it inside {inside}.";
                // At the edge of the markup, or below a component, the parent may be in another file.
                var known = element.Parent is not null && !element.BelowUnknown;
                if (!sure) findings.Warning("wrong-place", element.Line, element.Describe(), message);
                else if (known) findings.Problem("wrong-place", element.Line, element.Describe(), message);
                else findings.Warning("wrong-place", element.Line, element.Describe(), message + " Right when that is in another file.");
            }

            if (rules.WrongElement(name, element) is { } elements)
                findings.Problem("wrong-element", element.Line, element.Describe(),
                    $".{name} is for {string.Join(" or ", elements.Select(e => $"<{e}>"))}, not <{element.Name}>.");
            else if (rules.MissingRole(name, element) is { } role && !element.Open)
                findings.Problem("missing-role", element.Line, element.Describe(), $".{name} has role=\"{role}\" in every example.");
        }
    }

    private static readonly FrozenSet<string> Unlabelled = "hidden submit button reset image".Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private void Accessible(MarkupElement element, HashSet<string> labelled, Findings findings)
    {
        var tag = element.Name.ToLowerInvariant();
        var role = element["role"];
        // One that takes the focus was made into a button knowingly, inside a text or another control. A link
        // that leads nowhere now has no address: role="link" with aria-disabled="true" is how it is written.
        if (role is "button" or "link" or "checkbox" or "textbox" && tag is "div" or "span" && !element.Open && element["tabindex"] is null && element["contenteditable"] is null
            && !(role is "link" && element["aria-disabled"] is "true"))
            findings.Problem("wrong-element", element.Line, element.Describe(), role switch
            {
                "button" => "role=\"button\" on an element that is no button has no keyboard and no focus. Write <button type=\"button\">.",
                "link" => "role=\"link\" on an element that is no link has no keyboard and no address. Write <a href>.",
                "checkbox" => "role=\"checkbox\" on an element that is no field is not sent and has no keyboard. Write <input type=\"checkbox\">.",
                _ => "role=\"textbox\" on an element that is no field. Write <input> or <textarea>.",
            });

        // Blazor keeps a form it handles the submit of from being sent, and method="dialog" closes by being sent.
        if (tag is "form" && "dialog".Equals(element["method"], StringComparison.OrdinalIgnoreCase)
            && element.Attributes.Keys.Any(k => k.StartsWith("@onsubmit", StringComparison.OrdinalIgnoreCase)))
            findings.Problem("dialog-form", element.Line, element.Describe(),
                "@onsubmit keeps this form from closing its dialog. Leave it out and read the value ShowModalAsync returns, "
                + "or leave out method=\"dialog\", handle the submit and close the dialog with CloseModalAsync.");

        if (rules.RoleNeedsName(element, labelled) is { } named)
            findings.Problem("missing-name", element.Line, element.Describe(), $"role=\"{named}\" needs a name: aria-label, or aria-labelledby with the id of its heading.");
        // The script writes what stands in a template.
        else if (element.InTemplate) return;
        else if (tag is "dialog" && !element.Open && !MarkupRules.IsNamed(element, labelled))
            findings.Problem("missing-name", element.Line, element.Describe(), "A dialog needs a name: aria-labelledby with the id of its heading, or aria-label.");
        // Hidden from assistive technology and out of the tab order, as a tab's close button is, there is nobody to name it for.
        else if (tag is "button" or "a" && !(element["aria-hidden"] is "true" && element["tabindex"] is "-1") && !element.HasContent && !element.Open && !MarkupRules.IsNamed(element, labelled)
                 && (tag == "button" || element.Attributes.ContainsKey("href")))
            findings.Problem("missing-name", element.Line, element.Describe(), "It has no text, so it needs an aria-label that says what it does.");
        else if (tag is "input" or "select" or "textarea" && !element.Open && !Unlabelled.Contains(element["type"] ?? "text") && !MarkupRules.IsNamed(element, labelled))
        {
            // A label may be in the component around this one.
            if (element["id"] is not null)
                findings.Warning("missing-name", element.Line, element.Describe(), "No <label for> in this markup names it. Right when the label is in another file.");
            else
                findings.Problem("missing-name", element.Line, element.Describe(), "It has no name: a <label for> with its id, or an aria-label.");
        }
        else if (rules.NeedsName(element, labelled) is { } css)
            findings.Problem("missing-name", element.Line, element.Describe(), $"{css} without text needs an aria-label, as every example has.");
    }

    // ── The styles ──────────────────────────────────────────────────────────

    private void Styles(MarkupDocument document, Findings findings, Func<string, bool> isApps)
    {
        var written = document.Styles.Select(s => (Element: "<style>", s.Css, s.Line, Rules: true))
            .Concat(document.Elements.Where(e => e["style"] is { Length: > 0 })
                .Select(e => (Element: e.Describe(), Css: e["style"]!, e.Line, Rules: false))).ToList();
        var declared = written.SelectMany(w => VariableDeclaration.Matches(w.Css).Select(m => m.Groups[1].Value)).ToHashSet(StringComparer.Ordinal);

        foreach (var (element, css, line, isSheet) in written)
        {
            foreach (var token in VariableUse.Matches(css).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal))
            {
                // An old token is under renamed.
                if (Renames.Of("token", token) is not null) continue;
                if (token.StartsWith("--blazor-", StringComparison.Ordinal) || index.TokenNames.Contains(token) || rules.Properties.Contains(token) || declared.Contains(token) || isApps(token[2..])) continue;
                // As with a class: only what an answer describes gets a nearest name.
                var near = findings.Problems.Count < Described ? SearchText.Nearest(token, index.TokenNames) : [];
                findings.Problem("unknown-token", line, element,
                    $"{token} is not a token of the library{(near.Count == 0 ? "." : $". Nearest: {string.Join(", ", near)}.")} A token of your app needs its prefix, given as appPrefix.");
            }

            if (!isSheet && LiteralColor.Match(css) is { Success: true } color)
                findings.Warning("literal-color", line, element, $"{color.Groups[1].Value.TrimEnd('(')} stays the same in the dark theme and in another brand. Use a token: get_tokens lists them.");

            else if (!isSheet && NamedColor.Match(css) is { Success: true } named)
                findings.Warning("literal-color", line, element, $"{named.Groups["name"].Value} stays the same in the dark theme and in another brand. Use a token: get_tokens lists them.");

            if (!isSheet) continue;
            foreach (var selector in Selectors(css))
                foreach (var name in StyleClass.Matches(selector).Select(m => m.Groups[1].Value).Where(index.Declares).Distinct(StringComparer.Ordinal))
                    findings.Problem("library-rule", line, element,
                        $"A rule for .{name}, which the library owns, wins over every one of its variants and states. Set a token, use a variant, or add a class with your app's prefix.");
        }
    }

    // What stands before each opening brace, back to the brace before it.
    private static IEnumerable<string> Selectors(string css)
    {
        var from = 0;
        for (var i = css.AsSpan().IndexOfAny('{', '}'); i >= 0;)
        {
            if (css[i] == '{' && i > from) yield return css[from..i];
            from = i + 1;
            var next = css.AsSpan(from).IndexOfAny('{', '}');
            i = next < 0 ? -1 : from + next;
        }
    }
}
