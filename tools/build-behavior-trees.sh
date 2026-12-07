#!/bin/sh
# Compiles tg's *.bt.json behaviour trees with tg's own tools/build_bt.py (it resolves the DM defines in them) and copies the output to
# src/Core/Tg/BehaviorTrees/, embedded in Anomaly.Core.Tg (BehaviorTreeFiles), so the server needs no tg clone at run time (DV251).
# Rerun only when tg's snapshot changes. tg's clone: $ANOMALY_TGSTATION, else ../tgstation beside the repository or beside a worktree's main checkout.
set -eu
root=$(git -C "$(dirname "$0")" rev-parse --show-toplevel)
main=$(dirname "$(git -C "$root" rev-parse --path-format=absolute --git-common-dir)")
tg=${ANOMALY_TGSTATION:-}
[ -n "$tg" ] || { [ -d "$root/../tgstation" ] && tg=$root/../tgstation; } || tg=$main/../tgstation
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
ln -s "$(cd "$tg" && pwd)/code" "$scratch/code"
python3 "$tg/tools/build_bt.py" --repo-root "$scratch"
out=$root/src/Core/Tg/BehaviorTrees
rm -rf "$out"
mkdir -p "$out"
cp -R "$scratch/build/behavior_trees/code" "$out/code"
# DEVIATION(DV1026): tg's mimic_animator.bt.json sets "key" on its basic_ranged_attack, move_to_target and acquire_target/update_combat_targets/nearest nodes, a var none has (theirs is target_key), so
# building the animator's controller (made when a wand or staff of animation is itself animated) throws; the compiled copy reads each as target_key, in that file only.
python3 - "$out/code/modules/mob/living/basic/ruin_defender/mimic/mimic_animator.bt.compiled.json" <<'PY'
import sys
path = sys.argv[1]
text = open(path, encoding="utf-8").read()
for node in ("basic_ranged_attack", "move_to_target", "acquire_target/update_combat_targets/nearest"):
    old = '"type":"/datum/bt_node/ai_behavior/%s","key":' % node
    assert text.count(old) == 1, "mimic_animator.bt.json changed: recheck DV1026"
    text = text.replace(old, '"type":"/datum/bt_node/ai_behavior/%s","target_key":' % node)
open(path, "w", encoding="utf-8", newline="").write(text)
PY
find "$out" -name '*.json' | wc -l
