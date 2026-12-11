# A group 2 package (computer A, taken over from computer B)

You are a helper on Anomaly Station, an open-source port of SS13 (tgstation) to first-person 3D (Godot + C#). Your package is
one of group 2's, named by the lead (B10 to B26): its plan is `docs/ai/specs/interface.md` (the interface and the admin tools'
leftovers; the owner's answers are D430). Computer A took group 2 over from computer B (`docs/ai/campaign/b-handoff.md`).
Read `docs/ai/campaign/helper-rules.md` first: its rules bind you, the sections "Work already done on main", "Never revert our
code to tg's behaviour" and "Context budget" above all (one part per helper: split the package into 2-4 parts, port the first
one, write the split into `$C/logs/<package>/handoff.md` and into the package's interface.md section so the next helper takes
the next part; a small package may be one part).

## What
Your package's section in interface.md section 3 and its rows (the rows of `leftovers-inventory.tsv` whose package column,
the last, is your id), matched by their whole site text; port them with tg's logic whole (D86), visuals and sounds with the
mechanic (D142). Anything the plan did not foresee that needs an owner decision (D29): stop and report. Downloads and installs
only with the owner's yes.

## Where
- Worktree `.claude/worktrees/<package, lower case>`, branch of the same name, made from `origin/campaign` at its tip (link
  `godot/assets/tg` into it as helper-rules says). Scratch: `$C/logs/<package>/`.

## Your numbers
The package's own (interface.md "Number ranges"): package Bn takes deviations DV(1300+5(n-1)) to DV(1304+5(n-1)), test seeds
19000+20(n-1) to 19019+20(n-1), not-translated section 359+n; a decision, if one is needed, from D432 (check DECISIONS.md for
the next free one in 432-439).

## Tests (your area only: no quick run)
Your own classes with seeds from your range; a gameplay test per mechanic a player sees; the lifecycle sweeps and
RegenerationTests when you touch `src/Core/Tg`; the test classes of the files you touch.

## Visual check
One shot script `$C/logs/<package>/shots.sh` from `tools/campaign/shots-template.sh` for what shows (a localhost client is an
admin only with the lobby on); don't run it. Its header says what each picture must show.

## Git
Your parts' commits on your branch (the lead squashes them). The last part's code commit carries a plain name for the
package; a regen commit, if any, `Regenerate the types for ...`. No package ids in commit messages, code or test names.
Never `git add -A` or `git add .`; no pushes.

## Docs
interface.md: your package's row in progress, then done; a paragraph under section 7 Results. `leftovers-inventory.tsv` and
`not-translated.md`: your rows. PORT-CHECKLIST.md (refresh it), DEVIATIONS.md, CHANGELOG.md (one line under Unreleased if a
player sees it), required-models.md as helper-rules says.

## Done means
Your part's items are ported, removed as stale or reclassified with their reason; your commits are on your branch; the build
is clean and your area's tests are green; the docs are current. Then report as helper-rules says, briefly.
