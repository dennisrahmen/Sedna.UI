#!/usr/bin/env bash
# Runs a command and, when it stops producing output or outlives its limit, leaves what is
# needed to see where it waits instead of being cancelled with nothing.
#
#   build/run-watched.sh --idle 420 --limit 1320 --out TestResults/stall -- dotnet test ...
#
#   --idle SECONDS   no output for this long is a stall (default 420)
#   --limit SECONDS  the command may not run longer than this (default: no limit)
#   --out DIR        where the evidence goes (default TestResults/stall)
#
# `--blame-hang` times one test; a stall in a fixture, a browser launch, the server or a
# teardown is not a test, so nothing else sees it. On a stall this writes the process
# list with each process's state, the last lines of output and a mini dump of every testhost
# with its managed stacks, stops the command, and exits 124. It only ever touches the command's own process tree.
# A `dotnet test` without a `--logger` is given the console logger, because it prints nothing until the end otherwise.
set -uo pipefail

# shellcheck source=build/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
accept 0 "--idle= --limit= --out=" "$@"

IDLE=420; LIMIT=0; OUT=TestResults/stall
while [ $# -gt 0 ]; do
    case "$1" in
        --idle) IDLE="$2"; shift 2 ;;
        --limit) LIMIT="$2"; shift 2 ;;
        --out) OUT="$2"; shift 2 ;;
        --) shift; break ;;
    esac
done
[ $# -gt 0 ] || { echo "run-watched.sh: no command" >&2; exit 2; }

# The modification time of a file in epoch seconds. Chosen by platform, never by trying one form and
# falling back: on GNU `stat -f` means "file system" and prints a report instead of failing.
if [ "$(uname -s)" = Darwin ]; then mtime() { stat -f %m "$1"; }; else mtime() { stat -c %Y "$1"; }; fi

# `timeout` is coreutils, not part of macOS: used where it is there, and the command runs without it where it is not.
bounded() { local n="$1"; shift; if command -v timeout > /dev/null 2>&1; then timeout "$n" "$@"; else "$@"; fi; }

# `dotnet test` prints nothing until the run ends unless the console logger reports each test, and a
# run that prints nothing for the idle limit is what this script calls a stall. So a `dotnet test`
# without a logger of its own is given the console logger at normal verbosity.
if [ "$(basename "$1")" = dotnet ] && [ "${2:-}" = test ]; then
    has_logger=0
    for a in "$@"; do case "$a" in --logger|--logger=*|-l) has_logger=1 ;; esac; done
    if [ "$has_logger" -eq 0 ]; then
        first="$1"; shift 2
        set -- "$first" test --logger "console;verbosity=normal" "$@"
    fi
fi

# The command's process and everything below it, found from its PID alone with `ps -o pid=,ppid=`
# (the same on BSD and GNU). Nothing is ever found by name: on a shared machine another session's
# test host has the same name as ours.
tree() {
    local table; table="$(ps -axo pid=,ppid=)"
    local found=" $1 " grew=1 pid ppid
    while [ "$grew" -eq 1 ]; do
        grew=0
        while read -r pid ppid; do
            case "$found" in *" $ppid "*) case "$found" in *" $pid "*) ;; *) found="$found$pid "; grew=1 ;; esac ;; esac
        done <<< "$table"
    done
    echo $found
}

# The tree's processes with their state, in the form each platform's ps has.
processes() {
    local pids; pids="$(tree "$PID" | tr ' ' ',')"
    if [ "$(uname -s)" = Darwin ]; then ps -o pid,ppid,stat,etime,pcpu,rss,args -p "$pids"
    else ps -o pid,ppid,stat,wchan:20,etime,pcpu,rss,args -p "$pids"; fi
}

LOG="$(mktemp)"
"$@" > >(tee "$LOG") 2>&1 &
PID=$!
START=$(date +%s)

evidence() {
    local why="$1"
    mkdir -p "$OUT"
    {
        echo "$why"
        echo "after $(( $(date +%s) - START )) s; output idle for $(( $(date +%s) - $(mtime "$LOG") )) s"
        echo; echo "--- processes (state, kernel wait) ---"
        processes
        echo; echo "--- last output ---"
        tail -n 40 "$LOG"
    } > "$OUT/stall.txt" 2>&1
    echo "run-watched.sh: $why" >&2

    # The dump tool comes from nuget.org, only now, so a healthy run never needs it.
    local tools="$OUT/.tools"
    if bounded 120 dotnet tool install --tool-path "$tools" dotnet-dump > "$OUT/dump-install.txt" 2>&1; then
        for p in $(for q in $(tree "$PID"); do ps -o pid=,args= -p "$q" | grep testhost | awk '{print $1}'; done); do
            bounded 90 "$tools/dotnet-dump" collect -p "$p" --type Mini -o "$OUT/testhost-$p.dmp" >> "$OUT/dump.txt" 2>&1
            bounded 90 "$tools/dotnet-dump" analyze "$OUT/testhost-$p.dmp" -c "clrthreads" -c "clrstack -all" -c "exit" \
                > "$OUT/testhost-$p.stacks.txt" 2>&1
        done
    fi
    rm -rf "$tools"
}

while kill -0 "$PID" 2>/dev/null; do
    sleep 15
    NOW=$(date +%s)
    AGE=$(( NOW - $(mtime "$LOG") ))
    WHY=""
    if [ "$AGE" -gt "$IDLE" ]; then WHY="stalled: no output for ${AGE} s (limit ${IDLE} s)"; fi
    if [ -z "$WHY" ] && [ "$LIMIT" -gt 0 ] && [ $(( NOW - START )) -gt "$LIMIT" ]; then WHY="over its limit of ${LIMIT} s"; fi
    if [ -n "$WHY" ]; then
        evidence "$WHY"
        # Only what this script started. The tree is taken once, before anything is signalled, and that list
        # is what is killed: a child whose parent has already died is no longer reachable from the PID.
        mine="$(tree "$PID")"
        kill -TERM $mine 2>/dev/null || true
        sleep 5
        kill -KILL $mine 2>/dev/null || true
        rm -f "$LOG"
        exit 124
    fi
done

wait "$PID"; RC=$?
rm -f "$LOG"
exit $RC
