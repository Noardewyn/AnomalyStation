# The porting campaign's kit

How a lead agent runs the porting campaign on a computer: the shared branch, the helpers, the merge train and the gate. Two
computers run it at once (`parallel.md`). The plan of group 1 and the inventory of everything left is
`docs/ai/specs/leftovers.md` (D358) with `leftovers-inventory.tsv`; the admin tools' plan is `docs/ai/specs/admin.md`,
off-station's `docs/ai/specs/offstation.md`, group 2's (computer B) `docs/ai/specs/interface.md`.

| File | What |
|---|---|
| `parallel.md` | who owns what on the two computers, their number ranges, the rules of the shared branch |
| `helper-rules.md` | the rules every package helper follows (given with each brief) |
| `briefs/` | the briefs of the packages not started yet |
| `open-notes.md` | what the owner should check by hand in the real client |
| `tools/campaign/` | the scripts: `heavy.sh` (one heavy run at a time), `gate.sh`, `pick.sh` and `trainpick.sh` (the merge train), the conflict resolvers, `recount-plan.py`, `shots-template.sh` |

## 1. Setting up a computer

1. Clone the repository; next to it, clone tgstation at snapshot `1d99bd7f` (read-only) and OpenDream (the types regen reads
   both: `TG=` and `OD=` point elsewhere). Run `tools/convert-tg.sh` once (the icons and sounds).
2. `git fetch origin && git switch campaign` (track `origin/campaign`).
3. Git identity: the GitHub noreply address (`git config user.email <id>+<name>@users.noreply.github.com`); GitHub refuses
   pushes with a private address. No AI attribution in commits.
4. `echo 'CHANGELOG.md merge=union' >> .git/info/attributes`.
5. This computer's scratch is `.claude/campaign/` (git-ignored): the heavy-run lock, the logs, the shots.

## 2. The rules the owner set

- Ask before EVERY push to main; nothing reaches main without the owner's yes. Pushes to `campaign` are part of the flow.
- At most two helpers at once on a computer, model opus, effort high; one part of a package per helper (`helper-rules.md`).
- Pause at 95% of the weekly usage limit and tell the owner; start no new package from about 92%.
- Every build and test through `tools/campaign/heavy.sh`, in the background; no polling. Helpers run only their area's tests;
  the gate is the only full run. Never build or test the Windows client. No paid services. Downloads only with the owner's yes.
- No package ids or owner notes in code, test names, CHANGELOG lines or commit messages (they are fine in `docs/ai`).
- Never `git add -A` or `git add .` in a worktree (the godot/assets/tg link gets committed). Delete branches after landing.
- `../tgstation` is read-only; no Goonstation code (D80).

## 3. A package, start to end

1. `git pull --rebase origin campaign` in the main checkout (which stays on `campaign`).
2. The helper's worktree: `git worktree add -b <pkg> .claude/worktrees/<pkg> campaign`, then
   `ln -s $PWD/godot/assets/tg .claude/worktrees/<pkg>/godot/assets/tg`. Brief: `helper-rules.md` plus the package's brief
   (numbers from this computer's ranges). The helper commits part by part on `<pkg>` and ends each part with
   `CHECKPOINT <pkg>: part n of m, <handoff>`; the lead starts a fresh helper for the next part.
3. The train (one or two packages): `git worktree add -b train-X .claude/worktrees/train-X campaign`, link the assets, then
   `tools/campaign/trainpick.sh train-X <commits...>` (it resolves the shared docs and the generated files; other conflicts by
   hand, `git add`, rerun with the commits left). Then `python3 tools/checklist/refresh-port-checklist.py` (commit "Docs:
   recount the port checklist") and, in the train worktree, `python3 tools/campaign/recount-plan.py` (commit "Docs: recount
   the leftovers plan"; class by hand what it lists).
4. The gate, in the background: `TRAIN=train-X tools/campaign/heavy.sh tools/campaign/gate.sh regen nometa`. Its known
   failures are listed in the last landing's notes; anything else is fixed on the train (its tests rerun filtered).
5. Land: `git branch land-X campaign; git switch land-X; git cherry-pick -n $(git rev-list --reverse campaign..train-X);
   git commit -m "$(git show -s --format=%B <the package's named commit>)"`. Check: `git diff --stat train-X HEAD` is empty, the
   message has no package id, no `godot/assets/tg`. Then `git switch campaign && git merge --ff-only land-X`,
   `git pull --rebase origin campaign` (section 4 of `parallel.md` when it brought something), `git push origin campaign`.
6. Clean up: remove the assets links, `git worktree remove --force` the package and train worktrees, `git branch -D` the
   three branches, mark the package done in its plan.
7. Shots: the package's shot script (`shots-template.sh`), one `ONLY=<shot>` per server, the first run builds (then
   `NOBUILD=1`). A fresh opus subagent reviews the PNGs (never the lead's own context); the good ones go to the owner.

## 4. Into main (only with the owner's yes)

`git fetch origin`, merge `origin/main` into `campaign`, run the gate, then fast-forward main to `campaign` and push, after
saying what would be pushed. If the wire protocol changed since the last release (warning ANOMVER01, BuildInfoTests red), a
release comes first (`tools/release.sh minor`, `docs/versioning.md`), when the owner agrees. Then the owner's machine runs
`tools/convert-tg.sh` once if the sounds or icons changed.
