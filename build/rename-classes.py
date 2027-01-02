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
  * a value an attribute takes in another form, such as an id written with its #;
  * a member of the sednaUi global.

A class is replaced whole, never as a prefix. One old class can become two: two words in a class
list, one compound selector in a stylesheet. A class already there is not written twice. A class
that became an attribute is taken out of the class list and the attribute is written on the element;
in a selector the class of the component is written with it, so the rule matches nothing else.

What the script cannot decide it leaves alone and names with its file and line: a name a release
removed (with what to use instead), a class or an id completed at run time (badge-@tone), a string
that may be a class, two values for one attribute, a C# member, and every place where the name stands as an id, an address or text.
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
        self.extends = None        # for an extension method: the type it was called on
        # The component a modifier belonged to, where what replaced it does not name the component.
        self.base = None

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


def describe_many(names):
    """What became of the names a name completed at run time can be."""
    prefix = names[0].new[0][:-len(names[0].old)] if names[0].kind == "id" and names[0].new else ""
    if prefix and all(n.new == [prefix + n.old] for n in names):
        return (f"The id of every state illustration begins with '{prefix}' now. Write that in the page, as in "
                f"href=\"#{prefix}@Name\", and the rest of the id in the code: a place written so is not listed again.")
    if len(names) == 1:
        return names[0].describe() + " Check by hand what it can become."
    shown = []
    for n in names[:6]:
        now = [f"'{' '.join(n.new)}'"] if n.new else []
        now += [f"the attribute '{' '.join(n.attributes)}'"] if n.attributes else []
        shown.append(f"'{n.old}' is " + ("now " + " and ".join(now) if now else "gone"))
    more = f", and {len(names) - 6} more" if len(names) > 6 else ""
    return "Old names begin so: " + ", ".join(shown) + more + ". Check by hand what it can become."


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
            name.extends = c.get("extends")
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
        for changes in self.attributes.values():
            changes.sort(key=lambda c: c[0] is None)       # a line for one value says more than the bare one
        self._words = {old for kind in ("class", "token", "id") for old in self.by_kind[kind]}
        # The classes that are the library's beside certain others only: word -> its names.
        self.paired = {old: names for (kind, old), names in self.beside.items() if kind == "class"}
        self._words.update(self.paired)
        self._words.update(on for names in self.paired.values() for n in names for on in n.on)
        if self.by_kind["id"]:
            self._words.add("state-art")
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
        base, modifier, _ = change["old"].partition("--")
        if change["kind"] == "class" and modifier and base and not any(n.startswith(base + "--") for n in siblings):
            name.base = base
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

    def beside_one_of(self, word, others):
        """What became of a class that is the library's beside certain others, when one of them is there."""
        return next((n for n in self.paired.get(word, ()) if n.on & others), None)

    def starting(self, prefix):
        """The old classes a class completed at run time can be, and whether most of them are old.

        A scale such as --sev-1 to --sev-5 counts as one name.
        """
        if len(prefix) < 2 or not prefix.endswith("-"):
            return [], False
        def of(names):
            return [n for n in names if n.startswith(prefix) and len(n) > len(prefix)
                    and (prefix.endswith("--") or n[len(prefix)] != "-")]
        old = sorted(of(n.old for n in self.by_kind["class"].values() if not n.changed))
        return old, len(old) > len({SCALE.sub("", n) for n in of(self.current)})


def camel(attribute):
    """"data-follow-resume" as a script reads it from dataset: followResume."""
    return re.sub(r"-([a-z])", lambda m: m.group(1).upper(), re.sub(r"^data-", "", attribute))


def takes(old, value):
    """Whether an attribute's value is the old one: any for None, and one that begins with # for "#*"."""
    return old is None or old == value \
        or (old.endswith("*") and value is not None and len(value) >= len(old) and value.startswith(old[:-1]))


