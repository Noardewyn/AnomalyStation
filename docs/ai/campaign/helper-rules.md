# The rules for a package helper

The rules every package helper follows, on either computer. They bind you as much as your own brief does. Read this file first,
then `docs/ai/campaign/parallel.md` (who owns what, your computer's number ranges), then your brief.

## Places
- Repository: the main checkout of Anomaly Station (call it $R; `tools/campaign/env.sh` finds it from any worktree). It is
  public and open source, and other people read and extend its code.
- Your worktree: $R/.claude/worktrees/<your branch>, on the branch your brief names, made from the `campaign` branch.
  godot/assets/tg is linked into it (`ln -s $R/godot/assets/tg <worktree>/godot/assets/tg`). Work ONLY there. Never touch the
  main checkout or another worktree; you may READ them.
- tg reference, read-only: $TG, the tgstation clone next to the repository (snapshot 1d99bd7f). OpenDream (the types regen
  reads it): $OD, next to it too. env.sh sets both; TG= and OD= override them.
- Scratch: $C/logs/<your package>/ (create it), where $C is this computer's `.claude/campaign/` (git-ignored).
  `tools/campaign/heavy.sh` is the lock wrapper, shared with the other helper and the lead on this computer.
- Work alone until your package is committed, then report. Do NOT spawn subagents or forks: the owner caps the helpers at
  two at a time on a computer, and you are one of them.

## Open-source rules (the owner, 2026-11-24)
- Code reads as written by a person for other people. In code comments, test names, CHANGELOG lines and commit messages:
  no package or train ids (`BR2`, `CI2`, "gaps train 14"), no notes about what the owner asked, wanted or decided, and
  prefer plain words over D/DV register numbers. A comment says what the code does and why.
  tg file:line references stay (`_netpod.dm:132`): they help every contributor of a port.
- The agent registers in docs/ai/ (gaps.md, not-translated.md, DEVIATIONS.md, DECISIONS.md, PORT-CHECKLIST.md,
  required-models.md) are where ids belong; use them there as before.
- Test classes get plain names (`BitrunningDomainTests`, not `BitrunningBR2Tests`). Old classes with ids stay as they are:
  don't rename or sweep existing code unasked.
- Git: commit on your branch only, with the messages your brief gives (ids would be tolerated there, but use the plain ones). The lead squashes your branch into one commit
  and lands it after the gate. You never push, never merge into main, never `git stash`, never
  `git commit -a`, never `git add -A` or `git add .` (the godot/assets/tg link would be committed: stage by name or
  `git add -u`), and use no `rm -rf` in scripts.
- ABSOLUTELY NO Co-Authored-By or any Claude/AI attribution anywhere.

## Context budget (the owner, 2026-12-01)
Every tool call re-reads your whole context, so a long context, not the code you write, is what spends the weekly limit
(helpers reached 500-570k tokens and 600-700 calls a package). Keep it small:
- **One part per helper.** Before porting, split your package into parts of about a third of it each (2-4 parts; a part
  is a group of tg files or rows that builds and tests on its own) and write the list to `$C/logs/<package>/handoff.md`.
  Port ONE part only: when it builds and its tests pass, commit it on your branch (the train squashes it), update the
  handoff (the parts done, the next part, open problems, the commands and filters you were using), and end your turn with
  a report whose first line is `CHECKPOINT <package>: part <n> of <m>, <handoff path>`. The lead starts a fresh helper
  on your brief plus that handoff for the next part. A helper given a handoff reads it after the brief and ports only the
  next part. After the last part, the full report (below) replaces the checkpoint. A package too small to split is one
  part.
- **Wait without polling.** Every long run (heavy.sh, a server, a client, Godot's import) goes in the background
  (run_in_background) and you wait for its completion notification. No `sleep`/`until` loops, no repeated `tail` of a
  running log, no "is it done yet" checks.
- **Small outputs.** Never let a command print a whole log or file into your context: pipe to `tail -n 30`, `grep -n`
  with a tight pattern, `| head`, or `wc -l` first. Read tg and our files by line range (offset/limit, `sed -n a,bp`)
  around what grep found, never whole large files; don't re-read a file you already read unless it changed. Build and
  test output: only the summary and the failures (`grep -E "error|Failed|Passed!|Failed!"`).
- **No screenshots in your context.** Never open a screenshot (the Read tool on a .png) yourself. If you have the Agent
  tool, give the shot paths with what each should show to one fresh subagent (model opus) and let it answer in a few lines
  per shot; otherwise check what you can from the server log and the client's text output, and list the shots with what
  each should show in your report: the lead has them reviewed.

## Read first
- docs/ai/campaign/parallel.md; your group's plan (its rules, your package's section) and your package's rows in
  docs/ai/specs/leftovers-inventory.tsv.
- CLAUDE.md, docs/ai/DECISIONS.md (the rows your brief names), docs/ai/translation-rules.md (binding),
  docs/ai/specs/waiting-model.md, docs/ai/specs/types-converter.md, docs/testing.md.

## Work already done on main (the owner, 2026-12-01)
- Main holds work that did not come from a package: the owner and other contributors ported parts of tg themselves and
  reworked others (the hints and screentips, the HUD styles and themes, controls and keys, the settings window, the photo
  pipeline, the new maps, and more). Never port anything twice.
- Before you port an item, search for it: the tg proc or feature in src/ and godot/, and `git log origin/main` (with
  `-- <path>` or `--grep`) for its area. If it is already done, don't redo it: reclassify its inventory row as stale with
  the file that does it now.
- If a system was reworked (its client presentation, its controls, its hints, its data), port the leftover onto the
  rework, not onto tg's original form, and keep the rework's behaviour. Name each such case in your report.
- Never revert our code to tg's behaviour where it already differs from tg on purpose (the owner, 2026-12-01). Changes made
  in our own commits on main take priority over tg: a mechanic that was reworked (the guns' spread is the owner's example:
  the gun mechanics were reworked heavily, so their spread is not set back to tg's) stays as it is. When you find code that
  differs from tg, check `git log -L` / `git blame` and DEVIATIONS.md before "fixing" it; if it was changed deliberately,
  leave it, port your leftover around it, and name it in your report. A test that pins our reworked behaviour is right.
- At the start, `git fetch origin` and compare origin/campaign and origin/main with your base; if either moved and touches
  your area (the other computer works on the same branch), tell the lead in your report rather than merging it yourself.

## Porting
- Reference first (D86): tg's formulas, numbers, logic and order of events. Port the visuals (D142: icon states,
  overlays, flicks) and the sounds with the mechanic.
- Player-visible text goes through I18n.T with [] placeholders. English everywhere. No Goonstation code (D80).
  No paid services.
- No silent narrowing (D29): what you leave gets a row. If the real work is far bigger than the brief suggests, or a
  piece needs an owner decision (for example something tg's 2D view does that first-person 3D cannot show the same way),
  stop and report rather than inventing a rule.
- Lavaland's mobs belong to the Lavaland package LV1-5 (D348: `basic/lavaland`, the tendrils, the megafauna and the
  elites with the `simple_animal/hostile` base, the crusher trophies, and the ice moon's `basic/icemoon`). Don't port them; leave a row naming LV1-5 (D348).
- The antagonists' own mobs and powers wait for their antagonist (D333): leave a row naming what it waits for.
- Translation gotchas:
  - A hand-declared instance var drops the generated ctor; copy it into your hand file.
  - A regen that moves a class to hand mode drops its base from the generated block; declare `: Base` in the hand file.
  - Live types expose inert dependencies; port them or stub them properly.
  - Dm.initial on a list var reads null. Dm.bitor takes two arguments. Sync DmTask overrides return.
  - Use `SS?.` for subsystems read at Initialize and in harness worlds (rules 10.6).
  - Use SEND_SIGNAL(sig, Dm.list(this, args...)). Dm.each iterates a snapshot.
  - Dummies have no client, so a test asserting a visible_message needs a joined player (`r.Join`) as witness.
  - Moods, reagents, diseases and organs are live: call into them as tg does (`add_mood_event` and so on).
  - BYOND's x/y of an atom inside another atom are 0.
  - tg's SEND_SIGNAL calls every queued handler even on a datum an earlier handler deleted.
  - Tests may pin the old state (a type expected inert). Grep tests/ and update those pins to the new behaviour.

## Regen
After any code that makes types live or translates procs:
  $R/tools/campaign/heavy.sh bash -c 'cd <worktree> && dotnet run -c Release --project tools/Anomaly.Tools.Types -p:UseSharedCompilation=false -- --tg $TG --opendream $OD --out . --scratch <a fresh dir under your scratch>'
- After each regen these two diffs must be empty or intended:
  `git diff -- src/Core/Tg/Generated/Types | grep -E "^-    public [a-z_0-9]+\(\)"` and the diff of
  tests/Anomaly.Core.Tests/Tools/Types/handwritten-mismatches.tsv.
- Change the converter only if you must, and say why in your report.

## Memory
- Run EVERY build and test through $R/tools/campaign/heavy.sh (it serializes heavy runs and caps a test host's heap at 8 GiB;
  HEAVY_HEAP_GIB changes the cap on a computer with more memory).
- heavy.sh may wait a long time for the lock (the lead's merge-train gate holds it for about an hour). Start a long heavy.sh
  run with the Bash tool's run_in_background and wait for its completion notification; never poll its log in a sleep loop
  (each poll re-reads your whole context). While you wait, do work that needs no build: reading, porting, docs.
  It kills a test host that has used almost no CPU for 10 minutes (a hung test) or has run for an hour (the core project's
  quick part takes about 10 minutes, so an hour means your change made the tests far slower): a run that ends "Test host
  process crashed" with fewer tests than expected had a hang or a slowdown; compare a slow test's time with the lead's
  gate logs before blaming the machine. Find the test with `--blame-hang --blame-hang-timeout 5m
  --blame-hang-dump-type none` on that filter (it names the test that was running) and fix it; never wait on a run.
- One test project at a time, always filtered. Never `dotnet test AnomalyStation.sln`. Run the [MetaFact] classes one at
  a time, by class name.
- Build: `dotnet build AnomalyStation.sln -p:UseSharedCompilation=false`; main builds with 0 warnings and 0 errors, and
  so must you.
- Never build or run the Windows client.

## Tests
- Your own classes with fixed seeds from your brief's range; a sweep over every type you make live (New, Initialize,
  Destroy); the lifecycle sweeps
  `FullyQualifiedName~CreateAndDestroyTests|FullyQualifiedName~MobLifecycleTests|FullyQualifiedName~datum_unit_test_create_and_destroy|FullyQualifiedName~RegenerationTests`;
  the test classes of the files you touch (grep tests/); tg's own unit tests for your area if the harness takes them
  (tests/Anomaly.Core.Tests/Tg/UnitTests).
- Do NOT run the quick run (core-tg, core-rest, the whole server suite) yourself: the train's gate runs it once for
  every package (the owner, 2026-12-01). Run only your area's tests listed above, through heavy.sh, and report.
  A new subsystem or a new rand() can move a fixed seed's stream and break tests far from your files: the lead finds
  those in the gate and may send you back to fix them. When you fix such a test, don't make it lean on the stream: pin
  the roll with `r.World.Rng.Reseed(seed, 1)` right before the action, or take baselines right before it. Never weaken
  a test to pass, never change the code to fit a test.

## Visual check, if feasible
- The real server and the macOS client: copy `tools/campaign/shots-template.sh` to your scratch, describe each shot in its
  header and fill in the shots (M= your worktree). A fresh worktree may need Godot's import first:
  `godot-mono --headless --path godot --import` through heavy.sh.
- EVERY client a script starts needs `--screenshot-after` or `--quit-after`: a client without one runs forever and holds
  the shared heavy.sh lock (it once blocked the other helper for an hour).
- Put the subject in frame by its tile, not by moving the player: on the showroom a joining player lands on a tile around
  x 2-4, y 3-4 facing north, and `spawn TYPE` without X Y drops it at the player's feet, under the camera (a mob there also
  blocks a step back). Spawn at fixed tiles about three ahead (`spawn TYPE 3 6`, two subjects at 2 6 and 4 6; DIR 1 to
  show a mob's back), pitch about -8, and give each hostile mob its own run (`ONLY=<shot>`).
  To centre a subject, first put the player on a fixed tile (`--dev-after=5.5,tp me 3 3`). To use an item on a floor object,
  spawn the object at the player's feet and click at pitch -85, then `tp me` one tile back for the shot.
  Objects left by one shot block the next: let the script start its own server per shot (the lead runs `ONLY=<shot>` one
  at a time). Never pass `--quit-after` (the client quits before its screenshots); spawn's DIR is the fifth number
  (`spawn TYPE X Y Z N DIR`, e.g. `3 6 1 1 2` faces south), a third number alone is Z.
- If it is not feasible in your worktree, say so; the lead shoots it on main after landing.
- Look at the shots only as the context budget says (a subagent, or list them for the lead), never with your own Read.

## Docs
- docs/ai/specs/not-translated.md: your section (number in your brief), with an intro and a table
  `| tg site | What is left | Reached by | Milestone | Mirror file |`. Close the rows elsewhere that you finish.
- Your group's plan (docs/ai/specs/leftovers.md for group 1, D358; the plan your brief names otherwise): your package's row in section 3's table gets a Status
  note (`in progress`, then `done` with your commit); a paragraph for your package under section 8 Results. In
  docs/ai/specs/leftovers-inventory.tsv, remove the rows your package translates, and reclassify (with the reason) those
  you find blocked, never or stale. Change only your own rows: match a row by its whole site text, never by its section
  alone (one package once overwrote six other packages' rows of its section). Check `git diff` on the file before you commit.
- docs/ai/DEVIATIONS.md: your DV numbers (from your brief, inside your computer's range), only for real deviations.
- docs/ai/PORT-CHECKLIST.md: tick your rows, and section 13 for each tgui window you register, as `- [x] Name (<package id>)`.
  After your regen run `python3 tools/checklist/refresh-port-checklist.py` so the counts are current. The owner reads it.
- CHANGELOG.md: one plain line under `## [Unreleased]` / `### Added`, at most ~150 characters, saying what a player now
  gets.
- docs/ai/required-models.md: the new 3D models your objects need.

## Report
- the commit hashes; what is live per tg file and what is left (the rows); the visuals and the windows in a few lines;
  the deviations; the test counts and class names (core, Meta, server gameplay); the screenshots'
  paths; what needs a gameplay check in the real client; surprises (tg bugs kept, inert dependencies ported, changes
  outside your files, converter changes).
- If you are blocked on a scope decision, stop and report.
- Shot scripts that start clients in the background: wait on the clients' own PIDs (`CP="$CP $!"` then `wait $CP`), never a bare
  `wait`: the server runs in the background too and never exits, so a bare wait holds heavy.sh's lock forever (2026-12-02: two
  hours lost with every helper's build queued behind it).
- Shot scripts: before starting a server, wait until the port (UDP 7777) is free; a server from the shot before may still be
  shutting down, and the clients would join it instead ("that name is in use").
- Shot scripts: give the clients fresh names on every run (a run id suffix): the server keeps a name across restarts for the
  client that took it, so a reused name is refused ("that name is in use") and that client never joins.
