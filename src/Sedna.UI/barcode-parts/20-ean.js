/* ── EAN-13 and EAN-8 ─────────────────────────────────────────────────────────
   ISO/IEC 15420, as written: seven or eight digits are an EAN-8, twelve or thirteen an
   EAN-13. The last digit checks the others. Left out, it is worked out; written, it has to
   be right — a wrong one is a number mistyped, and nothing is drawn.
   ─────────────────────────────────────────────────────────────────────────── */
const DIGITS = ['3211', '2221', '2122', '1411', '1132', '1231', '1114', '1312', '1213', '3112'];
/* An EAN-13's first digit has no bars: it says which of the left six are drawn mirrored. */
const MIRRORED = ['000000', '001011', '001101', '001110', '010011', '011001', '011100', '010101', '010110', '011010'];

/* The digits with their check digit, or null for what is not an EAN. */
function eanDigits(text) {
    const digits = text.replace(/[\s-]/g, '');
    if (!/^([0-9]{7,8}|[0-9]{12,13})$/.test(digits)) return null;
    const long = digits.length > 8, body = digits.slice(0, long ? 12 : 7);
    // Weighted three and one in turn, from the right.
    const sum = Array.from(body).reduceRight((total, d, i) => total + d * ((body.length - i) % 2 ? 3 : 1), 0);
    const whole = body + (10 - sum % 10) % 10;
    return digits.length === whole.length && digits !== whole ? null : whole;
}

function ean(text) {
    const whole = eanDigits(text);
    if (!whole) return null;
    const long = whole.length === 13, digits = Array.from(long ? whole.slice(1) : whole, Number);
    const mirrored = long ? MIRRORED[whole[0]] : '0000', half = digits.length / 2;
    const left = digits.slice(0, half).map((d, i) => (mirrored[i] === '1' ? Array.from(DIGITS[d]).reverse().join('') : DIGITS[d]));
    const right = digits.slice(half).map(d => DIGITS[d]);
    return Array.from('111' + left.join('') + '11111' + right.join('') + '111', Number);
}
