using System.Text.RegularExpressions;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests.Css;

/// <summary>
/// A theme only remaps tokens, which is what keeps CSS load order irrelevant.
/// </summary>
public class ThemeRemapTests
{
    [Fact]
    public void Theme_blocks_only_remap_tokens_and_never_override_selectors()
    {
        var css = Assets.StripComments(Assets.Css);

        // A rule scoped to an appearance attribute that also targets a descendant
        // means a value escaped the token layer. Density is on the list too: it
        // changes geometry rather than colour, but through --cell-pad-* and
        // --card-pad-*, and a `[data-density="compact"] .card-body` rule is exactly
        // the specificity fight an app used to write for itself.
        //
        // The attribute list is an allowlist rather than `data-[a-z-]+`, so that
        // ordinary attribute selectors (`[data-tip]`) are not swept up. ADD ANY NEW
        // APPEARANCE ATTRIBUTE HERE — a theme this test does not know about is a
        // theme that may quietly override selectors. `:root` is optional because
        // `[data-variant="light"] .btn { }` is the same mistake written shorter.
        var offenders = Regex.Matches(
                css,
                @"(?::root)?(?:\[[^\]]*\])*\[data-(?:theme|variant|cvd|contrast|density)=[^\]]*\](?:\[[^\]]*\])*\s+[^{,]+\{",
                RegexOptions.Compiled)
            .Select(m => m.Value.Trim())
            .ToList();

        Assert.True(offenders.Count == 0,
            "The light and colour-blind themes must be pure token remapping — that is what keeps " +
            "load order from being load-bearing. Express these as tokens instead: " +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void Appearance_media_queries_only_remap_tokens()
    {
        // The light and colour-blind themes are pure token remaps, and that is what
        // makes CSS load order irrelevant. A media query that varies *appearance* is
        // the same kind of block and carries the same obligation — with the sharper
        // edge that @media adds source order without adding specificity, which is
        // exactly how the five light-theme cascade bugs found migrating a consuming
        // app outranked the semantic rules above them.
        //
        // Layout media queries (min-width / max-width / orientation / print) are NOT
        // covered: a responsive frame has to move real selectors, and a print sheet
        // has to hide chrome. Only appearance is constrained.
        string[] appearance = ["prefers-color-scheme", "prefers-contrast", "forced-colors"];

        var css = Assets.StripComments(Assets.Css);

        var offenders = new List<string>();
        foreach (var (condition, body) in Assets.MediaBlocks(css))
        {
            if (!appearance.Any(f => condition.Contains(f, StringComparison.OrdinalIgnoreCase)))
                continue;

            foreach (var (selector, ruleBody) in Assets.TopLevelRules(body))
            {
                // A token block is `:root` plus attribute filters and NOTHING else.
                // StartsWith(":root") would wave through `:root .btn` and
                // `:root[data-variant="light"] .table`, which are the very overrides
                // this guard exists to catch.
                //
                // A selector list is one when every member is: the page's own form, or the
                // same state on a subtree that names its own variant
                // (`:root :where([data-variant])`, `:root [data-variant="light"]`).
                if (selector.Split(',').Select(m => m.Trim()).All(m =>
                        Regex.IsMatch(m, @"^:root(?:\[[^\]]*\]|:not\(\[[^\]]*\]\))*(?: (?::where\(\[data-variant\]\)|\[data-variant=""light""\]))?$")))
                    continue;

                // forced-colors is the one appearance query with legitimate non-token
                // rules, and there are exactly two kinds.
                //
                // `forced-color-adjust` opts an element out of the forced palette,
                // for the few things whose actual colour IS the content — a status
                // dot is not a coloured label, it is the label.
                //
                // `outline` restates a focus ring. Every ring in this library is a
                // box-shadow, and forced colours does not paint box-shadow at all —
                // so without these rules the library becomes unusable by keyboard for
                // exactly the people most likely to be in that mode. An outline is
                // what the mode does paint, and it cannot be expressed as a token.
                string[] permitted = ["forced-color-adjust", "outline"];

                var declarations = ruleBody
                    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(d => d.Length > 0)
                    .ToList();

                if (declarations.Count > 0 && declarations.TrueForAll(
                        d => permitted.Any(p => d.StartsWith(p, StringComparison.Ordinal))))
                    continue;

                offenders.Add($"@media {condition} → {selector}");
            }
        }

        Assert.True(offenders.Count == 0,
            "An appearance media query must remap tokens on :root, not restyle selectors — otherwise " +
            "load order becomes load-bearing again. Express the difference as token values. The only " +
            "permitted exception is a rule whose declarations are all forced-color-adjust:" +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    /// <summary>
    /// The system's high-contrast setting changes every token the app's own does. The media block
    /// repeats the attribute's two blocks, and a token added to one and not the other leaves one
    /// reader with a half of the mode.
    /// </summary>
    [Fact]
    public void The_system_contrast_setting_remaps_every_token_the_attribute_does()
    {
        var css = Assets.StripComments(Assets.Css);
        var rule = new Regex(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.Compiled);
        var declaration = new Regex(@"(?<name>--[a-z0-9-]+)\s*:\s*(?<value>[^;]+);", RegexOptions.Compiled);

        Dictionary<string, string> Declarations(string body) =>
            declaration.Matches(body).ToDictionary(d => d.Groups["name"].Value, d => Assets.Squash(d.Groups["value"].Value));

        // The attribute's blocks: the dark one names no variant, the light one names it.
        var attribute = rule.Matches(Tokens.WithoutMediaBlocks(css))
            .Where(m => m.Groups["selector"].Value.Contains("[data-contrast=\"more\"]", StringComparison.Ordinal))
            .ToList();
        var attributeDark = attribute.Single(m => !m.Groups["selector"].Value.Contains("\"light\"", StringComparison.Ordinal));
        var attributeLight = attribute.Single(m => m.Groups["selector"].Value.Contains("\"light\"", StringComparison.Ordinal));

        var media = Assets.MediaBlocks(css)
            .Single(b => Regex.IsMatch(b.Condition, @"prefers-contrast\s*:\s*more"));
        var mirrored = rule.Matches(media.Body).ToList();
        var mirrorDark = mirrored.Single(m => !m.Groups["selector"].Value.Contains("\"light\"", StringComparison.Ordinal));
        var mirrorLight = mirrored.Single(m => m.Groups["selector"].Value.Contains("\"light\"", StringComparison.Ordinal));

        foreach (var (name, attr, mirror) in new[] { ("dark", attributeDark, mirrorDark), ("light", attributeLight, mirrorLight) })
        {
            var want = Declarations(attr.Groups["body"].Value);
            var got = Declarations(mirror.Groups["body"].Value);
            Assert.NotEmpty(want);

            var differ = want.Keys.Union(got.Keys)
                .Where(k => !want.TryGetValue(k, out var a) || !got.TryGetValue(k, out var b) || a != b)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToList();
            Assert.True(differ.Count == 0,
                $"The {name} high-contrast block and its prefers-contrast copy differ in: {string.Join(", ", differ)}. "
                + "Change both in 04-theme-contrast.css.");
        }

        // The copy is in force only while the attribute is absent, so an app's "more" and "off" both beat it.
        Assert.All(mirrored, m => Assert.Contains(":not([data-contrast])", m.Groups["selector"].Value, StringComparison.Ordinal));
    }
}
