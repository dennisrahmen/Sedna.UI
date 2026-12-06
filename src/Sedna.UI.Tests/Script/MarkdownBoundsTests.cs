using Microsoft.Playwright;
using Sedna.UI.Tests.TestSupport;

namespace Sedna.UI.Tests;

/// <summary>
/// <c>sednaUi.md.render</c> reads any source in time that grows no faster than the source: a
/// line separator, a bracket that never closes, a run of spaces or a stack of nested items is
/// the same cost per character as a paragraph.
/// </summary>
/// <remarks>
/// Time is the contract, because a read whose time grows with the square of the source differs from
/// a slow one only by the clock. Each ratio test renders a source of one size and of four times
/// that, and fails when the larger takes more than eight times the smaller: linear reads take about
/// four, a read that grows with the square about sixteen. The output is bounded too: its
/// size stays within a fixed multiple of the source's.
/// </remarks>
public class MarkdownBoundsTests : ScriptTestBase
{
    private const string Fixture = """<div id="out"></div>""";

    /// <summary>The source of each shape at a size; the sizes are chosen so the smaller takes a few milliseconds.</summary>
    private const string Shapes = """
        ({
            'a heading padded with spaces':   n => '#' + ' '.repeat(n) + 'x' + ' '.repeat(n) + 'y',
            'a heading closed by hashes':     n => '# a' + ' '.repeat(n) + '#',
            'a link destination that never ends': n => '[a]('.repeat(n),
            'a link title that never ends':   n => '[a](x "'.repeat(n),
            'a link title closed once at the end': n => '[a](x ('.repeat(n) + ')z',
            'a link title in quotes closed once':  n => '[a](x "'.repeat(n) + '"z',
            'an address followed by parentheses': n => 'http://a.b/' + ')'.repeat(n * 4),
            'an address followed by dots':    n => 'www.' + '.'.repeat(n * 4),
            'brackets that close in a stack': n => '['.repeat(n) + ']'.repeat(n),
            'open brackets, then links':      n => '['.repeat(n) + '[a](x)'.repeat(n),
            'open image brackets, then links': n => '!['.repeat(n) + '[a](x)'.repeat(n),
            'open brackets, then references': n => '['.repeat(n) + '[a]'.repeat(n) + '\n\n[a]: /x',
            'a reference whose address escapes, used often':  n => '[a]: /' + '&'.repeat(n) + '\n\n' + '[a]'.repeat(n),
            'a reference whose title escapes, used often':    n => '[a]: /x "' + '&'.repeat(n) + '"\n\n' + '[a]'.repeat(n),
            'a reference with a plain address, used often':   n => '[a]: /' + 'x'.repeat(n) + '\n\n' + '[a]'.repeat(n),
            'brackets that never close':      n => '['.repeat(n * 2),
            'references to labels':           n => '[a][b]'.repeat(n) + '\n\n[b]: /x',
            'alternating emphasis':           n => '*a_'.repeat(n * 2),
            'emphasis in two kinds':          n => '*_'.repeat(n) + 'x' + '_*'.repeat(n),
            'openers closed by one closer each (stars)':       n => ' *a'.repeat(n) + ' b*'.repeat(n),
            'openers closed by one closer each (underscores)': n => ' _a'.repeat(n) + ' b_'.repeat(n),
            'openers closed by one closer each (tildes)':      n => ' ~~a'.repeat(n) + ' b~~'.repeat(n),
            'reference definitions':          n => Array.from({ length: n }, (_, i) => `[r${i}]: /x${i}`).join('\n') + '\n\n' + Array.from({ length: n }, (_, i) => `[r${i}]`).join(' '),
            'unfinished definitions':         n => '[a'.repeat(n) + ']: ' + 'x '.repeat(n),
            'task items inside task items':   n => '- [ ] '.repeat(n) + 'x',
            'images that close':              n => '!['.repeat(n) + 'a' + '](x)'.repeat(n),
        })
        """;

    [Fact]
    public async Task Every_shape_costs_the_same_per_character_at_four_times_the_size()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var slow = await page.EvaluateAsync<string[]>($$"""
            () => {
                const shapes = {{Shapes}};
                const sizes = { 'an address followed by parentheses': 2500, 'an address followed by dots': 2500 };
                const take = (src, runs) => { let best = Infinity; for (let k = 0; k < runs; k++) { const t = performance.now(); sednaUi.md.render(src); best = Math.min(best, performance.now() - t); } return best; };
                // A shape over the line is measured again with more runs, so one pause of the runner's
                // is not read as growth; a quadratic shape stays near sixteen times on the second pass.
                const over = (make, n, runs) => {
                    const small = Math.max(take(make(n), runs), 2), large = take(make(n * 4), runs);
                    return { small, large, slow: large > small * 8 && large > 40 };
                };
                const found = [];
                for (const [name, make] of Object.entries(shapes)) {
                    const n = sizes[name] || 1500;
                    let m = over(make, n, 3);
                    if (m.slow) m = over(make, n, 7);
                    if (m.slow) found.push(`${name}: ${m.small.toFixed(1)} ms at ${n}, ${m.large.toFixed(1)} ms at ${n * 4}`);
                }
                return found;
            }
            """);

