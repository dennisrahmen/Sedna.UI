using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Build.Framework;
using Sedna.UI.Tests.TestSupport;
using Sedna.UI.Tooling;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// The rename script and the class check over one small app, <c>RenameFixture/</c>: every place an
/// app writes a class, a token, an attribute, an id or a member, and every place the same letters
/// are an id, an address, a key or a sentence.
/// </summary>
public class RenameFixtureTests
{
    private static string Fixture => Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Tests", "Packaging", "RenameFixture");
    private static string Script => Path.Combine(Assets.RepoRoot, "build", "rename-classes.py");
    private static string Maps => Path.Combine(Fixture, "maps");
    private static string History => Path.Combine(Fixture, "history.json");

    [Fact]
    public void The_script_changes_the_uses_and_reports_the_rest()
    {
        using var app = new TemporaryCopy(Path.Combine(Fixture, "before"));

        var output = RunScript(app.Root, ".");

        Assert.Equal(Files(Path.Combine(Fixture, "after")), Files(app.Root));
        Assert.Equal(File.ReadAllText(Path.Combine(Fixture, "report.txt")).ReplaceLineEndings("\n"), output);
    }

    [Fact]
    public void A_second_run_changes_nothing()
    {
        using var app = new TemporaryCopy(Path.Combine(Fixture, "after"));

        var output = RunScript(app.Root, ".");

        Assert.Equal(Files(Path.Combine(Fixture, "after")), Files(app.Root));
        Assert.Contains("0 names changed in 0 files", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_output_vendored_files_and_what_the_app_leaves_out_stay_as_they_are()
    {
        using var app = new TemporaryCopy(Path.Combine(Fixture, "before"));
        const string page = "<b class=\"btn-sm\"></b>";
        string[] skipped = ["bin/a.html", "src/obj/a.html", "node_modules/x/a.html", "legacy/a.html", "Pages/Old.razor"];
        foreach (var path in skipped) app.Write(path, page);

        RunScript(app.Root, "--exclude", "legacy", "--exclude", "Old.razor", ".");

        Assert.All(skipped, path => Assert.Equal(page, File.ReadAllText(Path.Combine(app.Root, path))));
    }

    [Fact]
    public void A_byte_order_mark_and_the_line_ends_of_a_file_are_kept()
    {
        using var app = new TemporaryCopy(Path.Combine(Fixture, "before"));
        app.Write("Pages/Windows.razor", "\uFEFF<b class=\"badge-warn\"></b>\r\n<b class=\"btn-sm\"></b>\r\n");

        RunScript(app.Root, "Pages/Windows.razor");

        Assert.Equal("\uFEFF<b class=\"badge--warn\"></b>\r\n<b class=\"btn--sm\"></b>\r\n"u8.ToArray(),
            File.ReadAllBytes(Path.Combine(app.Root, "Pages/Windows.razor")));
    }

    /// <summary>
    /// The script is Python because an app runs it without a build, the check is C# because a build
    /// runs it: two copies of one scanner, which have to find the same places and say the same.
    /// </summary>
    [Theory]
    [InlineData("before")]
    [InlineData("after")]
    public void The_script_and_the_class_check_find_the_same_places(string app)
    {
        var root = Path.Combine(Fixture, app);
        var names = new RenamedNames(Directory.GetFiles(Maps).Select(ReadMap), ReadHistory(History), release => release.Length == 0 || RenamedNames.VersionOf(release) > new Version(9, 0, 0));

        Assert.Equal(ScriptFindings(root, "--maps", Maps, "--history", History, "--from", "9.0.0"), CheckFindings(root, names));
    }

    [Fact]
    public void They_find_the_same_places_in_this_repository_by_the_committed_maps()
    {
        var maps = Path.Combine(Assets.RepoRoot, "docs", "renames");
        var history = Path.Combine(Assets.ProjectDir, "Contract", "class-history.json");
        var names = new RenamedNames(Directory.GetFiles(maps, "*.json").Select(ReadMap), ReadHistory(history));

        foreach (var root in new[] { Path.Combine(Assets.RepoRoot, "src", "Sedna.UI.Catalogue"), Path.Combine(Assets.ProjectDir, "js-parts") })
            Assert.Equal(ScriptFindings(root, "--maps", maps, "--history", history, "--from", "0.0.1", "--to", "99.0.0"), CheckFindings(root, names));
    }

    [Fact]
    public void They_find_the_same_places_in_every_case()
    {
        using var app = new TemporaryCopy();
        foreach (var (one, i) in RenameCase.All.Select((c, i) => (c, i))) app.Write($"{i}/{one.File}", one.Before);
        var maps = Path.Combine(Assets.RepoRoot, "docs", "renames");
        var history = Path.Combine(Assets.ProjectDir, "Contract", "class-history.json");
        var names = new RenamedNames(Directory.GetFiles(maps, "*.json").Select(ReadMap), ReadHistory(history));

        Assert.Equal(ScriptFindings(app.Root, "--maps", maps, "--history", history, "--from", "0.0.1", "--to", "99.0.0"), CheckFindings(app.Root, names));
    }

    [Fact]
    public void A_drawing_chosen_at_run_time_is_told_how_to_be_written_and_a_member_is_not_said_to_be_converted()
    {
        var maps = Directory.GetFiles(Path.Combine(Assets.RepoRoot, "docs", "renames"), "*.json").Select(ReadMap);
        var names = new RenamedNames(maps, ReadHistory(Path.Combine(Assets.ProjectDir, "Contract", "class-history.json")));
        string Said(string markup) => ClassCheckTask.Judge(Assert.Single(NameScanner.Scan(markup, "page.razor", names)))!.Value.Message;

        Assert.Contains("href=\"#sedna-state-@Name\"", Said("<svg class=\"state-art\"><use href=\"#@_art\" /></svg>"), StringComparison.Ordinal);
        Assert.DoesNotContain("rename-classes.py", Said("@inject ISednaUi Ui\n<p>@Ui.RevealAsync(_id)</p>"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_class_check_says_what_became_of_a_name_and_names_no_id_address_or_sentence()
    {
        var names = new RenamedNames(Directory.GetFiles(Maps).Select(ReadMap), ReadHistory(History));
        var said = Directory.GetFiles(Path.Combine(Fixture, "before"), "*", SearchOption.AllDirectories)
            .SelectMany(f => NameScanner.Scan(File.ReadAllText(f), f, names))
            .Select(f => (Finding: f, Said: ClassCheckTask.Judge(f)))
            .ToList();

        Assert.All(said.Where(s => s.Finding.State == NameState.Text || s.Finding.Name.Changed), s => Assert.Null(s.Said));
        Assert.All(said.Where(s => s.Finding.State == NameState.Use && !s.Finding.Name.Changed),
            s => Assert.Equal(s.Finding.Name.Removed ? ClassCheckTask.RemovedCode : ClassCheckTask.RenamedCode, s.Said!.Value.Code));
        Assert.All(said.Where(s => s.Finding.State == NameState.Maybe), s => Assert.Equal(ClassCheckTask.UnclearCode, s.Said!.Value.Code));
        foreach (var kind in RenamedNames.Kinds) Assert.Contains(said, s => s.Finding.Kind == kind && s.Said is not null);
    }

    public static TheoryData<string> Cases() => [.. RenameCase.All.Select(c => c.Name)];

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_script_changes_what_is_certain_and_names_the_rest(string name)
    {
        var one = RenameCase.Of(name);
        using var app = new TemporaryCopy();
        app.Write(one.File, one.Before);

        var output = Run(app.Root, ["-I", Script, "--from", "0.40.1", "--to", "0.41.0", "."]);

        Assert.Equal(one.After, Files(app.Root)[one.File]);
        var lines = one.Before.Split('\n');
        var byHand = output.Split("\nLeft as they are:")[0].Split("\nChanged, with something to know:")[0].Split('\n').Where(l => l.StartsWith("./", StringComparison.Ordinal))
            .Select(l => l.Split(':')).Select(p => lines[int.Parse(p[1], CultureInfo.InvariantCulture) - 1][(int.Parse(p[2], CultureInfo.InvariantCulture) - 1)..]).ToList();
        Assert.True(one.ByHand.Count == byHand.Count, output);
        Assert.All(one.ByHand.Zip(byHand), p => Assert.StartsWith(p.First, p.Second, StringComparison.Ordinal));

        // What a person is left with stays, and nothing else is changed by a second run.
        Run(app.Root, ["-I", Script, "--from", "0.40.1", "--to", "0.41.0", "."]);
        Assert.Equal(one.After, Files(app.Root)[one.File]);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_class_check_warns_of_every_place_an_old_name_is_used(string name)
    {
        var one = RenameCase.Of(name);
        var maps = Directory.GetFiles(Path.Combine(Assets.RepoRoot, "docs", "renames"), "*.json").Select(ReadMap);
        var names = new RenamedNames(maps, ReadHistory(Path.Combine(Assets.ProjectDir, "Contract", "class-history.json")));

        var warned = NameScanner.Scan(one.Before, one.File, names).Select(f => (f.Written, Said: ClassCheckTask.Judge(f)))
            .Where(f => f.Said is not null).Select(f => $"{f.Said!.Value.Code[^1]} {f.Written.Split('=')[0]}");

        Assert.Equal(one.Check.Select(c => $"{c.Code} {c.Written.Split('=')[0]}"), warned);
    }

    /// <summary>Markup that is not a page but an attempt to keep the reader busy.</summary>
    [Theory]
    [MemberData(nameof(Tangles.All), MemberType = typeof(Tangles))]
    public void The_work_of_a_scan_grows_with_the_file_and_not_with_its_square(string start, string repeated)
    {
        var maps = Directory.GetFiles(Path.Combine(Assets.RepoRoot, "docs", "renames"), "*.json").Select(ReadMap);
        var names = new RenamedNames(maps, ReadHistory(Path.Combine(Assets.ProjectDir, "Contract", "class-history.json")));
        // A name the maps know, so that the text is read at all.
        long Steps(int length)
        {
            NameScanner.Scan("<i class=\"badge--ghost\"></i>" + Tangles.Of(start, repeated, length), "page.razor", names, out var steps);
            return steps;
        }

        try
        {
            Assert.InRange(Steps(32_000), 0, 3 * Steps(16_000));
        }
        catch (InvalidDataException refused)
        {
            Assert.NotEmpty(refused.Message);
        }
    }

    [Fact]
    public void A_file_the_build_cannot_read_is_warned_about_and_the_next_one_is_checked()
    {
        var folder = Directory.CreateTempSubdirectory("sedna-class-check-");
        try
        {
            var tangled = Path.Combine(folder.FullName, "Tangled.razor");
            var plain = Path.Combine(folder.FullName, "Plain.razor");
            const string Old = "<i class=\"badge--ghost badge\"></i>";
            File.WriteAllText(tangled, Old + string.Concat(Enumerable.Repeat("@if (a) { <p title=\"@(b(", 5_000)));
            File.WriteAllText(plain, Old);
            var engine = new WarningsOnly();

            var done = new ClassCheckTask
            {
                BuildEngine = engine,
                Files = [new TaskFile(tangled), new TaskFile(plain)],
                Maps = [.. Directory.GetFiles(Path.Combine(Assets.RepoRoot, "docs", "renames"), "*.json").Select(m => new TaskFile(m))],
                History = Path.Combine(Assets.ProjectDir, "Contract", "class-history.json"),
            }.Execute();

            Assert.True(done);
            Assert.Collection(engine.Warnings,
                w =>
                {
                    Assert.Equal((ClassCheckTask.UnclearCode, tangled), (w.Code, w.File));
                    Assert.StartsWith("The file was not checked for old names. ", w.Message, StringComparison.Ordinal);
                },
                w => Assert.Equal(plain, w.File));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // ── Plumbing ─────────────────────────────────────────────────────────────────────

    private static RenameMap ReadMap(string path)
    {
        using var stream = File.OpenRead(path);
        return RenameMap.Read(stream);
    }

    private static NameHistory ReadHistory(string path)
    {
        using var stream = File.OpenRead(path);
        return NameHistory.Read(stream);
    }

    private static List<string> CheckFindings(string root, RenamedNames names)
    {
        var found = new List<string>();
        string[] endings = [.. NameScanner.Markup, .. NameScanner.Styles, .. NameScanner.Code];
        foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (!endings.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase))) continue;
            if (path.EndsWith(".min.css", StringComparison.Ordinal) || path.EndsWith(".min.js", StringComparison.Ordinal)
                || path.EndsWith(".g.cs", StringComparison.Ordinal)) continue;
            if (path.Split('/').Any(p => p is "bin" or "obj" or "node_modules") || path.Contains("wwwroot/lib/", StringComparison.Ordinal)) continue;
            var text = File.ReadAllText(file);
            foreach (var f in NameScanner.Scan(text, file, names))
                found.Add($"{path}:{text.AsSpan(0, f.Start).Count('\n') + 1}:{f.Start - (f.Start == 0 ? -1 : text.LastIndexOf('\n', f.Start - 1))} "
                    + $"{f.Kind} {f.Written} {f.State.ToString().ToLowerInvariant()} {f.State == NameState.Built && f.Most} {(f.State is NameState.Built or NameState.Maybe ? f.Says : f.Name.Describe())}");
        }
        return [.. found.Order(StringComparer.Ordinal)];
    }

    private static List<string> ScriptFindings(string root, params string[] arguments) =>
    [
        .. Run(root, ["-I", Script, .. arguments, "--findings", "."]).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line =>
        {
            using var doc = JsonDocument.Parse(line);
            string Of(string name) => doc.RootElement.GetProperty(name).ToString();
            return $"{Of("file")[2..]}:{Of("line")}:{Of("column")} {Of("kind")} {Of("name")} {Of("state")} {Of("likely")} {Of("says")}";
        }).Order(StringComparer.Ordinal),
    ];

    private static string RunScript(string root, params string[] arguments) =>
        Run(root, ["-I", Script, "--maps", Maps, "--history", History, "--from", "9.0.0", .. arguments]);

    private static string Run(string directory, string[] arguments)
    {
        var start = new ProcessStartInfo("python3") { WorkingDirectory = directory, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        start.Environment["LC_ALL"] = "C.UTF-8";
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        return output.ReplaceLineEndings("\n");
    }

    private static Dictionary<string, string> Files(string root) => Directory.GetFiles(root, "*", SearchOption.AllDirectories)
        .ToDictionary(f => Path.GetRelativePath(root, f).Replace('\\', '/'), f => File.ReadAllText(f).ReplaceLineEndings("\n"));

    private sealed class TemporaryCopy : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("sedna-ui-rename-").FullName;

        public TemporaryCopy()
        {
        }

        public TemporaryCopy(string from)
        {
            foreach (var (path, text) in Files(from)) Write(path, text);
        }

        public void Write(string path, string text)
        {
            var full = Path.Combine(Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }

    private sealed class WarningsOnly : IBuildEngine
    {
        public List<BuildWarningEventArgs> Warnings { get; } = [];
        public bool ContinueOnError => true;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => "";
        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => false;
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public void LogErrorEvent(BuildErrorEventArgs e) => Assert.Fail(e.Message);
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogWarningEvent(BuildWarningEventArgs e) => Warnings.Add(e);
    }

    /// <summary>A file as the build hands it to a task.</summary>
    private sealed class TaskFile(string path) : ITaskItem
    {
        public string ItemSpec { get; set; } = path;
        public ICollection MetadataNames => Array.Empty<string>();
        public int MetadataCount => 0;
        public string GetMetadata(string metadataName) => metadataName == "FullPath" ? ItemSpec : "";
        public IDictionary CloneCustomMetadata() => new Hashtable();
        public void CopyMetadataTo(ITaskItem destinationItem) { }
        public void RemoveMetadata(string metadataName) { }
        public void SetMetadata(string metadataName, string metadataValue) { }
    }
}
