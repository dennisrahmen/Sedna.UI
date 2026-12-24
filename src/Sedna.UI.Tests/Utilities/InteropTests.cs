using Bunit;
using Microsoft.AspNetCore.Components;
using Sedna.UI.Tests.TestSupport;
using Microsoft.JSInterop;

namespace Sedna.UI.Tests.Utilities;

/// <summary>
/// The typed wrappers over the browser API. These assert the <b>call shape</b> —
/// the JavaScript identifier and the arguments — because that is the contract
/// between this package's C# and this package's script, and the two are versioned
/// together.
/// </summary>
/// <remarks>
/// The browser end is proved separately: <c>Script/</c> drives the real functions
/// in a real browser, and the catalogue's own toggles exercise the settings path
/// end to end. A fake alone would happily agree with a wrapper that calls a
/// function nobody ships.
/// </remarks>
public class InteropTests : BunitContext
{
    private ISednaUi Wrapper(SednaUiOptions? options = null) =>
        new SednaUi(JSInterop.JSRuntime, options ?? new SednaUiOptions());

    private JSRuntimeInvocation Only(string identifier)
    {
        var calls = JSInterop.Invocations[identifier];
        return Assert.Single(calls);
    }

    [Fact]
    public async Task Toast_passes_the_message_and_the_options_the_script_reads()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        JSInterop.Setup<int>("sednaUi.toast.show", _ => true).SetResult(7);

        var toast = await Wrapper().ToastAsync("Restarted orders-console-01", ToastKind.Go, title: "Done",
            timeoutMs: 0, dismissible: false);

        Assert.Equal(7, toast.Id);
        var call = Only("sednaUi.toast.show");
        Assert.Equal("Restarted orders-console-01", call.Arguments[0]);

