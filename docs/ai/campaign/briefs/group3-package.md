# A group 3 package (computer A)

You are a helper on Anomaly Station, an open-source port of SS13 (tgstation) to first-person 3D (Godot + C#). Your package is
one of group 3's, named by the lead: its plan is `docs/ai/specs/character-round.md` (the character, the creatures and the
round; the owner's answers are D381). Read `docs/ai/campaign/helper-rules.md` first: its rules bind you, the sections "Work
already done on main", "Never revert our code to tg's behaviour" and "Context budget" above all (one part per helper).

## What
Your package's section in `character-round.md` section 3: its systems, its items (the inventory rows it closes), its tests and
its visuals; port them with tg's logic whole (D86), visuals and sounds with the mechanic (D142). The character setup on main is
tg's tgui PreferencesMenu translated in the client: new pages and preferences follow it. Anything the plan did not foresee that
needs an owner decision (D29): stop and report.

## Where
- Worktree `.claude/worktrees/<package, lower case>`, branch of the same name, made from `campaign` at its tip. Scratch:
  `$C/logs/<package>/`.

## Your numbers
The ranges `character-round.md` gives your package (deviations, seeds, the not-translated section), inside computer A's.

## Tests (your area only: no quick run)
Your own classes with seeds from your range; a gameplay test per mechanic a player sees; the lifecycle sweeps and
RegenerationTests; the test classes of the files you touch.

## Visual check
One shot script under `$C/logs/<package>/` from `tools/campaign/shots-template.sh` for what shows; don't run it.

## Git
Your parts' commits on your branch (the train squashes them). The last part's code commit carries a plain name for the
package (`The quirks: ...`), a regen commit, if any, `Regenerate the types for ...`. No package ids in commit messages.

## Docs
- `character-round.md`: your package's row noted in progress, then done; a paragraph under its section 6 Results.
- `leftovers-inventory.tsv` and `not-translated.md`: your rows, matched by their whole site text. PORT-CHECKLIST.md (refresh
  it), DEVIATIONS.md, CHANGELOG.md, required-models.md as helper-rules says.

## Done means
Your package's items are ported, removed as stale or reclassified with their reason; your commits are on your branch; the
build is clean and your area's tests are green; the docs are current. Then report as helper-rules says.
