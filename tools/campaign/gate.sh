#!/bin/bash
# The last gate of a merge train, run inside heavy.sh:  TRAIN=<worktree name> [PKG=...] [META=...] [SERVERMETA=...] heavy.sh gate.sh [noregen] [nometa] [pre]
#   noregen  skip the types regen (otherwise one regen over the train's tip, then its diff checks)
#   nometa   skip the core Meta classes in META (space-separated class names, one host each)
#   pre      only the packages' filtered tests (PKG, a dotnet test filter) and stop; without it the whole quick run follows,
#            project by project (the core tg tree at four xUnit threads in a host of its own), then the server Meta gameplay
#            classes in SERVERMETA one at a time.
# The train is the worktree .claude/worktrees/<TRAIN> of the main checkout. Logs go to $C/logs/<TRAIN>/ (env.sh).
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
export DOTNET_gcServer=0 DOTNET_GCConserveMemory=5 DOTNET_GCHeapHardLimit=$(printf "0x%x" $(( ${HEAVY_HEAP_GIB:-8} << 30 )))
[ -n "$TRAIN" ] || { echo "gate.sh: set TRAIN to the train's worktree name"; exit 2; }
cd $R/.claude/worktrees/$TRAIN || exit 1
L=$C/logs/$TRAIN; mkdir -p $L
if [ "$1" != "noregen" ]; then
  SCR=$L/scratch-$(date +%s); mkdir -p $SCR
  (unset DOTNET_GCHeapHardLimit; dotnet run -c Release --project tools/Anomaly.Tools.Types -p:UseSharedCompilation=false -- --tg $TG --opendream $OD --out . --scratch $SCR > $L/regen.log 2>&1)
  echo "regen exit $?"; tail -3 $L/regen.log; grep -a ": error " $L/regen.log | sed -E 's# \[/[^]]*\]$##' | sort -u | head -20
  echo "generated ctors dropped:"; git diff -- src/Core/Tg/Generated/Types | grep -E "^-    public [a-z_0-9]+\(\)"
  echo "handwritten mismatches:"; git diff -- tests/Anomaly.Core.Tests/Tools/Types/handwritten-mismatches.tsv | grep -E "^\+[^+]"
  echo "files changed by the regen: $(git status --short | grep -v '^??' | wc -l)"
fi
dotnet build AnomalyStation.sln -p:UseSharedCompilation=false > $L/build.log 2>&1
echo "sln exit $?"; grep -aE "Warning\(s\)|Error\(s\)" $L/build.log | tail -2; grep -aE ": (error|warning) " $L/build.log | sed -E 's# \[/[^]]*\]$##' | sort -u | head -40 | cut -c1-300
dotnet build godot/Anomaly.Client.csproj -c ExportDebug -nologo -v q > $L/client-export.log 2>&1
echo "client ExportDebug exit $?"; grep -aE ": (error|warning) " $L/client-export.log | sed -E 's# \[/[^]]*\]$##' | sort -u | head -20 | cut -c1-300
# macOS time -l reports the peak memory; Git Bash on Windows has no /usr/bin/time, so the runs go untimed there
/usr/bin/time -l true >/dev/null 2>&1 && TIMED="/usr/bin/time -l" || TIMED=
t() { # name, project, filter, extra runner args
  local start=$(date +%s)
  $TIMED dotnet test $2 --no-build --filter "$3" --logger "console;verbosity=normal" $4 > $L/$1.log 2>&1
  echo "$1 exit $? ($(( ($(date +%s)-start)/60 )) min, $(grep -aE "maximum resident set size" $L/$1.log | awk '{printf "%.1f GB peak RSS", $1/1e9}'))"
  grep -aE "^\s+(Passed|Failed|Skipped|Total): |^\s+Failed |Test Run Aborted|OutOfMemory" $L/$1.log | sort -u | head -30 | cut -c1-250
  grep -a -A8 "Error Message" $L/$1.log | head -40 | cut -c1-400
}
if [ "$2" != "nometa" ]; then
  for m in $META; do t meta-$m tests/Anomaly.Core.Tests "FullyQualifiedName~$m"; done
fi
if [ "$3" = "pre" ]; then
  LIFE="FullyQualifiedName~CreateAndDestroyTests|FullyQualifiedName~MobLifecycleTests|FullyQualifiedName~datum_unit_test_create_and_destroy|FullyQualifiedName~RegenerationTests"
  t pkg tests/Anomaly.Core.Tests "Category!=Meta&(${PKG:+$PKG|}$LIFE)"
  exit 0
fi
t analyzers tests/Anomaly.Analyzers.Tests "Category!=Meta"
t maps tools/Anomaly.Tools.Maps/Tests "Category!=Meta"
t core-tg tests/Anomaly.Core.Tests "Category!=Meta&FullyQualifiedName~Anomaly.Core.Tests.Tg.&FullyQualifiedName!~MultizDebugMapTests" "-- xUnit.MaxParallelThreads=4"
t core-rest tests/Anomaly.Core.Tests "Category!=Meta&FullyQualifiedName!~Anomaly.Core.Tests.Tg.&FullyQualifiedName!~MultizDebugMapTests"
t core-multiz tests/Anomaly.Core.Tests "Category!=Meta&FullyQualifiedName~MultizDebugMapTests"
t server tests/Anomaly.Server.Tests "Category!=Meta&FullyQualifiedName!~MultiZGameplayTests&FullyQualifiedName!~MultizDebugBreachTests&FullyQualifiedName!~LevelKeyGameplayTests&FullyQualifiedName!~FallImpactGameplayTests&FullyQualifiedName!~ChangeMapTests"
for c in MultiZGameplayTests MultizDebugBreachTests LevelKeyGameplayTests FallImpactGameplayTests ChangeMapTests; do
  t server-$c tests/Anomaly.Server.Tests "Category!=Meta&FullyQualifiedName~$c"
done
for c in $SERVERMETA; do
  t servermeta-$c tests/Anomaly.Server.Tests "FullyQualifiedName~$c"
done
