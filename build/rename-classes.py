#!/usr/bin/env python3
"""Apply the renames between two Sedna.UI releases to an app's own files.

    python3 -I rename-classes.py --from 0.27.0 [--to 0.28.0] [--dry-run] [--maps DIR] PATH...

Reads every rename map (docs/renames/<version>.json, described in docs/renames/README.md) whose
release is newer than --from and not newer than --to (default: the newest map), follows each old
name through all of them to the name it has at the end, and rewrites the files under each PATH:

    markup    .razor .cshtml .html .htm
    styles    .css .scss .less
    code      .cs .js .mjs .ts

A directory is walked, skipping bin/, obj/, node_modules/, wwwroot/lib/ and *.min.css, *.min.js,
*.g.cs. --exclude names a folder or a file pattern to leave out as well.

What is rewritten, and nothing else:

  * a class in a class attribute, in a component attribute whose name ends in Class, in a selector,
    and in a string of C# or JavaScript that is a class list: one assigned to such a name or
    handed to a call that takes one, or several words of which another is a class of the library;
  * a token in a stylesheet, a style attribute or a string that is the token;
  * an attribute on an element, in an attribute selector or in a string that is its name;
  * the id a <use href="#..."> of a state illustration points at;
  * a member of the sednaUi global.

A class is replaced whole, never as a prefix. One old class can become two: two words in a class
list, one compound selector in a stylesheet. A class already there is not written twice. A class
that became an attribute is taken out of the class list and the attribute is written on the element.

What the script cannot decide it leaves alone and names with its file and line: a name a release
removed (with what to use instead), a class completed at run time (badge-@tone), a string that may
be a class, a C# member, and every place where the name stands as an id, an address or text.
Running it twice changes nothing.

--dry-run writes nothing and prints a unified diff of what would change. A file that is not UTF-8
is named and left alone, and the exit code is then 1. --findings prints every place found as one
JSON line and writes nothing.

The maps are found beside this script: tooling/renames/ in the NuGet package, docs/renames/ in the
repository. --maps names another directory. --history names the class history, which knows the
library's classes; it is found beside the script as well. The class check in the app's build reads
the same maps by the same rules (src/Sedna.UI/Tooling/NameScanner.cs).
"""
import argparse
import bisect
import difflib
import fnmatch
import json
import os
import re
import sys

MARKUP = (".razor", ".cshtml", ".html", ".htm")
RAZOR = (".razor", ".cshtml")
STYLES = (".css", ".scss", ".less")
CODE = (".cs", ".js", ".mjs", ".ts")
SKIP_DIRS = {"bin", "obj", "node_modules", ".git"}
SKIP_FILES = ("*.min.css", "*.min.js", "*.g.cs")
KINDS = ("class", "token", "attribute", "id", "csharp", "script")
HISTORY_KINDS = {"classes": "class", "tokens": "token", "csharp": "csharp"}
VERSION = re.compile(r"^\d+\.\d+\.\d+$")


def version_key(text):
    return tuple(int(p) for p in text.split("."))


# ── The maps ─────────────────────────────────────────────────────────────────────────
# RenameMaps.cs is the same in C#.

class Name:
    """One old name and what it is after every release in the range."""

    def __init__(self, kind, old, release, on=()):
        self.kind, self.old, self.release, self.on = kind, old, release, frozenset(on)
        self.new, self.attributes, self.advice = [], [], []
        self.removed = self.changed = False

    @property
    def renamed(self):
        return not self.removed and not self.changed

    def describe(self):
        what = {"class": "the class", "token": "the token", "attribute": "the attribute", "id": "the id",
                "csharp": "the C# member", "script": "the script member"}[self.kind]
        who = "Sedna.UI" + (" " + self.release if self.release else "")
        shown = f"{what} '{self.old}'"
        if self.changed:
            text = f"{who} changed {shown}"
        elif self.removed:
            text = f"{who} removed {shown}"
            if not self.advice:
                return text + ". The release notes say what to use instead."
        elif self.new:
            text = f"{who} renamed {shown} to '{' '.join(self.new)}'"
            if self.attributes:
                text += f" and the attribute '{' '.join(self.attributes)}'"
        else:
            text = f"{who} replaced {shown} with the attribute '{' '.join(self.attributes)}'"
        return ". ".join([text] + [a.rstrip(".") for a in self.advice]) + "."


