using System.Diagnostics;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Packaging;

/// <summary>
/// A script in <c>build/</c> called with an option it does not know does nothing: a mistyped
/// <c>--check</c> must not write the files it was asked to compare. Each takes <c>--help</c>.
/// </summary>
public sealed class BuildScriptTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sedna-build-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Every script but the one the others source.</summary>
    public static TheoryData<string> Scripts => new(
        Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "build"), "*.sh")
            .Select(f => Path.GetFileName(f)).Where(f => f != "lib.sh").Order(StringComparer.Ordinal));

    /// <summary>Runs a copy of the script in an empty repository, so what it writes is seen and harms nothing.</summary>
    private (int Exit, string Output, string Error) Run(string script, string argument)
    {
        var build = Directory.CreateDirectory(Path.Combine(_root, "build")).FullName;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "build")))
            File.Copy(file, Path.Combine(build, Path.GetFileName(file)), overwrite: true);

        var info = new ProcessStartInfo("bash") { WorkingDirectory = _root, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add(Path.Combine(build, script));
        info.ArgumentList.Add(argument);
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        var expected = Directory.EnumerateFiles(Path.Combine(Assets.RepoRoot, "build")).Select(f => "build/" + Path.GetFileName(f));
        var present = Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'));
        Assert.Equal(expected.Order(StringComparer.Ordinal), present.Order(StringComparer.Ordinal));
        return (process.ExitCode, output, error.Result);
    }

    [Theory]
    [MemberData(nameof(Scripts))]
    public void An_unknown_option_is_refused_and_nothing_is_written(string script)
    {
        var (exit, output, error) = Run(script, "--chek");
        Assert.True(exit == 2, $"{script} --chek exited with {exit}. Give it `accept` from build/lib.sh.\n{output}{error}");
        Assert.Contains($"{script}: unknown option --chek", error, StringComparison.Ordinal);
        Assert.Contains($"build/{script}", error, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Scripts))]
    public void Help_says_how_the_script_is_called(string script)
    {
        var (exit, output, error) = Run(script, "--help");
        Assert.True(exit == 0, error);
        Assert.Contains($"build/{script}", output, StringComparison.Ordinal);
    }
}
