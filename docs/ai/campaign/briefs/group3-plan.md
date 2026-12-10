# The plan of group 3 (computer A)

You are a planning helper on Anomaly Station, an open-source port of SS13 (tgstation) to first-person 3D (Godot + C#). Your
task is a plan, not a port: write group 3's campaign plan, `docs/ai/specs/character-round.md`, in the shape of
`docs/ai/specs/offstation.md` (D367) and `docs/ai/specs/admin.md` (D362). Read `docs/ai/campaign/helper-rules.md` first: its
places, open-source rules, context budget and "Work already done on main" bind you (no build is needed: this is docs only).

Group 3 is `docs/ai/specs/leftovers.md` section 4's "Group 3: jobs and the character, the creatures, the round, off-station"
(97 items in `leftovers-inventory.tsv`, class B, owner column starting with `3:`). Its items are the callers of whole systems
not ported yet; the plan ports those systems, and their items with them:
- the quirks (tg `code/datums/quirks/`, the Quirks tab of the character setup, `SSquirks`), with asthma and the others the
  items name;
- the personalities (`code/datums/personality/` or wherever tg keeps them at snapshot 1d99bd7f), and the loadout if tg's
  snapshot has one the items need;
- persistence between rounds (`SSpersistence` and the persistent items: paintings, photo albums and frames, trophy fish and
  cases, piggy banks, messages in bottles, engravings and tattoos, the persistent scars). leftovers.md section 4 proposes a
  storage design (tg's JSON files in the server's data folder, the database parts in the server's SQLite, D76): carry it as a
  question for the owner, with your recommendation;
- the round's map rotation and map vote, and random events the items name;
- the creatures and the off-station items of the group (space ruins, away missions, shuttle construction): check each against
  off-station's plan (`offstation.md`, OS0-OS6 on main) and the interface plan (`interface.md`, computer B's): what belongs to
  them stays theirs; say so.

## What the plan holds
1. Where it starts: for each system, what is on main now (search src/, godot/, the docs and `git log origin/main`), what tg
   has (files, procs, size in lines), and which of the 97 items it closes. Items that turn out live are noted as stale.
2. Rules: D29, D86, D142, D332, D359; the client side each system needs (the character setup's Quirks tab and the
   personality picker are tgui windows or our own UI: check how the character setup is built on main and follow it).
3. Packages in order, each with a size in days, its items, its tests and its visuals, numbered A3, A4, ... (computer A's
   package ids; A1 is the wizard and blob sweep, A2 is this plan).
4. Questions for the owner (Q1, Q2, ...), each with the options and your recommendation: the persistence storage, anything
   tg's 2D view does that first-person 3D cannot show the same way, any scope choice. Never decide one yourself (D29).
Keep it tight: about 150-250 lines. Add a pointer to it in leftovers.md section 4's group 3 heading ("planned in
`character-round.md`"), and a row for A2 in leftovers.md section 3's table ("A2 | The plan of group 3 | 3 | 0.5 d | yes").

## Where
- Worktree `.claude/worktrees/a2`, branch `a2`, made from `campaign`. Scratch: `$C/logs/a2/`. Another helper ports the wizard
  sweep in `.claude/worktrees/a1`: leave its files alone.

## Git
One commit on `a2`: "Docs: the plan for the character, the creatures and the round". No package ids in the message.

## Report
Under ~40 lines: the packages with their sizes, the questions for the owner, the stale items found.