class Names:
    """Every old name in the range, by kind, and the classes the library has or had."""

    def __init__(self, maps, history, inside):
        self.by_kind = {k: {} for k in KINDS}
        # A name that is the library's only beside certain classes: a class, or an attribute with a value.
        self.beside = {}
        self.current = set(history.get("classes", {}))
        self.known = set(self.current)
        order = sorted(maps, key=lambda m: version_key(m["release"]))
        entries = [(i, m["release"], c) for i, m in enumerate(order) for c in m["changes"]]
        later = {}
        for i, release, c in entries:
            later.setdefault((c["kind"], c["old"]), []).append((i, c))
        for i, release, c in entries:
            if c["kind"] == "class":
                self.known.add(c["old"])
                self.known.update(c.get("new", ()))
            if not inside(release):
                continue
            name = Name(c["kind"], c["old"], release, c.get("on", ()))
            self._follow(name, i, c, later, inside, order)
            if name.on:
                self.beside.setdefault((c["kind"], c["old"]), []).append(name)
            else:
                self.by_kind[c["kind"]].setdefault(c["old"], name)
        for section, kind in HISTORY_KINDS.items():
            for old, when in history.get("removed", {}).get(section, {}).items():
                if kind == "class":
                    self.known.add(old)
                if old in self.by_kind[kind] or (when["removed"] and not inside(when["removed"])):
                    continue
                # A member of a type that went is said once, with the type.
                if kind == "csharp" and "." in old and old.split(".")[0] in history["removed"][section]:
                    continue
                if any(c["kind"] == kind and c["old"] == old for _, _, c in entries):
                    continue
                name = Name(kind, old, when["removed"] or "")
                name.removed = True
                self.by_kind[kind][old] = name
        # An attribute can be old with one value only: name -> [(value or None, Name)].
        self.attributes = {}
        for name in [n for (kind, _), names in self.beside.items() if kind == "attribute" for n in names] \
                + list(self.by_kind["attribute"].values()):
            attribute, _, value = name.old.partition("=")
            self.attributes.setdefault(attribute, []).append((value or None, name))
        self._words = {old for kind in ("class", "token", "id") for old in self.by_kind[kind]}
        self._words.update(old for kind, old in self.beside if kind == "class")
        for attribute in self.attributes:
            self._words.update((attribute, camel(attribute)))
        # "ISednaUi.RevealAsync" is looked for as RevealAsync in a file that names the type.
        self.members = {}
        for old, name in self.by_kind["csharp"].items():
            holder, _, member = old.rpartition(".")
            self.members.setdefault(member, []).append((holder or None, name))
        self._words.update(self.members)
        self._paths = [set(old.split(".")) for old in self.by_kind["script"]]

    def _follow(self, name, i, change, later, inside, order):
        if "removed" in change:
            name.removed = True
            name.advice.append(change["removed"])
            return
        if "changed" in change:
            name.changed = True
            name.advice.append(change["changed"])
            return
        if change.get("note"):
            name.advice.append(change["note"])
        siblings = change.get("new", [])
        steps = [(change["kind"], n) for n in siblings]
        if "attribute" in change:
            steps.append(("attribute", change["attribute"]))
        for kind, new in steps:
            follow = next(((j, c) for j, c in self._later(later, kind, new) if j > i and inside(order[j]["release"])
                           and "changed" not in c
                           and (not c.get("on") or set(c["on"]) & set(siblings))), None)
            if follow:
                self._follow(name, follow[0], follow[1] if kind != "attribute" or "=" in follow[1]["old"]
                             else valued(follow[1], new), later, inside, order)
            elif kind == "attribute" and name.kind != "attribute":
                name.attributes.append(new)
            elif new not in name.new:
                name.new.append(new)

    @staticmethod
    def _later(later, kind, new):
        found = list(later.get((kind, new), ()))
        if kind == "attribute" and "=" in new:
            found += later.get((kind, new.partition("=")[0]), ())
        return sorted(found, key=lambda f: f[0])

    def old_class(self, word, others):
        """What became of a class that stands beside others, or None."""
        name = self.by_kind["class"].get(word)
        return next((n for n in self.beside.get(("class", word), ()) if n.on & others), name)

    def wanted(self, text):
        """Whether a file holds a name, or the beginning of one, at all: most files hold none."""
        words = set(IDENT.findall(text))
        return (not self._words.isdisjoint(words) or any(path <= words for path in self._paths)
                or any(w.endswith("-") and self.starting(w)[0] for w in words))

    def starting(self, prefix):
        """The old classes a class completed at run time can be, and whether most of them are old."""
        if len(prefix) < 2 or not prefix.endswith("-"):
            return [], False
        def of(names):
            return [n for n in names if n.startswith(prefix) and len(n) > len(prefix)
                    and (prefix.endswith("--") or n[len(prefix)] != "-")]
        old = sorted(of(n.old for n in self.by_kind["class"].values() if not n.changed))
        return old, len(old) > len(of(self.current))


def camel(attribute):
    """"data-follow-resume" as a script reads it from dataset: followResume."""
    return re.sub(r"-([a-z])", lambda m: m.group(1).upper(), re.sub(r"^data-", "", attribute))


def valued(change, new):
    """A rename of a bare attribute, applied to one written with a value."""
    value = new.partition("=")[2]
    if "new" not in change or not value:
        return change
    return dict(change, new=[n if "=" in n else f"{n}={value}" for n in change["new"]])


# ── The scanner ──────────────────────────────────────────────────────────────────────
# Where a name is written. NameScanner.cs is the same in C#, and the fixture app in
# src/Sedna.UI.Tests/Packaging/RenameFixture/ holds the two to one answer.

# What a place is: a use of the name; a string that may be a class; a class completed at run
# time; or the name in an id, an address or text, which only this script's report lists.
USE, MAYBE, BUILT, TEXT = "use", "maybe", "built", "text"

HOLE = "\x01"     # stands in a string or an attribute for what an expression puts there
IDENT = re.compile(r"[\w-]+")
WORD = re.compile(r"\S+")
PLAIN = re.compile(r"-?[A-Za-z_][\w-]*$")
TAG = re.compile(r"[A-Za-z][\w:.-]*")
MARKUP_IN_STRING = re.compile(r"<[A-Za-z]")
ATTRIBUTE_NAME = re.compile(r"""[^\s=>"'/]+""")
UNQUOTED = re.compile(r"[^\s>]+")
CONTROL = re.compile(r"(?:if|for|foreach|while|switch|using|lock|try|do)\b")
CONTINUED = re.compile(r"\s*(?:else\s+if|else|catch|finally|while)\b")
CODE_BLOCK = re.compile(r"(?:code|functions)\s*(?=\{)")
VOID = {"area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"}
CHAR = re.compile(r"'(?:\\[^\n']+|\\'|[^'\\\n])'")
STRING_PREFIX = re.compile(r'[$@]+"')
REGEX = re.compile(r"/(?![*/])(?:\\.|\[(?:\\.|[^\]\\\n])*\]|[^/\\\n\[])+/[a-z]*")
CODE_IDENT = re.compile(r"[A-Za-z_$][\w$]*")
SELECTOR = re.compile(r"""\s*[.\[][\w\s.#>+~,:()\[\]="'*^$|\\\x01-]+$""")
SCRIPT_PATH = re.compile(r"\bsednaUi(?:\.[\w$]+)+")
DATASET = re.compile(r"\.([A-Za-z]\w*)")
BRACKET = re.compile(r"""\[\s*([\w-]+)\s*(?:([~|^$*]?=)\s*(?:\\?"([^"\]\\]*)\\?"|\\?'([^'\]\\]*)\\?'|([\w-]+))\s*)?[iIsS]?\s*\]""")
BEFORE = re.compile(r"(?:[\w-]*(?:\.[\w-]+|\[[^\]\n]*\]|::?[\w-]+)*)$")
AFTER = re.compile(r"(?:\.[\w-]+|\[[^\]\n]*\]|::?[\w-]+)*")
CLASS_IN_COMPOUND = re.compile(r"\.([\w-]+)")

# What a string is, by the name it is assigned to or the call it is handed to.
CLASS_NAME = re.compile(r"(?:class|classes|classname|classnames|classlist|css)$", re.I)
OTHER_NAME = re.compile(r"(?:id|ids|name|names|key|route|url|uri|href|path|src|slug|anchor|fragment|file|title|text"
                        r"|label|message|ref|for|page)$", re.I)
