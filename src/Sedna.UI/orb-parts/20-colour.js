/* ── Colour ───────────────────────────────────────────────────────────────────
   Three roles — the focal body, the moving dots, the orbit paths — read through a
   probe inside the orb, so its own tone, the variant, colour vision, contrast,
   forced colours and the app's brand all reach the canvas. The browser resolves
   whatever a role holds (a ramp step, a color-mix) to a colour, and ui._.channelsOf
   answers it as channels the renderer can fade.
   ─────────────────────────────────────────────────────────────────────────── */
const ROLES = ['body', 'dot', 'trail'];
/**
 * Reads the orb's three roles. Called when it starts and whenever anything that colours
 * it changes — never per frame. Each role keeps its channels, for the core's glow, and
 * the opaque colour as a string, which the renderer hands the canvas as it is: a string
 * built and parsed per dot was most of a frame's script.
 */
function readColours(o) {
    const probe = o.probe, out = {};
    for (const role of ROLES) {
        const c = window.sednaUi._.channelsOf(`var(--orb-${role})`, probe) || [0, 0, 0, 0];
        c.css = `rgb(${c[0]},${c[1]},${c[2]})`;
        out[role] = c;
    }
    o.colours = out;
}
