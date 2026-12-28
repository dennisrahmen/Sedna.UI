namespace Sedna.UI.Catalogue.Navigation;

/// <summary>
/// The catalogue's page registry: the one list the sidebar, the landing-page
/// tiles, the search filter, the command palette, the legacy redirects and the MCP
/// server are all built from.
/// </summary>
/// <remarks>
/// <para>
/// <c>NavigationTests</c> compares this against the <c>[Route]</c> attributes the
/// compiler emits, in both directions, so an entry with no page and a page with no
/// entry both fail.
/// </para>
/// <para>
/// One family per page, and one job per group. A group is an area on the sidebar's
/// rail, so it can hold as many pages as its job has; a page that carries two
/// families gets split rather than named with an ampersand.
/// </para>
/// <para>
/// <c>Keywords</c> is hand-kept and deliberately not generated. It carries the terms
/// a reader would actually type that appear nowhere in the label or the blurb —
/// "sticky" should find the Tables page, and it does not.
/// </para>
/// </remarks>
internal static class CataloguePages
{
    public const string Start = "Start";
    public const string Frame = "Frame";
    public const string Structure = "Structure";
    public const string Actions = "Actions";
    /// <summary>The layout around the controls, and the controls themselves.</summary>
    public const string Forms = "Forms";
    public const string Data = "Data";
    /// <summary>The small things that name or mark a record: badges, chips, avatars.</summary>
    public const string Labels = "Labels";
    /// <summary>Content the app did not author: media, prose, Markdown.</summary>
    public const string Content = "Content";
    /// <summary>What an agent is, what it is doing, and talking to it.</summary>
    public const string Agents = "Agents";
    public const string Feedback = "Feedback";
    public const string Overlays = "Overlays";
    public const string Utilities = "Utilities";
    /// <summary>The section of Start that holds how a page is composed and how the CSS is written against the library.</summary>
    public const string Foundations = "Foundations";
    /// <summary>The section of Start that holds the tokens and the tools that write a brand.css.</summary>
    public const string Theming = "Theming";
    /// <summary>The section of Start that holds the reference pages: the script, C#, the MCP server.</summary>
    public const string Reference = "Reference";
    /// <summary>The section of Data that holds the table's pages: the class, the keyboard grid, large tables and the reader's columns.</summary>
    public const string Tables = "Tables";
    /// <summary>The section of Data that holds the calendar's pages: the views, then the agenda and editing.</summary>
    public const string Calendar = "Calendar";
    /// <summary>The section of Data that holds the chart surface: lines, areas, columns, bars, pies and scatters.</summary>
    public const string Charts = "Charts";
    /// <summary>The section of Data that holds the graph's pages: one family, too big for one page.</summary>
    public const string Graph = "Graph";
    /// <summary>The section of Data that holds the workflow diagram's pages.</summary>
    public const string Workflow = "Workflow";
    /// <summary>The section of Frame that holds what tells the reader something about the app: the status bar, banners, hover hints.</summary>
    public const string Notices = "Notices";
    /// <summary>The section of Frame that holds whole pages: the common ones and the recipes.</summary>
    public const string Pages = "Pages";
    /// <summary>The section of Structure that holds the ways to lay out many items: lists, collections, trees, a timeline.</summary>
    public const string Lists = "Lists";
    /// <summary>The section of Forms that holds the fields a reader types into.</summary>
    public const string TextInput = "Text input";
    /// <summary>The section of Forms that holds the fields a reader picks from.</summary>
    public const string Choices = "Choices";
    /// <summary>The section of Forms that holds the remaining inputs: files, ranges, colour, a signature.</summary>
    public const string MoreInputs = "More inputs";
    /// <summary>The section of Content that holds files and documents.</summary>
    public const string Documents = "Documents";
    /// <summary>The section of Content that holds text: prose, Markdown, diffs, the editor, chat.</summary>
    public const string Writing = "Writing";
    /// <summary>The section of Agents that holds what an agent is doing.</summary>
    public const string AtWork = "At work";
    /// <summary>The section of Agents that holds talking to an agent.</summary>
    public const string Talking = "Talking";
    /// <summary>The section of Feedback that holds the states a region is in: loading, empty, live.</summary>
    public const string States = "States";

    /// <summary>
    /// The page every unknown address renders. Deliberately not in <see cref="All"/>:
    /// it is no catalogue page, so it belongs in no group, index or search.
    /// </summary>
    public const string NotFoundRoute = "/not-found";

    /// <summary>The page a request answers with when the server fails to build it. Not in <see cref="All"/> either.</summary>
    public const string ErrorRoute = "/error";