CLASS_KEYS = {"class", "classname"}
KEYED = re.compile(r"\s*(?:\]\s*=|,|:)[^,;]*$")
ELSE_ARM = re.compile(r"\s*:\s*$")
CLASS_LIST_CALL = re.compile(r"class(?:list|names)\s*\??\.\s*\w+$", re.I)
ATTRIBUTE_CALL = re.compile(r"(?:^attr|[aA]ttribute(?:Async|NS)?)$")
SELECTOR_CALL = re.compile(r"(?:^[qQ]uerySelector(?:All)?|^[cC]losest|^[mM]atches|^is|^[fF]ind(?:All)?|^filter|^not|^\$|^jQuery"
                           r"|^[lL]ocator)$")
OTHER_CALL = re.compile(r"(?:(?:ById|Async|Section)|^(?:Navigate|NavigateTo|Map\w*|Log\w*|Write\w*|Get\w*|Set\w*|nameof|Equals"
                        r"|[sS]tartsWith|[eE]ndsWith|[cC]ontains|[iI]ncludes|[iI]ndexOf|getItem|setItem|ContainsKey|TryGetValue))$")
PASSING_CALL = re.compile(r"(?:|if|while|return|switch|foreach|for|await|typeof|and|or|not|when|in|[jJ]oin|[cC]oncat|Format|Trim)$")
ASSIGNED = re.compile(r"([\w$]+)\s*(?:\?\?|\|\||&&|\+)?$")
COMPARED_BEFORE = re.compile(r"(?:[=!]=|\b(?:case|is|not|or))$")
COMPARED_AFTER = re.compile(r"(?:[=!]=|=>)")
SWITCH = re.compile(r"\bswitch$")


class Finding:
    __slots__ = ("start", "end", "kind", "old", "state", "name", "form", "extra")

    def __init__(self, start, end, kind, old, state, name, form, extra):
        self.start, self.end, self.kind, self.old, self.state = start, end, kind, old, state
        self.name, self.form, self.extra = name, form, extra


class Literal:
    """A string: from its prefix to past its quote, its content, and the holes in the content."""

    def __init__(self, open_, start, end, close, holes, escape):
        self.open, self.start, self.end, self.close = open_, start, end, close
        self.holes, self.escape = holes, escape
        self.content = self.where = ""


