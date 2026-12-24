namespace Sedna.UI.Tests.TestSupport;

/// <summary>
/// A guard's list of exceptions, applied so that it can only hold what the guard still finds.
/// </summary>
/// <remarks>
/// An exception whose cause is gone would let the next defect of the same name through. Give
/// <see cref="Apply"/> everything the guard finds before any exception; it takes the exempt ones
/// out and fails on an entry that matched nothing.
/// </remarks>
internal static class Exemptions
{
    /// <summary>What the guard found and no entry exempts.</summary>
    /// <param name="list">The name of the list in the test, for the message.</param>
    /// <param name="found">Everything the guard finds, the exempt ones included.</param>
    /// <param name="exempt">The entries of the list.</param>
    /// <param name="matches">Whether an entry exempts a finding; equal text when left out.</param>
    public static List<string> Apply(string list, IEnumerable<string> found, IEnumerable<string> exempt, Func<string, string, bool>? matches = null)
    {
        matches ??= (finding, entry) => string.Equals(finding, entry, StringComparison.Ordinal);
        var findings = found.Distinct(StringComparer.Ordinal).ToList();
        var entries = exempt.ToList();
        var problems = entries.Where(e => !findings.Any(f => matches(f, e))).Select(e => $"{e} (exempts nothing)")
            .Concat(entries.GroupBy(e => e, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => $"{g.Key} (listed twice)"))
            .ToList();
        Assert.True(problems.Count == 0, $"Remove from {list}, so it does not hide the next one:\n  " + string.Join("\n  ", problems));
        return findings.Where(f => !entries.Any(e => matches(f, e))).ToList();
    }
}
