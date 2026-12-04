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
# with its managed stacks, stops the command, and exits 124.
set -uo pipefail

IDLE=420; LIMIT=0; OUT=TestResults/stall
while [ $# -gt 0 ]; do
    case "$1" in
        --idle) IDLE="$2"; shift 2 ;;
        --limit) LIMIT="$2"; shift 2 ;;
        --out) OUT="$2"; shift 2 ;;
        --) shift; break ;;
        *) echo "run-watched.sh: unknown argument $1" >&2; exit 2 ;;
    esac
done
[ $# -gt 0 ] || { echo "run-watched.sh: no command" >&2; exit 2; }

# The modification time of a file in epoch seconds: BSD stat (macOS) takes -f, GNU stat -c.
mtime() { stat -f %m "$1" 2>/dev/null || stat -c %Y "$1"; }

# Every process with its state, biggest first, in the form each platform's ps has.
processes() {
    if [ "$(uname -s)" = Darwin ]; then ps -axo pid,ppid,stat,etime,pcpu,rss,args -r | head -40
    else ps -eo pid,ppid,stat,wchan:20,etime,pcpu,rss,args --sort=-rss | head -40; fi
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
    if timeout 120 dotnet tool install --tool-path "$tools" dotnet-dump > "$OUT/dump-install.txt" 2>&1; then
        for p in $(pgrep -f 'testhost' || true); do
            timeout 90 "$tools/dotnet-dump" collect -p "$p" --type Mini -o "$OUT/testhost-$p.dmp" >> "$OUT/dump.txt" 2>&1
            timeout 90 "$tools/dotnet-dump" analyze "$OUT/testhost-$p.dmp" -c "clrthreads" -c "clrstack -all" -c "exit" \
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
        pkill -TERM -f testhost || true
        sleep 5
        kill "$PID" 2>/dev/null || true
        pkill -KILL -f 'dotnet' || true
        rm -f "$LOG"
        exit 124
    fi
done

wait "$PID"; RC=$?
rm -f "$LOG"
exit $RC