class Scanner:
    def __init__(self, text, path, names):
        self.text, self.names, self.found, self.shift = text, names, {}, 0
        if not names.wanted(text):
            return
        lower = path.lower()
        if lower.endswith(MARKUP):
            self.markup(text, 0, len(text), lower.endswith(RAZOR))
        elif lower.endswith(STYLES):
            self.styles(text, 0, len(text), not lower.endswith(".css"))
        else:
            self.code(text, 0, len(text), lower.endswith(".cs"), False)

    def results(self):
        return [self.found[k] for k in sorted(self.found)]

    def add(self, start, end, kind, state, name, form="", extra=None, old=None):
        """The first answer for a place stands: the outer reading knows more than the inner one."""
        start, end = start + self.shift, end + self.shift
        self.found.setdefault((start, kind), Finding(start, end, kind, old or name.old, state, name, form, extra))

    def inside(self, offset, scan, content, *arguments):
        """Runs a scan over a stretch of the text whose holes are blanked, at its own place."""
        self.shift += offset
        try:
            return scan(content, 0, len(content), *arguments)
        finally:
            self.shift -= offset

    # ── A list of classes ──

    def class_list(self, t, a, b, state, form="list", extra=None, joined=(False, False)):
        """Every old class among the words of t[a:b]; a word that touches a hole is built."""
        words = [(m.start(), m.group(0)) for m in WORD.finditer(t, a, b)]
        extra = extra or [a]           # one object for the list, which groups its words
        whole = {w for _, w in words if HOLE not in w}
        for at, word in words:
            name = self.names.old_class(word, whole)
            if joined[0] and at == a:
                continue
            if joined[1] and at + len(word) == b:
                self.built(at, word)
            elif HOLE in word:
                self.built(at, word[:word.index(HOLE)])
            elif name:
                self.add(at, at + len(word), "class", state, name, form, extra)

    def built(self, at, prefix):
        old, most = self.names.starting(prefix)
        if old:
            self.add(at, at + len(prefix), "class", BUILT, self.names.by_kind["class"][old[0]], "", most, prefix)

    def plain_text(self, t, a, b):
        """Old names in prose, an id or an address: named in the report, never changed."""
        for m in IDENT.finditer(t, a, b):
            word = m.group(0)
            if "-" not in word:
                continue       # an ordinary word of the language
            for kind in ("class", "token"):
                name = self.names.by_kind[kind].get(word)
                if name:
                    self.add(m.start(), m.end(), kind, TEXT, name)

    # ── Styles ──

    def styles(self, t, a, b, nested, quoted=False):
        i = a
        while i < b:
            c = t[i]
            if t.startswith("/*", i):
                i = past(t, "*/", i + 2, b)
            elif nested and t.startswith("//", i):
                i = past(t, "\n", i, b)
            elif c in "\"'":
                i = past_quote(t, i, b)
            elif c == "[":
                m = BRACKET.match(t, i, b)
                if m:
                    self.bracket(t, a, b, m, quoted)
                i = m.end() if m else i + 1
            elif c == ".":
                m = IDENT.match(t, i + 1, b)
                if not m or m.group(0)[0].isdigit():
                    i += 1
                    continue
                self.selector(t, a, b, i, m, nested, quoted)
                i = m.end()
            else:
                m = IDENT.match(t, i, b)
                if not m:
                    i += 1
                    continue
                name = self.names.by_kind["token"].get(m.group(0))
                if name:
                    self.add(m.start(), m.end(), "token", USE, name, "plain")
                i = m.end()
                if m.group(0).lower() == "url" and t.startswith("(", i):
                    i = past(t, ")", i, b)

    def selector(self, t, a, b, dot, m, nested, quoted):
        word, end = m.group(0), m.end()
        if end < b and (t.startswith("#{", end) or t.startswith("@{", end) or t[end] == HOLE):
            self.built(m.start(), word)
            return
        compound = compound_around(t, a, b, dot, end)
        beside = frozenset(CLASS_IN_COMPOUND.findall(compound))
        name = self.names.old_class(word, beside)
        if not name:
            return
        line = t[max(a, t.rfind("\n", a, dot) + 1):dot]
        form = "extend" if nested and "@extend" in line else "selector"
        self.add(m.start(), end, "class", USE, name, form, (beside, compound, quoted))

    def bracket(self, t, a, b, m, quoted):
        attribute, operator = m.group(1), m.group(2)
        group = next((g for g in (3, 4, 5) if m.group(g) is not None), 0)
        value = m.group(group) if group else None
        if attribute == "class":
            word = (value or "").strip()
            at = m.start(group) + (value or "").find(word)
            name = self.names.by_kind["class"].get(word)
            if name:
                self.add(at, at + len(word), "class", USE if operator == "~=" else MAYBE, name, "bracket",
                         (m.start() + self.shift, m.end() + self.shift, quoted))
            elif operator in ("*=", "^="):
                self.built(at, word)
            return
        beside = None
        for old_value, name in self.names.attributes.get(attribute, ()):
            if name.on and beside is None:
                beside = set(CLASS_IN_COMPOUND.findall(compound_around(t, a, b, m.start(), m.end())))
            if (not name.on or name.on & beside) and (old_value is None or old_value == value):
                span = (m.start(group) + self.shift, m.end(group) + self.shift) if group else None
                self.add(m.start(1), m.end(1), "attribute", USE, name, "attribute", (span, False))

    # ── Markup ──

    def markup(self, t, a, b, razor, element=False, escape=None):
        """The text and the tags of t[a:b]. With element, one element alone; answers where it ends."""
        depth, i = 0, a
        while i < b:
            if t.startswith("<!--", i):
                i = past(t, "-->", i, b)
            elif razor and t.startswith("@*", i):
                i = past(t, "*@", i, b)
            elif t.startswith("</", i):
                i = past(t, ">", i, b)
                depth -= 1
                if element and depth <= 0:
                    return i
            elif t[i] == "<" and TAG.match(t, i + 1, b):
                tag, i, closed = self.tag(t, i, b, razor, escape)
                lower = tag.lower()
                if lower in ("style", "script") and not closed:
                    end = t.lower().find("</" + lower, i, b)
                    end = b if end < 0 else end
                    if lower == "style":
                        self.styles(t, i, end, False)
                    else:
                        self.code(t, i, end, False, False)
                    i = end
                if not closed and tag not in VOID:
                    depth += 1
                elif element and depth == 0:
                    return i
            elif razor and t[i] == "@":
                i = self.transition(t, i, b)
            else:
                m = IDENT.match(t, i, b)
                if m:
                    self.plain_text(t, i, m.end())
                i = m.end() if m else i + 1
        return b

    def transition(self, t, i, b):
        """Past what an @ in the text of a page starts: a block, an expression, or nothing."""
        n = i + 1
        if i > 0 and (t[i - 1].isalnum() or t[i - 1] in "_-"):
            return n
        if t.startswith("@", n):
            return n + 1
        if t.startswith("{", n):
            return self.code(t, n + 1, b, True, True, "}")
        block = CODE_BLOCK.match(t, n, b)
        if block:
            return self.code(t, block.end() + 1, b, True, True, "}")
        control = CONTROL.match(t, n, b)
        if not control:
            return self.expression(t, i, b, False, False)
        at = control.end()
        while True:
            at = past_space(t, at, b)
            if t.startswith("(", at):
                at = past_space(t, self.code(t, at + 1, b, True, True, ")"), b)
            if not t.startswith("{", at):
                return at
            at = self.code(t, at + 1, b, True, True, "}")
            more = CONTINUED.match(t, at, b)
            if not more:
                return at
            at = more.end()

    def expression(self, t, i, b, in_class, in_use):
        """Past "@(...)" or "@name.Member(...)[...]", reading what is inside its brackets."""
        start = i + 1
        if t.startswith("(", start):
            return self.code(t, start + 1, b, True, True, ")", in_class, "", in_use)
        i = start
        while i < b:
            if t[i] in "([" and i > start:
                call = t[start:i] if t[i] == "(" else ""
                i = self.code(t, i + 1, b, True, True, ")" if t[i] == "(" else "]", in_class, call, in_use)
            elif is_word(t[i]) or (t[i] == "." and i + 1 < b and is_word(t[i + 1])):
                i += 1
            else:
                break
        return i

    def tag(self, t, start, b, razor, escape):
        """One start tag from its "<": its name, where it ends, and whether it closes itself."""
        m = TAG.match(t, start + 1, b)
        tag, i, closed, attributes = m.group(0), m.end(), False, []
        while True:
            i = past_space(t, i, b)
            if i >= b:
                break
            if t[i] == ">":
                i += 1
                break
            if t.startswith("/>", i):
                i, closed = i + 2, True
                break
            if razor and t.startswith("@*", i):
                i = past(t, "*@", i, b)
                continue
            if razor and t.startswith("@(", i):
                i = self.expression(t, i, b, False, False)
                continue
            m = ATTRIBUTE_NAME.match(t, i, b)
            if not m:
                i += 1
                continue
            name, at, i = m.group(0), i, m.end()
            equals = past_space(t, i, b)
            if not t.startswith("=", equals) or equals >= b:
                attributes.append((name, at, None))
                continue
            i = past_space(t, equals + 1, b)
            quote = escape if escape and t.startswith(escape, i) else t[i] if i < b and t[i] in "\"'" else ""
            first = i + len(quote)
            value, end = self.value(t, first, b, quote, razor, name, tag)
            i = min(b, end + len(quote))
            attributes.append((name, at, (first, end, value, i)))
        self.attributes(t, tag, start, attributes, bool(escape))
        return tag, i, closed

    def value(self, t, i, b, quote, razor, name, tag):
        """An attribute's value up to its quote, with a hole for each Razor expression, and its end."""
        if not quote and not (razor and t.startswith("@", i)):
            m = UNQUOTED.match(t, i, b)
            return (m.group(0), m.end()) if m else ("", i)
        if quote == "'" and razor and name.startswith("@"):
            # An event or a directive whose value is C# as it stands.
            end = t.find("'", i, b)
            end = b if end < 0 else end
            self.code(t, i, end, True, True)
            return HOLE * (end - i), end
        in_class = is_class_attribute(name)
        in_use = tag.lower() == "use" and name.lower() in ("href", "xlink:href")
        read = []
        while i < b and not (quote and t.startswith(quote, i)):
            if razor and t[i] == "@" and not t.startswith("@@", i):
                end = self.expression(t, i, b, in_class, in_use)
                read.append(HOLE * (end - i))
                i = end
                if not quote:
                    break
            else:
                step = 2 if razor and t[i] == "@" else 1
                read.append(t[i:i + step])
                i += step
        return "".join(read), i

    def attributes(self, t, tag, start, attributes, in_string):
        on, written = set(), {}
        for name, _, value in attributes:
            written[name.lower()] = value[2] if value else None
            if value and name.lower() == "class":
                on = {w for w in value[2].split() if HOLE not in w}
        for name, at, value in attributes:
            lower = name.lower()
            for old_value, change in self.names.attributes.get(name, ()):
                if change.on and not change.on & on:
                    continue
                if old_value is not None and (value is None or value[2] != old_value):
                    continue
                span = (value[0] + self.shift, value[1] + self.shift) if value else None
                self.add(at, at + len(name), "attribute", USE, change, "attribute", (span, True))
            if value is None:
                continue
            first, _, content, past_value = value
            if is_class_attribute(name):
                form = "attribute" if lower == "class" and not in_string else "list"
                self.inside(first, self.class_list, content, USE, form, [written, past_value + self.shift])
            elif lower.endswith("style") and "-" not in name:
                self.inside(first, self.styles, content, False)
            elif tag.lower() == "use" and lower in ("href", "xlink:href"):
                if content.startswith("#"):
                    self.symbol(t, start, first + 1, content[1:])
            elif lower.startswith("on") and name == lower and HOLE not in content:
                self.inside(first, self.code, content, False, False)      # an event attribute of HTML
            else:
                self.inside(first, self.plain_text, content)

    def symbol(self, t, start, at, symbol):
        """The id a <use> points at, inside a state illustration whose symbol the library writes."""
        name = self.names.by_kind["id"].get(symbol)
        if not name:
            return
        svg = t.rfind("<svg", 0, start)
        if svg < 0 or "state-art" not in t[svg:past(t, ">", svg, len(t))]:
            return
        # A page that declares a symbol of that id points at its own.
        if not re.search(r"""<symbol\b[^>]*\bid\s*=\s*["']""" + re.escape(symbol) + r"""["']""", self.text):
            self.add(at, at + len(symbol), "id", USE, name, "plain")

    # ── C# and JavaScript ──

    def code(self, t, a, b, cs, razor, until="", in_class=False, call="", in_use=False):
        """C# or JavaScript from a to the bracket that closes it, or to b; answers where it ends."""
        literals, blanks, depth, i = [], [], 0, a
        last = ""                      # the last piece of code read: a name, or one other character
        stop = after = b
        while i < b:
            c, end = t[i], 0
            if c.isspace():
                i += 1
                continue
            if t.startswith("//", i):
                end = past(t, "\n", i, b)
            elif t.startswith("/*", i):
                end = past(t, "*/", i + 2, b)
            elif razor and t.startswith("@*", i):
                end = past(t, "*@", i + 2, b)
            if end:
                blanks.append((i, end, " "))
                i = end
                continue
            if c == "'" and cs:
                m = CHAR.match(t, i, b)
                end = m.end() if m else i + 1
                blanks.append((i, end, " "))
                i, last = end, "'"
            elif c in "\"'`" or (cs and c in "$@" and STRING_PREFIX.match(t, i, b)):
                literal = read_literal(t, i, b, cs)
                end = literal.close if literal else i + 1
                if literal:
                    literals.append(literal)
                blanks.append((i, end, '"'))
                i, last = end, '"'
            elif c == "/" and not cs and (last in ("", "return") or last in "(,=:[!&|?{};+") and REGEX.match(t, i, b):
                end = REGEX.match(t, i, b).end()
                blanks.append((i, end, " "))
                i, last = end, '"'
            elif razor and c == "<" and (last == "" or last in "@{};:>") and TAG.match(t, i + 1, b):
                end = self.markup(t, i, b, True, True)
                blanks.append((i, end, ";"))
                i, last = end, ";"
            elif until and c in "([{":
                depth, last = depth + 1, c
                i += 1
            elif until and c in ")]}":
                if depth == 0:
                    stop, after = i, i + 1
                    break
                depth, last = depth - 1, c
                i += 1
            else:
                m = CODE_IDENT.match(t, i, b)
                if m:
                    self.identifier(t, m, cs)
                last = m.group(0) if m else c
                i = m.end() if m else i + 1

        if not literals:
            return after
        mask = list(t[a:stop])
        for first, end, char in blanks:
            mask[first - a:end - a] = char * (end - first)
        mask = "".join(mask)
        previous = None
        for literal in literals:
            content = t[literal.start:literal.end]
            for first, end, _ in literal.holes:
                content = content[:first - literal.start] + HOLE * (end - first) + content[end - literal.start:]
            literal.content = content
            literal.where, joined = context(mask, literal.open - a, literal.close - a, previous, a, in_class, call)
            classy = self.judge(t, literal, joined, in_use)
            for first, end, inner in literal.holes:
                self.code(t, inner, max(inner, end - 1), cs, razor, "", classy)
            previous = literal
        return after

    def judge(self, t, literal, joined, in_use):
        """Reads one string by what it is; answers whether it is a list of classes."""
        content, where, at = literal.content, literal.where, literal.start
        word = content.strip()
        if MARKUP_IN_STRING.search(content):
            self.inside(at, self.markup, content, False, False, literal.escape)
            return False
        if in_use and content.startswith("#"):
            self.symbol(t, literal.open, at + 1, content[1:])
            return False
        if where == "selector" or (where in ("", "name") and SELECTOR.match(content)):
            self.inside(at, self.styles, content, False, True)
            return False
        self.other_names(content, at, word, where)
        if where in ("class", "tokens", "token"):
            # classList takes one class to an argument, and only add and remove take several.
            self.inside(at, self.class_list, content, USE, "list" if where == "class" else where, None, joined)
            return True
        words = content.split()
        classes = self.names.by_kind["class"]
        plain = words and all(HOLE in w or PLAIN.match(w) for w in words)
        if plain and where == "":
            known = sum(1 for w in words if w in self.names.known)
            open_ = any(HOLE in w for w in words) or joined[1]
            if len(words) > 1 and (known > 1 or (known == 1 and open_)):
                self.inside(at, self.class_list, content, USE, "list", None, joined)
                return True
            # A lone word without a hyphen is a word of the language, and so are several.
            if any("-" in w for w in words) and (len(words) == 1 or any("-" in w and w not in classes for w in words)):
                self.inside(at, self.class_list, content, MAYBE, "list", None, joined)
                return False
        self.inside(at, self.plain_text, content)
        return False

    def other_names(self, content, at, word, where):
        """The names a string can hold that are no class: a token, an attribute, a script member."""
        start = at + content.find(word)
        for m in IDENT.finditer(content):
            name = self.names.by_kind["token"].get(m.group(0))
            if name and (m.group(0) == word or content[:m.start()].rstrip().endswith("var(")
                         or content[m.end():].lstrip().startswith(":")):
                self.add(at + m.start(), at + m.end(), "token", USE, name, "plain")
        if "-" in word:
            for old_value, name in self.names.attributes.get(word, ()):
                if old_value is None and not name.on:
                    self.add(start, start + len(word), "attribute", USE, name, "attribute", (None, False))
        m = SCRIPT_PATH.match(word)
        if m and m.end() == len(word):
            self.script(m.group(0), start)

    def script(self, path, at):
        while "." in path:
            name = self.names.by_kind["script"].get(path)
            if name:
                self.add(at, at + len(path), "script", USE, name, "plain")
                return
            path = path.rpartition(".")[0]

    def identifier(self, t, m, cs):
        word = m.group(0)
        if cs:
            for holder, name in self.names.members.get(word, ()):
                if holder is None:
                    self.add(m.start(), m.end(), "csharp", USE, name)
                elif t[max(0, m.start() - 80):m.start()].rstrip().endswith("."):
                    # Another type can have a member of that name: the file has to name the library's.
                    named = re.search(r"\b" + re.escape(holder) + r"\b", self.text)
                    self.add(m.start(), m.end(), "csharp", USE if named else TEXT, name)
        elif word == "sednaUi":
            path = SCRIPT_PATH.match(t, m.start())
            if path:
                self.script(path.group(0), m.start())
        elif word == "dataset":
            field = DATASET.match(t, m.end())
            if field:
                attribute = "data-" + re.sub("[A-Z]", lambda u: "-" + u.group(0).lower(), field.group(1))
                for old_value, name in self.names.attributes.get(attribute, ()):
                    if old_value is None and not name.on:
                        self.add(field.start(1), field.end(1), "attribute", USE, name, "dataset")


