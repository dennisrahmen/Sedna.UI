using System.Diagnostics;
using System.Globalization;
using Sedna.UI.Catalogue.Navigation;
using Sedna.UI.Catalogue.Tests.TestSupport;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Catalogue.Tests;

/// <summary>
/// <c>build/page-dates.sh</c> dates every registered page from git history, in the shape
/// <see cref="PageDates"/> reads.
/// </summary>
/// <remarks>Needs the repository's history, which the suite's checkout fetches in full.</remarks>
[Trait(Scope.Name, Scope.Site)]
public class PageDatesTests
{
    [Fact]
    public async Task Every_registered_page_is_dated()
    {
        var output = Path.Combine(Path.GetTempPath(), $"page-dates-{Guid.NewGuid():N}.json");
        try
        {
            var start = new ProcessStartInfo("bash")
            {
                WorkingDirectory = Assets.RepoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            start.ArgumentList.Add(Path.Combine(Assets.RepoRoot, "build", "page-dates.sh"));
            start.ArgumentList.Add("--out");
            start.ArgumentList.Add(output);

            using var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, await stdout + await stderr);

            var dates = PageDates.Parse(File.ReadAllText(output));
            var undated = CataloguePages.All.Select(p => p.Route).Where(r => !dates.ContainsKey(r)).ToList();
            Assert.True(undated.Count == 0,
                "No commit touches these pages' files, so they have no date — is the page committed? " + string.Join(", ", undated));

            foreach (var (route, day) in dates)
                Assert.True(DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _), $"{route}: {day}");
        }
        finally
        {
            File.Delete(output);
        }
    }
}