        Assert.True(slow.Length == 0, "Shapes whose time grows faster than their size:\n  " + string.Join("\n  ", slow));
    }

    [Fact]
    public async Task Items_nested_in_items_cost_the_same_at_twice_the_depth_as_a_linear_read()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        // A task item's first block is read once at every level, so a source one level deeper
        // takes the same time per level.
        var ms = await page.EvaluateAsync<double[]>("""
            () => {
                const nest = (d, lead) => d === 0 ? 'x' : lead + ' a\n' + nest(d - 1, lead).split('\n').map(l => '  ' + l).join('\n');
                const take = (src) => { const t = performance.now(); sednaUi.md.render(src); return performance.now() - t; };
                const out = [];
                for (const lead of ['- [ ] >', '- [ ] -', '- [ ] #', '- [x] ```', '1. [ ] >']) {
                    out.push(Math.max(take(nest(8, lead)), 1), take(nest(20, lead)));
                }
                return out;
            }
            """);

        for (var i = 0; i < ms.Length; i += 2)
            Assert.True(ms[i + 1] < ms[i] * 40 && ms[i + 1] < 1000, $"depth 20 took {ms[i + 1]:0.0} ms against {ms[i]:0.0} ms at depth 8 (shape {i / 2})");
    }

    [Fact]
    public async Task Every_expansion_path_writes_output_within_a_fixed_multiple_of_the_source()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var found = await page.EvaluateAsync<string[]>("""
            () => {
                const bad = [];
                const cases = {
                    'table rows shorter than the header': n => '|' + 'a|'.repeat(n) + '\n|' + '-|'.repeat(n) + '\n' + '|x|\n'.repeat(n),
                    'one reference used again and again': n => '[a]: /' + 'x'.repeat(n) + '\n\n' + '[a] '.repeat(n),
                    'one reference used as an image':     n => '[a]: /' + 'x'.repeat(n) + ' "' + 'y'.repeat(n) + '"\n\n' + '![a] '.repeat(n),
                    'a reference with a title':           n => '[a]: /x "' + 'y'.repeat(n) + '"\n\n' + '[a][a] '.repeat(n),
                    'a reference whose address is escaped to more characters': n => '[a]: /' + '"'.repeat(Math.min(n, 2000)) + '\n\n' + '[a] '.repeat(Math.min(n, 2000)),
                    'nested quotes':                      n => '>'.repeat(n) + ' a',
                    'nested items':                       n => Array.from({ length: Math.min(n, 400) }, (_, i) => ' '.repeat(i * 2) + '- a').join('\n'),
                    'entities':                           n => '&amp;'.repeat(n) + '&#x41;'.repeat(n),
                    'bare addresses':                     n => 'http://a.b/c '.repeat(n),
                    'images':                             n => '![a](x) '.repeat(n),
                    'emphasis':                           n => '*a* '.repeat(n) + '**b** '.repeat(n),
                    'code spans':                         n => '`a` '.repeat(n),
                    'many small tables':                  n => ('|' + 'h|'.repeat(74) + '\n|' + ':-:|'.repeat(74) + '\n' + '|x|\n'.repeat(222) + '\n').repeat(Math.max(1, Math.floor(n / 100))),
                    'table cells':                        n => '|a|b|\n|-|-|\n' + '|x|y|\n'.repeat(n),
                    'line breaks':                        n => 'a  \n'.repeat(n),
                    'angle brackets':                     n => '< > <a '.repeat(n),
                };
                for (const [name, make] of Object.entries(cases)) {
                    for (const n of [200, 2000, 20000]) {
                        const src = make(n);
                        const out = sednaUi.md.render(src).length;
                        if (out > src.length * 64 + 4194304) bad.push(`${name}: ${out} characters of output from ${src.length} of source`);
                    }
                }
                return bad;
            }
            """);

        Assert.True(found.Length == 0, string.Join("\n", found));
    }

    [Fact]
    public async Task A_document_that_uses_one_reference_often_or_holds_a_large_table_renders_whole()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var result = await page.EvaluateAsync<int[]>("""
            () => {
                const refs = '[a]: https://example.com/a/rather/long/address/of/some/page?with=a&query=string "and a title"\n\n' + 'See [a] for more. '.repeat(400);
                const links = (sednaUi.md.render(refs).match(/<a /g) || []).length;
                const head = '|' + Array.from({ length: 50 }, (_, i) => 'h' + i + '|').join('') + '\n|' + ':-|'.repeat(50) + '\n';
                const table = head + Array.from({ length: 400 }, (_, i) => '|r' + i + '|').join('\n');
                const html = sednaUi.md.render(table);
                return [refs.length, links, (html.match(/<tr>/g) || []).length, html.includes('|r399|') ? 1 : 0];
            }
            """);

        Assert.Equal(400, result[1]);
        Assert.Equal(401, result[2]);
        Assert.Equal(0, result[3]);
    }

    [Fact]
    public async Task A_long_destination_renders_whole_and_an_unfinished_one_stays_fast()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var result = await page.EvaluateAsync<double[]>("""
            () => {
                const url = 'http://example.com/' + 'a'.repeat(100000);
                const html = sednaUi.md.render('[a](' + url + ')');
                const t = performance.now();
                sednaUi.md.render('[a]('.repeat(40000));
                return [html === '<p><a href="' + url + '" target="_blank" rel="noopener noreferrer">a</a></p>' ? 1 : 0, performance.now() - t];
            }
            """);

        Assert.Equal(1, result[0]);
        Assert.True(result[1] < 1500, $"an unfinished destination took {result[1]:0} ms");
    }

    [Fact]
    public async Task Line_separators_end_a_line_and_nothing_makes_the_parser_stand_still()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var result = await page.EvaluateAsync<string[]>("""
            () => {
                const bad = [];
                const same = (a, b) => { if (sednaUi.md.render(a) !== sednaUi.md.render(b)) bad.push(JSON.stringify(a) + ' reads differently from its newline form'); };
                same('>\u2028', '>\n'); same('>\u2029a', '>\na'); same('- a\u2028- b', '- a\n- b'); same('a\u2028b', 'a\nb');
                same('>\u2028'.repeat(5000), '>\n'.repeat(5000));
                // A seeded walk over the characters the block readers look at, with the line
                // separators among them: every source must come back, within a bound.
                const alphabet = ['>', '- ', '1. ', '[ ] ', '#', '```', '~~~', '|', '---', '===', ' ', '    ', '\t', '\n', '\u2028', '\u2029', '\r', '\u0085', 'a', '[a]: b', '*', '_'];
                let seed = 7;
                const next = () => (seed = (seed * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff;
                const slowest = { ms: 0, src: '' };
                for (let r = 0; r < 4000; r++) {
                    let src = '';
                    const len = 1 + Math.floor(next() * 40);
                    for (let k = 0; k < len; k++) src += alphabet[Math.floor(next() * alphabet.length)];
                    const t = performance.now();
                    try { sednaUi.md.render(src); } catch (e) { bad.push('threw on ' + JSON.stringify(src) + ': ' + e.message); }
                    const ms = performance.now() - t;
                    if (ms > slowest.ms) { slowest.ms = ms; slowest.src = src; }
                }
                if (slowest.ms > 500) bad.push(`${slowest.ms.toFixed(0)} ms on ${JSON.stringify(slowest.src)}`);
                return bad;
            }
            """);

        Assert.True(result.Length == 0, string.Join("\n", result));
    }

    [Fact]
    public async Task A_page_with_the_name_of_an_object_member_as_a_reference_label_renders_it_as_text()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var html = await page.EvaluateAsync<string[]>("""
            () => ['[constructor]', '[toString][]', '[x][valueOf]', '[hasOwnProperty]', '[\\_\\_proto\\_\\_]', '![constructor]', '[\\_\\_proto\\_\\_]: /a\n\n[\\_\\_proto\\_\\_]', '[constructor]: /a\n\n[constructor]']
                .map(src => sednaUi.md.render(src))
            """);

        Assert.Equal("<p>[constructor]</p>", html[0]);
        Assert.Equal("<p>[toString][]</p>", html[1]);
        Assert.Equal("<p>[x][valueOf]</p>", html[2]);
        Assert.Equal("<p>[hasOwnProperty]</p>", html[3]);
        Assert.Equal("<p>[__proto__]</p>", html[4]);
        Assert.Equal("<p>![constructor]</p>", html[5]);
        Assert.Contains("<a href=\"/a\"", html[6], StringComparison.Ordinal);
        Assert.Contains("<a href=\"/a\"", html[7], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Images_nested_as_deep_as_the_source_reads_do_not_overflow_the_stack()
    {
        if (NoBrowser) return;
        var page = await Open(Fixture);

        var html = await page.EvaluateAsync<string>("""
            () => { try { return sednaUi.md.render('!['.repeat(50000) + 'a' + '](x)'.repeat(50000)).slice(0, 12); }
                    catch (e) { return 'threw ' + e.name; } }
            """);

        Assert.Equal("<p><img src=", html);
    }
}