def is_id(value):
    """Whether an attribute's value is an id, and no selector."""
    return IDENT.fullmatch(value) is not None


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
SCALE = re.compile(r"-?\d+$")
QUOTED = re.compile(r"""["']([\w-]+)["']""")
SELECTOR_OF_ID = re.compile(r"""(?<!=)["']#[\w-]""")
# "NavigationManager Nav" of a field, a property, a parameter or an @inject line: the type and the name.
DECLARED = re.compile(r"(?<![\w.])([A-Z][\w.]*)(?:<[^<>\n]*>)?\??[ \t]+([A-Za-z_]\w*)\s*[;=,){]")
INJECTED = re.compile(r"@inject[ \t]+([\w.]+)(?:<[^<>\n]*>)?[ \t]+(\w+)")
OWN_TYPE = re.compile(r"\b(?:class|record|struct|interface|enum)[ \t]+([A-Za-z_]\w*)")
RECEIVER = re.compile(r"([A-Za-z_]\w*)[!?]*\s*\.$")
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
CLASS_IN_SELECTOR = re.compile(r"\.([\w-]+)")
SAME_ELEMENT = re.compile(r":(?:is|not|where|matches|-webkit-any|-moz-any)$", re.I)
NEXT_STATEMENT = re.compile(r"[;{}]|,[^,]*=>")
CALLED_LAST = re.compile(r"[\s@({$!]*(?:[\w$]+[?!]?\.)*([\w$]+)")
SYMBOL = re.compile(r"""<symbol\b[^<>]*\bid\s*=\s*["']([^"']+)["']""")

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
    __slots__ = ("start", "end", "kind", "old", "state", "name", "form", "extra", "among", "clash", "declares")

    def __init__(self, start, end, kind, old, state, name, form, extra):
        self.start, self.end, self.kind, self.old, self.state = start, end, kind, old, state
        self.name, self.form, self.extra = name, form, extra
        self.among = ()                          # the old names one completed at run time can be
        self.clash, self.declares = None, False  # for a token: whether it is declared here, and the name another line has too


class Literal:
    """A string: from its prefix to past its quote, its content, and the holes in the content."""

    def __init__(self, open_, start, end, close, holes, escape):
        self.open, self.start, self.end, self.close = open_, start, end, close
        self.holes, self.escape = holes, escape
        self.content = self.where = ""


class Group:
    """What the strings of one class attribute, or of one statement, say together about an element's classes."""

    def __init__(self):
        self.words, self.near = set(), set()   # certainly on the element; named beside it
        self.pending = []                       # a class that is the library's beside certain others only
        self.holes, self.literals = [], []      # words only an expression knows; where class lists are written


class Compound:
    """The classes and attributes a selector asks of one element."""

    def __init__(self):
        self.classes, self.attributes = set(), []
        self.outer, self.nested = None, False   # the compound its :is() or :not() stands in; whether it holds an &


