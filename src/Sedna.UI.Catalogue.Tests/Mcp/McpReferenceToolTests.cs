using System.Text.Json;
using Sedna.UI.Catalogue.Mcp;
using Sedna.UI.Catalogue.Mcp.Markup;
using Sedna.UI.Catalogue.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// <c>check_markup</c>, <c>get_changes</c> and <c>describe_api</c>, driven over the endpoint
/// the way an agent drives them.
/// </summary>
[Trait(Scope.Name, Scope.Site)]
[Collection(CatalogueAppCollection.Name)]
public class McpReferenceToolTests(CatalogueAppFixture app)
{
    private McpClient Mcp => new(app.Client);

    private static IEnumerable<string> Names(JsonElement list) =>
        list.EnumerateArray().Select(e => e.GetProperty("name").GetString()!);

    // ── check_markup ────────────────────────────────────────────────────────

    [Fact]
    public async Task Markup_longer_than_a_page_is_refused_with_its_size_and_the_limit()
    {
        var said = await Mcp.Failure("check_markup", new { markup = new string('x', McpLimits.Markup + 1) });

        Assert.Contains("the limit is", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_typo_is_unknown_and_names_the_class_it_meant()
    {
        var result = await Mcp.Tool("check_markup", new { markup = """<button class="btn btn--brnad" type="button">Save</button>""" });

        var unknown = result.GetProperty("unknown")[0];
        Assert.Equal(".btn--brnad", unknown.GetProperty("name").GetString());
        Assert.Contains(".btn--brand", unknown.GetProperty("nearest").EnumerateArray().Select(n => n.GetString()));
        Assert.False(result.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task A_renamed_class_names_every_class_that_replaced_it()
    {
        var result = await Mcp.Tool("check_markup", new { markup = """<button class="btn btn-go">Send</button>""" });

        var renamed = result.GetProperty("renamed")[0];
        Assert.Equal(".btn-go", renamed.GetProperty("name").GetString());
        Assert.Equal([".btn--go", ".btn--solid"], renamed.GetProperty("use").EnumerateArray().Select(n => n.GetString()!).ToArray());
        Assert.False(result.TryGetProperty("unknown", out _));
    }

    [Fact]
    public async Task A_class_the_installed_version_still_has_is_right_and_flagged_for_the_upgrade()
    {
        var result = await Mcp.Tool("check_markup", new
        {
            markup = """<button class="btn btn-go">Send</button>""",
            installedVersion = "0.27.0",
        });

        Assert.False(result.TryGetProperty("renamed", out _));
        Assert.False(result.TryGetProperty("unknown", out _));
        var later = result.GetProperty("changesOnUpgrade")[0];
        Assert.Equal(".btn-go", later.GetProperty("name").GetString());
        Assert.Equal("0.28.0", later.GetProperty("since").GetString());
        Assert.True(result.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task A_class_newer_than_the_installed_version_is_reported_with_its_release()
    {
        var result = await Mcp.Tool("check_markup", new
        {
            markup = """<div class="kv"><span class="k">Owner</span><span class="v">Alex Fischer</span><span class="kv-action"><a href="#">Change</a></span></div>""",
            installedVersion = "0.27.0",
        });

        var names = Names(result.GetProperty("notInInstalledVersion")).ToList();
        Assert.Contains(".kv-action", names);
        Assert.DoesNotContain(".kv", names);
        Assert.False(string.IsNullOrEmpty(result.GetProperty("meta").GetProperty("warning").GetString()));
    }

    [Fact]
    public async Task Clean_markup_is_ok_and_razor_built_classes_are_left_unchecked()
    {
        var result = await Mcp.Tool("check_markup", new
        {
            markup = """<span class="badge badge--go @Extra"><i class="ri-check-line"></i> Done</span>""",
        });

        Assert.True(result.GetProperty("ok").GetBoolean(), result.ToString());
        Assert.Contains("@Extra", result.GetProperty("dynamicClasses").EnumerateArray().Select(n => n.GetProperty("expression").GetString()));
    }

    [Theory]
    [InlineData("Btn")]
    [InlineData("BTN")]
    public async Task A_class_is_known_only_as_the_stylesheet_spells_it(string written)
    {
        var result = await Mcp.Tool("check_markup", new { markup = $"<button class=\"{written}\">Save</button>" });

        Assert.False(result.GetProperty("ok").GetBoolean());
        var unknown = result.GetProperty("unknown")[0];
        Assert.Equal("." + written, unknown.GetProperty("name").GetString());
        Assert.Contains(".btn", unknown.GetProperty("nearest").EnumerateArray().Select(n => n.GetString()));
    }

    [Theory]
    [InlineData("""<a class="btn @(active ? "is-on" : "is-off") btn--sm">""", "btn|@(active ? \"is-on\" : \"is-off\")|is-on|is-off|btn--sm")]
    [InlineData("""<a class="@Css("a )", x) card">""", "@Css(\"a )\", x)|a|)|card")]
    [InlineData("""<a class="btn btn--@(Tone["x y"])">""", "btn|btn--@(Tone[\"x y\"])")]
    [InlineData("""<a class="@(open" data-x="1">""", "@(open")]
    [InlineData("""<a data-class="foo" class = 'card'>""", "card")]
    [InlineData("""<Card Class="card" BodyClass="x" />""", "card")]
    [InlineData("""<a class="btn""", "btn")]
    public void The_tokens_of_a_class_attribute_are_read_with_a_razor_expression_as_one(string markup, string tokens) =>
        Assert.Equal(tokens, string.Join('|', MarkupReader.Read(markup).Elements.SelectMany(e => e.Words).Select(w => w.Text)));

    [Fact]
    public async Task The_classes_a_razor_expression_writes_are_checked_and_it_is_listed_whole()
    {
        var result = await Mcp.Tool("check_markup", new { markup = """<a class="btn @(active ? "btn--sm" : "btn--smal")" data-class="foo">x</a>""" });

        Assert.Equal([".btn--smal"], Names(result.GetProperty("unknown")).ToArray());
        Assert.Equal("@(active ? \"btn--sm\" : \"btn--smal\")",
            Assert.Single(result.GetProperty("dynamicClasses").EnumerateArray()).GetProperty("expression").GetString());
    }

    [Fact]
    public void Every_member_reads_the_same_when_it_is_described_from_many_calls_at_once()
    {
        var reference = new ApiReference();
        List<string> All() => reference.Types.SelectMany(t => reference.Csharp(t.Name)).SelectMany(m => m.Signatures).ToList();
        var expected = All();

        var read = new List<string>[16];
        Parallel.For(0, read.Length, i => read[i] = All());

        Assert.All(read, r => Assert.Equal(expected, r));
    }

    [Fact]
    public async Task An_icon_the_font_does_not_have_is_reported()
    {
        var result = await Mcp.Tool("check_markup", new { markup = """<i class="ri-not-an-icon-line"></i><i class="ri-check-line"></i>""" });

        Assert.Equal(["ri-not-an-icon-line"], Names(result.GetProperty("unknownIcons")).ToArray());
    }

    [Fact]
    public async Task Markup_over_the_limit_is_rejected_with_the_limit()
    {
        var message = await Mcp.Failure("check_markup", new { markup = new string('x', 70 * 1024) });
        Assert.Contains("64 KB", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Old_names_of_every_kind_are_answered_with_what_to_write()
    {
        var result = await Mcp.Tool("check_markup", new
        {
            markup = """
                <div style="color: var(--scrollbar-hover)"></div>
                <svg class="state-art" aria-hidden="true"><use href="#no-access"></use></svg>
                """,
        });

        var renamed = result.GetProperty("renamed").EnumerateArray().ToDictionary(r => r.GetProperty("name").GetString()!);
        Assert.Equal("#sedna-state-no-access", renamed["#no-access"].GetProperty("use")[0].GetString());
        Assert.Contains("--scrollbar", renamed["--scrollbar-hover"].GetProperty("note").GetString(), StringComparison.Ordinal);
        Assert.False(result.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task An_old_class_completed_at_run_time_is_named_with_its_line()
    {
        var result = await Mcp.Tool("check_markup", new { markup = "<p>State</p>\n<span class=\"badge badge-@Tone\">Paid</span>" });

        var place = Assert.Single(result.GetProperty("toCheck").EnumerateArray());
        Assert.Equal(2, place.GetProperty("line").GetInt32());
        Assert.Contains("Check by hand", place.GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_state_drawing_that_does_not_exist_is_named_with_the_nearest_one()
    {
        var result = await Mcp.Tool("check_markup", new
        {
            markup = """
                <svg class="state-art" aria-hidden="true"><use href="#sedna-state-no-result"></use></svg>
                <svg class="state-art" aria-hidden="true"><use href="#sedna-state-offline"></use></svg>
                <svg hidden><symbol id="orders-empty"></symbol></svg>
                <svg class="state-art" aria-hidden="true"><use href="#orders-empty"></use></svg>
                """,
        });

        var unknown = Assert.Single(result.GetProperty("unknownStateArt").GetProperty("ids").EnumerateArray());
        Assert.Equal("#sedna-state-no-result", unknown.GetProperty("name").GetString());
        Assert.StartsWith("#sedna-state-no-", unknown.GetProperty("nearest").GetString(), StringComparison.Ordinal);
        Assert.False(result.GetProperty("ok").GetBoolean());
    }

    [Theory]
    [InlineData("background:red", true)]
    [InlineData("border: 1px solid White;", true)]
    [InlineData("color: #ff0000", true)]
    [InlineData("color: var(--go); background: none", false)]
    [InlineData("grid-area: red", false)]
    [InlineData("color: currentColor", false)]
    public async Task A_fixed_color_in_a_style_is_warned_about(string style, bool warned)
    {
        var result = await Mcp.Tool("check_markup", new { markup = $"<p style=\"{style}\">Text</p>" });

        Assert.Equal(warned, result.GetRawText().Contains("stays the same in the dark theme", StringComparison.Ordinal));
    }

    // ── get_changes ─────────────────────────────────────────────────────────

    [Fact]
    public async Task A_release_that_renamed_classes_lists_them_as_renamed_and_not_as_removed()
    {
        var result = await Mcp.Tool("get_changes", new { from = "0.27.0", to = "0.28.0" });

        Assert.Contains(".btn-go", Names(result.GetProperty("renamed")));
        Assert.DoesNotContain(".btn-go", Names(result.GetProperty("removed")));
        Assert.Equal(["0.28.0"], result.GetProperty("releases").EnumerateArray().Select(r => r.GetProperty("version").GetString()!).ToArray());
        Assert.EndsWith("/tag/v0.28.0", result.GetProperty("releases")[0].GetProperty("notes").GetString(), StringComparison.Ordinal);
        Assert.True(result.GetProperty("releases")[0].GetProperty("breaking").GetBoolean());
    }

    [Fact]
    public async Task A_range_reports_what_it_added_and_nothing_from_before_it()
    {
        var result = await Mcp.Tool("get_changes", new { from = "0.27.0", to = "0.28.0", kind = "classes" });

        var added = result.GetProperty("added").GetProperty("classes").GetProperty("names").GetProperty("0.28.0")
            .EnumerateArray().Select(n => n.GetString()!).ToList();
        Assert.Contains(".btn--go", added);
        Assert.DoesNotContain(".btn", added);
        Assert.False(result.GetProperty("added").TryGetProperty("tokens", out _));
    }

    [Fact]
    public async Task Main_includes_what_no_release_has_shipped_yet()
    {
        var latest = (await Mcp.Tool("get_page", new { })).GetProperty("meta").GetProperty("latestRelease").GetString()!;
        var result = await Mcp.Tool("get_changes", new { from = latest, to = "main", kind = "classes" });

        foreach (var release in result.GetProperty("added").GetProperty("classes").GetProperty("names").EnumerateObject())
            Assert.Equal("unreleased", release.Name);
    }

    /// <remarks>
    /// The latest release is given, not read from the repository's tags: the answer changes
    /// the moment a release is tagged, and both sides of it have to hold on every commit.
    /// </remarks>
    [Fact]
    public void A_rename_map_is_mains_until_its_release_is_tagged_and_the_releases_after()
    {
        Assert.Contains("#no-access", RenamedIds(latest: "0.40.1", from: "0.40.1", to: "main"));
        Assert.Empty(RenamedIds(latest: "0.40.1", from: "0.40.0", to: "0.40.1"));

        Assert.Contains("#no-access", RenamedIds(latest: "0.41.0", from: "0.40.1", to: "0.41.0"));
        Assert.Empty(RenamedIds(latest: "0.41.0", from: "0.41.0", to: "main"));
    }

    /// <summary>The ids <c>get_changes</c> calls renamed on a site whose latest release is <paramref name="latest"/>.</summary>
    private static string[] RenamedIds(string latest, string from, string to)
    {
        var history = new HistoryMaps(latest, [], [], [], [], []);
        var versions = new VersionEnvelope(history, new ReleasedHistory(), "test");
        var tools = new ReferenceTools(index: null!, versions, api: null!); // get_changes reads neither

        var result = JsonSerializer.SerializeToElement(tools.GetChanges(from, to, "ids"), JsonSerializerOptions.Web);
        return [.. Names(result.GetProperty("renamed"))];
    }

    [Fact]
    public async Task The_releases_in_a_range_are_the_tags_of_the_repository()
    {
        var tags = Git("for-each-ref", "--format=%(refname:short)", "refs/tags/v[0-9]*")
            .Select(t => t[1..]).Where(t => VersionEnvelope.Compare(t, "0.30.0") > 0)
            .Order(Comparer<string>.Create(VersionEnvelope.Compare)).ToArray();
        if (tags.Length == 0) return; // a checkout without its tags

        var result = await Mcp.Tool("get_changes", new { from = "0.30.0" });

        Assert.Equal(tags, result.GetProperty("releases").EnumerateArray().Select(r => r.GetProperty("version").GetString()!).ToArray());
    }

    private static string[] Git(params string[] arguments)
    {
        using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", ["-C", Assets.RepoRoot, .. arguments])
        {
            RedirectStandardOutput = true,
        })!;
        var said = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        return said.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public async Task A_removed_name_comes_with_what_to_use_instead()
    {
        var result = await Mcp.Tool("get_changes", new { from = "0.37.0", to = "0.38.0" });

        var token = result.GetProperty("removed").EnumerateArray().Single(r => r.GetProperty("name").GetString() == "--scrollbar-hover");
        Assert.Contains("--scrollbar", token.GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Additions_are_a_count_until_a_kind_is_named()
    {
        var added = (await Mcp.Tool("get_changes", new { from = "0.27.0", to = "0.28.0" })).GetProperty("added").GetProperty("classes");

        Assert.True(added.GetProperty("count").GetInt32() > 0);
        Assert.False(added.TryGetProperty("names", out var names) && names.ValueKind != JsonValueKind.Null);
    }

    [Theory]
    [InlineData("btn--go orders-row")]
    [InlineData(".orders-row .btn--go { margin: 0 } /* 1.5rem */")]
    public async Task The_names_an_app_already_uses_are_the_only_collisions_said(string usedNames)
    {
        var result = await Mcp.Tool("get_changes", new { from = "0.27.0", to = "0.28.0", usedNames });

        Assert.Equal([".btn--go"], Names(result.GetProperty("collisions")).ToArray());
    }

    [Theory]
    [InlineData("0.30.0", "0.28.0", "newer than")]
    [InlineData("0.27.0", "0.28.0", "Unknown kind", "styles")]
    [InlineData("not-a-version", null, "not a version")]
    [InlineData("0.27.0", "99.0.0", "is no release")]
    public async Task A_bad_range_is_rejected_with_the_reason(string from, string? to, string reason, string? kind = null)
    {
        var message = await Mcp.Failure("get_changes", new { from, to, kind });
        Assert.Contains(reason, message, StringComparison.Ordinal);
    }

    // ── describe_api ────────────────────────────────────────────────────────

    [Fact]
    public async Task A_csharp_member_comes_with_its_signature_documentation_and_release()
    {
        var result = await Mcp.Tool("describe_api", new { names = new[] { "ISednaUi.ShowModalAsync" } });

        var member = result.GetProperty("csharp")[0];
        Assert.Equal("method", member.GetProperty("kind").GetString());
        Assert.Contains(member.GetProperty("signatures").EnumerateArray(), s => s.GetString()!.Contains("ShowModalAsync(", StringComparison.Ordinal));
        Assert.False(string.IsNullOrEmpty(member.GetProperty("summary").GetString()), "The XML documentation was not found.");
        Assert.NotEqual("unreleased", member.GetProperty("since").GetString());
        Assert.NotEmpty(member.GetProperty("usedByExamples").EnumerateArray());
    }

    [Fact]
    public async Task A_type_lists_its_members()
    {
        var result = await Mcp.Tool("describe_api", new { names = new[] { "ISednaOverlays" } });

        var type = result.GetProperty("csharp")[0];
        Assert.Equal("interface", type.GetProperty("kind").GetString());
        Assert.Contains(type.GetProperty("signatures").EnumerateArray(), s => s.GetString()!.Contains("ShowAsync", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("sednaUi.toast")]
    [InlineData("toast.show")]
    public async Task A_script_member_comes_with_its_row_of_the_documented_table(string name)
    {
        var result = await Mcp.Tool("describe_api", new { names = new[] { name } });

        var row = result.GetProperty("script")[0];
        Assert.Contains("toast-stack", row.GetProperty("purpose").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SednaRamp.FromAnchor", "SednaRamp.FromMain")]
    [InlineData("SednaUiSettings.Compact", "Density")]
    [InlineData("sednaUi.graph.release", "sednaUi.surfaces.release")]
    public async Task A_member_a_release_removed_is_answered_with_what_to_use(string name, string use)
    {
        var result = await Mcp.Tool("describe_api", new { names = new[] { name } });

        Assert.Contains(use, result.GetProperty("notFound")[0].GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_name_is_answered_with_the_nearest_ones()
    {
        var result = await Mcp.Tool("describe_api", new { names = new[] { "ISednaUi.ShowModalAsnc" } });

        var missing = result.GetProperty("notFound")[0];
        Assert.Contains("ISednaUi.ShowModalAsync", missing.GetProperty("nearest").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task A_member_named_under_the_wrong_type_is_answered_with_the_right_one()
    {
        var result = await Mcp.Tool("describe_api", new { names = new[] { "SednaOverlayService.ShowModalAsync" } });

        Assert.Contains("ISednaUi.ShowModalAsync",
            result.GetProperty("notFound")[0].GetProperty("nearest").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task A_member_that_stays_and_changed_says_so_to_an_older_version()
    {
        var older = await Mcp.Tool("describe_api", new { names = new[] { "ISednaGraphs.SelectAsync" }, installedVersion = "0.40.0" });
        Assert.Contains("CancellationToken", older.GetProperty("csharp")[0].GetProperty("changed").GetString(), StringComparison.Ordinal);

        var none = await Mcp.Tool("describe_api", new { names = new[] { "ISednaGraphs.SelectAsync" } });
        Assert.False(none.GetProperty("csharp")[0].TryGetProperty("changed", out var changed) && changed.ValueKind != JsonValueKind.Null);
    }
}
