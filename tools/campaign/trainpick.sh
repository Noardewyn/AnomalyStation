#!/bin/bash
# usage: trainpick.sh <train worktree> <commit>...: pick each; auto-resolve a leftovers.md-only stop; fix checklist doubles; report resurrected table rows
# The commits keep the checkout's git identity (user.name, user.email): set it to the GitHub noreply address before a train.
. "$(dirname "${BASH_SOURCE[0]}")/env.sh"
SP=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd); T=$1; shift
cd $R/.claude/worktrees/$T || exit 2
for c in "$@"; do
  if git rev-parse -q --verify CHERRY_PICK_HEAD >/dev/null; then out="STOP at $c:  docs/ai/specs/leftovers.md"; else out=$(TRAIN=$T $SP/pick.sh $c 2>&1 | tail -1); fi
  while echo "$out" | grep -q "^STOP"; do
    rest=$(echo "$out" | sed 's/^STOP at [^:]*: *//; s/docs\/ai\/specs\/leftovers.md//' | xargs)
    [ -n "$rest" ] && { echo "$out"; exit 1; }
    python3 $SP/lomd.py >/dev/null; git add docs/ai/specs/leftovers.md
    out=$(TRAIN=$T $SP/pick.sh --continue 2>&1 | tail -1)
  done
  echo "$out"
  if [ -n "$(python3 $SP/ckdup.py | grep '^\[')" ]; then python3 $SP/cklrows2.py $c HEAD^ | grep -v "deferred leaves"; git add docs/ai/PORT-CHECKLIST.md; git commit -q --amend --no-edit; echo "  checklist rebuilt"; fi
  for f in docs/ai/specs/not-translated.md docs/ai/specs/leftovers-inventory.tsv docs/ai/specs/live-partial.txt; do
    r=$(comm -12 <(diff <(git show $c^:$f) <(git show $c:$f) | grep "^<" | cut -c3- | grep -E '^\| `|	' | sort) <(sort $f))
    [ -n "$r" ] && { echo "  resurrected in $f:"; echo "$r" | while IFS= read -r l; do grep -nF -- "$l" $f | head -2 | cut -c1-120; done; }
  done
done