        var options = (IDictionary<string, object?>)call.Arguments[1]!;
        // The script's own vocabulary, which is also the CSS modifier suffix.
        Assert.Equal("go", options["kind"]);
        Assert.Equal("Done", options["title"]);
        // 0 means "stays until dismissed", so it has to survive as 0 rather than
        // being treated as "not set" and defaulted back to 4000.
        Assert.Equal(0, options["timeout"]);
        Assert.Equal(false, options["dismissible"]);
        // Unset, so the script uses the configured label rather than an empty one.
        Assert.False(options.ContainsKey("dismissLabel"));
    }

    [Fact]
    public async Task A_template_toast_is_presented_awaited_and_replaced_by_its_id()
    {
        JSInterop.Setup<int>("sednaUi.toast.present", _ => true).SetResult(9);
        JSInterop.Setup<string?>("sednaUi.toast.result", _ => true).SetResult("open");

        var data = new Dictionary<string, string?> { ["title"] = "Assigned to you", ["href"] = "/orders/4182" };
        var toast = await Wrapper().PresentToastAsync("assigned-toast", data, timeoutMs: 0);

        Assert.NotNull(toast);
        Assert.Equal(9, toast.Id);
        Assert.Equal("open", await toast.ResultAsync());
        Assert.True(await toast.ReplaceFromTemplateAsync("more-toast", new Dictionary<string, string?> { ["count"] = "+3 more" }, 0));

        var presents = JSInterop.Invocations["sednaUi.toast.present"];
        Assert.Equal(2, presents.Count);
        Assert.Equal("assigned-toast", presents[0].Arguments[0]);
        Assert.Same(data, presents[0].Arguments[1]);
        var first = (IDictionary<string, object?>)presents[0].Arguments[2]!;
        Assert.Equal(0, first["timeout"]);
        Assert.False(first.ContainsKey("replace"));
        var second = (IDictionary<string, object?>)presents[1].Arguments[2]!;
        Assert.Equal(9, second["replace"]);
        Assert.Equal([9], Only("sednaUi.toast.result").Arguments);
    }

    [Fact]
    public async Task Reveal_passes_the_element_or_the_id_and_whether_the_page_scrolls()
    {
        JSInterop.Setup<bool>("sednaUi.scrollTo", _ => true).SetResult(true);
        var passage = new ElementReference("passage-1");

        Assert.True(await Wrapper().ScrollToAsync(passage));
        Assert.True(await Wrapper().ScrollToAsync("policy-refund", scrollPage: true));

        var calls = JSInterop.Invocations["sednaUi.scrollTo"];
        Assert.Equal(new object?[] { passage, false }, calls[0].Arguments);
        Assert.Equal(new object?[] { "policy-refund", true }, calls[1].Arguments);
    }

    [Fact]
    public async Task A_template_that_is_not_there_answers_null_rather_than_throwing()
    {
        JSInterop.Setup<int>("sednaUi.toast.present", _ => true).SetResult(0);
        Assert.Null(await Wrapper().PresentToastAsync("no-such-template"));
    }

    [Fact]
    public async Task A_menu_opens_at_a_point_by_its_id_and_the_id_of_what_it_is_about()
    {
        JSInterop.Setup<bool>("sednaUi.menu.openAt", _ => true).SetResult(true);

        Assert.True(await Wrapper().OpenMenuAtAsync("tile-menu", 412.5, 230, "tile-orders-console-01"));

        var call = Only("sednaUi.menu.openAt");
        Assert.Equal(["tile-menu", 412.5, 230.0, "tile-orders-console-01"], call.Arguments);
    }

    [Fact]
    public async Task Moving_an_item_and_resizing_by_steps_call_the_script_members_a_drag_and_a_resize_share()
    {
        JSInterop.Setup<bool>("sednaUi.drag.move", _ => true).SetResult(true);
        JSInterop.Setup<bool>("sednaUi.resize.step", _ => true).SetResult(true);

        Assert.True(await Wrapper().MoveDragItemAsync("ORD-4209", "queue", 2));
        Assert.True(await Wrapper().ResizeByStepsAsync(default, -3));

        Assert.Equal(["ORD-4209", "queue", 2], Only("sednaUi.drag.move").Arguments);
        Assert.Equal(-3.0, Only("sednaUi.resize.step").Arguments[1]);
    }

    [Fact]
    public async Task A_toast_handle_dismisses_and_replaces_the_toast_it_names()
    {
        JSInterop.Setup<int>("sednaUi.toast.show", _ => true).SetResult(3);
        JSInterop.Setup<bool>("sednaUi.toast.dismiss", _ => true).SetResult(true);
        // The toast had gone, so the script showed a new one and reports its id.
        JSInterop.Setup<int>("sednaUi.toast.replace", _ => true).SetResult(4);

        var toast = await Wrapper().ToastAsync("Uploading…", timeoutMs: 0, dismissLabel: "Schließen");
        await toast.ReplaceAsync("Uploaded", ToastKind.Go);

        var replace = Only("sednaUi.toast.replace");
        Assert.Equal(3, replace.Arguments[0]);
        Assert.Equal("Uploaded", replace.Arguments[1]);
        // The label chosen for the toast survives replacing it.
        Assert.Equal("Schließen", ((IDictionary<string, object?>)replace.Arguments[2]!)["dismissLabel"]);
        Assert.Equal(4, toast.Id);

        Assert.True(await toast.DismissAsync());
        Assert.Equal(4, Only("sednaUi.toast.dismiss").Arguments[0]);
    }

    [Fact]
    public async Task Tips_are_switched_with_a_boolean()
    {
        JSInterop.SetupVoid("sednaUi.tips.setEnabled", _ => true).SetVoidResult();

        await Wrapper().SetTipsEnabledAsync(false);

        Assert.Equal(false, Only("sednaUi.tips.setEnabled").Arguments[0]);
    }

    [Theory]
    [InlineData(ToastKind.Info, "info")]
    [InlineData(ToastKind.Go, "go")]
    [InlineData(ToastKind.Warn, "warn")]
    [InlineData(ToastKind.Danger, "danger")]
    [InlineData(ToastKind.Brand, "brand")]
    [InlineData(ToastKind.Secret, "secret")]
    public async Task Every_toast_kind_maps_to_a_family_the_stylesheet_defines(
        ToastKind kind, string expected)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        await Wrapper().ToastAsync("x", kind);

        Assert.Equal(expected, ((IDictionary<string, object?>)Only("sednaUi.toast.show").Arguments[1]!)["kind"]);
        // .toast--go, .toast--warn, .toast--danger, .toast--info all exist.
        Assert.Contains($".toast--{expected}", Assets.Css, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InsertMarkdown_hands_the_textarea_and_the_text_to_the_editor()
    {
        JSInterop.SetupVoid("sednaUi.md.insert", _ => true).SetVoidResult();
        var textarea = new ElementReference("note");

        await Wrapper().InsertMarkdownAsync(textarea, "[ORD-4204](https://example.com/orders/ORD-4204)");

        var call = Only("sednaUi.md.insert");
        // The element itself, which the runtime turns into the DOM node; the text exactly
        // as given, with nothing wrapped or escaped on the way.
        Assert.Equal("note", Assert.IsType<ElementReference>(call.Arguments[0]).Id);
        Assert.Equal("[ORD-4204](https://example.com/orders/ORD-4204)", call.Arguments[1]);
    }

    [Fact]
    public async Task ShowModal_completes_with_the_return_value_the_script_resolves()
    {
        JSInterop.Setup<string?>("sednaUi.modal.show", _ => true).SetResult("delete");

        var answer = await Wrapper().ShowModalAsync("delete-queue");

        Assert.Equal("delete", answer);
        Assert.Equal("delete-queue", Only("sednaUi.modal.show").Arguments[0]);
    }

    [Fact]
    public async Task ShowModal_uses_the_overload_Blazor_does_not_time_out()
    {
        JSInterop.Setup<string?>("sednaUi.modal.show", _ => true).SetResult(null);

        await Wrapper().ShowModalAsync("delete-queue");

        // THE defect this guards. The token-less InvokeAsync wraps every call in Blazor
        // Server's one-minute default timeout, so a dialog a reader left open for a minute
        // threw TaskCanceledException into the app's handler. Only the CancellationToken
        // overload is exempt, and bUnit records which one was used.
        Assert.NotNull(Only("sednaUi.modal.show").CancellationToken);
    }

    [Fact]
    public async Task RequestNotify_uses_the_overload_Blazor_does_not_time_out()
    {
        JSInterop.Setup<bool>("sednaUi.requestNotify", _ => true).SetResult(true);

        Assert.True(await Wrapper().RequestNotifyAsync());

        // The browser's permission prompt waits on the reader, as a dialog does.
        Assert.NotNull(Only("sednaUi.requestNotify").CancellationToken);
    }

    [Fact]
    public async Task A_cancelled_ShowModal_closes_the_dialog_it_stopped_waiting_for()
    {
        var show = JSInterop.Setup<string?>("sednaUi.modal.show", _ => true);
        JSInterop.SetupVoid("sednaUi.modal.close", _ => true).SetVoidResult();
        using var cts = new CancellationTokenSource();

        var waiting = Wrapper().ShowModalAsync("delete-queue", cts.Token);
        await cts.CancelAsync();
        show.SetCanceled();     // what the real runtime does with a cancelled token

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        // A dialog left open with nobody awaiting its answer would be a trap.
        Assert.Equal("delete-queue", Only("sednaUi.modal.close").Arguments[0]);
    }

    [Fact]
    public async Task A_spotlight_step_sends_only_the_options_that_were_set()
    {
        JSInterop.SetupModule("sednaUi.spotlight.follow", _ => true).SetupVoid("stop").SetVoidResult();

        await using var step = await Wrapper().FollowSpotlightAsync("#hole", "[data-live]", new SpotlightOptions
        {
            Tip = "#tip",
            Placement = SpotlightPlacement.Auto,
            Lock = new SpotlightLock { Interactive = true },
        });

        var call = Only("sednaUi.spotlight.follow");
        Assert.Equal("#hole", call.Arguments[0]);
        Assert.Equal("[data-live]", call.Arguments[1]);

        // Unset options are left out rather than sent as null: the script tests several
        // with `typeof x === 'number'` and others with truthiness, and a null that reads
        // as "set" to one of them would move the bubble.
        var options = Assert.IsType<Dictionary<string, object>>(call.Arguments[2]);
        Assert.Equal(["lock", "placement", "tip"], options.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("auto", options["placement"]);
        Assert.Equal(true, ((Dictionary<string, object>)options["lock"])["interactive"]);
    }

    [Fact]
    public async Task Configure_sends_every_option_the_script_accepts()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var northwind = new SednaTheme("northwind", SednaColours.Sedna);

        await Wrapper(new SednaUiOptions
        {
            StoragePrefix = "app-a.",
            NotifyIcon = "/logo.png",
            LangCookie = true,
            Themes = [northwind],
            Default = "northwind",
            ToastDismissLabel = "Schließen",
            ToastPile = true,
            ToastLimit = 3,
        }).ConfigureAsync();

        var options = Only("sednaUi.configure").Arguments[0]!;
        Assert.Equal("app-a.", Read(options, "storagePrefix"));
        Assert.Equal("/logo.png", Read(options, "notifyIcon"));
        Assert.Equal(true, Read(options, "langCookie"));
        // The default theme travels too: the script stamps data-theme from it with nothing
        // stored, and SednaUiBrand.ToCss emits this theme — not "sedna" — at bare :root.
        Assert.Equal("northwind", Read(options, "themeDefault"));
        // The one word the library writes into the page itself.
        Assert.Equal("Schließen", Read(options, "toastDismissLabel"));
        // The stack's shape: a pile, and how many toasts show at once.
        Assert.Equal(true, Read(options, "toastPile"));
        Assert.Equal(3, Read(options, "toastLimit"));
    }

    [Fact]
    public async Task Settings_are_saved_through_the_scripts_own_path()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        await Wrapper().SaveSettingAsync("variant", "light");

        // Not setItem: settings.save also stamps <html> and writes the language
        // cookie, which a raw localStorage write would skip.
        var call = Only("sednaUi.settings.save");
        Assert.Equal("variant", call.Arguments[0]);
        Assert.Equal("light", call.Arguments[1]);
    }

    [Fact]
    public async Task Storage_helpers_do_not_apply_the_library_prefix()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        await Wrapper(new SednaUiOptions { StoragePrefix = "app-a." })
            .SetItemAsync("lastQueue", "42");

        // A plain bridge for the app's own keys, not a view onto library settings.
        Assert.Equal("lastQueue", Only("sednaUi.setItem").Arguments[0]);
    }

    [Fact]
    public async Task A_palette_command_travels_as_data_with_an_href()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        await Wrapper().RegisterCommandsAsync(
            [new PaletteCommand { Label = "Open the queue", Href = "/queue", Icon = "ri-inbox-line" }]);

        var commands = Assert.IsAssignableFrom<IReadOnlyList<PaletteCommand>>(
            Only("sednaUi.palette.register").Arguments[0]!);
        var command = Assert.Single(commands);

        // A function does not cross the boundary, so navigation is the one action a
        // serialisable command can carry.
        Assert.Equal("/queue", command.Href);
    }

    [Fact]
    public async Task A_search_item_travels_as_data_with_an_href()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        await Wrapper().RegisterSearchAsync(
            [new SearchItem { Title = "Badges", Href = "/badge", Code = "/badge", Meta = "Semantic pills." }]);

        var items = Assert.IsAssignableFrom<IReadOnlyList<SearchItem>>(
            Only("sednaUi.search.register").Arguments[0]!);
        var item = Assert.Single(items);

        // Same boundary as the palette: the index is data, and navigation is the
        // one action a serialisable result can carry.
        Assert.Equal("/badge", item.Href);
    }

    [Fact]
    public async Task The_time_zone_is_read_through_the_script_and_stored_nowhere()
    {
        JSInterop.Setup<string?>("sednaUi.timeZone").SetResult("Pacific/Auckland");

        var zone = await Wrapper().GetTimeZoneAsync();

        Assert.Equal("Pacific/Auckland", zone);
        // No arguments, and not a settings key: the zone is read from Intl on every
        // call, so there is no stored value to go stale when a reader travels — and
        // nothing for an app to have to invalidate.
        Assert.Empty(Only("sednaUi.timeZone").Arguments);
    }

    // The wrappers build anonymous objects, which is what the JSON serialiser sees.
    private static object? Read(object bag, string property) =>
        bag.GetType().GetProperty(property)?.GetValue(bag);

    [Fact]
    public async Task Starting_the_settings_twice_at_once_loads_them_once_and_both_wait()
    {
        var load = JSInterop.Setup<SednaUiSettings>("sednaUi.settings.load");
        JSInterop.Setup<SednaSettings.SettingsWatch>("sednaUi.watchSettings", _ => true).SetResult(new(1, null));
        JSInterop.SetupVoid("sednaUi.unwatchSettings", _ => true).SetVoidResult();
        var options = new SednaUiOptions();
        await using var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);

        var first = settings.StartAsync();
        var second = settings.StartAsync();
        Assert.False(second.IsCompleted, "The second caller returned before the settings were loaded.");

        load.SetResult(new SednaUiSettings { Theme = "forest" });
        await Task.WhenAll(first, second);
        await settings.StartAsync();

        Assert.True(settings.IsLive);
        Assert.Equal("forest", settings.Current.Theme);
        Only("sednaUi.settings.load");
        Only("sednaUi.watchSettings");
    }

    /// <summary>An app's component test in loose mode answers every call nobody set up with the type's default.</summary>
    [Fact]
    public async Task The_settings_start_once_where_the_browser_answers_nothing()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var options = new SednaUiOptions();
        await using var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);
        var heard = 0;
        settings.Changed += s => { Assert.NotNull(s); heard++; };

        await settings.StartAsync();
        await settings.StartAsync();

        Assert.Equal(options.Default, settings.Current.Theme);
        Assert.Equal(1, heard);
        Only("sednaUi.watchSettings");
    }

    [Fact]
    public async Task A_start_that_failed_releases_its_reference_and_can_be_tried_again()
    {
        var js = new FailingOnceJs();
        var options = new SednaUiOptions();
        await using var settings = new SednaSettings(new SednaUi(js, options), js, options);

        await Assert.ThrowsAsync<JSException>(settings.StartAsync);
        await settings.StartAsync();

        Assert.Equal(2, js.References.Count);
        Assert.Throws<ObjectDisposedException>(() => js.References[0].Value);
        Assert.NotNull(js.References[1].Value);
    }

    [Fact]
    public async Task The_settings_that_come_with_the_watcher_are_the_ones_announced()
    {
        JSInterop.Setup<SednaUiSettings>("sednaUi.settings.load").SetResult(new SednaUiSettings { Variant = "dark" });
        JSInterop.Setup<SednaSettings.SettingsWatch>("sednaUi.watchSettings", _ => true)
            .SetResult(new(1, new SednaUiSettings { Variant = "light" }));
        JSInterop.SetupVoid("sednaUi.unwatchSettings", _ => true).SetVoidResult();
        var options = new SednaUiOptions();
        await using var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);
        var heard = new List<string?>();
        settings.Changed += s => heard.Add(s.Variant);

        await settings.StartAsync();

        Assert.Equal(["light"], heard);
    }

    [Fact]
    public async Task A_handler_that_throws_is_logged_and_the_others_are_told()
    {
        var options = new SednaUiOptions();
        var log = new ListLogger();
        await using var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options, log);
        var heard = new List<string?>();
        settings.Changed += _ => throw new InvalidOperationException("the app's own");
        settings.Changed += s => heard.Add(s.Variant);

        settings.SettingsChanged(new SednaUiSettings { Variant = "light" });
        settings.SettingsChanged(new SednaUiSettings { Variant = "dark" });

        Assert.Equal(["light", "dark"], heard);
        Assert.Equal("dark", settings.Current.Variant);
        Assert.Equal(["the app's own", "the app's own"], log.Errors);
    }

    private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger<SednaSettings>
    {
        public List<string> Errors { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == Microsoft.Extensions.Logging.LogLevel.Error) Errors.Add(exception!.Message);
        }
    }

    [Fact]
    public async Task A_step_whose_stop_fails_is_released_all_the_same()
    {
        var failed = new StepReference(new JSException("stop"));
        await Assert.ThrowsAsync<JSException>(async () => await new SednaSpotlight(failed).DisposeAsync());
        Assert.True(failed.Disposed);

        var cancelled = new StepReference(new TaskCanceledException());
        await new SednaSpotlight(cancelled).DisposeAsync();
        Assert.True(cancelled.Disposed);
    }

    /// <summary>Loads the settings, and refuses the first watcher.</summary>
    private sealed class FailingOnceJs : IJSRuntime
    {
        public List<DotNetObjectReference<SednaSettings>> References { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, default, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            object settings = new SednaUiSettings();
            if (identifier == "sednaUi.settings.load") return new((TValue)settings);
            if (identifier != "sednaUi.watchSettings") return new(default(TValue)!);
            References.Add((DotNetObjectReference<SednaSettings>)args![0]!);
            object watch = new SednaSettings.SettingsWatch(1, null);
            return References.Count == 1
                ? ValueTask.FromException<TValue>(new JSException("watch"))
                : new((TValue)watch);
        }
    }

    private sealed class StepReference(Exception stop) : IJSObjectReference
    {
        public bool Disposed { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromException<TValue>(stop);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromException<TValue>(stop);

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return default;
        }
    }

    [Theory]
    [InlineData("comfortable")]
    [InlineData("compact")]
    [InlineData("touch")]
    public async Task A_density_is_saved_as_the_word_the_script_reads(string density)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var options = new SednaUiOptions();
        var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);

        await settings.SetDensityAsync(density);

        var call = Only("sednaUi.settings.save");
        Assert.Equal("density", call.Arguments[0]);
        Assert.Equal(density, call.Arguments[1]);
    }

    [Theory]
    [InlineData("Compact")]
    [InlineData("dense")]
    [InlineData("")]
    public async Task An_unknown_density_is_rejected_rather_than_coerced(string density)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var options = new SednaUiOptions();
        var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);

        await Assert.ThrowsAsync<ArgumentException>(() => settings.SetDensityAsync(density));
        Assert.Empty(JSInterop.Invocations["sednaUi.settings.save"]);
    }

    [Theory]
    [InlineData("system")]
    [InlineData("more")]
    [InlineData("off")]
    public async Task A_contrast_is_saved_as_the_word_the_script_reads(string contrast)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var options = new SednaUiOptions();
        var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);

        await settings.SetContrastAsync(contrast);

        var call = Only("sednaUi.settings.save");
        Assert.Equal("contrast", call.Arguments[0]);
        Assert.Equal(contrast, call.Arguments[1]);
    }

    [Theory]
    [InlineData("More")]
    [InlineData("high")]
    [InlineData("")]
    public async Task An_unknown_contrast_is_rejected_rather_than_coerced(string contrast)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var options = new SednaUiOptions();
        var settings = new SednaSettings(Wrapper(options), JSInterop.JSRuntime, options);

        await Assert.ThrowsAsync<ArgumentException>(() => settings.SetContrastAsync(contrast));
        Assert.Empty(JSInterop.Invocations["sednaUi.settings.save"]);
    }

    [Theory]
    [InlineData(SpotlightScroll.Nearest, "nearest")]
    [InlineData(SpotlightScroll.Center, "center")]
    public void A_spotlight_s_scroll_is_sent_in_the_script_s_words(SpotlightScroll scroll, string word)
    {
        var options = new SpotlightOptions { Scroll = scroll }.ToScript();
        Assert.Equal(word, options["scroll"]);
        Assert.False(new SpotlightOptions().ToScript().ContainsKey("scroll"));
    }

    [Fact]
    public void A_panel_grid_s_drop_and_resize_carry_the_whole_arrangement()
    {
        // As 26-drag.js and 26-resize.js send them for a .panel-grid; the initializer passes
        // event.detail through as it is.
        var web = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        var drop = System.Text.Json.JsonSerializer.Deserialize<SednaDropEventArgs>("""
            {"item":"orders","items":["orders"],"type":null,"from":"dashboard","to":"dashboard","index":0,"fromIndex":0,
             "keyboard":false,"fromSlot":null,"effect":"move","x":6,"y":0,
             "panels":[{"id":"orders","x":6,"y":0,"w":6,"h":4},{"id":"dispatch","x":6,"y":4,"w":6,"h":4}]}
            """, web)!;
        Assert.Equal((6, 0), (drop.X, drop.Y));
        Assert.Equal([new SednaPanel("orders", 6, 0, 6, 4), new SednaPanel("dispatch", 6, 4, 6, 4)], drop.Panels!);

        var resize = System.Text.Json.JsonSerializer.Deserialize<SednaResizeEventArgs>("""
            {"property":"--panel-w","value":8,"folded":false,"key":"orders","panels":[{"id":"orders","x":0,"y":0,"w":8,"h":4}]}
            """, web)!;
        Assert.Equal("orders", resize.Key);
        Assert.Equal(8, resize.Value);
        Assert.Equal([new SednaPanel("orders", 0, 0, 8, 4)], resize.Panels!);

        // Any other drop or resize carries none of it.
        var plain = System.Text.Json.JsonSerializer.Deserialize<SednaDropEventArgs>("""{"item":"a","index":2}""", web)!;
        Assert.Null(plain.Panels);
        Assert.Null(plain.X);
    }

    [Fact]
    public void The_resize_and_follow_events_carry_what_the_script_sends()
    {
        // The initializer passes event.detail through as it is; these are its names.
        var resize = System.Text.Json.JsonSerializer.Deserialize<SednaResizeEventArgs>(
            """{"property":"--card-height","value":240}""", new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.Equal("--card-height", resize.Property);
        Assert.Equal(240, resize.Value);

        var reset = System.Text.Json.JsonSerializer.Deserialize<SednaResizeEventArgs>(
            """{"property":"--card-height","value":null}""", new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.Null(reset.Value);

        var follow = System.Text.Json.JsonSerializer.Deserialize<SednaFollowEventArgs>(
            """{"following":false}""", new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.False(follow.Following);
    }

    [Fact]
    public void The_countdown_event_carries_what_the_script_sends()
    {
        var ended = System.Text.Json.JsonSerializer.Deserialize<SednaCountdownEventArgs>(
            """{"until":"2026-11-08T14:35:00Z"}""", new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.Equal("2026-11-08T14:35:00Z", ended.Until);
    }
}
