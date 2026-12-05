# The Blob (group 4, D358)

tg snapshot `1d99bd7f`, reference-first (D86), with its visuals and sounds (D142).

## 0. Decisions

The owner left the blob's design decisions to the contributor (2026-12-03, on the plan's pull request). Settled:

- The blob is the first antagonist of group 4.
- **Q1:** the overmind sees through the ghost's orbit camera around its eye, ceilings off, with F5 for first person. The server sends only what tg's eye would see.
- **Q2:** the eye is a capsule flown by the server, like the AI eye, at the ghost's 7 tiles a second. tg's `Move` rules apply: before placement it goes anywhere on station ground; after placement it must stay next to a blob.
- **Q3:** clicks are as in section 3. The radial lists tg's screentip labels.
- **Q4:** node, factory and resource blobs are built on the eye's own tile, as in tg, marked by tg's `marker` sprite lying flat.
- **Q5:** movement is exactly tg's: a blob tile is dense, never blocks sight, and blob creatures pass it. The look is the blob carpet with see-through tendrils (slice B2), which shows that the first tile stops crew and shots.
- **Q6:** the crew see the blob as tg shows it. The one addition is the carpet's: a new tile's carpet and tendrils rise out of the floor over half a second (B2, DV916). The user approved the rise on 2026-12-04 (the owner left the blob's design decisions to the user), on the condition that only tiles that really just grew rise: a blob tile never moves, so the LastMoveTick of its spawn record is the tick it was made, and tiles a client only now sees stand grown. No protocol change.
- **Q7:** the stat-panel numbers (blobs to win, the placement timers, rerolls) wait for group 2's stat panel. They are a gap row with the blob, as D142 allows.
- **Q8:** the victory's area recolour is a gap row.
- **Protocol:** a slice that changes the wire raises the protocol without a release commit. The owner makes the release after the merge.

## 1. Scope (tg's numbers)

- **Overmind** `/mob/eye/blob` (`overmind.dm`, `powers.dm`, `_onclick/overmind.dm`):
  - Points: starts with 60, holds at most 100. The core gives about 1 point a second: 2 points (`BLOB_BASE_POINT_RATE`) each time SSobj processes it, every 2 s; each resource blob gives 1 point every 4 s, plus 0.25 s per resource blob.
  - Placement: manual from 1 minute; the core is placed automatically at 6 minutes.
  - Alert: "Biohazard Alert" (outbreak5) at 75 tiles or 10 minutes after placement, checked when SSobj processes the overmind (every 2 s). The core grows the blob by itself 4 tiles out: `pulse_area` lets the blobs within its expand range (3) grow onto their neighbours, a 9x9 square of 81 tiles in open space (a node's reach is 3 tiles: expand range 2). The core also turns the normal blobs beside it into strong blobs (`reinforce_area`, 2.5% a second each), and the new blob that `change_to` makes is not in `blobs_legit`, so a lone core rarely counts 75 tiles; the overmind's expansion and its nodes take it there. The Meta gameplay test lowers the size threshold only so that it runs quickly. It also sets the status displays to the biohazard picture and unlocks the Tombstone shuttle.
  - The shuttle is held by `registerHostileEnvironment`.
  - Critical mass at 400 counted tiles: delta alert, then after 45 s the victory sequence (nuke alarm; every non-blob living mob in station areas killed and turned into spores; the areas recoloured).
  - Defeat: the core is destroyed; the news reports `BLOB_DESTROYED`.
- **Player powers (16):**
  - place core, jump to core, jump to node;
  - expand or attack (left click), strong blob (Ctrl), reflective upgrade (Ctrl on a strong blob), remove (Alt), rally spores (middle click);
  - resource blob, node blob, factory blob, blobbernaut, relocate core;
  - readapt strain (a radial of 6 choices, a free reroll every 4 minutes);
  - blob telepathy;
  - the infected host's Pop action.
- **Structures (9 concrete, 11 with the abstract bases):** normal, strong (shield), strong/core, reflective, reflective/core, core, node, factory and resource. Each has tg's HP, regeneration, armour, brute and fire resistance, atmos block, explosion block and refund.
- **Strains:** 14 selectable (13 reagent strains plus debris devourer) and multiplex (admin only); 17 types with the bases.
- **Reagents:** 13 `/datum/reagent/blob` subtypes plus their base, inert today (PORT-CHECKLIST 5.2, D333).
- **Mobs (3 kinds, 8 types):**
  - spores: base, minion, weak, independent;
  - zombie: base, controlled;
  - blobbernaut: base, minion.
  They come with the `blob_minion` component, three behaviour trees and the `blob_minion` antagonist.
- **Antagonist datums:** blob, blob/infection and blob_minion; the objectives `blob_takeover` and `blob_minion`; the round-end report; the preview pictures.
- **Rulesets (2 midround):** "Blob" (from ghosts, at a `blobstart` landmark; Meta has 25) and "Blob Infection" (from the living). Both have min_pop 30, weights 0/1/3/3 and a false alarm. Both are inert today (DV346).
- **HUD:** `/datum/hud/blob_overmind` (10 screen objects: 8 buttons plus the power and health maptext), and the blobbernaut's overmind-health screen.
- **Window:** `AntagInfoBlob.tsx`.
- **Sprites:** `blob.dmi` (32 states, 4-direction tiles animated over 12 frames, tinted by the strain colour), `icons/hud/blob.dmi`, and the `marker` state of `eyemob.dmi`.
- **Sounds:** splat, attackblob, blobattack, blob_spore_burst, blobbernaut_death, blobalert, announcer outbreak5, nuke_alarm, welder, tap, genhit1, ping.
- **Left out, with reasons (D29: nothing dropped silently):**
  - Multiplex needs group 2's View Variables.
  - The stat-panel numbers need group 2's stat panel (Q7).
  - The wizard's "blobies" event comes with the wizard.
  - The victory's area recolour needs an area appearance on the wire (Q8).
  - 3D models are art, listed in `required-models.md` (no AI art).

## 2. What the port already has

- **Antagonists and Dynamic:** `src/Core/Tg/modules/antagonists/_common/`, `src/Core/Tg/controllers/subsystem/dynamic/`. Inert rulesets weigh 0 (DV346); DynamicAdmin's Execute lets the admin pick the candidate (DV437). Precedents to copy: the xeno and changeling modules, and the `AntagInfo*.cs` windows.
- **Eyes:** `src/Core/Tg/modules/mob/eye/` (live since N1c). The AI eye flies as a capsule (`LocomotionSeam.AiEyes.cs`, DV423), as the ghost does (DV68).
- **Server:** `ServerHost.World.cs` (`ClientMobChanged` registers capsules only for ghosts and living mobs, so a blob eye needs a spike). `Replicator.Interest.cs` always sends the own mob.
- **Client:** `GameScene.cs` (Orbit for ghosts and camera eyes), `GameScene.Interaction.cs` (crosshair ray; pointer clicks through a camera eye in Tab mode), `PlaySession.cs` and `ObserverVision.cs` (the view chosen by type path).
- **HUD and UI:** tg screen objects with maptext (v18), tooltips (v19), the radial from `add_context` (D125), `show_radial_menu`, `tgui_input_list`. Models to follow: `_onclick/hud/alien.cs` and `ai.cs`.
- **Looks:** `PropKinds.cs` (billboard by default; block shapes), `BlockFaces.cs` (D152), `WorldLooks.cs` with `world_looks.json`, `models.json`. Xeno resin walls are billboards today.
- **Systems the blob reaches:**
  - SSpolling and `ghost_direct_control`;
  - chem smoke (D303), explosions (D150), EMP (D162), fire (D334);
  - status displays (`send_status_display_biohazard_alert`), `stationloving`;
  - the nuke (N1), behaviour trees (C1), ventcrawling (X5), possess (D346);
  - the `blobstart` landmarks (MT1).
- **Missing:** `relay_to_list_and_observers`.

## 3. First-person design decisions

Mockups (schematic: shapes and places, not final art): the overmind's orbit view with tg's blob HUD and the build marker, the blob carpet from the side, and a crew member's view.

![Blob mockups](blob/mockups.png)


- **Q1. How the overmind sees.** Recommended: the ghost's third-person orbit around the eye, ceilings off, with free-look and zoom, and F5 for first person (D160, D326). Pitched down, the orbit looks nearly top-down. The server keeps tg's line-of-sight interest, so the high camera reveals nothing tg hides (D40). Alternatives: a new top-down RTS camera; a first-person floating eye. *Contributor mockup; owner signs off the DV.*
- **Q2. How the eye moves.** Recommended: a server-flown capsule like the AI eye (DV423) at the ghost's 7 tiles/s, with each crossing tg's `Move`. Before placement it can go anywhere on station ground; after placement it must stay within one tile of a blob. Not predicted, so no protocol change. *The owner decides the speed.*
- **Q3. How it clicks.** Left click at the crosshair (orbit) or with the pointer (Tab). Ctrl for a strong or reflective blob, Alt to remove, middle click to rally. The radial lists tg's screentip labels (D125). No new keys and no protocol change.
- **Q4. Where special structures go.** tg builds node, factory and resource blobs on the eye's own tile. Recommended: keep that, and mark the eye's tile with tg's `marker` sprite lying flat. Alternatives (button then click; the hovered tile) are deviations for the owner.
- **Q5. How blob tiles look.** Movement stays exactly as in tg (`_blob.dm:7` `density = TRUE`, `opacity = FALSE`, `pass_flags_self = PASSBLOB`, `layer = BELOW_MOB_LAYER`):
  - a blob tile blocks the crew (they bump it and attack it);
  - blob creatures pass through it;
  - it never blocks sight.

  **Proposed by the contributor: the blob carpet with see-through tendrils** (built in B2, DV916).
  - Each blob tile is a low, lumpy layer of flesh covering the floor, about ankle deep (0.2 m). It uses tg's animated `blob.dmi` texture, tinted by the strain colour, on an uneven top that joins its blob neighbours, with rounded edges where it meets bare floor or a wall.
  - Tendrils rise from it nearly to the ceiling over a mass of short, thick stubs filling the lower half (32 tall and 24 short a tile), spread over the tile, leaning inward, with the same texture and tint. Looked at straight, a tile is mostly filled with only glimpses through, so you can tell the core is behind it (tg's `opacity = FALSE`) and a single tile reads as a barrier from any side: tg's "thick wall of writhing tendrils".
  - The tendrils are alive. All their motion is in the vertex shader, from a clock and two small uniform lists, with no per-strand work on the CPU (`BlobCarpetMotion.cs`):
    - each strand writhes with waves running up it at its own phase and speed, and a slow field over the world moves neighbours together, so the strands slide over each other like a worm swarm;
    - a hit on a tile (tg's `play_attack_sound` heard at the tile: `attackblob`, `tap` or `welder`, so no wire change) makes the strands within 1.25 tiles recoil away and ripple back over a second; the shader keeps the last 8 hits;
    - the strands within 2 tiles of a living mob lean toward it; the shader gets 4 mobs, the own mob first, then those nearest the eye. The client keeps its own list of living mobs as they come and go, so a tick looks at a few mobs, not at every entity;
    - a new tile's strands and carpet rise out of the floor over half a second (Q6);
    - the carpet itself ripples slowly.

    The hit and mob terms are reckoned only within 20 m of the eye. However the motion adds up, a strand's surface stays within 0.25 m of its tile's sides (the shader keeps the strand's axis that far in less its radius), so a tile's strands stay over it and never reach far over a free neighbour.
  - Performance: near the eye (blocks within 12 m) each strand is a round tube; farther, every third strand of a tile is a flat ribbon three times as wide, turned to face the eye and shaded round, so a far tile covers as much of the view with a third of the instances, each a fifth of a tube's triangles. A block of 4x4 tiles is at most three draws (its carpet, and its tubes or its ribbons by Godot's visibility ranges), whatever the number of strands. The strands cast no shadows and are opaque (no blending, no alpha test). Measured with the carpet shown and hidden in turns of 2 s within one client (an A/B in one scene), the median of 13 turns a run, 3 runs a view, the median of the runs given; 439 to 467 tiles during the runs, a laptop NVIDIA T550, 1600x900, the server on the same PC: first person at the edge +1.78 ms GPU (runs 1.61 to 1.81), +139k to +176k primitives; orbit over the whole blob +1.74 ms GPU (1.28 to 2.01), +8k to +98k primitives; zoomed out +1.34 ms GPU (1.13 to 1.45), +62k to +104k primitives; no extra draw calls to speak of. Those frames are bound by the client's own work (about 30 ms), so the frame time changes by less than its noise (run medians -3.2 to +2.5 ms). Thin far strands cost the GPU far more than wide ones covering as much: with every far strand drawn the orbit cost +2.85 to +3.55 ms GPU in four of five runs. The numbers are kept beside the table in `BlobCarpet.cs`.
  - Why the tendrils: a shot stops at the first blob tile it meets, as in tg (the tile is dense; the projectile's step into it bumps it, whatever the shot's height). Over a low carpet alone, a shot aimed at the core looked as if it should fly over and stopped for no visible reason.
  - Blob creatures walk through it looking as if they wade in it: they stand on the floor as everyone does, so the carpet hides their feet. Their height and the camera do not change.
  - The crew stop at its edge as at any dense thing.
  - Strong and reflective blobs are thicker, raised ridges of the same carpet (0.32 m) with 44 thicker tendrils over 32 stubs, close to solid. The core, node, factory and resource blobs are tg's sprites standing on the carpet, with no tendrils of their own, so they show through their neighbours' tendrils.
  - The heights and the tendrils of each kind of tile are one table (`BlobCarpet.cs`).

  *Mockup for the owner with B0; the owner signs off the look.*
- **Q6. How the crew see it spread.** As tg shows it:
  - the tiles appear without an animation: tg's successful expand plays no lunge (`blob_attack_animation` is for blocked expansions and attacks), and tg plays the splat when a blob dies or fails to spread into space, not when a tile appears;
  - the core's and nodes' lights;
  - the announcement and the status displays;
  - the analyzer readout and the medical HUD examine.

  The one port addition: a new tile's carpet and tendrils rise out of the floor over half a second (B2, DV916; approved by the user on 2026-12-04, as the owner left the blob's design decisions to the user). Only a tile that really just grew rises. The server already tells, with no protocol change: every spawn record carries `LastMoveTick`, the tick in which the entity's X, Y or Z last changed or it appeared (replication.md), and a blob tile never moves, so it is the tick the tile was made. The replicator makes a new entity's shadow in the tick it is made (it reads every new id that tick, with no budget), and a record sent later (the interest's spawn budget, a door, the join) carries the same tick. The client rises a tile made less than half a second before the tick it is at, from the moment it was made. These stand grown:
  - tiles the eye finds already there: the join, the interest range reaching them, a door opening on them, the interest's spawn budget holding them back;
  - a tile replaced by another kind (tg's `change_to`: a normal blob made strong makes the new tile and deletes the old one in one tick, so the client gets the despawn and the spawn in one Delta, the despawn first): a new tile made in the server tick a blob tile left its cell or the tick after keeps the grown look, as does one that arrives while the old one is still drawn. A tile that grows again later where one was destroyed rises.
- **Q7. The stat-panel numbers.** Either wait for group 2's stat panel, or a DV that puts "blobs to win" and the placement timer into the HUD's maptext. *Owner.*
- **Q8. The victory's area recolour.** A gap row (allowed by D142), or a protocol change for area appearance. *Owner.*

## 4. Slices (one feature per PR)

Each PR includes:
- a `CHANGELOG.md` line;
- the PORT-CHECKLIST ticks plus the refresh script;
- removed `not-translated.md` and `live-partial.txt` rows plus the regen;
- DV and section numbers taken at merge time;
- `required-models.md` entries;
- a 0-warning build, filtered tests and `tools/test-quick.sh`;
- a `MetaServerFact` gameplay test;
- no AI attribution and no D/DV ids in commit messages;
- big changes agreed on Discord first.

- **B0. Spec and mockups** (docs, 1 day). `docs/ai/specs/blob.md` plus the mockups for Q1, Q4 and Q5. The owner answers Q1, Q2, Q5, Q7 and Q8.
- **B1. The blob grows** (server, interim billboards; 4 days).
  - Structures with pulse, expand, claim and reinforce; damage and resistances; atmos and explosion blocks.
  - The strain framework plus 5 strains that need only live systems: reactive spines, replicating foam, synchronous mesh, networked fibers, shifting fragments. Inert strains are left out of `valid_blobstrains` under a temporary DV.
  - The overmind's server half: points, manual and automatic placement, the announcement, status displays, hostile environment, Tombstone, delta, victory and defeat, news.
  - The antagonist datum, objective and report.
  - The `blob_act` sweep: 11 roots and 8 stubs.
  - The analyzer readout, examine and screentips.
  - Sounds: splat, attackblob, welder, tap.
  - Tests:
    - core: the numbers, strain reactions, autoplacement, the 75-tile alert, critical mass with a small win count, and tg's `combat_welder` test;
    - Meta gameplay: a crew client sees the blob spread, breaks a tile and welds one.
- **B2. The blob carpet** (client; about 2.5 days). A blob render kind: a low flesh layer joined between neighbouring blob tiles with see-through tendrils rising from it, alive in the vertex shader (they writhe like a worm swarm, recoil and ripple from hits, lean toward living mobs nearby and rise in on a new tile), with tg's animated texture tinted by the strain, ridges with denser tendrils for strong and reflective blobs, and the specials standing on it without tendrils. The carpet (0.2 m) covers the feet of the mobs on it (blob creatures, which pass through blob tiles); their height and the camera do not change. Budget: at most about 1-2 ms of frame time at about 400 tiles in first person, orbit and a zoomed-out orbit, by round tubes near the eye and eye-facing ribbons beyond (section 3 Q5). Also `required-models.md` entries. No protocol change: a new tile is told by its spawn record's LastMoveTick (section 3 Q6).
- **B3. The overmind plays** (4 days after a half-day spike).
  - The eye capsule (Q2) and the camera rule (Q1).
  - Clicks (Q3) and the marker (Q4).
  - The HUD (10 screen objects).
  - All powers, including relocate and the reroll radial.
  - Blob telepathy (`relay_to_list_and_observers`).
  - The `AntagInfoBlob` window and the "Blob" ghost ruleset made live, with the preference picture and the alert stinger.
  - Protocol: none expected; if one is needed, it gets its own commit and the owner's release.
- **B4. PASSBLOB for player capsules** (1 day; **protocol change, the owner releases**). A blob cell flag in MapGrid and Delta (the v73 flaps precedent), so standing capsules treat blob cells as solid. No mispredictions (D314).
- **B5. Spores, zombies, blobbernauts** (3.5 days, after B4). Factory spores and their AI, zombification, controlled zombies, death clouds, rally, blobbernauts from the ghost poll with their HUD, the `blob_minion` component and antagonist, and minion telepathy.
- **B6. The other 9 strains and their reagents** (3 days): blazing oil, cryogenic poison, electromagnetic web, energized jelly, explosive lattice, pressurized slime, regenerative materia, distributed neurons, debris devourer. Retires B1's temporary DV.
- **B7. Blob infection and the rest** (1.5 days). The "Blob Infection" ruleset, the Pop action, the preview, the independent spore (gold core, cytology cell lines), and the brain's `blob_act`.

**Total:** about 20 builder-days. Protocol: B4 for certain, and maybe B3 and Q8.

## 5. Risks and open questions

- **Performance:** 400 or more animated, tinted tiles; pulse churn every second; lights. Measure with `tools/perf/fly.sh`.
- **Edge cases:** a body lying under a new tile; reflective blobs bouncing 3D projectiles (D177, DV97).
- **Waiting model:** the ghost poll, the radial and the input list sleep, so HUD clicks that reach them are async.
- **Tests:** min_pop 30 under a forced Execute; a small test win count.
- **For the owner:**
  - starting group 4 (D358 puts antagonists last; the lead dev asked for help);
  - Q1, Q2, Q5, Q7, Q8;
  - how protocol PRs land;
  - whether interim billboards may merge under D142.