class Scanner:
    def __init__(self, text, path, names):
        self.text, self.names, self.found, self.shift = text, names, {}, 0
        self.group, self.lone, self.loose, self.open = None, set(), [], []
        self.art, self.drawn, self.computed, self._symbols = False, 0, None, None
        self.tokens = {}               # the tokens each block of a stylesheet declares: block -> [(name, start)]
        self._quoted = self._types = None
        if not names.wanted(text):
            return
        lower = path.lower()
        if lower.endswith(MARKUP):
            self.markup(text, 0, len(text), lower.endswith(RAZOR))
        elif lower.endswith(STYLES):
            self.styles(text, 0, len(text), not lower.endswith(".css"))
        else:
            self.code(text, 0, len(text), lower.endswith(".cs"), False)
        self.finish()

    def results(self):
        return [self.found[k] for k in sorted(self.found)]

    def add(self, start, end, kind, state, name, form="", extra=None, old=None, among=()):
        """The first answer for a place stands: the outer reading knows more than the inner one."""
        self.put(start + self.shift, end + self.shift, kind, state, name, form, extra, old, among)

    def put(self, start, end, kind, state, name, form="", extra=None, old=None, among=()):
        if (start, kind) not in self.found:
            self.found[start, kind] = Finding(start, end, kind, old or name.old, state, name, form, extra)
            self.found[start, kind].among = among

    def inside(self, offset, scan, content, *arguments):
        """Runs a scan over a stretch of the text whose holes are blanked, at its own place."""
        self.shift += offset
        try:
            return scan(content, 0, len(content), *arguments)
        finally:
            self.shift -= offset

    # ── A list of classes ──

    def class_list(self, t, a, b, state, form="list", extra=None, joined=(False, False), elsewhere=False):
        """Every old class among the words of t[a:b]; a word that touches a hole is built."""
        words = [(m.start(), m.group(0)) for m in WORD.finditer(t, a, b)]
        extra = extra or [a]           # one object for the list, which groups its words
        whole = {w for _, w in words if HOLE not in w}
        group = self.group
        (group.words if state == USE else group.near).update(whole)
        group.literals.append(a + self.shift)
        for at, word in words:
            name = self.names.old_class(word, whole)
            if joined[0] and at == a:
                continue
            if joined[1] and at + len(word) == b:
                self.built(at, word)
            elif HOLE in word:
                if word.strip(HOLE):
                    hole = at + word.index(HOLE)
                    self.built(at, t[at:hole], (hole + self.shift, at + word.rindex(HOLE) + 1 + self.shift))
                else:
                    group.holes.append((at + self.shift, at + len(word) + self.shift))
            elif name:
                self.add(at, at + len(word), "class", state, name, form, extra)
            elif word in self.names.paired:
                group.pending.append((at + self.shift, word, state, elsewhere))

    def settle(self, group, written=None, tag=""):
        """Every string of a class attribute or a statement is read: decides what one of them alone does not."""
        for start, word, state, elsewhere in group.pending:
            name = self.names.beside_one_of(word, group.words)
            if not name:
                name, state = self.names.beside_one_of(word, group.near), MAYBE
            if name:
                self.put(start, start + len(word), "class", state, name, "list", [start])
            else:
                self.lone.add(word)
                if elsewhere:
                    self.loose.append((start, word))
        literals = sorted(group.literals)
        for start, end in group.holes:
            inside = bisect.bisect_left(literals, start)
            if tag == "NavLink" or (inside < len(literals) and literals[inside] < end):
                continue       # Blazor's own link marks itself; a string in the expression was judged by itself
            for word in self.names.paired:
                name = self.names.beside_one_of(word, group.words)
                if name and not any(a.partition("=")[0] in (written or ()) for a in name.attributes):
                    self.open.append((start, end, word, name))

    def finish(self):
        """What only the whole file can answer."""
        for tokens in self.tokens.values():
            becomes = {}
            for word, start in tokens:
                name = self.names.by_kind["token"].get(word)
                becomes.setdefault(name.new[0] if name and name.renamed else word, []).append((word, start))
            for new, lines in becomes.items():
                for word, start in lines:
                    finding = self.found.get((start, "token"))
                    if finding:
                        finding.declares = True
                        finding.clash = new if len({w for w, _ in lines}) > 1 else None
        if self.loose:
            present = set(IDENT.findall(self.text))
            for start, word in self.loose:
                name = self.names.beside_one_of(word, present)
                if name:
                    self.put(start, start + len(word), "class", MAYBE, name, "list", [start])
        for start, end, word, name in self.open:
            shown = self.text[start:end].splitlines()[0][:60]
            called_last = CALLED_LAST.match(shown)
            likely = word in self.lone or (called_last is not None and word in called_last.group(1).lower())
            self.put(start, start + len(shown), "class", BUILT, name, "", likely, shown)

    @property
    def quoted(self):
        """Every string of the file that is one word."""
        if self._quoted is None:
            self._quoted = set(QUOTED.findall(self.text))
        return self._quoted

    def built(self, at, prefix, expression=None):
        """A class completed at run time: by the strings of its expression, by those of the file, or by what there is."""
        old, likely = self.names.starting(prefix)
        if not old:
            return
        written = QUOTED.findall(self.text, *expression) if expression else []
        among = [o for o in old if o[len(prefix):] in written]
        if not among and written and all(prefix + w in self.names.current for w in written):
            return             # every class the expression names is one of today
        among = among or [o for o in old if o[len(prefix):] in self.quoted]
        names = [self.names.by_kind["class"][o] for o in among or old]
        self.add(at, at + len(prefix), "class", BUILT, names[0], "", likely or bool(among), prefix, names)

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
        i, rule, filled, places = a, a, 0, None
        above = [frozenset()]          # the classes of the element each open rule is about
        blocks = [a + self.shift]      # where each open block begins
        while i < b:
            c = t[i]
            if t.startswith("/*", i):
                i = past(t, "*/", i + 2, b)
            elif nested and t.startswith("//", i):
                i = past(t, "\n", i, b)
            elif c in "\"'":
                i = past_quote(t, i, b)
            elif c in "{};":
                if c == "{" and i > a and t[i - 1] in "#@":
                    filled += 1        # #{$name} and @{name} stand in a rule and open none
                elif c == "}" and filled:
                    filled -= 1
                else:
                    if c == "{":
                        blocks.append(i + self.shift)
                        if t[rule:i].lstrip().startswith("@"):
                            above.append(above[-1])
                        else:
                            places = places or self.compounds(t, rule, b, nested, above[-1])
                            above.append(places[1])
                    elif c == "}" and len(above) > 1:
                        above.pop()
                        blocks.pop()
                    rule, places = i + 1, None
                i += 1
            elif c == "[":
                m = BRACKET.match(t, i, b)
                if m:
                    places = places or self.compounds(t, rule, b, nested, above[-1])
                    self.bracket(m, places[0].get(i) or Compound(), quoted)
                i = m.end() if m else i + 1
            elif c == ".":
                m = IDENT.match(t, i + 1, b)
                if not m or m.group(0)[0].isdigit():
                    i += 1
                    continue
                places = places or self.compounds(t, rule, b, nested, above[-1])
                self.selector(t, a, b, i, m, places[0].get(i) or Compound(), nested, quoted)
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
                if m.group(0).startswith("--") and t.startswith(":", past_space(t, i, b), b):
                    self.tokens.setdefault(blocks[-1], []).append((m.group(0), m.start() + self.shift))
                if m.group(0).lower() == "url" and t.startswith("(", i):
                    i = past(t, ")", i, b)

    @staticmethod
    def compounds(t, i, b, nested, above):
        """The selector that starts at i: the compound at each "." and "[", and the classes of what it is about.

        :is() and :not() ask of the same element, and so does & in a nested rule.
        """
        places, made, subjects = {}, [], []
        frames = []                    # an open bracket: the compound it stands in, and whether it is about the same element
        current, gap = Compound(), False
        made.append(current)

        def subject():
            if frames and frames[-1][1]:
                current.outer = frames[-1][0]
            elif not frames:
                subjects.append(current)

        while i < b:
            c = t[i]
            if c in "\"'":
                i = past_quote(t, i, b)
            elif t.startswith("/*", i):
                i = past(t, "*/", i + 2, b)
            elif nested and t.startswith("//", i):
                i = past(t, "\n", i, b)
            elif t.startswith("#{", i) or t.startswith("@{", i):
                i = past(t, "}", i, b)
            elif c in "{};":
                break
            elif c.isspace() or c in ">+~":
                i, gap = i + 1, True
            elif c == "(":
                frames.append((current, SAME_ELEMENT.search(t[max(0, i - 12):i]) is not None))
                current, gap, i = Compound(), False, i + 1
                made.append(current)
            elif c == ")":
                subject()
                if frames:
                    current = frames.pop()[0]
                gap, i = False, i + 1
            elif c == ",":
                subject()
                current, gap, i = Compound(), False, i + 1
                made.append(current)
            else:
                if gap:
                    current, gap = Compound(), False
                    made.append(current)
                if c == "&":
                    current.nested = True
                m = BRACKET.match(t, i, b) if c == "[" else IDENT.match(t, i + 1, b) if c == "." else IDENT.match(t, i, b)
                if c in ".[" and m:
                    places[i] = current
                    if c == ".":
                        current.classes.add(m.group(0))
                    else:
                        current.attributes.append((m.group(1), next((m.group(g) for g in (3, 4, 5) if m.group(g) is not None), None)))
                i = m.end() if m else i + 1
        subject()
        # A compound is made after the one it stands in, so one pass hands the classes down.
        for compound in made:
            if compound.nested:
                compound.classes |= above
            if compound.outer:
                compound.classes |= compound.outer.classes
        return places, frozenset().union(*(s.classes for s in subjects))

    def selector(self, t, a, b, dot, m, compound, nested, quoted):
        word, end = m.group(0), m.end()
        if end < b and (t.startswith("#{", end) or t.startswith("@{", end) or t[end] == HOLE):
            self.built(m.start(), word)
            return
        name = self.names.old_class(word, compound.classes)
        if not name:
            return
        line = t[max(a, t.rfind("\n", a, dot) + 1):dot]
        form = "extend" if nested and "@extend" in line else "selector"
        self.add(m.start(), end, "class", USE, name, form, (compound, quoted))

    def bracket(self, m, compound, quoted):
        attribute, operator = m.group(1), m.group(2)
        group = next((g for g in (3, 4, 5) if m.group(g) is not None), 0)
        value = m.group(group) if group else None
        if attribute == "class":
            word = (value or "").strip()
            at = m.start(group) + (value or "").find(word)
            name = self.names.old_class(word, compound.classes)
            if name:
                self.add(at, at + len(word), "class", USE if operator == "~=" else MAYBE, name, "bracket",
                         (m.start() + self.shift, m.end() + self.shift, compound, quoted))
            elif operator in ("*=", "^="):
                self.built(at, word)
            return
        for old_value, name in self.names.attributes.get(attribute, ()):
            if (not name.on or name.on & compound.classes) and takes(old_value, value) and self.differs(attribute, name, value):
                span = (m.start(group) + self.shift, m.end(group) + self.shift) if group else None
                self.add(m.start(1), m.end(1), "attribute", USE, name, "attribute", (span, False))

    def differs(self, attribute, name, value):
        """Whether a value may be one the attribute reads differently now.

        One whose map has "#*" took a selector and takes an id: an id, and no value, are right as they are.
        """
        if not name.changed or not any(v == "#*" for v, _ in self.names.attributes[attribute]):
            return True
        if not value or is_id(value):
            return False
        return HOLE not in value or value.strip(HOLE) != "" or SELECTOR_OF_ID.search(self.text) is not None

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
            elif CODE_IDENT.match(t, i, b):
                m = CODE_IDENT.match(t, i, b)
                self.identifier(t, m, True)
                i = m.end()
            elif is_word(t[i]) or (t[i] == "." and i + 1 < b and is_word(t[i + 1])):
                i += 1
            else:
                break
        return i

    def tag(self, t, start, b, razor, escape):
        """One start tag from its "<": its name, where it ends, and whether it closes itself."""
        m = TAG.match(t, start + 1, b)
        tag, i, closed, attributes = m.group(0), m.end(), False, []
        outer = self.group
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
            self.group = Group() if is_class_attribute(name) else None
            self.drawn, self.computed = 0, None
            value, end = self.value(t, first, b, quote, razor, name, tag)
            i = min(b, end + len(quote))
            attributes.append((name, at, (first, end, value, i, self.group)))
            if is_use(tag, name):
                self.drawing(t, first, end, value)
        self.group = None
        self.attributes(t, tag, attributes, bool(escape))
        self.group = outer
        if tag.lower() == "svg":
            self.art = "state-art" in t[start:i]
        return tag, i, closed

    def value(self, t, i, b, quote, razor, name, tag):
        """An attribute's value up to its quote, with a hole for each Razor expression, and its end."""
        if not quote and not (razor and t.startswith("@", i)):
            m = UNQUOTED.match(t, i, b)
            return (m.group(0), m.end()) if m else ("", i)
        if quote and razor and name.startswith("@") and (quote == "'" or not t.startswith("@", i)):
            # An event or a directive whose value is C# as it stands.
            end = t.find(quote, i, b)
            end = b if end < 0 else end
            self.code(t, i, end, True, True)
            return HOLE * (end - i), end
        in_class = is_class_attribute(name)
        in_use = is_use(tag, name)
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

    def attributes(self, t, tag, attributes, in_string):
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
                if not takes(old_value, value[2] if value else None) or not self.differs(name, change, value[2] if value else None):
                    continue
                span = (value[0] + self.shift, value[1] + self.shift) if value else None
                self.add(at, at + len(name), "attribute", USE, change, "attribute", (span, True))
            if value is None:
                continue
            first, _, content, past_value, group = value
            if is_class_attribute(name):
                form = "attribute" if lower == "class" and not in_string else "list"
                self.group = group
                self.inside(first, self.class_list, content, USE, form, [written, past_value + self.shift, tag])
                self.settle(group, written if lower == "class" else None, tag)
                self.group = None
            elif lower.endswith("style") and "-" not in name:
                self.inside(first, self.styles, content, False)
            elif is_use(tag, name):
                pass           # read as its value was
            elif lower.startswith("on") and name == lower and HOLE not in content:
                self.inside(first, self.code, content, False, False)      # an event attribute of HTML
            else:
                self.inside(first, self.plain_text, content)

    def drawing(self, t, first, end, content):
        """The id a <use> points at, or that an expression completes it at run time."""
        if content.startswith("#") and HOLE not in content:
            self.symbol(first + 1, content[1:])
            return
        if HOLE not in content or content[0] not in "#" + HOLE or not self.art:
            return
        prefix = content[1:content.index(HOLE)] if content[0] == "#" else self.computed
        if prefix is None and self.drawn:
            return             # every drawing the expression names is written out
        old = sorted(o for o in self.names.by_kind["id"] if o.startswith(prefix or ""))
        if not old:
            return
        # A file that writes the ids of today, and no old one, was converted.
        words = set(IDENT.findall(self.text))
        ids = self.names.by_kind["id"]
        if any(n in words for name in ids.values() for n in name.new) \
                and not any(quote + o + quote in self.text for o in ids for quote in "\"'"):
            return
        shown = t[first:end].splitlines()[0][:60]
        among = [ids[o] for o in old if o[len(prefix or ""):] in self.quoted] or [ids[o] for o in old]
        self.add(first, first + len(shown), "id", BUILT, among[0], "", True, shown, among)

    def symbol(self, at, symbol):
        """An id written out, inside a state illustration whose symbol the library writes."""
        name = self.names.by_kind["id"].get(symbol)
        if not name or not self.art:
            return
        if self._symbols is None:
            self._symbols = set(SYMBOL.findall(self.text))
        # A page that declares a symbol of that id points at its own.
        if symbol not in self._symbols:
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
        previous, shared = None, self.group
        group = shared or Group()
        for literal in literals:
            if shared is None and previous is not None and NEXT_STATEMENT.search(mask, previous.close - a, literal.open - a):
                self.settle(group)
                group = Group()
            self.group = group
            content = t[literal.start:literal.end]
            for first, end, _ in literal.holes:
                content = content[:first - literal.start] + HOLE * (end - first) + content[end - literal.start:]
            literal.content = content
            literal.where, joined = context(mask, literal.open - a, literal.close - a, previous, a, in_class, call)
            classy = self.judge(t, literal, joined, in_use)
            for first, end, inner in literal.holes:
                self.code(t, inner, max(inner, end - 1), cs, razor, "", classy)
            previous = literal
        self.group = shared
        if shared is None:
            self.settle(group)
        return after

    def judge(self, t, literal, joined, in_use):
        """Reads one string by what it is; answers whether it is a list of classes."""
        content, where, at = literal.content, literal.where, literal.start
        word = content.strip()
        if MARKUP_IN_STRING.search(content):
            self.inside(at, self.markup, content, False, False, literal.escape)
            return False
        if in_use and content.startswith("#"):
            if HOLE in content or joined[1]:
                self.computed = content[1:].partition(HOLE)[0]
            else:
                self.drawn += 1
                self.symbol(at + 1, content[1:])
            return False
        if where == "selector" or (where in ("", "name") and SELECTOR.match(content)):
            self.inside(at, self.styles, content, False, True)
            self.group.near.update(CLASS_IN_SELECTOR.findall(content))
            return False
        self.other_names(content, at, word, where)
        if where in ("class", "classes", "tokens", "token"):
            # classList takes one class to an argument, and only add and remove take several.
            self.inside(at, self.class_list, content, USE, where if where.startswith("token") else "list", None, joined,
                        where != "class")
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
            for m in WORD.finditer(content):
                if m.group(0) in self.names.paired:
                    self.group.pending.append((at + m.start() + self.shift, m.group(0), MAYBE, False))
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
                    # The app's own field or parameter can have the name of a type that went: SednaUi, of the type ISednaUi.
                    if word not in self.types() or word in self.types()[word]:
                        self.add(m.start(), m.end(), "csharp", USE, name)
                elif name.extends:
                    state = self.called_on(t, m, holder, name.extends)
                    if state:
                        self.add(m.start(), m.end(), "csharp", state, name)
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


    def types(self):
        """Every name the file declares, each with the types it is declared with."""
        if self._types is None:
            self._types = {}
            for pattern in (DECLARED, INJECTED):
                for kind, name in pattern.findall(self.text):
                    self._types.setdefault(name, set()).add(kind.rpartition(".")[2])
            for name in OWN_TYPE.findall(self.text):
                self._types.setdefault(name, set()).add(name)
        return self._types

    def called_on(self, t, m, holder, extends):
        """What a member with the name of a removed extension method is, by what it is called on, or None for the app's own.

        The type itself, and what the file declares with the extended type, are certain. What it declares with
        another type is the app's. A receiver from another file (an @inject in _Imports.razor) counts when it is
        named after the type, as Nav is after NavigationManager; any other is only listed.
        """
        before = t[max(0, m.start() - 80):m.start()].rstrip()
        if not before.endswith("."):
            return None
        receiver = RECEIVER.search(before)
        receiver = receiver.group(1) if receiver else ""
        if receiver in (holder, extends):
            return USE
        if receiver in self.types():
            return USE if extends in self.types()[receiver] else None
        if not t.startswith("(", past_space(t, m.end(), len(t))):
            return None        # a property, or a method that is only named
        return USE if receiver.lstrip("_").lower()[:3] == extends.lower()[:3] else TEXT


