/* ── Code 128 ─────────────────────────────────────────────────────────────────
   ISO/IEC 15417, as written. Three character sets share one table of patterns: A holds
   capitals and control characters, B capitals and small letters, C two digits at once. The
   text is encoded in the fewest symbols, changing set where that pays for itself.

   A symbol is six widths, bar and space in turn, eleven modules in all; the stop has a
   seventh. Both encoders return their widths as one array that starts with a bar.
   ─────────────────────────────────────────────────────────────────────────── */
const PATTERNS = ('212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 '
    + '123122 123221 223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 '
    + '232121 111323 131123 131321 112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 '
    + '313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 '
    + '111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 '
    + '111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 '
    + '114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112').split(' ');

const SHIFT = 98, START = 103, STOP = 106;
/* What changes to a set, from any of the others. */
const TO = [101, 100, 99];
const PAIR = /^[0-9]{2}$/;

/* A character's value in set A (0) or B (1), or -1 where the set does not hold it. */
function valueIn(set, code) {
    if (code >= 32 && code < 96) return code - 32;
    if (set === 0) return code < 32 ? code + 64 : -1;
    return code >= 96 && code < 128 ? code - 32 : -1;
}

/* The text's widths, or null for a character Code 128 does not hold. */
function code128(text) {
    const n = text.length;
    // From the end: the fewest symbols for the rest of the text in each set, and the first step there.
    const cost = new Array(n + 1), step = new Array(n + 1);
    cost[n] = [0, 0, 0];
    for (let i = n - 1; i >= 0; i--) {
        const code = text.charCodeAt(i);
        const stay = [Infinity, Infinity, Infinity], how = [null, null, null];
        for (const set of [0, 1]) {
            const own = valueIn(set, code), other = valueIn(1 - set, code);
            if (own >= 0) { stay[set] = 1 + cost[i + 1][set]; how[set] = { values: [own], next: i + 1, set }; }
            else if (other >= 0) { stay[set] = 2 + cost[i + 1][set]; how[set] = { values: [SHIFT, other], next: i + 1, set }; }
        }
        if (PAIR.test(text.slice(i, i + 2))) { stay[2] = 1 + cost[i + 2][2]; how[2] = { values: [Number(text.slice(i, i + 2))], next: i + 2, set: 2 }; }
        cost[i] = stay.slice();
        step[i] = how.slice();
        for (const set of [0, 1, 2]) for (const to of [0, 1, 2]) {
            if (1 + stay[to] < cost[i][set]) { cost[i][set] = 1 + stay[to]; step[i][set] = { values: [TO[to]], next: i, set: to }; }
        }
    }
    const least = Math.min(...cost[0]);
    if (!n || least === Infinity) return null;
    // B first among equals: it is the set most readers' own examples start with.
    let set = [1, 2, 0].find(s => cost[0][s] === least);
    const values = [START + set];
    for (let i = 0; i < n;) {
        const s = step[i][set];
        values.push(...s.values);
        i = s.next;
        set = s.set;
    }
    values.push(values.reduce((sum, v, i) => sum + v * Math.max(1, i), 0) % 103, STOP);
    return Array.from(values.map(v => PATTERNS[v]).join(''), Number);
}
