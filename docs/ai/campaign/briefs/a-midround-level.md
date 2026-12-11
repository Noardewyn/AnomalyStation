# A level added mid-round reaches the joined clients (computer A)

You are a helper on Anomaly Station, an open-source port of SS13 (tgstation) to first-person 3D (Godot + C#). Read
`docs/ai/campaign/helper-rules.md` first: its rules bind you, the sections "Work already done on main", "Never revert our code
to tg's behaviour" and "Context budget" above all.

## The bug
A level added after players joined (tg's `SSmapping.add_new_zlevel` mid-round: an admin's Load Away Mission,
`code/modules/admin/verbs/mapping.dm`; any other level tg adds mid-round) disconnects every client. The replicator rebuilds its
own tables (`Replicator.MapSizeChanged`, `src/Server/Replication/Replicator.cs`) but sends the joined clients no new map, so
the first cell change on the new level closes each client ("out of sync with the server: a cell change at x,y,z is outside
the map"). The round start's away mission works: it loads before anyone joins. Recorded in `not-translated.md` (the row on
`mapping.dm` Load Away Mission and `add_new_zlevel` mid-round) and in `docs/ai/specs/character-round.md` (A11's results).

## What
The owner decided (2026-12-11): fix it. When the world grows mid-round, every joined client gets the grown map (the new
level's grid, its turfs, its entities, its lighting and atmos data as a join sends them) and keeps playing without a
reconnect; nothing on its existing levels is resent or reset (its camera, its windows, its predicted movement). Find what a
join sends per level and send the same for the new level only; the client grows its map, renderers and per-level tables
(the level stack: a new level has its own stack or none, `ZTRAIT` traits as at join). Bump the wire protocol if the messages
change (warning ANOMVER01 is known: the version and the release are the owner's, do not release). Check whether a level can
also go away mid-round in the port (tg never deletes one; reservations reuse theirs): if not, say so in the docs.

## Where
- Worktree `.claude/worktrees/midlevel`, branch `midlevel`, from `campaign` at its tip. Scratch: `$C/logs/midlevel/`.

## Your numbers
Computer A's: decision D384 (the owner's answer above: "A level added mid-round reaches the joined clients"), deviations from
DV1194 if any are needed, test seeds 18745-18754.

## Tests (your area only: no quick run)
A server integration test with a real headless world and two clients joined: an admin loads an away mission (the museum or a
small one) mid-round; both stay connected, receive the level, and one walks or teleports onto it and sees its turfs and an
entity there; a cell change on the new level reaches the other. A client-side test of the map growing if the client's code
allows one. The test classes of the files you touch (`AwayMissionGameplayTests`, the replication tests).

## Visual check
A shot script `$C/logs/midlevel/shots.sh` from `tools/campaign/shots-template.sh` (see `$C/logs/a11/shots.sh` for the away
mission setup and the admin rank): a client joined on MetaStation, the admin console loads the museum mid-round, the client
teleports there and takes a shot. Run it once (`M=$PWD tools/campaign/heavy.sh bash $C/logs/midlevel/shots.sh` from your
worktree as the template says) and report the shot paths; do not look at the shots yourself.

## Git
Commits on your branch; the code commit's message is plain ("A level added mid-round reaches the joined clients: ..."), no
package ids. CHANGELOG.md: one "### Fixed" line under Unreleased.

## Docs
D384 in DECISIONS.md; the not-translated row and the leftovers-inventory row (if any) closed; character-round.md's A11 result's
"Found (owner)" sentence updated to say it is fixed; `docs/ai/campaign/open-notes.md`'s A11 entry likewise; PORT-CHECKLIST.md
refreshed (`python3 tools/checklist/refresh-port-checklist.py`).

## Done means
The bug is fixed, tested and documented; your commits are on your branch; the build is clean (0 warnings) and your area's tests
are green. Then report as helper-rules says.
