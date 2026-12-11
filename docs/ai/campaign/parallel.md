# Two computers on one campaign (2026-12-09)

The rest of the port (D358's order: the leftovers, then the interface and the admin tools, then jobs and the character, the
creatures, the round and off-station, then everything else with the antagonists last) is worked on two computers at once. Both
land their packages on one shared branch, `campaign` on GitHub; the owner merges it into main when a part is ready. This file
says who owns what and how the two stay out of each other's way. Read it at the start of every session, on either computer.

## 1. Who owns what

The owner tells each computer's lead which one it is.

**Computer A**
1. LO30, the last package of group 1: the fat sucker whole and the animal blood types (`briefs/lo30.md`). The luxury
   shuttle's gate's emag came with off-station's OS2.
2. The sweep of the wizard and the blob: both are on main now, yet the plan's group 4 still lists 27 wizard items and 12 blob
   items whose sites are there. Each one is ported or reclassified.
3. Group 3 (`leftovers.md` section 4): jobs and the character, the creatures, the round. Its items are the callers of whole
   systems still to port: the quirks, the personalities, persistence between rounds, the away missions.

**Computer B**
1. Group 2 (`leftovers.md` section 4) after the admin campaign (`docs/ai/specs/admin.md`, D362): the achievements given in
   play, tg's stat panel, the tgui kit, the minimap, the other mobs' HUD buttons, the chat window's leftovers, the admin
   campaign's own leftovers. Its work in progress goes onto `campaign` first. Plan: `docs/ai/specs/interface.md`.
2. Group 4's antagonists still to port (ninja, heretic, cult, abductors, revenant, pirates and the rest), one antagonist a
   package: porting one closes its leftover items.
3. Since 2026-12-11 computer A carries on with items 1 and 2: `b-handoff.md`.

An item that touches both sides (the overmind's stat panel, a wizard achievement) is done by whoever owns its system; the
other leaves it. A new group plan of B's goes in its own file (as `admin.md` and `offstation.md` are).

## 2. Number ranges

Every package takes new numbers; each computer takes them only from its own range. Toma and teatreeman also push to main, so
the ranges start well above the numbers in use on 2026-12-09 (D371, DV1077, not-translated section 300).

| Register | Computer A | Computer B |
|---|---|---|
| Decisions (`DECISIONS.md`) | D380-D429 | D430-D479 |
| Deviations (`DEVIATIONS.md`) | DV1100-DV1299 | DV1300-DV1499 |
| `not-translated.md` sections | 310-359 | 360-409 |
| Test seeds | 18000-18999 | 19000-19999 |
| Package ids | LO30, then A-prefixed (`A1`, `A2`, ...) | B-prefixed (`B1`, `B2`, ...) |

The wire protocol's version (107 on 2026-12-09) cannot be split: a package that changes it takes the next number only when it
lands, after pulling `campaign`; if the other computer landed a bump meanwhile, it takes the one after. A release is made only
when the owner asks, from either computer, after both have pulled.

## 3. Files both computers change

- `CHANGELOG.md`: lines of both sides are kept. Set a union merge once per clone:
  `echo 'CHANGELOG.md merge=union' >> .git/info/attributes`; after a pull, check that no package's line is there twice.
- The generated code (`src/Core/Tg/Generated/**`, `docs/ai/specs/generated/*`, `handwritten-mismatches.tsv`): never merged by
  hand. After a pull that conflicts there, take either side and run the types regen (`tools/convert-tg.sh`, or the regen
  command in `helper-rules.md`). `docs/ai/specs/live-partial.txt`: each computer edits only its own rows.
- `docs/ai/specs/leftovers.md` and `leftovers-inventory.tsv`: computer A owns them. B removes or reclassifies only its own
  rows; A runs `tools/campaign/recount-plan.py` after each pull that brought B's packages.
- `docs/ai/PORT-CHECKLIST.md`: each ticks only its own rows; `python3 tools/checklist/refresh-port-checklist.py` after a pull.
- `docs/ai/specs/not-translated.md`, `DEVIATIONS.md`, `DECISIONS.md`: new entries only inside the computer's range.

## 4. The shared branch

- **Only finished packages go onto `campaign`**: a package is ported on its own local branch and worktree, goes through the
  merge train and the gate (`README.md`), and is squashed into one commit with a plain message. Half-done work never goes
  there: the other computer builds and tests on top of it.
- **Before every push**: `git pull --rebase origin campaign`. If that brought the other computer's packages, build again and
  run the package's own tests; if they touched the same areas or the generated code, run the gate again. Never force-push
  `campaign`.
- **Main moves too** (contributors): every few days one computer, by agreement, merges `origin/main` into `campaign`, runs the
  gate and pushes; the other pulls before its next package.
- **Into main**: when a group or a sensible part of one is ready, one computer merges `campaign` into main, only with the
  owner's yes (ask before EVERY push to main; say what would be pushed). Pushes to `campaign` need no ask.
- After every push to `campaign`, the other computer pulls before it starts its next package.