def context(mask, start, end, previous, offset, in_class, call):
    """What the string at mask[start:end] is, and whether it is joined to what stands before and after.

    "class", "tokens" and "token" (arguments of a classList call), "selector", "name" (of an attribute), "other" (an id, an address, a key, text), or ""
    where the code does not say.
    """
    last, after = start, past_space(mask, end, len(mask))
    while last > 0 and mask[last - 1].isspace():
        last -= 1
    joined = (mask.endswith("+", 0, last), mask.startswith("+", after))
    if COMPARED_BEFORE.search(mask[max(0, last - 8):last]) or COMPARED_AFTER.match(mask, after):
        return "other", joined
    if mask.endswith("[", 0, last) and mask.startswith("]", after):
        return "other", joined
    if previous is not None:
        between = mask[previous.close - offset:start]
        if previous.content.lower() in CLASS_KEYS and KEYED.match(between):
            return "class", joined
        if ELSE_ARM.match(between):
            return previous.where, joined

    depth, listed, i = 0, False, last - 1
    floor = max(0, i - 2000)
    while i >= floor:
        c = mask[i]
        if c in ")]}":
            depth += 1
        elif c in "([{" and depth:
            depth -= 1
        elif depth:
            pass
        elif c == ";":
            break
        elif c == "{":
            if not SWITCH.search(mask[max(0, i - 20):i].rstrip()):
                break
            listed = False
        elif c == "[":
            listed = False
        elif c == "(":
            where = called(callee(mask, i), previous, i, offset)
            if where is not None:
                return where, joined
            listed = False
        elif c == ",":
            listed = True
        elif not listed and (c == ":" or c == "="):
            following = mask[i + 1:min(i + 2, last)]
            if c == "=" and (following == "=" or mask[max(0, i - 1):i] in ("=", "!", "<", ">")):
                i -= 1
                continue
            target = mask[max(0, i - 400):i].rstrip()
            if c == "=" and following == ">" and target.endswith(")"):
                target = target[:opening(target)].rstrip()
            name = ASSIGNED.search(target[-100:])
            if name and CLASS_NAME.search(name.group(1)):
                return "class", joined
            if name and OTHER_NAME.search(name.group(1)):
                return "other", joined
        i -= 1
    if i < 0 and call:
        where = called(call, previous, -1, offset)
        if where is not None:
            return where, joined
    return ("class" if in_class and i < 0 else ""), joined


