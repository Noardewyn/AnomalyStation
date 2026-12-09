#!/bin/bash
# Runs one heavy command (a build or a test run) at a time across the lead and its helpers on this machine: waits for the lock,
# holds it while the command runs, frees it on exit. A lock whose holder is gone is taken over.
# Test runs are kept small for a 16 GB machine (two hosts that boot MetaStation took 10 and 22 GB): the workstation GC (one heap
# instead of the server GC's heap per core), memory-conserving compaction, a heap cap per .NET process (8 GiB; HEAVY_HEAP_GIB
# changes it) so a host that outgrows it fails with an OutOfMemoryException instead of swapping the machine, and the quick run's
# test projects one at a time.
# A test run also gets a watchdog: a test host that, with its child processes, uses under 3 s of CPU in 10 minutes is hung, and
# is killed, so the run ends with "Test host process crashed", the passed count shows how far it got, and the lock passes on.
# So is a busy test host that has run for an hour (a whole project's quick part takes about 10 minutes).
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
lock=$C/heavy.lock
waited=0
while ! mkdir "$lock" 2>/dev/null; do
  if [ -f "$lock/pid" ] && ! kill -0 "$(cat "$lock/pid" 2>/dev/null)" 2>/dev/null; then rm -rf "$lock"; continue; fi
  [ $waited -eq 0 ] && echo "heavy.sh: waiting for: $(cat "$lock/cmd" 2>/dev/null)"
  waited=1; sleep 5
done
echo $$ > "$lock/pid"; echo "$PWD: $*" > "$lock/cmd"
wd=
trap '[ -n "$wd" ] && kill $wd 2>/dev/null; rm -rf "$lock"' EXIT

# shortcut: Git Bash on Windows has no pgrep and its ps sees no native dotnet process, so the watchdog idles there;
# a hung test on Windows needs a manual kill until it gets a Windows process walk
descendants() { command -v pgrep >/dev/null || return 0; local p; for p in $(pgrep -P "$1"); do echo "$p"; descendants "$p"; done; }
cpusec() { ps -o time= -p "$1" 2>/dev/null | awk -F: '{ s = 0; for (i = 1; i <= NF; i++) s = s * 60 + $i; printf "%d\n", s }'; }
elapsed() { ps -o etime= -p "$1" 2>/dev/null | awk '{ d = 0; t = $1; if (index(t, "-")) { split(t, a, "-"); d = a[1]; t = a[2] }
  n = split(t, b, ":"); s = 0; for (i = 1; i <= n; i++) s = s * 60 + b[i]; print d * 86400 + s }'; }
treecpu() { local t=0 p c; for p in "$1" $(descendants "$1"); do c=$(cpusec "$p"); t=$((t + ${c:-0})); done; echo $t; }
watchdog() {
  local top=$1 p c c0 t0 now f
  while kill -0 "$top" 2>/dev/null; do
    sleep 60
    for p in $(descendants "$top"); do
      ps -o command= -p "$p" 2>/dev/null | grep -q -E '^[^ ]*(dotnet exec --runtimeconfig|testhost)' || continue
      if [ "$(elapsed "$p")" -ge 3600 ]; then
        echo "heavy.sh: test host $p has run for an hour (a whole project's quick part takes about 10 minutes): killing it" >&2
        kill "$p" 2>/dev/null; sleep 10; kill -9 "$p" 2>/dev/null; continue
      fi
      c=$(treecpu "$p"); now=$(date +%s); f="$lock/wd.$p"
      if [ ! -f "$f" ]; then echo "$c $now" > "$f"; continue; fi
      read c0 t0 < "$f"
      if [ $((c - c0)) -ge 3 ]; then echo "$c $now" > "$f"
      elif [ $((now - t0)) -ge 600 ]; then
        echo "heavy.sh: test host $p used under 3 s of CPU in 10 minutes: a hung test; killing it" >&2
        kill "$p" 2>/dev/null; sleep 10; kill -9 "$p" 2>/dev/null; rm -f "$f"
      fi
    done
  done
}

case " $* " in
  *" test "*|*test-quick*|*"dotnet test"*|*-tests.sh*|*-full.sh*|*-quick.sh*|*.sh\ *)
    export DOTNET_gcServer=0 DOTNET_GCConserveMemory=5 DOTNET_GCHeapHardLimit=$(printf "0x%x" $(( ${HEAVY_HEAP_GIB:-8} << 30 )))
    # no build process outlives the build: a reused MSBuild node or the compiler server a test's `dotnet run` starts inherits
    # its redirected output, and the test then waited at no CPU until it idled out
    export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false
    watchdog $$ & wd=$! ;;
esac
case "$1" in
  *test-quick.sh)
    # tools/test-quick.sh with its test projects one after another (dotnet test of the solution runs them side by side)
    cd "$(dirname "$1")/.." || exit 1
    shift
    dotnet build AnomalyStation.sln || exit 1
    rc=0
    for p in tests/Anomaly.Analyzers.Tests tools/Anomaly.Tools.Maps/Tests tests/Anomaly.Core.Tests tests/Anomaly.Server.Tests; do
      if [[ " $* " == *" --filter "* ]]; then dotnet test "$p" --no-build "$@" || rc=1
      else dotnet test "$p" --no-build --filter "Category!=Meta" "$@" || rc=1; fi
    done
    exit $rc ;;
esac
"$@"