    public static IReadOnlyList<CataloguePage> All { get; } =
    [
        new("/", Start, "Overview", "ri-home-4-line",
            "What the library is, and what an app built with it looks like.",
            "overview home intro showcase"),
        new("/getting-started", Start, "Getting started", "ri-rocket-2-line",
            "Install the package, wire the host page, and rebrand the app.",
            "install nuget host page brand.css tokens registration setup agent mcp"),
        new("/design-guide", Start, "Design guide", "ri-compass-3-line",
            "Which part answers what the user has to do, and how to compose, space, colour and word a page.",
            "design guide principles guidelines best practice when to use combine composition spacing rhythm margin gap colour color tone primary action feedback density motion words goal user goal pattern"),
        new("/principles", Start, "Design principles", "ri-ruler-2-line",
            "How any page is composed: spacing, colour, actions, feedback, density, motion, words and accessibility.",
            "principles rules guidelines composition layout spacing rhythm colour color actions primary feedback density motion animation words copy writing tone accessibility a11y",
            Section: Foundations),
        new("/concepts", Start, "How the CSS works", "ri-shapes-line",
            "The three tiers, the cascade layers, the z-order scale and the token contract.",
            "concepts tier layer cascade z-index override specificity naming contract state hover focus-visible aria-pressed aria-selected aria-current aria-expanded aria-busy words wording copy content writing label save apply sentence case error message empty state",
            Section: Foundations),
        new("/compared", Start, "Compared with component libraries", "ri-scales-3-line",
            "How Sedna.UI differs from MudBlazor, Radzen, Syncfusion and Fluent UI Blazor, and when to pick which.",
            "compare comparison versus vs alternative alternatives component library mudblazor radzen syncfusion fluent ui fluentui microsoft material choose which migrate move from",
            Section: Foundations),
        new("/tokens", Start, "Tokens", "ri-palette-line",
            "Every colour, font and shadow token, read live from the loaded stylesheet.",
            "colour color token variable var swatch",
            Section: Theming),
        new("/theme-builder", Start, "Theme builder", "ri-paint-brush-line",
            "Edit every token in dark and light, switch the registered themes, pin a mandated colour, and copy the brand.css.",
            "theme builder generator editor brand colour color picker brand.css ramp palette accent canvas base surface text border radius spacing font shadow motion token override dark light variant rebrand contrast wcag hue check switch theme forest cobalt graphite colour-blind density direction rtl exact anchor FromAnchor Surface WithStep",
            Section: Theming),
        new("/branding", Start, "Branding", "ri-drop-line",
            "Sedna.UI's own mark, its detail tiers, the palette read live, and the decisions behind it.",
            "logo mark tile wordmark lockup clear space misuse svg outfit",
            Section: Theming),

        new("/frame", Frame, "Shell", "ri-layout-3-line",
            "The three page shells, the rhythm inside them, and the skip link.",
            "layout shell bare auth sign-in full-bleed workspace panes side by side split view document source columns page-gap rhythm spacing margin stack owl skip-link landmark narrow responsive drawer f6 region collapse sidebar button icon rail toggle hamburger remember"),
        new("/nav", Frame, "Sidebar and nav", "ri-side-bar-line",
            "Links, the current one, collapsible groups, and the icon rail.",
            "sidebar nav nav-link nav-group active link collapsed rail flyout icon badge count external open details group ActiveLink"),
        new("/nav-layouts", Frame, "Nav layouts", "ri-route-line",
            "Arranging a nav that has outgrown one list: accordions, a filter, an area rail, areas in the topbar.",
            "accordion filter search narrow long many pages area areas rail panel two-level topbar-nav header links sidebar--areas nav-areas nav-filter data-nav-filter data-nav-area keywords overwhelming"),
        new("/bottombar", Frame, "Bottom bar", "ri-layout-bottom-2-line",
            "The bar across the bottom of a phone, for the few places or actions used most.",
            "bottombar bottom bar tab bar mobile phone dock accessory hide on scroll layout--bottombar tint card icons menu first sheet actions"),
        new("/topbar", Frame, "Topbar and user", "ri-layout-top-2-line",
            "The header strip: the status and version chips, the app switcher and the user widget.",
            "topbar header user-widget user-menu avatar version build tag status health tip hover hint app-switcher app switcher apps launcher waffle grid topbar-wide topbar--responsive phone mobile narrow width responsive hide overflow off-screen"),
        new("/search", Frame, "Header search", "ri-search-line",
            "The search box in the topbar, and the result panel the script ranks and fills from the app's templates.",
            "search header search search-max search-panel search-item results find query index rank ranking typeahead autocomplete data-search data-search-source data-search-live server database sednaUi.search topbar-btn--search"),
        new("/status-bar", Frame, "Status bar", "ri-signal-wifi-error-line",
            "The strip that says the circuit dropped, the session expired, or something threw.",
            "status-bar reconnect reconnecting paused failed expired error blazor-error-ui unhandled circuit disconnect banner",
            Section: Notices),
        new("/banner", Frame, "Banners", "ri-flag-2-line",
            "The notice under the topbar: an outage, a phase, a success after a redirect, and cookie consent.",
            "page-banner notice announcement notification maintenance outage incident phase beta alpha preview success redirect dismiss cookie cookies consent gdpr accept reject privacy",
            Section: Notices),
        new("/hover-hints", Frame, "Hover hints", "ri-question-line",
            "One line of what-it-does on any control, and which side it opens.",
            "tip tooltip hover hint data-tip data-tip-pos sedna-tip gate title bubble delegated explain consequence",
            Section: Notices),
        new("/common-pages", Frame, "Common pages", "ri-signpost-line",
            "Access denied, not found, the error, the expired session, the maintenance window.",
            "403 404 500 503 401 access denied forbidden unauthorized permission role not found missing error crash session expired signed out timeout maintenance outage unavailable downtime status code reference trace correlation",
            Section: Pages),
        new("/page-recipes", Frame, "Page recipes", "ri-pages-line",
            "Whole pages in the app's frame: an overview, a list, a record, its forms, search, settings, an account and sign-in.",
            "recipe template composition whole page dashboard overview list index loading skeleton empty first run onboarding detail record view create edit new form wizard step multi-step master detail inbox split messages search results settings preferences account profile sessions sign-in login page-head toolbar table pager aside feedback useful helpful survey report problem sticky searchable keep in view",
            Section: Pages),

        new("/structure", Structure, "Page structure", "ri-layout-top-line",
            "Title rows, dividers and callouts.",
            "page-head page-head--collapse sticky fold collapse collapsing shrink scroll divider callout note"),
        new("/page-navigation", Structure, "In-page navigation", "ri-list-indefinite",
            "A long page's contents with the section in view marked, and a way back to the top.",
            "page-toc on this page contents table of contents toc anchor scroll spy scrollspy section heading current location data-spy fragment jump long contents overflow page-toc--collapse current section page-toc--rail rail minimap marks back-to-top back to top scroll up"),
        new("/breadcrumbs", Structure, "Breadcrumbs", "ri-arrow-right-s-line",
            "The trail above a page's title that says where it sits, when the sidebar cannot show how deep it is.",
            "breadcrumb breadcrumbs trail path hierarchy parent where am i location aria-current"),
        new("/card", Structure, "Cards", "ri-square-line",
            "Head, body and key/value rows. Put whatever markup you need inside.",
            "card-head card-body card-foot footer foot kv key value warning caveat flush padding canvas actions card-resize--inline card-resize--corner width corner resize"),
        new("/grid", Structure, "Grid and layout", "ri-layout-grid-line",
            "A 24-column grid for dashboards, a wrapping grid of peers, and a main column beside an aside.",
            "sedna-grid sedna-grid-24 sedna-span sedna-row-span sedna-stack sedna-grid-24--rows sedna-grid-24--dense row span tall stack fixed rows tiles board dense holes sedna-split sedna-split-aside card--fill dashboard panels columns 24 12 span place layout two-pane aside sidebar main masonry card-grid field-grid form fields two-up full row stranded equal height"),
        new("/panel-grid", Structure, "Panel grid", "ri-dashboard-line",
            "Panels on cells that the reader moves and resizes, from the pointer or the keyboard, and the app stores.",
            "panel-grid panel cells arrange data-arrange free layout reader-arranged widgets dashboard customise customize drag resize SednaPanels SednaPanel aspect ratio drag-grid card--resizable reorder"),
        new("/list", Structure, "Lists", "ri-list-unordered",
            "Rows that open, act or merely show, as dividers or as cards, with stacking group headers.",
            "list list-row list-main list-title list-sub list-meta lockup line count clamp wrap list--cards cards sticky group header flush density list-empty empty nothing",
            Section: Lists),
        new("/collections", Structure, "Collections", "ri-list-ordered",
            "The steps of a task in order, with the current one marked, and accordions: sections that open one at a time or together.",
            "steps wizard accordion details summary expand exclusive",
            Section: Lists),
        new("/tree", Structure, "Trees", "ri-node-tree",
            "An ARIA tree: one tab stop, arrow keys, typeahead, selection, tri-state checkboxes and lazy children.",
            "tree treeitem tree-row tree-toggle tree-grid treegrid child-rows tree-check tree-label tree-count hierarchy folder nested expand collapse branch leaf select multiselect checkbox tri-state mixed lazy load children typeahead drag reorder",
            Section: Lists),
        new("/timeline", Structure, "Timeline", "ri-time-line",
            "A record of what happened and when, with icon, avatar and gutter variants.",
            "timeline history audit trail event feed activity log run comment thread marker dot when",
            Section: Lists),
        new("/tabs", Structure, "Tabs", "ri-folder-2-line",
            "Swap a region of content in place, and a strip of links that only looks like one.",
            "tab tablist panel tab-count data-tabs managed SednaTabs strip links closable close document tabs-bar tab-item tab-close"),

        new("/button", Actions, "Buttons", "ri-cursor-line",
            "Six variants chosen by meaning, three sizes, plus icon-only, ghost and the FAB.",
            "btn primary go warn danger secret disabled icon link ghost fab floating small large busy pending aria-busy loading spinner in flight"),
        new("/button-group", Actions, "Button groups", "ri-layout-row-line",
            "Adjacent actions joined into one control, and the split button.",
            "btn-group split-btn caret dropdown zoom"),
        new("/toolbar", Actions, "Toolbar", "ri-filter-3-line",
            "The filter bar that sits above a table or list.",
            "filter search count width wide grow toolbar-input selection bulk sticky stays in view toolbar--sticky"),
        new("/menu", Actions, "Menus", "ri-more-2-fill",
            "A dropdown of actions opened from a control, and the value trigger.",
            "dropdown actions anchor scrim disclosure menu-anchor data-menu-toggle value-trigger picker overflow"),
        new("/popover", Actions, "Popovers", "ri-message-2-line",
            "A small amount of content anchored to the control that opened it.",
            "popover popovertarget anchor top layer light dismiss definition detail explain tooltip rich"),
        new("/drag-drop", Actions, "Drag and drop", "ri-drag-move-2-line",
            "Reorder a list, move cards between lanes, rearrange tiles — by mouse, touch and keyboard.",
            "drag drop dnd sortable reorder sort move kanban board lane column tile grid nested restricted accept handle grip touch hold long press keyboard auto-scroll autoscroll copy duplicate palette template slot data-drag-zone data-drag-item data-drag-handle data-drag-effect sedna-drop SednaDropEventArgs onsedna-drop cells panel grid"),

        new("/form", Forms, "Form layout", "ri-edit-box-line",
            "The anatomy of a field, two-up rows, sections and the actions row.",
            "form-field form-label form-hint sedna-grid field-grid two-up fieldset legend section actions split start required settings card assemble submit whole"),
        new("/form-validation", Forms, "Validation", "ri-shield-check-line",
            "How a rejected value is shown, and what a screen reader is told.",
            "form-error form-warning aria-invalid aria-describedby required label marker invalid message reject summary"),
        new("/form-flow", Forms, "Multi-page forms", "ri-survey-line",
            "One question to a page, a task list, checking the answers, and the confirmation at the end.",
            "wizard multi-page multi-step transaction question page one thing per page back continue task list status completed in progress not started cannot start yet problem check answers summary list change kv-action list--tasks list-status confirmation panel reference number what happens next form-section--question"),
        new("/form-saving", Forms, "Saving and leaving", "ri-save-3-line",
            "A save bar while the work is unsaved, actions that stay in reach, and asking before the reader leaves.",
            "save bar unsaved changes dirty data-dirty discard sticky footer form-actions--sticky form-actions--save-bar form-actions-status leave confirm beforeunload navigation lock NavigationLock data-close-guard long editor"),
        new("/form-text", Forms, "Text fields", "ri-input-field",
            "The text input in three sizes, its states, and asking for names, addresses, email, phones and bank details.",
            "input text email search password url placeholder disabled readonly form-input--sm form-input--lg value-display input-group input-affix input-clear clear unit prefix affix width narrow form-trigger input-reveal reveal show hide eye data-reveal strength new-password mask format pattern inputmode autocomplete phone postcode iban card name address telephone tel bank account sort code spellcheck",
            Section: TextInput),
        new("/form-code", Forms, "One-time codes", "ri-shield-keyhole-line",
            "A code typed into one input drawn as cells, and a code to read out.",
            "otp one-time code pin verification two-factor 2fa sms autofill paste form-code code-length code-group cells digits text-code read out groups spell visually-hidden",
            Section: TextInput),
        new("/form-textarea", Forms, "Text areas", "ri-text-block",
            "Multi-line input, and locking which way it can be dragged.",
            "textarea rows resize resize-none resize-both vertical lock multiline comment note maxlength counter",
            Section: TextInput),
        new("/form-datetime", Forms, "Date and time", "ri-calendar-line",
            "Date and time inputs, a date picker and a range on the calendar grid, a time range with quick select, and iOS.",
            "datepicker date picker range cal-months cal-years cal-pick datepicker-time date time datetime-local month week calendar picker range from to min max step iphone ios stretch of birth dob birthday day year three fields bday autocomplete inputmode memorable quick select last 15 minutes relative absolute auto-refresh refresh interval super",
            Section: TextInput),
        new("/form-select", Forms, "Selects", "ri-dropdown-list",
            "The themed drop-down, options with content, and the list box.",
            "select form-select select-sm select-lg option optgroup legend selectedcontent picker caret multiple size listbox multiselect base-select transfer picklist dual list move",
            Section: Choices),
        new("/form-combo", Forms, "Combo fields", "ri-menu-search-line",
            "A searchable select, chips for several picks, a server-backed list and free entry.",
            "combo combobox form-combo autocomplete typeahead searchable select multiselect chips tags token input email recipients free entry server lazy load more paging debounce",
            Section: Choices),
        new("/form-choice", Forms, "Checks and switches", "ri-checkbox-line",
            "Checkboxes, radios and the switch — and which of the three to reach for.",
            "checkbox radio switch toggle form-check fieldset exclusive setting immediate saved disabled policy dependent hint choice",
            Section: Choices),
        new("/form-check-list", Forms, "Checkbox groups", "ri-checkbox-multiple-line",
            "A field whose answer is a set picked from a list: select all, a count, an every option and long lists.",
            "checkbox group checkboxes set multiple fieldset legend form-check-list select all indeterminate mixed half ticked count selected every all exclusive none or divider sub-group scroll long list cards compact inline skeleton loading empty choice-meta choice-dependent--off data-check-all data-check-count data-check-exclusive required invalid",
            Section: Choices),
        new("/segmented", Forms, "Segmented control", "ri-toggle-line",
            "Change a setting in place: a few short options, built from radios.",
            "segmented radio toggle group option setting view switch sizes toolbar",
            Section: Choices),
        new("/form-rating", Forms, "Ratings", "ri-star-line",
            "Stars that show a score, and radios that take one, in whole or half stars.",
            "rating stars star score review feedback half radio rating-star rating-half rating--sm rating--lg",
            Section: Choices),
        new("/form-file", Forms, "File inputs", "ri-attachment-2",
            "File pickers and a dropzone that takes a real drop.",
            "file dropzone upload attachment drag drop file-list",
            Section: MoreInputs),
        new("/form-numeric", Forms, "Ranges and steppers", "ri-number-1",
            "Ranges, steppers and date inputs — the controls whose internals are per-engine.",
            "range slider stepper number spinner appearance disabled dual two-thumb span ticks datalist vertical bubble output",
            Section: MoreInputs),
        new("/form-color", Forms, "Colour", "ri-sip-line",
            "The platform's colour picker, a preset palette of swatches, and a spectrum picker for any colour.",
            "color colour picker form-color swatch swatch-grid palette aria-pressed label category spectrum hue saturation brightness alpha opacity hex rgb form-color-picker form-color-area form-color-preview form-range--hue form-range--alpha",
            Section: MoreInputs),
        new("/form-signature", Forms, "Signature", "ri-quill-pen-line",
            "A signature drawn with a mouse, pen or finger, posted from the app's field, beside a typed name.",
            "signature sign pad canvas draw ink stroke pen touch handwriting e-signature form-signature form-signature-pad form-signature-hint form-signature-actions data-signature undo clear svg path proof of delivery typed name",
            Section: MoreInputs),
        new("/form-crop", Forms, "Picture crop", "ri-crop-line",
            "The part of a picture that is kept, chosen with a frame over it and posted as numbers.",
            "crop picture image photo avatar profile cut trim area frame handles resize move ratio square round circle form-crop form-crop--round form-crop-stage form-crop-frame form-crop-actions data-crop data-crop-ratio data-crop-min data-crop-value data-crop-action form-crop-shade form-crop-handle",
            Section: MoreInputs),

        new("/table", Data, "Tables", "ri-table-line",
            "One class on the table, plus sticky headers, sorting, pinned columns and a stacked layout.",
            "sticky sortable aria-sort zebra selected expandable tfoot totals numeric stacked col-num pinned frozen pin-start pin-end column width min-width shrink fit prose control actions group grouped rowgroup tr-group SednaSort AriaSort Toggle tr-filter filter row per column filtered col-filtered th-filter form-trigger input-clear multi-select checkboxes selected range date boolean yes no any reset all admin grid tr-empty tr-busy empty nothing found no results refreshing colspan",
            Section: Tables),
        new("/table-editing", Data, "Editing tables", "ri-edit-2-line",
            "A table as a keyboard grid, its cells and rows edited in place.",
            "grid role=grid keyboard arrow keys roving tabindex tab stop range selection multiselect aria-selected aria-multiselectable inline edit cell editor cell-editor data-editing row edit mode save cancel data-row-save data-row-cancel dirty changed data-dirty invalid aria-invalid spreadsheet F2 escape bind",
            Section: Tables),
        new("/table-large", Data, "Large tables", "ri-database-line",
            "Virtualized rows, loading more, a tree grid, pinned totals and filter choices with their counts.",
            "virtualize virtualized virtualization Virtualize SpacerElement spacer infinite scroll thousands rows aria-rowindex aria-rowcount load more tr-more tr-more-count paging treegrid tree grid child rows sub-rows rows that expand into child rows pinned first column hierarchy aria-level aria-expanded nested rows expand collapse data-tree-lazy sedna-tree-expand sedna-tree-collapse expanded sticky footer tfoot totals table--sticky-foot pinned row tr-pinned my row facet facets counts form-check-count state",
            Section: Tables),
        new("/table-columns", Data, "Table columns", "ri-layout-column-line",
            "Columns the reader resizes, moves and chooses, kept as the app's own state.",
            "column columns resize resizable width widths col-width col-min col-max table--fixed table-layout fixed col-resize grip separator data-resize data-resize-key sedna-resize SednaResizeEventArgs reorder move drag header data-drag-zone data-drag-axis data-drag-item data-drag-handle pointer sedna-drop chooser picker show hide visible menu form-check persist preferences",
            Section: Tables),
        new("/filtering", Data, "Filtering", "ri-filter-2-line",
            "A filter side panel or drawer with facet counts, applied chips, saved views and a query builder.",
            "filter filters filtering facet facets faceted search side panel sidebar drawer apply reset clear applied chips count saved views view switcher save as default modified query builder rule rules condition conditions and or group nested rule-group rule-group-head rule-group-body rule-group-row rule-group-actions advanced search",
            Section: Tables),
        new("/stat", Data, "Stat tiles", "ri-numbers-line",
            "One number that matters, which way it moved, and what it is measured against.",
            "kpi number metric delta tile target unavailable dashboard stat--sm small value timestamp date stat--warn stat--danger tone threshold limit budget quota over warning danger rolling count up counter animated stat-value--roll roll-to"),
        new("/bars", Data, "Bars and meters", "ri-bar-chart-horizontal-line",
            "A list of bars to compare a few values, one bar split into parts, and a value against its thresholds.",
            "bar chart bar-list stack-bar stacked segment share percent meter gauge gauge--arc dial arc semicircle threshold mark target marker stack-bar-figure stack-bar-labels boundary total scale series colour legend compare comparison previous last year last month delta"),
        new("/sparkline", Data, "Sparklines", "ri-line-chart-line",
            "The last few dozen readings as one line, under a figure or in a table cell.",
            "sparkline trend line chart svg polyline area reference stat table cell series"),
        new("/tracker", Data, "Trackers and heatmaps", "ri-grid-line",
            "A row of status blocks, one per day or run, and a calendar of cells shaded by how much happened.",
            "tracker tracker-block uptime status history availability incident builds runs blocks heatmap heatmap-cell heatmap-legend contribution calendar activity intensity heat level step days weeks hours grid"),
        new("/calendar", Data, "Calendar", "ri-calendar-2-line",
            "A month with event pills, a week or day on a time axis, and a year.",
            "calendar cal-month cal-row cal-day cal-day-num cal-event cal-more cal-week cal-day-col cal-block cal-now cal-year cal-month--mini cal-weeknum cal-month--weeknums cal-month--grow cal-week--by-lanes cal-event--filled cal-event--outline cal-event--tentative cal-event-title cal-event-icon cal-event-dot cal-event-avatars cal-day--holiday cal-holiday schedule booking shift agenda appointment assignee tentative holiday week number iso month week day year today",
            Section: Calendar),
        new("/calendar-agenda", Data, "Agenda and editing", "ri-calendar-schedule-line",
            "An agenda list, business hours, background events, a busy day's popover, and events dragged and resized.",
            "calendar agenda list view upcoming cal-agenda cal-agenda-day cal-agenda-head cal-agenda-event cal-agenda-time cal-agenda-title cal-agenda-meta cal-agenda-empty past business hours opening hours closed cal-closed cal-day-col--closed background event cal-event--background freeze maintenance more popover cal-more cal-event-list drag drop move reschedule resize stretch duration end time cal-slots cal-slot cal-resize data-drag-axis slot fromSlot sedna-drop sedna-resize data-resize-key",
            Section: Calendar),
        new("/pager", Data, "Pagination", "ri-more-line",
            "Moving through a long result set a page at a time.",
            "pagination page-link page-gap button view state server paged previous next SednaPager Window PagerSlot"),

        new("/chart", Data, "Charts", "ri-bar-chart-2-line",
            "Lines, areas, columns, bars, pies and scatters drawn from the app's own table, with a tooltip, a legend and the keyboard.",
            "chart charts data-chart line area column bar pie donut scatter waterfall bridge funnel conversion stages stacked stack axis axes ticks gridlines legend tooltip series colour shape marker keyboard screen reader accessible table text alternative svg chart-data chart-plot chart-tip chart-legend chart-key chart-swatch chart-total chart-wait chart-empty sedna-chart-select data-chart-toggle data-chart-format intl number format compact currency percent rtl reduced motion chart-limits chart-limit chart-limit-name chart-joins chart-join chart-taper chart-figure",
            Section: Charts),

        new("/gantt", Data, "Gantt chart", "ri-timeline-view",
            "A plan of tasks as bars over days, with links, milestones and progress, to read or to edit.",
            "gantt chart plan project schedule task tasks bar dependency dependencies link milestone progress group today day week month scale move resize drag keyboard gantt data-gantt data-gantt-task data-gantt-start data-gantt-end data-gantt-progress data-gantt-after data-gantt-kind data-gantt-tone data-gantt-locked data-gantt-edit data-gantt-scale data-gantt-today data-gantt-off data-gantt-action data-gantt-frame data-gantt-announce sedna-gantt-change sedna-gantt-link sedna-gantt-select --gantt-day --gantt-bar --gantt-height gantt-chart gantt-head gantt-spans gantt-units gantt-unit gantt-unit-name gantt-grid gantt-line gantt-off gantt-today gantt-links gantt-link gantt-link--drawn gantt-arrow gantt-row gantt-bar gantt-bar--milestone gantt-bar--group gantt-bar--brand gantt-bar--go gantt-bar--warn gantt-bar--danger gantt-bar--info gantt-bar--secret gantt-bar--cyan gantt-bar--orange gantt-bar--teal gantt-done gantt-grip gantt-knob gantt-port gantt-tip gantt--flush",
            Section: Charts),

        new("/graph", Data, "Graph", "ri-share-circle-line",
            "Records and the links between them on a canvas: the markup, the frame, and how a reader moves through it.",
            "graph network node edge link relationship diagram canvas cytoscape data-graph graph-canvas graph-data stage-tools graph-wait graph-empty graph-frame tone shape icon dot box keyboard screen reader accessible full screen sizes chart-joins chart-join chart-taper chart-figure waterfall funnel",
            Section: Graph),
        new("/graph-layouts", Data, "Graph layouts", "ri-mind-map",
            "Springs, islands per group, rings around a record, hierarchies, grids and circles, and switching between them.",
            "layout force islands rings concentric tree dagre hierarchy fcose compound grid circle preset direction spacing curve taxi bezier org chart flow",
            Section: Graph),
        new("/graph-exploring", Data, "Exploring a graph", "ri-zoom-in-line",
            "Filters that are also the legend, search, a record's neighbourhood, the side panel, tooltips and the menu.",
            "filter chip legend search focus depth neighbourhood selection detail panel tooltip context menu colour by labels hide stats zoom slider range percent data-graph-filter data-graph-show data-graph-search data-graph-option data-graph-stats",
            Section: Graph),
        new("/graph-plugins", Data, "Graph plugins", "ri-puzzle-2-line",
            "The minimap, drawing links, folding groups, outlining groups, and exporting the drawing.",
            "minimap navigator edgehandles draw link connect expand collapse fold compound group hull bubblesets outline export svg png download",
            Section: Graph),
        new("/graph-gallery", Data, "Graph gallery", "ri-gallery-view-2",
            "Whole graphs for real jobs: an org chart, a service map, a network, a knowledge graph, a workflow, a large map.",
            "gallery recipe example org chart service map dependency network topology rack knowledge graph workflow state machine lineage mind map blast radius large performance automation flow run state data-state running waiting done failed skipped next pipeline graph-line--flow editor placeholder add step edge button remove link data-placeholder data-graph-edge-tool graph-edge-tool sedna-graph-edge",
            Section: Graph),
        new("/graph-blazor", Data, "Graph in Blazor", "ri-braces-line",
            "Records from C#, the reader's clicks as events, live updates, drawn links and filters from a component.",
            "blazor csharp c# ISednaGraphs SetDataAsync FilterAsync onsedna-graph-select onsedna-graph-connect SednaGraphData SednaGraphNode SednaGraphEdge SednaGraphState deferred live update circuit run state step workflow",
            Section: Graph),

        new("/workflow", Data, "Workflow", "ri-flow-chart",
            "A run through a process as a diagram: steps, parallel branches, decisions, loops, and the step at work.",
            "workflow flow process pipeline run automation diagram node step wire connector fork branch parallel join decision loop retry state running waiting done failed skipped next taken trail data-follow workflow-node workflow-step workflow-fork workflow-branch workflow-path workflow-loop workflow-label workflow-end workflow-decision confidence score option chosen rejected agent add step placeholder workflow-node--add",
            Section: Workflow),
        new("/workflow-run", Data, "Watching a run", "ri-play-list-2-line",
            "A run followed live from C#: the overview for the room, every step under it, the call and the decisions.",
            "live run presentation demo voice call transcript ticket triage on call page escalate events webhook callback automation http blazor csharp state overview stages",
            Section: Workflow),

        new("/badge", Labels, "Badges", "ri-price-tag-3-line",
            "Pills for a state, a category, a rank, an identifier or a label a reader coloured, in three sizes.",
            "pill status cyan orange teal small large severity ai label generated sparkle badge-ai-icon explain revert identifier id version hash mono copy badge--mono badge-copy scoped key value group badge--scoped badge-key swatch colour color custom label tag badge--swatch more overflow folded badge-more due date overdue"),
        new("/chip", Labels, "Chips", "ri-price-tag-line",
            "Removable filters and recipients, and the set they sit in.",
            "chip tag filter dismissible removable chip-set"),
        new("/avatar", Labels, "Avatars", "ri-user-line",
            "A person or an actor, the group, and the lockup that names them.",
            "avatar initials group person user identity lockup name email subtext"),
        new("/status-dot", Labels, "Status dots", "ri-record-circle-line",
            "The state of a connection, a stream or a service as a dot and a word, and how old a figure is.",
            "status dot indicator health health-badge health-dot live streaming connecting idle degraded down offline online connection stale updated ago pulse"),
        new("/count", Labels, "Counts", "ri-hashtag",
            "A number or a dot on the corner of an icon, an avatar or a button: unread, waiting, new.",
            "count counter badge number unread notification dot corner overlay count-host count-badge bell avatar button new 99+ indicator"),
        new("/kbd", Labels, "Keyboard keys", "ri-keyboard-line",
            "A key to press, and keys pressed together or in turn, in a list, a button or a sentence.",
            "kbd keyboard key keys shortcut hotkey keybinding combination combo chord ctrl shift cmd command kbd-combo kbd--sm"),
        new("/ribbon", Labels, "Ribbons", "ri-bookmark-3-line",
            "A word across the corner of a card or a tile: new, beta, retiring.",
            "ribbon corner flag new beta popular retiring tile card banner tab ribbon-host ribbon--tab"),

        new("/media", Content, "Media", "ri-image-line",
            "A bounded frame for an image you did not size, and a gallery of attachments.",
            "image figure gallery aspect ratio contain cover thumbnail attachment photo"),
        new("/stage", Content, "Stage", "ri-artboard-2-line",
            "Tools and a folding sheet on a map, a canvas, a 3D model or a large picture that stays usable.",
            "stage canvas map 3d model viewer floating toolbar tools overlay controls zoom bottom sheet panel non-modal stage-area stage-tools stage-tools--stack stage-sheet stage-sheet-body"),
        new("/carousel", Content, "Carousel", "ri-slideshow-3-line",
            "Slides the reader moves through one at a time, with buttons, dots and a peek at the next.",
            "carousel slider slideshow slides swipe scroll snap peek dots previous next prev aria-roledescription slide data-carousel data-carousel-prev data-carousel-next data-carousel-to data-carousel-live data-carousel-say per view gallery rotator"),
        new("/files", Content, "Files", "ri-folder-3-line",
            "A folder as a table or a grid of tiles, attachments, and uploads with their progress.",
            "file files folder document attachment upload progress failed retry download type icon extension middle ellipsis truncate name size owner modified breadcrumb path tile thumbnail select selection empty folder drive",
            Section: Documents),
        new("/video", Content, "Video", "ri-film-line",
            "A frame around the native player with its title, length and transcript, and video tiles.",
            "video player movie clip recording training poster duration captions subtitles transcript track vtt tile thumbnail grid"),
        new("/audio", Content, "Audio", "ri-music-2-line",
            "A player around the native audio element, a waveform for a recording, and a track list.",
            "audio sound player recording call voicemail voice message podcast waveform wave playlist track list transcript"),
        new("/prose", Content, "Prose", "ri-article-line",
            "Long-form text from a source the app does not control, passages marked in it, and redacted values.",
            "prose article body measure foreign contain sanitized html mark highlight marked passage match current redacted secret masked",
            Section: Writing),
        new("/markdown", Content, "Markdown", "ri-markdown-line",
            "Rendered Markdown, and an editor with a live preview.",
            "md-editor preview render markdown-body insert caret cursor link picker image video",
            Section: Writing),
        new("/diff", Content, "Diffs", "ri-git-commit-line",
            "Two versions of a text line by line, unified or side by side, from a diff the app computes.",
            "diff compare comparison changes changed added removed before after unified side by side split patch hunk version revision line numbers gutter ins del diff-table diff-add diff-del diff-fold diff-gap diff--split diff--wrap",
            Section: Writing),
        new("/code-blocks", Content, "Code blocks", "ri-code-box-line",
            "A block of code or output to copy: one file, several files as tabs in a card, and a long one clamped.",
            "code-block code block pre copy clipboard snippet output files tabs clamp expand lip monospace",
            Section: Writing),
        new("/json-view", Content, "JSON viewer", "ri-brackets-line",
            "A JSON document as a tree to open and close, coloured by type, with a copy button.",
            "json viewer payload tree object array key value collapse expand fold webhook api response json-view data-json-view data-json-view-label data-json-view-open data-json-view-action data-json-view-frame data-json-view-state --json-view-height --json-key --json-string --json-number --json-boolean --json-null json-view-tree json-view-key json-view-range json-view-value",
            Section: Writing),
        new("/pdf", Content, "PDF documents", "ri-file-pdf-2-line",
            "A PDF in the page through the browser's own viewer, with a bar and a fallback to download it.",
            "pdf document viewer embed object iframe download open new tab fallback page a4 invoice delivery note report pdf-frame pdf-frame--page",
            Section: Documents),
        new("/qr", Content, "QR codes", "ri-qr-code-line",
            "A link, Wi-Fi network, contact, place or event as a QR code, in your colours, with a logo, saved as SVG or PNG.",
            "qr qr code 2d scan camera link url pairing wifi ticket qr--sm qr--lg qr-figure qr-caption data-qr error correction level data-qr-shape data-qr-eye data-qr-invert data-qr-download data-qr-size data-qr-name data-qr-for data-qr-mode qr-logo --qr-ink --qr-paper --qr-quiet --qr-logo-size qr--brand qr--go qr--warn qr--danger qr--info qr--secret qr--cyan qr--orange qr--teal qr--navy qr--orbit qr--coral rounded dots eyes quiet zone logo download png svg contrast tone colour vcard mecard geo event email phone sms SednaQrPayload"),
        new("/barcode", Content, "Barcodes", "ri-barcode-line",
            "A parcel, shelf or product number as a barcode a scanner reads.",
            "barcode code 128 code128 ean ean-13 ean-8 upc gtin product number parcel label shelf serial scanner check digit bars barcode--sm barcode--lg barcode-figure barcode-caption data-barcode data-barcode-type data-barcode-state --barcode-module --barcode-height --barcode-quiet --barcode-ink --barcode-paper"),
        new("/editor", Content, "Rich-text editor", "ri-draft-line",
            "Formatted text a reader writes, posted as HTML from a textarea.",
            "editor data-editor editor-toolbar editor-sep editor-body editor-link editor-media editor-notice data-editor-file-notice paste drop notice rich text wysiwyg quill html textarea bind toolbar aria-pressed link bold list heading image video picture upload",
            Section: Writing),
        new("/chat", Content, "Chat", "ri-chat-3-line",
            "Bubbles, groups, replies, reactions and emoji, the composer, and the launcher with its flyover.",
            "chat message bubble thread conversation group reply quote mention reaction emoji picker typing seen read receipt composer data-enter-submit enter to send shift enter data-follow follow stick to bottom autoscroll streaming jump to latest attachment launcher flyover widget support messenger",
            Section: Writing),

        new("/orb", Agents, "Orb", "ri-planet-line",
            "What an agent is doing, drawn as an orbit that moves the way the work does.",
            "orb data-orb thinking searching working listening speaking waiting error done solving writing connecting planning shaping reading remembering syncing analyzing canvas ai agent state indicator voice level"),
        new("/agent-status", Agents, "Work in flight", "ri-loader-2-line",
            "That an agent is busy and with what: the status pill, the beam, shimmer, and what came back.",
            "agent-status pill beam border glow shimmer text-shimmer skeleton badge-ai generated confidence context-ring context window token meter busy loading ai",
            Section: AtWork),
        new("/agent-avatar", Agents, "Agent avatars", "ri-robot-2-line",
            "Who an agent is: a sphere lit from inside, in one of six tones, that moves with its state.",
            "agent-avatar bot avatar sphere tone aurora ember orbit nebula glacier sedna thinking working listening speaking offline identity ai assistant"),
        new("/mochi", Agents, "Mochi", "ri-emotion-happy-line",
            "The agent's character, rigged: actions, moods and tones, perched on a card, a divider or a control, or pointing at one.",
            "mochi mascot character bot avatar sprite SednaMochi action mood tone perch perched divider field button search sit sits sitting peek peeking look side stand standing hang hangs hanging point pointing anchor wave think celebrate sleep talk bust still calm paused cute"),
        new("/agent-steps", Agents, "Steps and approvals", "ri-list-check-3",
            "What an agent thought, which tools it ran, its plan, and the permission it asks for.",
            "reasoning thought chain of thought tool call steps agent-steps plan todo approval permission human in the loop approve deny take over undo",
            Section: AtWork),
        new("/agent-chat", Agents, "Asking an agent", "ri-chat-ai-line",
            "An agent's turn in a chat: reasoning, steps, a streamed answer, citations, feedback and the prompt.",
            "agent chat assistant answer stream streaming caret citation source footnote ScrollToAsync reveal scroll to passage feedback thumbs regenerate versions prompt composer model toggle copilot ai",
            Section: Talking),
        new("/assistant-panels", Agents, "Assistant panels", "ri-layout-right-2-line",
            "An assistant docked beside the page, and what it generated kept open beside the conversation.",
            "assistant sidebar dock docked drawer--dock push copilot side panel artifact artifact-head artifact-title artifact-actions artifact-body generated file document code canvas version copy download open",
            Section: Talking),
        new("/voice", Agents, "Voice", "ri-voice-ai-line",
            "A spoken conversation with an agent: the stage, live captions, the bars and the mic button.",
            "voice call speech microphone mic mute listening speaking caption transcript level audio bars waveform realtime",
            Section: Talking),

        new("/alert", Feedback, "Alerts", "ri-error-warning-line",
            "Inline banners for a state that persists while the page is open.",
            "banner inline warning danger info"),
        new("/toast", Feedback, "Toasts", "ri-notification-3-line",
            "A confirmation that appears, says what happened, and goes away.",
            "toast stack notification transient dismiss pile limit swipe promise loading when not to use"),
        new("/notifications", Feedback, "Notification inbox", "ri-notification-badge-line",
            "A bell with an unread count, opening a panel of notifications with tabs, actions and a menu.",
            "notification inbox notification-center bell unread count badge dot mark all as read archive snooze tabs feed activity"),
        new("/progress", Feedback, "Progress and spinners", "ri-loader-4-line",
            "Determinate bars, indeterminate bars, and spinners.",
            "progress bar spinner loading busy indeterminate route navigation page load progress--route top bar",
            Section: States),
        new("/skeleton", Feedback, "Skeletons", "ri-layout-masonry-line",
            "Placeholders the shape of what is coming: lines, cards, rows, tables, forms, tiles, a chart.",
            "skeleton placeholder loading shimmer aria-busy lines card list table form stat chart image block height",
            Section: States),
        new("/empty-state", Feedback, "Empty states", "ri-inbox-line",
            "Nothing to show, and waiting for something: the drawing, the icon, and the block itself.",
            "empty-state nothing found access failed retry pending illustration drawing icon state-art",
            Section: States),
        new("/state-art", Feedback, "State art", "ri-landscape-line",
            "The thirteen drawings that say which state a view is in, their accents and motion, and drawing your own.",
            "state-art illustration drawing sprite symbol use SednaStateArt empty icon accent motion animation live sedna-sprite sedna-art own custom svg",
            Section: States),
        new("/live-state", Feedback, "Live states", "ri-pulse-line",
            "The state of a connection, a pane of machine output, relative times and countdowns, and work still running.",
            "live output log follow tail activity running job cancel relative time ago timeago countdown timer session timeout data-relative data-countdown degraded outage partial failure unavailable fallback",
            Section: States),
        new("/logs", Feedback, "Logs", "ri-file-list-2-line",
            "An application log in columns, a live tail, expanding rows, and developer output: terminal, traces, test runs, env vars.",
            "log logs logging viewer tail follow jump latest paused level debug info warn error severity stack trace exception details expand highlight token id syntax source timestamp filter wrap nowrap dense row actions copy output-columns data-follow-paused sedna-follow data-follow-resume terminal shell prompt command console frames file line test results suite passed failed skipped duration environment variables env secret masked reveal api key"),

        new("/modal", Overlays, "Modal", "ri-window-2-line",
            "A question that has to be answered before anything else happens.",
            "dialog backdrop confirm confirmation returnValue showModal sm lg scroll tall max-height footer ShowModalAsync CloseModalAsync deck first-run component ISednaOverlays SednaOverlay SednaOverlayHost ShowAsync edit form typed result"),
        new("/drawer", Overlays, "Drawers and sheets", "ri-layout-right-line",
            "A panel from an edge, for a secondary flow that can be left.",
            "drawer sheet side panel filter edge scrim ISednaOverlays SednaOverlay SednaOverlayHost ShowAsync overlay component result"),
        new("/palette", Overlays, "Command palette", "ri-command-line",
            "The Ctrl-K box: type, see matching commands, run one.",
            "palette command ctrl-k cmdk combobox listbox spotlight-search pages nested sub-page loading pinned separator palette-item-text palette-item-title palette-item-meta data-palette-source data-palette-live data-palette-keep server async database records"),
        new("/spotlight", Overlays, "Spotlight", "ri-focus-3-line",
            "Dims the page except one element, for a tour or a first-run hint.",
            "spotlight tour onboarding hint highlight hole walkthrough follow lock placement coach mark FollowSpotlightAsync SednaSpotlight SpotlightOptions"),

        new("/utility-layout", Utilities, "Layout", "ri-align-item-vertical-center-line",
            "Rows, columns, alignment, sizing and the hairline between them.",
            "sedna-row sedna-row-wrap sedna-col sedna-push flex align baseline between wrap fill shrink w-full divider hairline min-width"),
        new("/utility-spacing", Utilities, "Spacing", "ri-space",
            "The gap inside a row or column, and a top or bottom margin on one element.",
            "sedna-gap sedna-mt sedna-mb margin gap space rhythm zero reset"),
        new("/utility-text", Utilities, "Text", "ri-text",
            "Where a line sits, how loud it is, and what happens when it is too long.",
            "text-start text-center text-end text-muted text-mono text-nums tabular text-nowrap text-sm text-lg text-break text-clamp text-truncate ellipsis overflow show more less read more expand collapse data-clamp-toggle data-clamp-open data-clamp-fits text-clamp-more text-clamp-less"),
        new("/utility-visibility", Utilities, "Visibility", "ri-eye-off-line",
            "Screen-reader-only text, unavailable state, and what reaches the printer.",
            "visually-hidden sr-only screen reader focusable skip sedna-invisible sedna-busy sedna-disabled aria-busy aria-disabled sedna-no-print sedna-print-only paper"),
        new("/utility-scroll", Utilities, "Scrolling", "ri-scroll-to-bottom-line",
            "A region that scrolls on its own, with the library's scroll shadows.",
            "sedna-scroll sedna-scroll-x scroll-max overflow max-height shadow fade sm md lg horizontal wide table"),
        new("/utility-safe-area", Utilities, "Safe area", "ri-smartphone-line",
            "Holding your own bar clear of a home indicator, a notch or a rounded corner.",
            "sedna-safe-top sedna-safe-bottom sedna-safe-inline env safe-area-inset viewport-fit cover notch home indicator iphone island phone landscape"),

        // Not "/mcp": that route is the MCP endpoint itself, mapped in Program.cs.
        new("/mcp-server", Start, "MCP server", "ri-plug-line",
            "The read-only endpoint an agent points at, its tools and its resources.",
            "mcp agent ai claude tool resource read-only streamable http rate limit since",
            Section: Reference),
        new("/script", Start, "Script and C#", "ri-code-s-slash-line",
            "The JavaScript behind toasts, the clipboard and menus, and ISednaUi, the same members called from a component.",
            "sednaUi toast modal copy clipboard menu tabs dropzone follow javascript boot theme default time zone cookie tz select refresh selectedcontent ISednaUi interop C# csharp AddSednaUi ToastAsync ShowModalAsync ISednaOverlays FollowSpotlightAsync ISednaSettings LoadSettingsAsync GetTimeZoneAsync prerender OnAfterRenderAsync from c#",
            Section: Reference),
        new("/changes", Start, "What changed", "ri-history-line",
            "What a release added, renamed and removed, from the version an app has to the one it goes to.",
            "changelog, release notes, breaking changes, what's new, upgrade, migrate, version, renamed class, removed class, deprecated, history",
            Section: Reference),
        new("/tooling", Start, "Upgrade tools", "ri-tools-line",
            "The build warning on a renamed class, the rename script, the Stylelint config and the agent skill.",
            "stylelint lint linter msbuild targets build warning SEDNAUI001 SEDNAUI002 rename codemod upgrade migrate removed class skill SKILL.md claude agent nowarn",
            Section: Reference),
    ];