def callee(mask, paren):
    """What is called by the bracket at paren, with what it is called on: "el.classList.add"."""
    end = paren
    while end > 0 and mask[end - 1].isspace():
        end -= 1
    if mask.endswith(">", 0, end):                     # the type arguments of a generic call
        depth = 0
        while end > 0:
            end -= 1
            depth += {">": 1, "<": -1}.get(mask[end], 0)
            if depth == 0 or mask[end] in ";{}":
                break
    start = end
    while start > 0:
        c = mask[start - 1]
        if is_word(c) or c in "$.?":
            start -= 1
        elif c.isspace():
            before = start - 1
            while before > 0 and mask[before - 1].isspace():
                before -= 1
            if not (mask.startswith((".", "?"), start) or mask.endswith(".", 0, before)):
                break
            start = before
        else:
            break
    return mask[start:end]


def called(path, previous, paren, offset):
    """What a string handed to a call is, or None where the call only passes it on."""
    name = re.split(r"[.\s?]+", path)[-1]
    if CLASS_LIST_CALL.search(path):
        return "tokens" if name.lower() in ("add", "remove") else "token"
    if ATTRIBUTE_CALL.search(name):
        first = previous is None or previous.open - offset < paren
        return "name" if first else "other"
    if SELECTOR_CALL.search(name):
        return "selector"
    if CLASS_NAME.search(name) or re.match(r"(?:add|remove|has|toggle|set)class", name, re.I):
        return "class"
    if OTHER_CALL.search(name):
        return "other"
    return None if PASSING_CALL.match(name) else ""


def opening(text):
    """Where the bracket opens that the last character closes."""
    depth = 0
    for i in range(len(text) - 1, -1, -1):
        if text[i] in ")]}":
            depth += 1
        elif text[i] in "([{":
            depth -= 1
            if depth == 0:
                return i
    return 0


