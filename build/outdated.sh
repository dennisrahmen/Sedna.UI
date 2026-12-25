#!/usr/bin/env bash
#
# Lists the NuGet packages, GitHub Actions and Docker images that have a newer version. It
# only prints: nothing is changed, and nothing opens a pull request. Run it before a release.
#
# Known security problems in the NuGet packages are reported by the repository's Dependabot
# alerts. Those do not cover an action pinned to a commit or a Docker image; this list does.
#
# Prints a table and exits 0 whether or not something is newer. Exits 1 when a source could not be
# read, because a missing answer would otherwise look like "up to date". Needs the network, the
# .NET SDK, git and python3.
#
# Usage:  build/outdated.sh
#
set -euo pipefail

# shellcheck source=build/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
accept 0 "" "$@"

cd "$(dirname "${BASH_SOURCE[0]}")/.."

python3 - <<'PY'
import concurrent.futures
import json
import pathlib
import re
import subprocess
import sys
import urllib.request

# What moves by hand, and why. NEW_MAJOR holds back a new major version only.
NEW_MAJOR = {
    "Microsoft.AspNetCore.Components.Web": "a new .NET version is a decision",
    "Microsoft.AspNetCore.Mvc.Testing": "a new .NET version is a decision",
    "Microsoft.Build.Framework": "moves with .NET: 18.x brings a package that does not support .NET 10",
    "dotnet/sdk": "a new .NET version is a decision",
    "dotnet/aspnet": "a new .NET version is a decision",
}
ALWAYS = {
    "Microsoft.Playwright": "moves with the image in tests.yml (BrowserFloorTests)",
    "playwright/dotnet": "moves with the Microsoft.Playwright package (BrowserFloorTests)",
}


def run(*command):
    done = subprocess.run(command, capture_output=True, text=True, timeout=300)
    if done.returncode:
        raise RuntimeError(f"{' '.join(command)}\n{done.stdout}{done.stderr}".strip())
    return done.stdout


def number(version):
    return tuple(int(part) for part in version.split("."))


def held(name, current, latest):
    major = current.split(".")[0] != latest.split(".")[0]
    return ALWAYS.get(name) or (NEW_MAJOR.get(name) if major else None)


def packages():
    # Asked twice: the newest version of all would hide a newer one of the same major version.
    return sorted(outdated() | outdated("--highest-minor"))


def outdated(*options):
    report = json.loads(run("dotnet", "list", "Sedna.UI.slnx", "package", "--outdated", *options, "--format", "json"))
    problems = [p["text"] for p in report.get("problems", []) if p.get("level") == "error"]
    if problems:
        raise RuntimeError("\n".join(problems))
    return {
        (package["id"], package["resolvedVersion"], package["latestVersion"])
        for project in report["projects"]
        for framework in project.get("frameworks", [])
        for package in framework.get("topLevelPackages", [])
    }


def action(repository, current):
    refs = run("git", "ls-remote", "--tags", "--refs", f"https://github.com/{repository}")
    latest = max(re.findall(r"refs/tags/v(\d+\.\d+\.\d+)$", refs, re.M), key=number)
    return [(repository, current, latest)] if number(latest) > number(current) else []


def image(name, current, shape):
    with urllib.request.urlopen(f"https://mcr.microsoft.com/v2/{name}/tags/list", timeout=60) as answer:
        tags = json.load(answer)["tags"]
    latest = max((m.group(1) for m in map(re.compile(shape).fullmatch, tags) if m), key=number)
    return [(name, current, latest)] if number(latest) > number(current) else []


workflows = "\n".join(f.read_text() for f in sorted(pathlib.Path(".github/workflows").glob("*.yml")))
dockerfile = pathlib.Path("src/Sedna.UI.Catalogue/Dockerfile").read_text()

actions = sorted(set(re.findall(r"uses: ([\w.-]+/[\w.-]+)[\w./-]*@[0-9a-f]{40} # v(\d+\.\d+\.\d+)", workflows)))
dotnet = sorted(set(re.findall(r"^FROM mcr\.microsoft\.com/(dotnet/\w+):(\d+\.\d+)", dockerfile, re.M)))
browsers = sorted(set(re.findall(r"mcr\.microsoft\.com/(playwright/dotnet):v(\d+\.\d+\.\d+)-(\w+)", workflows)))
if not (actions and dotnet and browsers):
    sys.exit("outdated.sh: found no actions or no images to look up; their notation has changed.")

lookups = [("NuGet packages", packages, ())]
lookups += [("GitHub Actions", action, found) for found in actions]
lookups += [("Docker images", image, (name, current, r"(\d+\.\d+)")) for name, current in dotnet]
lookups += [("Docker images", image, (name, current, rf"v(\d+\.\d+\.\d+)-{base}")) for name, current, base in browsers]

newer, failed = {}, []
with concurrent.futures.ThreadPoolExecutor(8) as pool:
    started = [(kind, pool.submit(look, *arguments)) for kind, look, arguments in lookups]
    for kind, lookup in started:
        rows = newer.setdefault(kind, [])
        try:
            rows += lookup.result()
        except Exception as problem:
            failed.append(f"{kind}: {problem}")

for kind, rows in newer.items():
    print(kind)
    for name, current, latest in rows:
        reason = held(name, current, latest)
        print(f"  {name:<40} {current:>10} -> {latest:<10}{f'   held: {reason}' if reason else ''}".rstrip())
    if not rows and not any(f.startswith(kind) for f in failed):
        print("  nothing newer")
    print()

if failed:
    sys.exit("Could not be read, so the list is incomplete:\n" + "\n".join(failed))
PY
