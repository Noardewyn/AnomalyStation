# A1: the sweep of the wizard and the blob (computer A)

You are a helper on Anomaly Station, an open-source port of SS13 (tgstation) to first-person 3D (Godot + C#). Your package
is A1 of the leftovers campaign: the sweep of the wizard's and the blob's leftover items. Read
`docs/ai/campaign/helper-rules.md` first: its rules bind you, the sections "Work already done on main", "Never revert our code
to tg's behaviour" and "Context budget" above all (one part per helper).

The wizard (pull request #45, commit 79dd2031) and the blob (#34, #35, #44, and the contributor's plan `docs/ai/specs/blob.md`)
were ported on main by contributors, outside the campaign. The plan's group 4 (`docs/ai/specs/leftovers.md` section 4) still
lists their items: the rows of `leftovers-inventory.tsv` of class B whose owner column (the fifth) starts with `4:` and names
the wizard or the blob (about 58 rows, some of them shared with other antagonists: `4: antags (heretic, wizard, cult, ...)`).
Their sites are in the code now, so each item is ported or reclassified (D29: nothing dropped silently).

## The parts
**Part 1, the audit (always first, docs only).** For every such row, find whether its item is live now (search src/, godot/,
`git log origin/main -- <path>`, the wizard's and the blob's own docs and their "left out" lists), and sort it:
- live now: remove the row (it is stale) and close its not-translated.md row, naming the file that does it now;
- waits for the blob plan's own next package (blob.md "B5. Spores, zombies, blobbernauts": the factory's spores, the
  blobbernaut, `create_spore`, the zombies): keep it B with the owner `4: blob plan B5 (spores, zombies, blobbernauts)`. B5 is
  the blob contributor's package: don't port it;
- left out on purpose by the wizard's or the blob's port (their docs say why): keep it B or C with that reason;
- still blocked by another system (another antagonist, the achievements of group 2, the quirks of group 3): keep it B and
  correct the owner, dropping the wizard or blob part of a shared row's owner if that part is live;
- portable now (its system is live, it only needs translating): class A, with a size in hours.
Write the result to the handoff: a table (row, verdict, file or reason) and, for the class A items, a split into port parts
of about a day each. Update the inventory and not-translated.md for the stale and reclassified rows, run
`python3 tools/campaign/recount-plan.py`, check `git diff --stat` and commit part 1 ("Docs: sort the wizard's and the blob's
leftover items"). If the class A items come to more than about four days of work, stop after part 1 and say so in your
report with the list: the lead decides the scope with the owner.

**Parts 2 and on, the ports.** One part per helper, as helper-rules says, on the wizard's and the blob's code as it is on
main (their reworks stay: the overmind's keys and eye, the wizard's HUD and spellbook).

## Where
- Worktree `.claude/worktrees/a1`, branch `a1`, made from `campaign` at its tip when you start. Scratch: `$C/logs/a1/`.
- LO30 is ported at the same time on branch `lo30` (the fat sucker and the animal blood types): leave those.

## Read first (beyond helper-rules)
- `docs/ai/DECISIONS.md`: D29, D86, D142, D333, D358, D359. `docs/ai/specs/blob.md`. leftovers.md sections 4 and 8.
- The wizard's code: `src/Core/Tg/modules/antagonists/wizard/`, `src/Core/Tg/modules/spells/`, and the wizard docs #45 added
  (`git show --stat 79dd2031 -- docs`).

## Your numbers (computer A's ranges)
- not-translated section 311, "## 311. The wizard's and the blob's items left (leftovers A1, D358)", appended at the end,
  only for rows you leave that have no row yet. Deviations DV1110-DV1129. Test seeds 18100-18299.

## Tests (your area only: no quick run)
- Part 1 is docs only: no build. The ports: a gameplay test per ported item where tg's behaviour is visible, the lifecycle
  sweeps and RegenerationTests, and the wizard and blob test classes you touch (grep tests/).

## Visual check
For the ported items whose state shows: one shot script under `$C/logs/a1/` from `tools/campaign/shots-template.sh`; don't run
it. Otherwise say none is needed.

## Git
Your parts' commits on `a1` (the train squashes them). The last part's code commit is named
`The wizard's and the blob's leftover items`; a regen commit, if any, `Regenerate the types for the wizard's and the blob's
items`. No package ids in commit messages.

## Docs
- leftovers.md: an A1 row in section 3's package table ("A1 | The sweep of the wizard and the blob | 4 | (after the audit) |
  yes") and a "### A1." section after LO30's; section 4's sweep note updated; a paragraph under section 8 Results.
- leftovers-inventory.tsv: your rows only, matched by their whole site text. PORT-CHECKLIST.md, DEVIATIONS.md and
  CHANGELOG.md as helper-rules says.

## Done means
Every wizard and blob row of group 4 is ported, removed as stale or reclassified with its reason; your commits are on `a1`;
the build is clean and your area's tests are green; the docs are current. Then report as helper-rules says.