def read_literal(t, i, b, cs):
    """The string that opens at i, or None when it does not close on its line."""
    start, dollars, verbatim = i, 0, False
    while cs and t[i] in "$@":
        dollars += t[i] == "$"
        verbatim = verbatim or t[i] == "@"
        i += 1
    if cs and t.startswith('"""', i):
        n = i
        while n < b and t[n] == '"':
            n += 1
        end = t.find(t[i:n], n, b)
        if end < 0:
            return None
        close = end + n - i
        while close < b and t[close] == '"':
            end, close = end + 1, close + 1
        holes, at = [], n
        while dollars:
            at = t.find("{" * dollars, at, end)
            if at < 0:
                break
            done = closing(t, at, end)
            holes.append((at, done, at + dollars))
            at = done
        return Literal(start, n, end, close, holes, '"')
    quote, at, holes = t[i], i + 1, []
    while at < b:
        c = t[at]
        if verbatim and t.startswith('""', at):
            at += 2
        elif c == quote:
            return Literal(start, i + 1, at, at + 1, holes, '""' if verbatim else "\\" + quote)
        elif c == "\\" and not verbatim:
            at += 2
        elif c in "\r\n" and not verbatim and quote != "`":
            return None
        elif (quote == "`" and t.startswith("${", at)) or (dollars and c == "{" and not t.startswith("{{", at)):
            inner = at + (2 if quote == "`" else 1)
            end = closing(t, inner - 1, b)
            holes.append((at, end, inner))
            at = end
        elif dollars and c == "{":
            at += 2
        else:
            at += 1
    return None


def closing(t, i, b):
    """Past the bracket that closes the one at i; a string inside is stepped over."""
    depth = 0
    while i < b:
        c = t[i]
        if c in "\"'`":
            i = past_quote(t, i, b)
            continue
        if c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
            if depth == 0:
                return i + 1
        i += 1
    return b


def past(t, mark, i, b):
    end = t.find(mark, i, b)
    return b if end < 0 else end + len(mark)


def past_space(t, i, b):
    while i < b and t[i].isspace():
        i += 1
    return i


def past_quote(t, i, b):
    """Past the string that opens at i, or past its quote alone when the line ends first."""
    at = i + 1
    while at < b and t[at] not in "\r\n":
        if t[at] == t[i]:
            return at + 1
        at += 2 if t[at] == "\\" else 1
    return i + 1


def compound_around(t, a, b, start, end):
    """The compound selector around t[start:end], without that part."""
    return BEFORE.search(t[max(a, start - 300):start]).group(0) + " " + AFTER.match(t, end, b).group(0)


def is_word(c):
    return c.isalnum() or c == "_"


def is_class_attribute(name):
    return name.lower().endswith("class") and "-" not in name and ":" not in name


# ── The rewrite ──────────────────────────────────────────────────────────────────────

def selector_of(attribute, quoted):
    name, _, value = attribute.partition("=")
    if not value:
        return f"[{name}]"
    return f"[{name}={value}]" if quoted else f'[{name}="{value}"]'


def rewrite(text, findings):
    """The text with every place changed that can be, and the findings that are left for a person."""
    edits, left, done = [], [], 0
    lists = {}
    for f in findings:
        if f.state != USE or not f.name.renamed:
            left.append(f)
        elif f.kind == "class" and f.form in ("list", "tokens", "token", "attribute"):
            lists.setdefault(id(f.extra), []).append(f)
        else:
            edit = replace_one(f, text)
            if edit is None:
                left.append(f)
            else:
                edits += edit
                done += 1
    for group in lists.values():
        for f in group:
            edit = replace_word(f, group, text)
            if edit is None:
                left.append(f)
            else:
                edits += edit
                done += 1
    for start, end, new in sorted(edits, key=lambda e: (e[0], e[1]), reverse=True):
        text = text[:start] + new + text[end:]
    return text, sorted(left, key=lambda f: f.start), done


def replace_one(f, text):
    name = f.name
    if f.kind == "class":
        if f.form == "selector":
            beside, brackets, quoted = f.extra
            new = "".join("." + n for n in name.new if n not in beside)
            for attribute in name.attributes:
                if "[" + attribute.partition("=")[0] not in brackets:
                    new += selector_of(attribute, quoted)
            return [(f.start - 1, f.end, new)] if new or beside else None
        if f.form == "bracket":
            start, end, quoted = f.extra
            mark = "" if quoted else '"'
            new = "".join(f"[class~={mark}{n}{mark}]" for n in name.new)
            return [(start, end, new + "".join(selector_of(a, quoted) for a in name.attributes))]
        if len(name.new) == 1 and not name.attributes:      # @extend takes one class
            return [(f.start, f.end, name.new[0])]
        return None
    if f.kind == "attribute":
        new, _, value = name.new[0].partition("=")
        if f.form == "dataset":
            if not new.startswith("data-"):
                return None
            return [(f.start, f.end, camel(new))]
        span, on_element = f.extra
        edits = [(f.start, f.end, new)]
        if value and span:
            edits.append((span[0], span[1], value))
        elif value:
            return None
        return edits
    if f.kind in ("token", "id", "script"):
        return [(f.start, f.end, name.new[0])]
    return None


def replace_word(f, group, text):
    """One word of a class list. What the class became is not written twice."""
    name = f.name
    edits = []
    if name.attributes:
        # Only an element's own class attribute has a place to write an attribute.
        if f.form != "attribute" or len(name.attributes) > 1:
            return None
        attribute, _, value = name.attributes[0].partition("=")
        written, end = f.extra
        if attribute.lower() not in written:
            edits.append((end, end, f' {attribute}="{value}"' if value else f" {attribute}"))
        elif value and written[attribute.lower()] != value:
            return None
    first = max((text.rfind(c, 0, f.start) for c in "\"'`"), default=-1) + 1
    last = min((n for n in (text.find(c, f.end) for c in "\"'`") if n >= 0), default=len(text))
    # Every other word of the same list, each with what it becomes.
    beside = set(text[first:f.start].split() + text[f.end:last].split())
    beside -= {g.old for g in group}
    for g in group:
        if g.start < f.start:
            beside.update(g.name.new)
    words = [n for n in name.new if n not in beside]
    new = " ".join(words)
    if len(words) > 1 and f.form in ("tokens", "token"):
        quote = text[f.start - 1]
        if f.form == "token" or text[f.end:f.end + 1] != quote:
            return None
        new = f"{quote}, {quote}".join(words)
    start, end = f.start, f.end
    if not new:
        # The word goes, and one space with it.
        if text[end:end + 1].isspace():
            end += 1
        elif text[start - 1:start].isspace():
            start -= 1
    return edits + [(start, end, new)]


