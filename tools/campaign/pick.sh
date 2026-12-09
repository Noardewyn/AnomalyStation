#!/bin/bash
# TRAIN=<worktree name> pick.sh <commit>...: cherry-pick into the train's worktree, resolving the shared docs additively and the
# generated index and bitmap as ours. Stops on a conflict in any other file.
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
P=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
[ -n "$TRAIN" ] || { echo "pick.sh: set TRAIN to the train's worktree name"; exit 2; }
cd $R/.claude/worktrees/$TRAIN || exit 2
for c in "$@"; do
  git cherry-pick $c > /dev/null 2>&1
  while true; do
    conf=$(git diff --name-only --diff-filter=U)
    [ -z "$conf" ] && break
    other=""
    for f in $conf; do
      case "$f" in
        CHANGELOG.md) python3 $P/resolve-union.py --theirs-first "$f" > /dev/null ;;
        docs/ai/PORT-CHECKLIST.md|docs/ai/specs/gaps.md|godot/scripts/Shared/Tgui/TguiWindows.cs|docs/ai/specs/not-translated.md|docs/ai/required-models.md|docs/ai/DEVIATIONS.md|docs/ai/translation-rules.md)
          python3 $P/resolve-union.py "$f" > /dev/null ;;
        docs/ai/specs/generated/*|src/Core/Tg/Generated/Types/TypeConstants.g.cs|src/Core/Tg/Generated/TypeOrder.g.cs|tests/Anomaly.Core.Tests/Tools/Types/handwritten-mismatches.tsv)
          git checkout --ours "$f" ;;
        src/Core/Tg/Generated/Types/UndeclaredOverrides.g.cs) python3 $P/resolve-gen.py --intersect "$f" > /dev/null ;;
        tests/Anomaly.Core.Tests/Tools/Types/handwritten-defaults.tsv) python3 $P/resolve-gen.py --sorted-union "$f" > /dev/null ;;
        src/Core/Tg/Generated/Types/*.g.cs) python3 $P/resolve-gen.py --intersect "$f" > /dev/null ;;
        *) other="$other $f" ;;
      esac
    done
    if [ -n "$other" ]; then echo "STOP at $c: $other"; exit 1; fi
    git add -u
    if grep -lE "^(<<<<<<<|>>>>>>>) " $conf 2>/dev/null; then echo "markers left at $c"; exit 1; fi
    GIT_EDITOR=true git cherry-pick --continue > /dev/null 2>&1 || { [ -z "$(git diff --name-only --diff-filter=U)" ] && break; }
  done
  echo "picked $c -> $(git log --oneline -1 | cut -c1-80)"
done