def context(mask, start, end, previous, offset, in_class, call):
    """What the string at mask[start:end] is, and whether it is joined to what stands before and after.

    "class"; "classes" (of an addClass call), "tokens" and "token" (arguments of a classList call), where
    the element is not in the string; "selector"; "name" (of an attribute); "other" (an id, an address, a
    key, text); or "" where the code does not say.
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
    if re.match(r"(?:add|remove|has|toggle|set)class", name, re.I):
        return "classes"
    if CLASS_NAME.search(name):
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


def is_word(c):
    return c.isalnum() or c == "_"


def is_class_attribute(name):
    return name.lower().endswith("class") and "-" not in name and ":" not in name


def is_use(tag, name):
    return tag.lower() == "use" and name.lower() in ("href", "xlink:href")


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
        if f.state != USE or not f.name.renamed or f.clash:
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
        changed, by_hand = replace_list(group, text)
        edits += changed
        left += by_hand
        done += len(group) - len(by_hand)
    for start, end, new in sorted(edits, key=lambda e: (e[0], e[1]), reverse=True):
        text = text[:start] + new + text[end:]
    return text, sorted(left, key=lambda f: f.start), done


def replace_one(f, text):
    name = f.name
    if f.kind == "class":
        if f.form == "selector":
            compound, quoted = f.extra
            new = "".join("." + n for n in name.new if n not in compound.classes)
            stated = state_in(name, compound, quoted)
            return None if stated is None else [(f.start - 1, f.end, stated[0] + new + stated[1])]
        if f.form == "bracket":
            start, end, compound, quoted = f.extra
            mark = "" if quoted else '"'
            new = "".join(f"[class~={mark}{n}{mark}]" for n in name.new)
            stated = state_in(name, compound, quoted)
            return None if stated is None else [(start, end, stated[0] + new + stated[1])]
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
        old_value = name.old.partition("=")[2]
        if old_value.endswith("*") and value.endswith("*"):
            # What stands before the name changes, and the name stays. More than a name is left to a person.
            rest = text[span[0] + len(old_value) - 1:span[1]]
            if not (IDENT.fullmatch(rest) or rest.startswith("@")):
                return None
            edits.append((span[0], span[0] + len(old_value) - 1, value[:-1]))
        elif value and span:
            edits.append((span[0], span[1], value))
        elif value:
            return None
        return edits
    if f.kind in ("token", "id", "script"):
        return [(f.start, f.end, name.new[0])]
    return None


def state_in(name, compound, quoted):
    """What a selector says in place of the class: the component, and the attributes. None when it is not certain."""
    if name.attributes and not (name.base or name.on or name.new):
        return None            # the attribute alone would match every component that has it
    base = "." + name.base if name.base and name.base not in compound.classes else ""
    attributes = ""
    for attribute in name.attributes:
        key, _, value = attribute.partition("=")
        there = [v for k, v in compound.attributes if k == key and v is not None]
        if value and there and value not in there:
            return None
        if value not in there and (value or not any(k == key for k, _ in compound.attributes)):
            attributes += selector_of(attribute, quoted)
    return base, attributes


LINKS = {"a", "area", "navlink"}


def replace_list(group, text):
    """The old words of one class list. What a class became is not written twice, nor is an attribute."""
    left = []
    in_attribute = group[0].form == "attribute"
    for f in group:
        attributes = f.name.attributes
        if not attributes:
            continue
        # Only an element's own class attribute has a place to write an attribute.
        if not in_attribute or len(attributes) > 1:
            left.append(f)
            continue
        written, _, tag = f.extra
        key, _, value = attributes[0].partition("=")
        others = {a for g in group for a in g.name.attributes if a.partition("=")[0] == key}
        # Two values for one attribute, one that says something else already, and a current page that is no link.
        if len(others) > 1 or (value and written.get(key, value) != value) \
                or (attributes[0] == "aria-current=page" and tag.lower() not in LINKS):
            left.append(f)

    edits, gone, attributes, beside = [], [], [], set()
    olds = {g.old for g in group}
    for f in group:
        if f in left:
            continue
        first = max((text.rfind(c, 0, f.start) for c in "\"'`"), default=-1) + 1
        last = min((n for n in (text.find(c, f.end) for c in "\"'`") if n >= 0), default=len(text))
        there = set(text[first:f.start].split() + text[f.end:last].split()) - olds
        words = [n for n in f.name.new if n not in there and n not in beside]
        new = " ".join(words)
        if len(words) > 1 and f.form in ("tokens", "token"):
            quote = text[f.start - 1]
            if f.form == "token" or text[f.end:f.end + 1] != quote:
                left.append(f)
                continue
            new = f"{quote}, {quote}".join(words)
        beside.update(f.name.new)
        attributes += [a for a in f.name.attributes if a not in attributes]
        if new:
            edits.append((f.start, f.end, new))
        elif gone and text[gone[-1][1]:f.start].isspace():
            gone[-1] = (gone[-1][0], f.end)
        else:
            gone.append((f.start, f.end))
    for start, end in gone:
        # The words go, and one space beside them.
        new = ""
        if text[end:end + 1].isspace():
            end += 1
        elif text[start - 1:start].isspace():
            start -= 1
        elif text[start - 1:start] == "=":
            new = '""'         # a value without quotes cannot be empty
        edits.append((start, end, new))
    if attributes:
        written, end, _ = group[0].extra
        pairs = [a.partition("=") for a in attributes if a.partition("=")[0] not in written]
        edits.append((end, end, "".join(f' {key}="{value}"' if value else f" {key}" for key, _, value in pairs)))
    return edits, left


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
        return f"'{f.old}' is completed at run time. {describe_many(f.among or [f.name])}"
    if f.state == MAYBE:
        return f"'{f.old}' may be a class. {f.name.describe()}"
    if f.state == TEXT:
        if f.kind == "csharp":
            return f"'{f.old}' may be meant. {f.name.describe()}"
        return f"'{f.old}' not changed, looks like an id, an address or text"
    if f.clash:
        return f"{f.name.describe()} This block declares '{f.clash}' more than once then, and the last one wins: keep one."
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

    total, changed, unread, left, known = 0, 0, 0, [], []
    for path in files_under(args.paths, args.exclude):
        try:
            with open(path, encoding="utf-8", newline="") as f:
                text = f.read()
        except UnicodeDecodeError:
            print(f"{path}: not UTF-8, so it was left alone. Save it as UTF-8 and run this again.", file=sys.stderr)
            unread += 1
            continue
        try:
            findings = Scanner(text, path, names).results()
        except RecursionError:
            left.append((USE, f"{path}:1:1: nested too deep to be read, so nothing in it was changed. Check it by hand."))
            continue
        starts = [0] + [m.end() for m in re.finditer("\n", text)]
        if args.findings:
            for f in findings:
                line = bisect.bisect_right(starts, f.start)
                print(json.dumps({"file": path, "line": line, "column": f.start - starts[line - 1] + 1,
                                  "kind": f.kind, "name": f.old, "state": f.state, "likely": f.state == BUILT and bool(f.extra), "says": message(f) if f.state in (BUILT, MAYBE) else f.name.describe()}, ensure_ascii=False))
            continue
        new_text, remaining, count = rewrite(text, findings)
        for f in remaining:
            line = bisect.bisect_right(starts, f.start)
            left.append((f.state, f"{path}:{line}:{f.start - starts[line - 1] + 1}: {message(f)}"))
        for f in findings:
            if f.declares and not f.clash and f.name.renamed and f.name.advice:
                line = bisect.bisect_right(starts, f.start)
                known.append(f"{path}:{line}:{f.start - starts[line - 1] + 1}: {f.name.describe()}")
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
    if known:
        print(f"\n{'To change' if args.dry_run else 'Changed'}, with something to know:")
        print("\n".join(known))
    verb = "would change" if args.dry_run else "changed"
    print(f"{plural(total, 'name')} {verb} in {plural(changed, 'file')} (releases {', '.join(releases)}); "
          f"{plural(len(hand), 'place')} to do by hand.")
    return 1 if unread else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