# ── The run ──────────────────────────────────────────────────────────────────────────

def files_under(paths, excluded):
    def skipped(path, name):
        relative = os.path.normpath(path).replace(os.sep, "/")
        return any(fnmatch.fnmatch(name, p) or fnmatch.fnmatch(relative, p) or relative.endswith("/" + p.strip("/"))
                   or relative == p.strip("/") for p in excluded)
    for path in paths:
        if os.path.isfile(path):
            yield path
            continue
        for root, dirs, names in os.walk(path):
            dirs[:] = sorted(d for d in dirs if d not in SKIP_DIRS and not skipped(os.path.join(root, d), d)
                             and not (d == "lib" and os.path.basename(root) == "wwwroot"))
            for name in sorted(names):
                lower = name.lower()
                if lower.endswith(MARKUP + STYLES + CODE) and not any(fnmatch.fnmatch(lower, p) for p in SKIP_FILES) \
                        and not skipped(os.path.join(root, name), name):
                    yield os.path.join(root, name)


def beside_script(*candidates):
    here = os.path.dirname(os.path.abspath(__file__))
    for candidate in candidates:
        path = os.path.normpath(os.path.join(here, candidate))
        if os.path.exists(path):
            return path
    return None


def is_map(name):
    return name.endswith(".json") and VERSION.match(name[:-5]) is not None


def load_maps(directory):
    maps = []
    for name in sorted(os.listdir(directory)):
        if is_map(name):
            with open(os.path.join(directory, name), encoding="utf-8") as f:
                maps.append(json.load(f))
    return maps


def message(f):
    """One line of the report for a place that is left to a person."""
    if f.state == BUILT:
        return f"'{f.old}' is completed at run time. {f.name.describe()} Check by hand what it can become."
    if f.state == MAYBE:
        return f"'{f.old}' may be a class. {f.name.describe()}"
    if f.state == TEXT:
        if f.kind == "csharp":
            return f"'{f.old}' may be meant. {f.name.describe()}"
        return f"'{f.old}' not changed, looks like an id, an address or text"
    return f.name.describe()


def plural(count, one):
    return f"{count} {one}" + ("" if count == 1 else "s")


def main(argv):
    parser = argparse.ArgumentParser(description="Apply the renames between two Sedna.UI releases to an app's files.")
    parser.add_argument("--from", dest="start", required=True, help="the version the app has now, e.g. 0.27.0")
    parser.add_argument("--to", dest="end", help="the version the app moves to (default: the newest map)")
    parser.add_argument("--maps", help="the directory holding the <version>.json rename maps")
    parser.add_argument("--history", help="the class-history.json of the version the app moves to")
    parser.add_argument("--exclude", action="append", default=[], help="a folder or file pattern to leave out; repeatable")
    parser.add_argument("--dry-run", action="store_true", help="print a diff and write nothing")
    parser.add_argument("--findings", action="store_true", help="print every place as a line of JSON and write nothing")
    parser.add_argument("paths", nargs="+", help="files or directories to rewrite")
    args = parser.parse_args(argv)

    directory = args.maps or beside_script("renames", "../docs/renames")
    if not directory or not os.path.isdir(directory):
        parser.error("no rename maps found; pass --maps <directory>")
    maps = load_maps(directory)
    end = args.end or max([m["release"] for m in maps] + [args.start], key=version_key)
    for label, value in (("--from", args.start), ("--to", end)):
        if not VERSION.match(value):
            parser.error(f"{label} must be a version such as 0.27.0, not {value!r}")
    if version_key(end) < version_key(args.start):
        parser.error(f"--to {end} is older than --from {args.start}")

    history = {}
    path = args.history or beside_script("class-history.json", "../src/Sedna.UI/Contract/class-history.json")
    if path and os.path.isfile(path):
        with open(path, encoding="utf-8") as f:
            history = json.load(f)

    names = Names(maps, history, lambda release: version_key(args.start) < version_key(release) <= version_key(end))
    releases = sorted({n.release for kind in names.by_kind.values() for n in kind.values() if n.release}, key=version_key)
    if not releases:
        print(f"No release between {args.start} and {end} renamed or removed a name. Nothing to do.")
        return 0

    total, changed, unread, left = 0, 0, 0, []
    for path in files_under(args.paths, args.exclude):
        try:
            with open(path, encoding="utf-8", newline="") as f:
                text = f.read()
        except UnicodeDecodeError:
            print(f"{path}: not UTF-8, so it was left alone. Save it as UTF-8 and run this again.", file=sys.stderr)
            unread += 1
            continue
        findings = Scanner(text, path, names).results()
        starts = [0] + [m.end() for m in re.finditer("\n", text)]
        if args.findings:
            for f in findings:
                line = bisect.bisect_right(starts, f.start)
                print(json.dumps({"file": path, "line": line, "column": f.start - starts[line - 1] + 1,
                                  "kind": f.kind, "name": f.old, "state": f.state, "says": f.name.describe()}, ensure_ascii=False))
            continue
        new_text, remaining, count = rewrite(text, findings)
        for f in remaining:
            line = bisect.bisect_right(starts, f.start)
            left.append((f.state, f"{path}:{line}:{f.start - starts[line - 1] + 1}: {message(f)}"))
        if new_text == text:
            continue
        total += count
        changed += 1
        if args.dry_run:
            sys.stdout.writelines(difflib.unified_diff(
                text.splitlines(keepends=True), new_text.splitlines(keepends=True), fromfile=path, tofile=path))
        else:
            with open(path, "w", encoding="utf-8", newline="") as f:
                f.write(new_text)
    if args.findings:
        return 1 if unread else 0

    hand = [text for state, text in left if state != TEXT]
    if hand:
        print("\nTo do by hand:")
        print("\n".join(hand))
    notes = [text for state, text in left if state == TEXT]
    if notes:
        print("\nLeft as they are:")
        print("\n".join(notes))
    verb = "would change" if args.dry_run else "changed"
    print(f"{plural(total, 'name')} {verb} in {plural(changed, 'file')} (releases {', '.join(releases)}); "
          f"{plural(len(hand), 'place')} to do by hand.")
    return 1 if unread else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
