#!/usr/bin/env python3
"""Reads the results of a test run.

    python3 build/test-results.py check --engine webkit TestResults/*.trx
    python3 build/test-results.py failures --title "scan 1/12, webkit" TestResults/*.trx
    python3 build/test-results.py seconds --write [--engine webkit] <trx or log> ...

check     Fails when a test did not run that should have. A run with a browser may skip a test only
          because this engine cannot do what the test needs ("webkit cannot: ForcedColors", written by
          TestSupport/BrowserFact.cs); any other skip, and a run in which no test ran, is an error.
failures  The failed tests with their messages, as Markdown on standard output.
seconds   How long each catalogue page takes to scan, per engine, which is what the shards even out
          (TestSupport/Shard.cs). It reads trx files, or a run's log: `gh run view <run> --log > run.log`.
          In such a log the engine is the job's; for a trx or one job's log name it with --engine.
          --write updates the engines it read in scan-seconds.json; without it the table is printed.
"""
import argparse
import collections
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
SECONDS_FILE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                            "src", "Sedna.UI.Catalogue.Tests", "TestSupport", "scan-seconds.json")
ENGINES = ("chromium", "webkit")
ROUTE = re.compile(r'\(route: "(/[^"]*)"')
LOG_LINE = re.compile(r"\sPassed (?P<name>\S.*) \[(?P<time>[^\]]+)\]\s*$")
JOB = re.compile(r"\((?P<slice>[^()]*), (?P<engine>" + "|".join(ENGINES) + r")\)")


def results(paths):
    """(name, outcome, message, seconds) of every test in the trx files."""
    for path in paths:
        for r in ET.parse(path).getroot().iterfind(".//t:UnitTestResult", NS):
            message = r.findtext("t:Output/t:ErrorInfo/t:Message", "", NS)
            h, m, s = (r.get("duration") or "0:0:0").split(":")
            yield r.get("testName"), r.get("outcome"), message.strip(), int(h) * 3600 + int(m) * 60 + float(s)


def check(args):
    ran, wrong, skipped = 0, [], 0
    for name, outcome, message, _ in results(args.files):
        if outcome in ("Passed", "Failed"):
            ran += 1
        elif message.startswith(f"{args.engine} cannot: "):
            skipped += 1
        else:
            wrong.append(f"{name}: {outcome}, {message or 'no reason given'}")
    print(f"{ran} test(s) ran, {skipped} skipped because {args.engine} cannot do what they need.")
    if ran == 0:
        print("::error::No test ran in this slice: its filter matches nothing, or the results are missing.")
    if wrong:
        print(f"::error::{len(wrong)} test(s) did not run although a browser is expected.")
        print("\n".join(wrong[:50]))
    return 1 if wrong or ran == 0 else 0


def failures(args):
    failed = [(name, message) for name, outcome, message, _ in results(args.files) if outcome == "Failed"]
    print(f"### Failed tests — {args.title}\n")
    if not failed:
        print("No failed test in the results: the slice stopped before it reported (a build error, a hang or "
              "the timeout), or a test did not run. See the log and the uploaded results.\n")
    for name, message in failed:
        print(f"**`{name}`**\n")
        if message:
            print("```\n" + message[:1500].replace("```", "'''") + "\n```\n")
    return 0


def spelled(time):
    """The seconds of `1 m 3 s`, `977 ms` or `< 1 ms`."""
    unit = {"ms": 0.001, "s": 1, "m": 60, "h": 3600}
    return sum(float(n) * unit[u] for n, u in re.findall(r"([\d.]+) ?(ms|s|m|h)\b", time))


def seconds(args):
    total = {e: collections.Counter() for e in ENGINES}

    def add(engine, name, time, path):
        route = ROUTE.search(name)
        if not route:
            return
        if not engine:
            sys.exit(f"{path}: nothing says which engine this is; pass --engine.")
        total[engine][route[1]] += time

    for path in args.files:
        if path.endswith(".trx"):
            for name, _, _, time in results([path]):
                add(args.engine, name, time, path)
            continue
        with open(path, encoding="utf-8", errors="replace") as f:
            for line in f:
                test = LOG_LINE.search(re.sub(r"\x1b\[[0-9;]*m", "", line))
                if not test:
                    continue
                job = JOB.search(line[:test.start()])
                if job and not job["slice"].startswith("scan"):
                    continue
                add(job["engine"] if job else args.engine, test["name"], spelled(test["time"]), path)

    read = {e: {r: max(1, round(s)) for r, s in sorted(t.items())} for e, t in total.items() if t}
    if not read:
        print("No page scan in these files.", file=sys.stderr)
        return 1
    table = {}
    if args.write and os.path.exists(SECONDS_FILE):
        with open(SECONDS_FILE, encoding="utf-8") as f:
            table = json.load(f)
    table.update(read)
    text = json.dumps({e: table[e] for e in ENGINES if e in table}, indent=2) + "\n"
    if args.write:
        with open(SECONDS_FILE, "w", encoding="utf-8") as f:
            f.write(text)
        print(f"wrote {os.path.relpath(SECONDS_FILE)}: " + ", ".join(f"{e} {len(t)} pages" for e, t in read.items()))
    else:
        print(text, end="")
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    for name, run in (("check", check), ("failures", failures), ("seconds", seconds)):
        sub = commands.add_parser(name)
        sub.set_defaults(run=run)
        sub.add_argument("files", nargs="*" if name == "failures" else "+")
        if name == "failures":
            sub.add_argument("--title", required=True)
        else:
            sub.add_argument("--engine", choices=ENGINES, required=name == "check")
        if name == "seconds":
            sub.add_argument("--write", action="store_true")
    args = parser.parse_args()
    return args.run(args)


if __name__ == "__main__":
    sys.exit(main())
