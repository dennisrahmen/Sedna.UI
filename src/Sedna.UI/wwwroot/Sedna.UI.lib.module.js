/* Sedna.UI — Blazor JavaScript initializer.
   ───────────────────────────────────────────────────────────────────────────
   Blazor finds and loads this file by its name; no app references it, and nothing
   outside Blazor runs it.

   It does two things. It tells Blazor that the events Sedna.UI.js dispatches carry
   data, so `@onsedna-drop` in a component receives a SednaDropEventArgs, and
   `@onsedna-graph-select` a SednaGraphNodeEventArgs, rather than an empty EventArgs.
   The events themselves are ordinary bubbling DOM events, and a page with no Blazor on
   it listens to them with addEventListener. And it tells the graph and the editor when
   Blazor has started, so one on a prerendered page starts once, in the markup the
   interactive render leaves, rather than in the prerendered markup it replaces.
   Nothing here calls into .NET.

   The C# half is the `EventHandlers` class in Sedna.UI.
   ─────────────────────────────────────────────────────────────────────────── */

const events = [
    'sedna-dragstart', 'sedna-drop', 'sedna-dragend',
    'sedna-graph-ready', 'sedna-graph-change', 'sedna-graph-select', 'sedna-graph-open', 'sedna-graph-hover',
    'sedna-graph-context', 'sedna-graph-connect', 'sedna-graph-edge', 'sedna-graph-expand', 'sedna-graph-collapse',
    'sedna-editor-ready', 'sedna-editor-change', 'sedna-editor-media', 'sedna-editor-mention', 'sedna-editor-file',
    'sedna-chart-select',
    'sedna-gantt-change', 'sedna-gantt-link', 'sedna-gantt-select',
    'sedna-follow', 'sedna-resize', 'sedna-countdown-end',
    'sedna-tree-expand', 'sedna-tree-collapse', 'sedna-tree-select', 'sedna-tree-check',
    'sedna-selection', 'sedna-popover-fill', 'sedna-listbox-select', 'sedna-transfer',
    'sedna-md-file',
    'sedna-qr-download', 'sedna-qr-error',
    'sedna-row-select', 'sedna-row-open', 'sedna-row-find', 'sedna-tile-columns',
    'sedna-name-save', 'sedna-name-cancel', 'sedna-dropzone',
];

/* The buttons of the reconnect and error bars, written by the app as
   `<button type="button" data-status-action="…">`:

     resume    keeps the reader's state: blazor.resumeCircuit(), and a reload only when that fails
     retry     blazor.reconnect(), then blazor.resumeCircuit(), and a reload only when both fail
     reload    reloads the page
     dismiss   hides the `#blazor-error-ui` bar the button is in

   They are wired here because the bars are shown when the circuit is gone, so a Blazor handler
   cannot run, and an inline `onclick` is blocked by a Content Security Policy without
   'unsafe-inline'. The object called is the one the framework handed this initializer; nothing
   looks for .NET. One delegated handler, so the markup can be written or re-rendered at any time. */
let framework = null;
let statusWired = false;

function reload() { location.reload(); }

const statusActions = {
    resume() {
        framework.resumeCircuit().then(ok => { if (!ok) reload(); }, reload);
    },
    retry() {
        framework.reconnect()
            .then(ok => ok || framework.resumeCircuit())
            .then(ok => { if (!ok) reload(); }, reload);
    },
    reload,
    dismiss(button) {
        const bar = button.closest('#blazor-error-ui');
        if (bar) bar.style.display = 'none';
    },
};

function wireStatusBars(blazor) {
    framework = blazor;
    if (statusWired) return;
    statusWired = true;
    document.addEventListener('click', event => {
        const button = event.target instanceof Element ? event.target.closest('[data-status-action]') : null;
        if (!button) return;
        const name = button.getAttribute('data-status-action');
        if (!Object.hasOwn(statusActions, name)) return;
        event.preventDefault();
        statusActions[name](button);
    });
}

let registered = false;

function register(blazor) {
    if (blazor) wireStatusBars(blazor);
    if (registered || !blazor) return;
    registered = true;
    for (const name of events) {
        // Blazor throws on a name registered twice, and an app may have registered one of
        // these itself before the library did — the way round a missing registration.
        // Theirs stays, the rest are still registered, and nothing stops the app starting.
        try {
            blazor.registerCustomEventType(name, {
                createEventArgs: event => Object.assign({}, event.detail)
            });
        } catch (err) { /* already registered by the app */ }
    }
}

function started() {
    // The surface loader holds every surface on a page carrying interactive markers, and
    // releases itself after a few seconds if this is never called.
    // A layout that does not load Sedna.UI.js, or a script that failed to load, still gets this
    // module from Blazor.
    const ui = window.sednaUi;
    if (!ui) return;
    ui.surfaces.release();
}

// Every hosting model calls a different one of these: a Blazor Web App `afterWebStarted`
// and then the one for the render mode that starts; a standalone WebAssembly app
// `afterWebAssemblyStarted` instead of `afterStarted` once the module exports it; a
// standalone Server app `afterStarted`, or `afterServerStarted` the same way. So each of
// them registers, and `register` runs once however many are called — a name registered
// twice throws. EventRegistrationTests holds the four exports and the event list.
export function afterWebStarted(blazor) { register(blazor); }
export function afterStarted(blazor) { register(blazor); started(); }

// A Blazor Web App's interactive render replaces what was prerendered once its circuit,
// or its WebAssembly runtime, has started.
export function afterServerStarted(blazor) { register(blazor); started(); }
export function afterWebAssemblyStarted(blazor) { register(blazor); started(); }
