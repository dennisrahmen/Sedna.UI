using System.Globalization;
using System.Text.RegularExpressions;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// The MCP endpoint, driven the way an agent drives it: JSON-RPC over HTTP.
/// </summary>
/// <remarks>
/// Against the running app rather than the tool class directly, because half of
/// what can break here is wiring — a missing <c>UseCors</c>, an antiforgery
/// rejection, a serialiser that drops a null. Calling the C# method would have
/// passed through every one of those.
/// </remarks>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class McpToolTests(CatalogueAppFixture app)
{
    private static readonly string[] Expected =
        ["search", "get_example", "describe_class", "get_page", "get_guide", "get_tokens",
         "get_integration_guide", "check_markup", "get_changes", "describe_api"];

    /// <summary>One valid call per tool.</summary>
    private static readonly (string Name, object Arguments)[] EveryTool =
    [
        ("search", new { query = "badge" }),
        ("get_example", new { ids = new[] { "Badge/Semantic" } }),
        ("describe_class", new { names = new[] { ".btn" } }),
        ("get_page", new { }),
        ("get_guide", new { topic = "principles" }),
        ("get_tokens", new { filter = "brand" }),
        ("get_integration_guide", new { }),
        ("check_markup", new { markup = "<span class=\"badge\">x</span>" }),
        ("get_changes", new { from = "0.27.0" }),
        ("describe_api", new { names = new[] { "ISednaUi" } }),
    ];

    [Fact]
    public async Task The_server_offers_exactly_the_documented_tools()
    {
        var tools = (await Rpc("tools/list")).GetProperty("tools").EnumerateArray().ToList();
        var names = tools.Select(t => t.GetProperty("name").GetString()).OrderBy(n => n).ToList();

        Assert.Equal(Expected.OrderBy(n => n), names);
    }

    [Fact]
    public async Task Every_tool_is_read_only()
    {
        // The endpoint is public and unauthenticated, and a client honouring the
        // read-only hint calls these without prompting. There must never be a
        // tool that writes.
        var tools = (await Rpc("tools/list")).GetProperty("tools").EnumerateArray().ToList();
        Assert.NotEmpty(tools);
        foreach (var tool in tools)
        {
            var hints = tool.GetProperty("annotations");
            Assert.True(hints.GetProperty("readOnlyHint").GetBoolean(),
                $"{tool.GetProperty("name")} is not marked read-only.");
            Assert.False(hints.GetProperty("destructiveHint").GetBoolean());
        }
    }

    [Fact]
    public async Task No_schema_a_tool_publishes_uses_a_boolean_subschema()
    {
        // `{"properties":{"result":true}}` is legal JSON Schema and the Zod validator
        // in the MCP TypeScript SDK rejects it, so a client that validates the tool
        // list drops every tool in it — while the server stays connected and its
        // instructions load. The whole surface disappears with no error anywhere,
        // which is why this is a test and not a comment.
        var tools = (await Rpc("tools/list")).GetProperty("tools").EnumerateArray().ToList();
        Assert.NotEmpty(tools);
        foreach (var tool in tools)
        {
            var name = tool.GetProperty("name").GetString();

            foreach (var key in new[] { "inputSchema", "outputSchema" })
            {
                if (tool.TryGetProperty(key, out var schema))
                    AssertEverySubschemaIsAnObject(schema, $"{name}.{key}");
            }
        }
    }

    private static void AssertEverySubschemaIsAnObject(JsonElement schema, string path)
    {
        if (schema.ValueKind != JsonValueKind.Object) return;

        foreach (var keyword in new[] { "properties", "patternProperties", "$defs", "definitions" })
        {
            if (!schema.TryGetProperty(keyword, out var map)
                || map.ValueKind != JsonValueKind.Object) continue;

            foreach (var member in map.EnumerateObject())
            {
                Assert.True(member.Value.ValueKind == JsonValueKind.Object,
                    $"{path}.{keyword}.{member.Name} is {member.Value.ValueKind}, not a schema object.");
                AssertEverySubschemaIsAnObject(member.Value, $"{path}.{keyword}.{member.Name}");
            }
        }

        foreach (var keyword in new[] { "items", "additionalProperties" })
        {
            if (schema.TryGetProperty(keyword, out var nested))
                AssertEverySubschemaIsAnObject(nested, $"{path}.{keyword}");
        }
    }

    [Fact]
    public async Task A_tool_returns_the_structured_content_it_advertises()
    {
        // A tool that declares an outputSchema MUST return structuredContent that
        // conforms to it. Advertising one and returning text is a protocol
        // violation, and a client is entitled to drop the tool for it — which is
        // exactly what it looks like from the other side: the server connects, its
        // instructions load, and not one tool registers.
        var advertised = (await Rpc("tools/list")).GetProperty("tools").EnumerateArray()
            .ToDictionary(t => t.GetProperty("name").GetString()!,
                t => t.TryGetProperty("outputSchema", out _));

        foreach (var (name, arguments) in EveryTool)
        {
            var result = await Rpc("tools/call", new { name, arguments });

            Assert.Equal(advertised[name], result.TryGetProperty("structuredContent", out _));
        }
    }

    [Fact]
    public async Task The_handshake_states_the_version_rule()
    {
        var instructions = (await Initialize()).GetProperty("instructions").GetString();

        Assert.NotNull(instructions);
        Assert.Contains("since", instructions, StringComparison.Ordinal);
        Assert.Contains("installedVersion", instructions, StringComparison.Ordinal);
    }

    [Theory]
    // The page beats an example that merely contains the thing.
    [InlineData("table", "page", "/table")]
    [InlineData("badge", "page", "/badge")]
    // A page whose route IS the query wins outright — "drawer" wants the Drawers page,
    // not the class it documents.
    [InlineData("drawer", "page", "/drawer")]
    [InlineData("toast", "page", "/toast")]
    [InlineData("tabs", "page", "/tabs")]
    [InlineData("carousel", "page", "/carousel")]
    // A compound name is found by its compound name, not by its stem.
    [InlineData("badge go", "class", ".badge--go")]
    [InlineData("stat delta", "class", ".stat-delta")]
    [InlineData("chip dismiss", "class", ".chip-dismiss")]
    public async Task The_ranking_puts_the_obvious_answer_first(
        string query, string kind, string reference)
    {
        var hits = (await Tool("search", new { query, limit = 1 }))
            .GetProperty("hits").EnumerateArray().ToList();

        var top = Assert.Single(hits);
        Assert.Equal(kind, top.GetProperty("kind").GetString());
        Assert.Equal(reference, top.GetProperty("ref").GetString());
    }

    [Fact]
    public async Task Search_returns_references_and_never_markup()
    {
        // A search that returned markup would spend the context window on the first
        // call, which is the whole reason get_example is a separate tool.
        var result = await Tool("search", new { query = "badge" });

        foreach (var hit in result.GetProperty("hits").EnumerateArray())
        {
            Assert.False(hit.TryGetProperty("markup", out _));
        }
    }

    [Fact]
    public async Task Every_example_asked_for_alone_is_whole()
    {
        var examples = app.Services.GetRequiredService<CatalogueIndex>().Examples;
        Assert.All(examples, e => Assert.True(e.Markup.Length <= CatalogueTools.MarkupBudget, $"{e.Id} is {e.Markup.Length} characters."));

        var longest = examples.MaxBy(e => e.Markup.Length)!;
        var alone = (await Tool("get_example", new { ids = new[] { longest.Id } })).GetProperty("examples")[0];
        Assert.False(alone.TryGetProperty("truncated", out _));
        Assert.Equal(longest.Markup, alone.GetProperty("markup").GetString());

    }

    [Fact]
    public async Task The_place_of_an_example_is_a_section_of_its_page()
    {
        var index = app.Services.GetRequiredService<CatalogueIndex>();
        var missing = new List<string>();
        foreach (var page in index.Examples.GroupBy(e => e.Route))
        {
            var html = await RouteWait.Text(app.Client, page.Key);
            missing.AddRange(page.Where(e => !html.Contains($"id=\"{e.Place[(e.Place.IndexOf('#', StringComparison.Ordinal) + 1)..]}\"", StringComparison.Ordinal))
                .Select(e => $"{e.Id}: {e.Place}"));
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));

        // A companion file shares its section with the example that presents it, which answers for the place.
        Assert.Equal("Interop/ModalFromComponent", index.At("/modal#component-of-its-own")?.Id);
    }

    [Fact]
    public void Markup_that_no_longer_fits_an_answer_is_cut_at_a_tag_and_says_so()
    {
        var markup = string.Concat(Enumerable.Repeat("<p>One row</p>\n", 1000));
        var left = markup.Length + 100;

        Assert.Equal(markup, CatalogueTools.Fit(markup, ref left, out var truncated));
        Assert.False(truncated);

        var cut = CatalogueTools.Fit(markup, ref left, out truncated);
        Assert.True(truncated);
        Assert.StartsWith(cut[..cut.IndexOf("\n<!-- truncated", StringComparison.Ordinal)], markup, StringComparison.Ordinal);
        Assert.Contains("this id alone", cut, StringComparison.Ordinal);
        Assert.Equal(100, left);
    }

    [Fact]
    public async Task Search_refuses_a_limit_out_of_range_and_names_the_range()
    {
        foreach (var limit in new[] { 0, 500 })
        {
            var said = await Failure("search", new { query = "table", limit });
            Assert.Contains(CatalogueTools.MaxSearchResults.ToString(CultureInfo.InvariantCulture), said, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Search_goes_on_where_an_answer_stopped()
    {
        var refs = new List<string>();
        var offset = 0;
        for (var i = 0; i < 3; i++)
        {
            var page = await Tool("search", new { query = "table", limit = 5, offset });
            refs.AddRange(page.GetProperty("hits").EnumerateArray().Select(h => h.GetProperty("ref").GetString()!));
            offset = page.GetProperty("nextOffset").GetInt32();
        }

        var whole = (await Tool("search", new { query = "table", limit = 15 })).GetProperty("hits").EnumerateArray()
            .Select(h => h.GetProperty("ref").GetString()!).ToList();
        Assert.Equal(whole, refs);
    }

    [Fact]
    public async Task Get_example_returns_the_bytes_the_site_renders()
    {
        var example = (await Tool("get_example", new { ids = new[] { "Badge/Semantic" } }))
            .GetProperty("examples").EnumerateArray().Single();

        var markup = example.GetProperty("markup").GetString()!;
        var onDisk = File.ReadAllText(
                Path.Combine(CatalogueAssets.ExamplesDir, "Badge", "Semantic.razor"))
            .Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

        // Byte-for-byte the file the page compiles and prints.
        Assert.Equal(onDisk, markup);
    }

    [Fact]
    public async Task Get_example_refuses_more_than_five_ids_and_says_what_the_limit_is()
    {
        var message = await Failure("get_example",
            new { ids = new[] { "a", "b", "c", "d", "e", "f" } });

        // Every rejection is an McpException, whose message the SDK propagates. Any
        // other exception type reaches the caller as the bare "An error occurred
        // invoking 'get_example'.", which leaves a model guessing at the limit.
        Assert.Contains("At most 5", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_kind_names_the_kinds_instead_of_returning_nothing()
    {
        // Zero hits reads as "the catalogue has none of those" rather than "that is
        // not a kind", and an agent retries the same wrong call.
        var message = await Failure("search", new { query = "badge", kind = "component" });

        foreach (var kind in new[] { "example", "class", "token", "page" })
            Assert.Contains(kind, message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Example")]
    [InlineData("CLASS")]
    public async Task A_kind_is_matched_whatever_its_case(string kind)
    {
        var result = await Tool("search", new { query = "badge", kind });

        Assert.True(result.GetProperty("hits").GetArrayLength() > 0);
    }

    [Fact]
    public async Task An_unknown_guide_section_names_the_sections()
    {
        var message = await Failure("get_integration_guide", new { section = "everything" });

        foreach (var section in IntegrationGuide.Sections)
            Assert.Contains(section, message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_installed_version_that_is_not_a_version_is_rejected()
    {
        // It would otherwise compare as 0.0.0 and produce a confident warning built
        // from nonsense — ".btn is not in not-a-version" — and a typo would silently
        // stop protecting the one thing the envelope exists to protect.
        var message = await Failure("describe_class",
            new { names = new[] { ".btn" }, installedVersion = "not-a-version" });

        Assert.Contains("not a version", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0.3.0")]
    [InlineData("v0.3.0")]
    [InlineData("0.3")]
    [InlineData("1.0.0-rc.1")]
    public async Task A_version_a_project_file_could_hold_is_accepted(string installedVersion)
    {
        var result = await Tool("describe_class",
            new { names = new[] { ".btn" }, installedVersion });

        Assert.Equal(installedVersion,
            result.GetProperty("meta").GetProperty("installedVersion").GetString());
    }

    [Fact]
    public async Task Describe_class_reports_what_the_stylesheet_declares()
    {
        var css = (await Tool("describe_class", new { names = new[] { ".badge--go" } }))
            .GetProperty("classes").EnumerateArray().Single();

        Assert.Equal(".badge--go", css.GetProperty("name").GetString());
        Assert.Equal("sedna.paint", css.GetProperty("layer").GetString());

        // Read from the sheet, so it cannot describe a rule that is not there.
        var declarations = css.GetProperty("declarations").GetString()!;
        Assert.Contains("--go-bg", declarations, StringComparison.Ordinal);
        Assert.DoesNotContain("/*", declarations, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Describe_class_reports_the_variants_and_states_the_selectors_name()
    {
        var classes = (await Tool("describe_class", new { names = new[] { ".tab", ".btn--solid", ".btn" } }))
            .GetProperty("classes").EnumerateArray()
            .ToDictionary(c => c.GetProperty("name").GetString()!, StringComparer.Ordinal);

        static List<string> Strings(JsonElement e) => e.EnumerateArray().Select(v => v.GetString()!).ToList();

        // The state a tab answers to is the attribute the script writes on it.
        var tab = classes[".tab"];
        Assert.Equal(".tab", tab.GetProperty("family").GetString());
        Assert.Contains("[aria-selected=\"true\"]", Strings(tab.GetProperty("states").GetProperty("attributes")));
        Assert.Contains(":focus-visible", Strings(tab.GetProperty("states").GetProperty("pseudoClasses")));

        var btn = classes[".btn"];
        Assert.Contains(".btn--solid", Strings(btn.GetProperty("variants")));
        Assert.Contains("[aria-pressed=\"true\"]", Strings(btn.GetProperty("states").GetProperty("attributes")));
        // A variant names its block and no variants of its own.
        var solid = classes[".btn--solid"];
        Assert.Equal(".btn", solid.GetProperty("family").GetString());
        Assert.Empty(solid.GetProperty("variants").EnumerateArray());
        Assert.Contains(".btn", Strings(solid.GetProperty("combinedWith")));
    }

    [Theory]
    // `:is(.btn, .fab):is(:disabled, [aria-disabled="true"])` says it of both.
    [InlineData(".btn", ":disabled", "[aria-disabled=\"true\"]")]
    [InlineData(".fab", ":disabled", "[aria-disabled=\"true\"]")]
    [InlineData(".form-input", ":disabled", "[aria-invalid=\"true\"]")]
    // The state is the control's inside it.
    [InlineData(".segmented-option", ":has(input:checked)", null)]
    public async Task A_state_written_with_is_or_has_is_a_state_of_the_class(string name, string pseudo, string? attribute)
    {
        var states = (await Tool("describe_class", new { names = new[] { name } })).GetProperty("classes")[0].GetProperty("states");

        Assert.Contains(pseudo, states.GetProperty("pseudoClasses").EnumerateArray().Select(v => v.GetString()));
        if (attribute is not null)
            Assert.Contains(attribute, states.GetProperty("attributes").EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    public async Task A_state_written_on_an_ancestor_is_not_the_state_of_the_class_inside_it()
    {
        // `:root[data-density="compact"] .btn` puts .btn under a density, not in a state.
        var btn = (await Tool("describe_class", new { names = new[] { ".btn" } }))
            .GetProperty("classes").EnumerateArray().Single();

        var attributes = btn.GetProperty("states").GetProperty("attributes").EnumerateArray()
            .Select(v => v.GetString()!).ToList();
        Assert.DoesNotContain(attributes, a => a.Contains("data-density", StringComparison.Ordinal)
                                               || a.Contains("data-variant", StringComparison.Ordinal));
    }

    [Fact]
    public void The_class_states_describe_exactly_the_classes_the_stylesheet_declares()
    {
        // Data/class-states.json is generated by build/class-states.sh and committed; CI runs
        // its --check, and this catches a stylesheet regenerated without it.
        var path = Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue", "Data", "class-states.json");
        using var states = JsonDocument.Parse(File.ReadAllText(path));
        var described = states.RootElement.GetProperty("classes").EnumerateObject()
            .Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var declared = Assets.ClassSelectors(Assets.StripComments(Assets.Css));

        var missing = declared.Except(described).OrderBy(n => n, StringComparer.Ordinal).ToList();
        var extra = described.Except(declared).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0 && extra.Count == 0,
            "Run build/class-states.sh. Missing: " + string.Join(", ", missing) + ". Not declared: " + string.Join(", ", extra));
    }

    [Fact]
    public async Task An_id_the_stylesheet_declares_is_reported_rather_than_missed()
    {
        // The expensive answer was silence: `notFound` for #blazor-error-ui read as
        // "the library does not style that", and the app wrote its own twenty lines
        // for a rule the sheet already ships.
        var result = await Tool("describe_class", new { names = new[] { "#blazor-error-ui" } });

        // Not a class, so not among the classes — the tool does not pretend otherwise.
        Assert.Empty(result.GetProperty("classes").EnumerateArray());

        var other = result.GetProperty("otherSelectors").EnumerateArray().Single();
        Assert.Equal("#blazor-error-ui", other.GetProperty("name").GetString());
        // The id is the MOUNT — fixed to the bottom edge, hidden until the framework
        // reveals it — and nothing else. The severity moved onto `.status-bar--error`
        // when the reconnect rows and this bar became one family, which is the whole
        // point of that rename: the id is the framework's, the strip inside it is ours.
        var declarations = other.GetProperty("declarations").GetString()!;
        Assert.Contains("position: fixed", declarations, StringComparison.Ordinal);
        Assert.Contains("StatusBar/ErrorBarHostPage",
            other.GetProperty("usedByExamples").EnumerateArray().Select(e => e.GetString()));

        var note = result.GetProperty("notes").EnumerateArray().Single();
        Assert.Contains("indexes classes", note.GetProperty("note").GetString()!,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_name_that_is_not_a_class_is_told_why()
    {
        var notes = (await Tool("describe_class", new
            {
                names = new[] { "#no-such-id", ".table th", ".no-such-class" },
            }))
            .GetProperty("notes").EnumerateArray()
            .ToDictionary(n => n.GetProperty("name").GetString()!,
                n => n.GetProperty("note").GetString()!);

        Assert.Contains("declares no", notes["#no-such-id"], StringComparison.Ordinal);
        Assert.Contains("selector", notes[".table th"], StringComparison.Ordinal);
        Assert.Contains("search", notes[".no-such-class"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_class_is_findable_by_what_its_rules_say()
    {
        // "checkbox" is a word in no class NAME — the sheet reaches the control as
        // input[type="checkbox"] on two classes. This query answered total: 0, which
        // reads as "the library has no checkbox" and cost an app a hand-written one.
        var refs = (await Tool("search", new { query = "checkbox", kind = "class" }))
            .GetProperty("hits").EnumerateArray()
            .Select(h => h.GetProperty("ref").GetString()).ToList();

        Assert.Contains(".form-check", refs);
    }

    [Fact]
    public async Task An_example_is_findable_by_the_id_it_is_about()
    {
        // Searching this id returned the reconnect banner — a different mechanism —
        // while the snippet that IS about it went unlisted, because ids were indexed
        // nowhere.
        var refs = (await Tool("search", new { query = "blazor-error-ui" }))
            .GetProperty("hits").EnumerateArray()
            .Where(h => h.GetProperty("kind").GetString() == "example")
            .Select(h => h.GetProperty("ref").GetString()).ToList();

        Assert.Contains("StatusBar/ErrorBarHostPage", refs);
    }

    [Fact]
    public async Task Since_is_always_a_word_never_a_missing_key()
    {
        // The SDK serialises with WhenWritingNull, so a null `since` would vanish
        // and "unreleased" would be indistinguishable from "not reported" — the one
        // distinction the field exists to make.
        var classes = (await Tool("describe_class",
                new { names = new[] { ".accordion", ".btn--go.btn--solid" } }))
            .GetProperty("classes").EnumerateArray().ToList();

        foreach (var css in classes)
        {
            Assert.True(css.TryGetProperty("since", out var since));
            Assert.False(string.IsNullOrEmpty(since.GetString()));
        }
    }

    [Fact]
    public async Task An_installed_version_is_warned_about_what_it_does_not_have()
    {
        var result = await Tool("describe_class", new
        {
            names = new[] { ".accordion", ".btn" },
            installedVersion = "0.1.0",
        });

        // .accordion is on main and in no release; .btn shipped in 0.1.0.
        var warning = result.GetProperty("meta").GetProperty("warning").GetString();
        Assert.Contains(".accordion", warning!, StringComparison.Ordinal);
        Assert.DoesNotContain(".btn,", warning!, StringComparison.Ordinal);

        // Still returned. Filtering silently would hide that an upgrade is the fix.
        Assert.Equal(2, result.GetProperty("classes").GetArrayLength());
    }

    [Fact]
    public async Task Every_response_carries_the_version_envelope()
    {
        foreach (var (name, arguments) in EveryTool)
        {
            var meta = (await Tool(name, arguments)).GetProperty("meta");

            Assert.Equal("main", meta.GetProperty("source").GetString());
            Assert.False(string.IsNullOrEmpty(meta.GetProperty("latestRelease").GetString()));
        }
    }

    [Fact]
    public async Task The_integration_guide_serves_the_repositorys_own_documentation()
    {
        // Never retyped: every consuming app copies the host page's block from here.
        var markdown = (await Tool("get_integration_guide", new { section = "host-page" }))
            .GetProperty("markdown").GetString()!;
        var documented = Normalise(File.ReadAllText(Path.Combine(Assets.RepoRoot, "docs", "getting-started.md")));

        var blocks = Regex.Matches(Normalise(markdown), "```.*?```", RegexOptions.Singleline).Select(m => m.Value).ToList();
        Assert.Contains(blocks, b => b.Contains("Sedna.UI.boot.js", StringComparison.Ordinal));
        Assert.All(blocks, b => Assert.Contains(b, documented, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Every_part_of_a_guide_section_can_be_read()
    {
        foreach (var section in IntegrationGuide.Sections)
        {
            var whole = await Tool("get_integration_guide", new { section });
            // Every rule binds on every page, so that one is answered whole.
            if (section != "rules") Assert.InRange(whole.GetProperty("markdown").GetString()!.Length, 1, IntegrationGuide.Budget);
            if (!whole.TryGetProperty("headings", out var headings)) continue;

            foreach (var heading in headings.EnumerateArray().Select(h => h.GetString()!))
            {
                var part = (await Tool("get_integration_guide", new { section, heading })).GetProperty("markdown").GetString()!;
                Assert.StartsWith("#", part, StringComparison.Ordinal);
                Assert.Contains(heading, part.Split('\n')[0], StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task Get_tokens_answers_with_the_root_and_names_the_other_blocks()
    {
        var all = await Tool("get_tokens", new { });
        var root = Assert.Single(all.GetProperty("blocks").EnumerateArray());
        Assert.Equal(":root", root.GetProperty("selector").GetString());
        Assert.NotEmpty(all.GetProperty("otherBlocks").EnumerateArray());

        // A token the dark theme sets again is reported in every block that sets it.
        var one = await Tool("get_tokens", new { filter = "--card-bg" });
        Assert.All(one.GetProperty("blocks").EnumerateArray(),
            b => Assert.All(b.GetProperty("tokens").EnumerateObject(), t => Assert.Contains("card-bg", t.Name, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_snippet_is_dated_by_the_classes_its_prose_names()
    {
        // Spotlight/SpotlightLock applies .btn and .btn-group, and names
        // .spotlight-lock in prose because its API is what puts the class on the
        // page. Reading the class attributes alone dated the snippet to the release
        // the buttons came from — understated, which is the direction that gets an
        // agent to copy something its app does not have.
        var example = (await Tool("get_example",
                new { ids = new[] { "Spotlight/SpotlightLock" } }))
            .GetProperty("examples").EnumerateArray().Single();

        var classes = example.GetProperty("classes").EnumerateArray()
            .Select(c => c.GetString()).ToList();
        Assert.Contains("spotlight-lock", classes);

        var declared = (await Tool("describe_class", new { names = new[] { ".spotlight-lock" } }))
            .GetProperty("classes").EnumerateArray().Single().GetProperty("since").GetString()!;
        var since = example.GetProperty("since").GetString()!;

        Assert.True(since == "unreleased" || VersionEnvelope.Compare(since, declared) >= 0,
            $"The snippet reports {since}, older than .spotlight-lock's {declared}.");
    }

    [Fact]
    public void The_commit_falls_back_to_the_environment()
    {
        // Nothing passes SOURCE_COMMIT as a build argument on the host that runs
        // this, so without the fallback meta.commit is permanently "unknown".
        Assert.Equal("baked",
            VersionEnvelope.ResolveCommit("1.0.0+baked", _ => "from-environment"));
        Assert.Equal("from-build-arg",
            VersionEnvelope.ResolveCommit("1.0.0", n => n == "SOURCE_COMMIT" ? "from-build-arg" : null));
        Assert.Equal("from-railway",
            VersionEnvelope.ResolveCommit(null, n => n == "RAILWAY_GIT_COMMIT_SHA" ? "from-railway" : null));
        Assert.Equal("unknown", VersionEnvelope.ResolveCommit("1.0.0+", _ => null));

        // A Railway variable set to ${{RAILWAY_GIT_COMMIT_SHA}} renders empty when the
        // platform has no git variable to resolve, and an empty commit reads as a
        // field nobody populated rather than one that could not be.
        Assert.Equal("unknown", VersionEnvelope.ResolveCommit("1.0.0", _ => ""));
        Assert.Equal("from-railway",
            VersionEnvelope.ResolveCommit("1.0.0", n => n == "SOURCE_COMMIT" ? "" : "from-railway"));
    }

    // ── plumbing ────────────────────────────────────────────────────────────

    private static string Normalise(string s) => s.Replace("\r\n", "\n", StringComparison.Ordinal);

    // ── Arguments, checked against each tool's own schema (ArgumentGuard) ──────────────
    // A consuming app's agent called get_example with "ids": "Stat/Tones" and got only
    // "An error occurred invoking 'get_example'", and reported the tool broken. Every test
    // below walks every tool the server lists, so a tool added later is held to the same.

    private static readonly string[] Opaque = ["An error occurred invoking"];

    [Fact]
    public async Task Every_tool_the_server_lists_is_called_once_and_answers()
    {
        var listed = (await Rpc("tools/list")).GetProperty("tools").EnumerateArray()
            .Select(t => t.GetProperty("name").GetString()!).OrderBy(n => n, StringComparer.Ordinal).ToList();

        Assert.Equal(listed, EveryTool.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal));
        foreach (var (name, arguments) in EveryTool)
        {
            var result = await Rpc("tools/call", new { name, arguments });
            Assert.False(result.TryGetProperty("isError", out var e) && e.GetBoolean(),
                $"{name} failed on its known-good call: {result.GetProperty("content")[0].GetProperty("text").GetString()}");
        }
    }

    [Fact]
    public async Task Every_list_argument_also_takes_a_single_value()
    {
        foreach (var tool in (await Rpc("tools/list")).GetProperty("tools").EnumerateArray())
        {
            var name = tool.GetProperty("name").GetString()!;
            var good = JsonSerializer.SerializeToElement(EveryTool.Single(t => t.Name == name).Arguments);
            foreach (var property in tool.GetProperty("inputSchema").GetProperty("properties").EnumerateObject())
            {
                if (!property.Value.TryGetProperty("type", out var type) || type.ToString() != "array") continue;
                Assert.True(good.TryGetProperty(property.Name, out var list) && list.GetArrayLength() > 0,
                    $"EveryTool's call to {name} gives no {property.Name}, so the single-value form is untested.");

                var arguments = good.EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
                arguments[property.Name] = list[0];
                var result = await Rpc("tools/call", new { name, arguments });

                Assert.False(result.TryGetProperty("isError", out var e) && e.GetBoolean(),
                    $"{name} refused a single {property.Name}: {result.GetProperty("content")[0].GetProperty("text").GetString()}");
            }
        }
    }

    [Fact]
    public async Task A_wrong_argument_is_answered_in_words_that_name_it()
    {
        foreach (var tool in (await Rpc("tools/list")).GetProperty("tools").EnumerateArray())
        {
            var name = tool.GetProperty("name").GetString()!;
            var good = JsonSerializer.SerializeToElement(EveryTool.Single(t => t.Name == name).Arguments);

            var unknown = good.EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
            unknown["no_such_argument"] = "x";
            var said = await Failure(name, unknown);
            Assert.Contains("no_such_argument", said, StringComparison.Ordinal);
            Assert.DoesNotContain(Opaque[0], said, StringComparison.Ordinal);

            foreach (var property in tool.GetProperty("inputSchema").GetProperty("properties").EnumerateObject())
            {
                var wrong = good.EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
                wrong[property.Name] = new { not = "a value any tool takes" };
                said = await Failure(name, wrong);
                Assert.Contains(property.Name, said, StringComparison.Ordinal);
                Assert.DoesNotContain(Opaque[0], said, StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [InlineData("data-copy", "Script/CopyValue")]
    [InlineData("copy a value", "Script/CopyValue")]
    [InlineData("data-copied-show", "Script/CopyWithoutHandler")]
    public async Task A_behaviour_is_findable_by_its_attribute_and_its_task(string query, string expected)
    {
        // An app asked for "copy a value", "data-copy" and "clipboard" and found nothing
        // relevant, while the script supported all of it. Examples now carry the data-*
        // attributes they use beside their classes. Every copy button announces its outcome now,
        // so ten examples tie on `data-copy` and the canonical one is among them.
        var refs = (await Tool("search", new { query, kind = "example" }))
            .GetProperty("hits").EnumerateArray()
            .Select(h => h.GetProperty("ref").GetString()).Take(10).ToList();

        Assert.Contains(expected, refs);
    }

    [Fact]
    public async Task Every_class_the_stylesheet_declares_can_be_described()
    {
        // Read independently of the index: every class name in a selector of the served
        // sheet, at any depth. A class declared only inside @media — .table--stack — used
        // to come back notFound, which reads to an agent as "the library has no such class".
        var css = Regex.Replace(File.ReadAllText(Path.Combine(Assets.RepoRoot,
            "src", "Sedna.UI", "wwwroot", "css", "Sedna.UI.css")), @"/\*.*?\*/", " ", RegexOptions.Singleline);
        var names = Regex.Matches(css, @"(?:^|[},;])\s*(?<selector>[^{};@]+)\{")
            .SelectMany(m => Regex.Matches(m.Groups["selector"].Value, @"\.(-?[a-zA-Z][a-zA-Z0-9-]*)").Select(c => c.Groups[1].Value))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        Assert.Contains("table--stack", names);

        var missing = new List<string>();
        foreach (var batch in names.Chunk(10))
        {
            var found = await Tool("describe_class", new { names = batch });
            missing.AddRange(found.GetProperty("notFound").EnumerateArray().Select(n => n.GetString()!));
        }
        Assert.True(missing.Count == 0, "describe_class does not find: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task Every_resource_the_server_lists_can_be_read()
    {
        var resources = (await Rpc("resources/list")).GetProperty("resources").EnumerateArray().ToList();
        Assert.NotEmpty(resources);
        foreach (var resource in resources)
        {
            var uri = resource.GetProperty("uri").GetString()!;
            var contents = (await Rpc("resources/read", new { uri })).GetProperty("contents");
            Assert.True(contents.GetArrayLength() > 0, $"{uri} read back nothing.");
            Assert.False(string.IsNullOrWhiteSpace(contents[0].GetProperty("text").GetString()), $"{uri} is empty.");
        }
    }

    [Fact]
    public async Task An_old_class_name_is_answered_with_what_replaced_it()
    {
        var result = await Tool("describe_class", new { names = new[] { ".btn-primary", "badge-go" } });

        var renamed = result.GetProperty("renamed").EnumerateArray()
            .ToDictionary(r => r.GetProperty("name").GetString()!, r => r.GetProperty("use").EnumerateArray().Select(u => u.GetString()).ToArray());
        Assert.Equal(new[] { ".btn--brand", ".btn--solid" }, renamed[".btn-primary"]);
        Assert.Equal(new[] { ".badge--go" }, renamed[".badge-go"]);
        Assert.Contains("Sedna.UI 0.28.0 renamed the class", result.GetProperty("notes")[0].GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tab--active", null)]
    [InlineData(".btn-primary", ".btn--brand")]
    [InlineData("--shadow-flyout", null)]
    [InlineData("ISednaUi.RevealAsync", "ISednaUi.ScrollToAsync")]
    [InlineData("sednaUi.reveal", "sednaUi.scrollTo")]
    public async Task A_search_for_an_old_name_is_answered_with_what_replaced_it(string query, string? use)
    {
        var result = await Tool("search", new { query });

        var renamed = Assert.Single(result.GetProperty("renamed").EnumerateArray());
        Assert.Contains(query.TrimStart('.'), renamed.GetProperty("name").GetString(), StringComparison.Ordinal);
        if (use is not null) Assert.Contains(use, renamed.GetProperty("use").EnumerateArray().Select(u => u.GetString()));
        Assert.Contains(query.TrimStart('.'), result.GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tab")]
    [InlineData("reveal")]
    [InlineData("card")]
    [InlineData("confirm a destructive action")]
    [InlineData("btn--brand")]
    public async Task A_search_for_a_word_is_not_taken_for_an_old_name(string query)
    {
        var result = await Tool("search", new { query });

        Assert.False(result.TryGetProperty("renamed", out var renamed) && renamed.ValueKind != JsonValueKind.Null, renamed.ToString());
    }

    [Fact]
    public async Task A_class_whose_meaning_changed_says_so_to_an_older_version()
    {
        var older = await Tool("describe_class", new { names = new[] { "kv" }, installedVersion = "0.40.0" });
        Assert.Contains(".kv--mono", older.GetProperty("classes")[0].GetProperty("changed").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("btn", "/button")]
    [InlineData("btn--sm", "/button")]
    [InlineData("btn--solid", "/button")]
    [InlineData("btn-group", "/button-group")]
    [InlineData("card-head", "/card")]
    [InlineData("kv", "/card")]
    [InlineData("spinner", "/progress")]
    [InlineData("badge--outline", "/badge")]
    [InlineData("empty-state-title", "/empty-state")]
    [InlineData("nav-link", "/nav")]
    [InlineData("page-head", "/structure")]
    [InlineData("sedna-grid", "/grid")]
    [InlineData("sedna-gap-12", "/utility-spacing")]
    public async Task A_class_is_filed_under_the_page_that_is_about_it(string name, string page)
    {
        var result = await Tool("describe_class", new { names = new[] { name } });

        Assert.Equal(page, result.GetProperty("classes")[0].GetProperty("page").GetString());
    }

    [Fact]
    public async Task An_unknown_example_is_answered_with_near_ones()
    {
        var result = await Tool("get_example", new { ids = new[] { "upload-a-file-with-its-progress" } });

        Assert.NotEmpty(result.GetProperty("notFound")[0].GetProperty("nearest").EnumerateArray());
    }

    [Fact]
    public async Task The_upgrade_guide_lists_every_rename_of_every_map_in_the_repository()
    {
        var first = await Tool("get_integration_guide", new { section = "upgrade" });
        var markdown = first.GetProperty("markdown").GetString()!;
        // What does not fit into the first answer is asked for by its heading.
        if (first.TryGetProperty("headings", out var headings))
            foreach (var heading in headings.EnumerateArray().Select(h => h.GetString()!))
                markdown += "\n" + (await Tool("get_integration_guide", new { section = "upgrade", heading })).GetProperty("markdown").GetString();

        var maps = Directory.GetFiles(Path.Combine(Assets.RepoRoot, "docs", "renames"), "*.json");
        Assert.NotEmpty(maps);
        foreach (var file in maps)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Assert.Contains($"→ {doc.RootElement.GetProperty("release").GetString()}\n", markdown, StringComparison.Ordinal);
            foreach (var r in doc.RootElement.GetProperty("changes").EnumerateArray())
            {
                var old = r.GetProperty("old").GetString()!.Split('=');
                Assert.Matches($@"(?:\| |, )`[.#]?{System.Text.RegularExpressions.Regex.Escape(old[0])}[=`]", markdown);
            }
        }
    }

    [Theory]
    [InlineData("editor", "editor.md")]
    [InlineData("graph", "graph.md")]
    [InlineData("charts", "charts.md")]
    public async Task A_surface_s_reference_is_its_own_guide_section(string section, string file)
    {
        var first = await Tool("get_integration_guide", new { section });
        var text = first.GetProperty("markdown").GetString()!;
        if (first.TryGetProperty("headings", out var headings))
            foreach (var heading in headings.EnumerateArray().Select(h => h.GetString()!))
                text += "\n" + (await Tool("get_integration_guide", new { section, heading })).GetProperty("markdown").GetString();

        // Nothing of the document is out of reach, whatever part an answer has room for.
        foreach (var line in File.ReadLines(Path.Combine(Assets.RepoRoot, "docs", file)).Where(l => l.Length > 0))
            Assert.Contains(line, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_doc_in_the_repository_is_served_by_the_docs_resource()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Assets.RepoRoot, "docs"), "*.md"))
        {
            var uri = "sednaui://docs/" + Path.GetFileNameWithoutExtension(file);
            var contents = (await Rpc("resources/read", new { uri })).GetProperty("contents");
            Assert.False(string.IsNullOrEmpty(contents[0].GetProperty("text").GetString()), $"{uri} is empty.");
        }
    }

    private async Task<JsonElement> Initialize() => await Rpc("initialize", new
    {
        protocolVersion = "2025-06-18",
        capabilities = new { },
        clientInfo = new { name = "tests", version = "1" },
    });

    private async Task<JsonElement> Tool(string name, object arguments)
    {
        var result = await Rpc("tools/call", new { name, arguments });

        // The SDK answers with the payload as JSON text; structuredContent is not
        // guaranteed for an anonymous return type.
        var text = result.GetProperty("content")[0].GetProperty("text").GetString()!;
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    /// <summary>A rejected call's message, which the SDK propagates from McpException.</summary>
    private async Task<string> Failure(string name, object arguments)
    {
        var result = await Rpc("tools/call", new { name, arguments });

        Assert.True(result.GetProperty("isError").GetBoolean(), $"{name} was expected to fail.");
        return result.GetProperty("content")[0].GetProperty("text").GetString()!;
    }

    private async Task<JsonElement> Rpc(string method, object? parameters = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new
            {
                jsonrpc = "2.0",
                id = 1,
                method,
                @params = parameters ?? new { },
            }),
        };
        // Streamable HTTP may answer as either, and the server picks.
        request.Headers.Add("Accept", "application/json, text/event-stream");

        var response = await app.Client.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode,
            $"{method} returned {(int)response.StatusCode}.");

        var body = await response.Content.ReadAsStringAsync();
        foreach (var line in body.Split('\n'))
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
                return JsonDocument.Parse(line[6..]).RootElement.GetProperty("result").Clone();
        }

        return JsonDocument.Parse(body).RootElement.GetProperty("result").Clone();
    }
}