    /// <summary>The group names, in the order the sidebar's rail shows them.</summary>
    public static IReadOnlyList<string> Groups { get; } =
        [Start, Frame, Structure, Actions, Forms, Data, Labels, Content, Agents, Feedback, Overlays, Utilities];

    /// <summary>
    /// The icon each group carries in the sidebar's area rail. <c>NavigationTests</c>
    /// fails on a group without one.
    /// </summary>
    public static IReadOnlyDictionary<string, string> GroupIcons { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Start] = "ri-compass-3-line",
            [Frame] = "ri-layout-masonry-line",
            [Structure] = "ri-layout-grid-line",
            [Actions] = "ri-play-circle-line",
            [Forms] = "ri-file-list-3-line",
            [Data] = "ri-database-2-line",
            [Labels] = "ri-price-tag-3-line",
            [Content] = "ri-file-text-line",
            [Agents] = "ri-sparkling-2-line",
            [Feedback] = "ri-notification-3-line",
            [Overlays] = "ri-stack-line",
            [Utilities] = "ri-tools-line",
        };

    /// <summary>
    /// Routes that used to exist, and where they went. The site is public and linked
    /// from the README, the package page and the docs, so a split page leaves its old
    /// address working rather than 404ing.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Moved { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["/feedback"] = "/toast",
            // One page carrying nine families, split into the Utilities group. It is
            // linked from the README and from apps' own CLAUDE.md blocks.
            ["/utility"] = "/utility-layout",
            // The Frame group was two pages carrying fourteen examples between them, with
            // the nav documented on one and most of its examples on the other. Four now.
            ["/layouts"] = "/frame",
            ["/overlay"] = "/drawer",
            ["/everything"] = "/",
            // From C# was the script's members typed for a component, on a page of its own.
            ["/interop"] = "/script",
        };

    /// <summary>The pages in one group, in registration order.</summary>
    public static IEnumerable<CataloguePage> InGroup(string group) =>
        All.Where(p => p.Group == group);

    /// <summary>
    /// The pages of one group in the order its panel lists them: the pages with no
    /// section first, then each section's in first-seen order. A group's rail link
    /// opens the first of these, so the link opens the page the panel shows on top.
    /// </summary>
    public static IEnumerable<CataloguePage> InPanelOrder(string group) =>
        InGroup(group).Where(p => p.Section is null)
            .Concat(SectionsOf(group).SelectMany(s => InGroup(group).Where(p => p.Section == s)));

    /// <summary>The section names one group's panel carries, in first-seen order.</summary>
    public static IEnumerable<string> SectionsOf(string group) =>
        InGroup(group).Select(p => p.Section).OfType<string>().Distinct(StringComparer.Ordinal);
}
