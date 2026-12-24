using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// Token blocks declare values and nothing else, and every token used is declared.
/// </summary>
public class TokenDeclarationTests
{
    [Fact]
    public void Token_blocks_declare_only_custom_properties()
    {
        var css = Assets.StripComments(Assets.Css);

        var offenders = new List<string>();
        foreach (var (selector, blockBody) in Assets.TokenBlocks(css))
        {
            var declarations = blockBody
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(d => d.Length > 0);

            offenders.AddRange(
                declarations
                    .Where(d => !d.StartsWith("--", StringComparison.Ordinal))
                    .Select(d => $"{selector} {{ {d} }}"));
        }

        Assert.True(offenders.Count == 0,
            "A token block defines values, it does not style anything. Move these declarations to " +
            $"a real selector:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void Every_referenced_token_is_declared()
    {
        var css = Assets.StripComments(Assets.Css);

        var declared = Assets.DeclaredCustomProperties(css);
        var referenced = Assets.ReferencedCustomProperties(css);
        var missing = referenced
            .Except(declared, StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(missing.Count == 0,
            "These tokens are used but never declared, so they silently resolve to nothing: " +
            string.Join(", ", missing));
    }

    /// <summary>Tokens that no rule reads, with who does.</summary>
    private static readonly Dictionary<string, string> ReadElsewhere = new(StringComparer.Ordinal)
    {
        ["--surface-app"] = "a surface by its plain name, for an app's own rules",
        ["--surface-chrome"] = "a surface by its plain name, for an app's own rules",
        ["--surface-content"] = "a surface by its plain name, for an app's own rules",
        ["--secret-mark"] = "the fifth of the family marks, for an app's own dot or bar",
    };

    [Fact]
    public void Every_declared_property_is_read()
    {
        // A step of a palette ramp is there to be chosen from; everything else is there because something reads it.
        var css = Assets.StripComments(Assets.Css);
        var palette = Assets.DeclaredCustomProperties(Assets.StripComments(Assets.CssPart("00-palette.css")));
        var script = string.Concat(Directory.EnumerateDirectories(Assets.ProjectDir, "*-parts")
            .SelectMany(d => Directory.EnumerateFiles(d, "*.js")).Select(File.ReadAllText));
        var read = Assets.ReferencedCustomProperties(css);
        read.UnionWith(Regex.Matches(css, @"style\(\s*(--[\w-]+)").Select(m => m.Groups[1].Value));

        // A script may put a name together: `var(--orb-${role})`.
        var families = Regex.Matches(script, @"(--[a-z][\w-]*-)\$\{").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        var unread = Assets.DeclaredCustomProperties(css)
            .Where(t => !read.Contains(t) && !palette.Contains(t) && !ReadElsewhere.ContainsKey(t))
            .Where(t => !Regex.IsMatch(script, Regex.Escape(t) + @"(?![\w-])"))
            .Where(t => !families.Any(f => t.StartsWith(f, StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal).ToList();
        Assert.True(unread.Count == 0, "Nothing reads these. Use them or take them out: " + string.Join(", ", unread));

        var stale = ReadElsewhere.Keys.Where(read.Contains).ToList();
        Assert.True(stale.Count == 0, "A rule reads these now: " + string.Join(", ", stale));
    }

    [Fact]
    public void The_documented_override_tokens_exist()
    {
        // The tokens an app is documented to redefine. docs/getting-started.md's
        // rebrand recipe and the consuming-app CLAUDE.md template both name this
        // family; the README carries no token list. Renaming one silently breaks
        // every app's brand file, which makes it a MAJOR version change. This test
        // is the tripwire. --brand-tint and --brand-glow are listed although they are derived from --brand:
        // an app may still pin them, so removing the name would be breaking.
        string[] required =
        [
            "--brand", "--brand-hover", "--brand-active", "--brand-soft", "--brand-text",
            "--brand-tint", "--brand-glow", "--accent", "--sidebar-active", "--focus-ring"
        ];

        var declared = Assets.DeclaredCustomProperties(Assets.StripComments(Assets.Css));
        var missing = required.Where(t => !declared.Contains(t)).ToList();

        Assert.True(missing.Count == 0,
            "Renaming or removing a documented override token breaks every consuming app's brand " +
            $"file. Missing: {string.Join(", ", missing)}");
    }

    [Fact]
    public void Every_root_rule_parses_as_a_token_block()
    {
        // The token-block parser requires a body with no braces. CSS nesting inside a
        // :root rule is valid CSS but stops matching, and the block then silently
        // leaves the token layer: its lines re-enter the colour scan and
        // Token_blocks_declare_only_custom_properties stops seeing it at all. Fail
        // loudly here instead, so adopting nesting means fixing the parser first.
        var css = Assets.StripComments(Assets.Css);

        var opened = Regex.Matches(css, @":root(?:\[[^\]]*\]|:not\(\[[^\]]*\]\))*\s*\{", RegexOptions.Compiled).Count;
        var parsed = Assets.TokenBlocks(css).Count();

        Assert.True(opened == parsed,
            $"{opened} :root rules open but {parsed} parse as token blocks. A :root rule whose body " +
            "contains a nested rule or at-rule is no longer recognised as a token block and drops out " +
            "of every token guard silently. Make the parser brace-aware before nesting inside :root.");
    }
}
