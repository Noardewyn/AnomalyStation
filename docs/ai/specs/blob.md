# The Blob (group 4, D358)

tg snapshot `1d99bd7f`, reference-first (D86), with its visuals and sounds (D142).

## 0. Decisions

The owner left the blob's design decisions to the contributor (2026-12-03, on the plan's pull request). Settled:

- The blob is the first antagonist of group 4.
- **Q1:** the overmind sees through the ghost's orbit camera around its eye, ceilings off, with F5 for first person. The server sends only what tg's eye would see.
- **Q2:** the eye is a capsule flown by the server, like the AI eye, at the ghost's 7 tiles a second. tg's `Move` rules apply: before placement it goes anywhere on station ground; after placement it must stay next to a blob.
- **Q3:** clicks are as in section 3. The radial lists tg's screentip labels.
- **Q4:** node, factory and resource blobs are built on the eye's own tile, as in tg, marked by tg's `marker` sprite lying flat.
- **Q5:** movement is exactly tg's: a blob tile is dense, never blocks sight, and blob creatures pass it. The look, proposed by the contributor (the user chose it on 2026-12-05; the owner has not signed it off), is the jelly blob (slice B2): each tile filled to the ceiling with murky see-through jelly, tendrils and veins inside, which shows that the first tile stops crew and shots while the core and nodes stay in view.
- **Q6:** the crew see the blob as tg shows it. The one addition is the jelly's (proposed by the contributor, as Q5): a new tile's jelly, carpet and tendrils rise out of the floor over half a second (B2, DV916). The user approved the rise on 2026-12-04 (the owner left the blob's design decisions to the user), on the condition that only tiles that really just grew rise: a blob tile never moves, so the LastMoveTick of its spawn record is the tick it was made, and tiles a client only now sees stand grown. No protocol change.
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
- **Missing:** `relay_to_list_and_observers` (translated with B3).

## 3. First-person design decisions

Mockups (schematic: shapes and places, not final art): the overmind's orbit view with tg's blob HUD and the build marker, the blob carpet from the side, and a crew member's view.

![Blob mockups](blob/mockups.png)


- **Q1. How the overmind sees.** Recommended: the ghost's third-person orbit around the eye, ceilings off, with free-look and zoom, and F5 for first person (D160, D326). Pitched down, the orbit looks nearly top-down. The server keeps tg's line-of-sight interest, so the high camera reveals nothing tg hides (D40). Alternatives: a new top-down RTS camera; a first-person floating eye. *Contributor mockup; owner signs off the DV.*
- **Q2. How the eye moves.** Recommended: a server-flown capsule like the AI eye (DV423) at the ghost's 7 tiles/s, with each crossing tg's `Move`. Before placement it can go anywhere on station ground; after placement it must stay within one tile of a blob. Not predicted, so no protocol change. *The owner decides the speed.*
- **Q3. How it clicks.** Left click at the crosshair (orbit) or with the pointer (Tab). Ctrl for a strong or reflective blob, Alt to remove, middle click to rally. The radial lists tg's screentip labels (D125). No protocol change; the HUD's powers also have rebindable keys (DV918, section 4 B3).
- **Q4. Where special structures go.** tg builds node, factory and resource blobs on the eye's own tile. Recommended: keep that, and mark the eye's tile with tg's `marker` sprite lying flat. Alternatives (button then click; the hovered tile) are deviations for the owner.
- **Q5. How blob tiles look.** Movement stays exactly as in tg (`_blob.dm:7` `density = TRUE`, `opacity = FALSE`, `pass_flags_self = PASSBLOB`, `layer = BELOW_MOB_LAYER`):
  - a blob tile blocks the crew (they bump it and attack it);
  - blob creatures pass through it;
  - it never blocks sight.

  **Proposed by the contributor: the jelly blob** (built in B2, DV916; the user chose it on 2026-12-05 from four built prototypes: a translucent skin, a woven lattice, a jelly mass, and the skin filled with jelly, which is this).
  - Each blob tile is filled with jelly up to just under the ceiling (16 cm under it, below the ceiling's flesh lining). Neighbouring blob tiles are one body. Where it meets bare floor its side rounds down in a pillowy edge (within 0.6 m of the side, a quarter ellipse, steep at the floor); against a wall, a closed door or a window it stands straight up to its full height; over the core, a node, a factory or a resource blob it dips to 0.3 m, so tg's sprite (D104) stands in the dip and shows.
  - The see-through rule is tg's: a blob tile has `opacity = FALSE` (`_blob.dm:8`), so it never blocks sight. The jelly is murky, not opaque: the view through it absorbs 0.48 a metre (one tile 62%, two 85%, three 94%; a strong blob counts 1.7 times), so what is inside or behind shows softened by the jelly in front of it, more the deeper it is, and the core and nodes can be spotted through a few tiles. They glow through it as a coloured blur. The dense rule is tg's too (`_blob.dm:7` `density = TRUE`): a mass that fills the storey reads as something you cannot walk or shoot through.
  - Its skin is a cell membrane in the strain's colour: fine wrinkles, pores, tg's animated `blob.dmi` tile picture (its icon state, dir and frames) as capillaries, its darkest pixels as opaque veins, slow peristaltic waves and a wet sheen (glossier on a reflective blob); a hit dimples it and sends a ring out. The jelly behind it is milky, in a lightened strain colour that glows dully as it thickens; a light strain is greyed and lightened less, so it keeps its colour.
  - Inside hang dark veins (two or three arches a tile, three on a strong blob, and one high sagging vein to the east and the north neighbour; none over a special) and the tendrils, which stay inside the jelly (30 cm inside their tile's sides). Under it the floor is a low carpet of flesh. Flesh 10 cm thick lines the walls, closed doors, windows and ceiling round the blob's tiles; it follows a door as it opens or closes and a window as it breaks, and its wall and ceiling layers meet without poking through each other.
  - A creature inside the jelly (a blobbernaut) sees round itself: the jelly within 0.6 m of its eye is not counted and all of it from 3 m, at 0.3 a metre, so about two tiles stay readable, and the tendrils by its eye dissolve.
  - Tendrils rise from the carpet in clumps, with tg's texture and tint: 3 or 4 clumps of 3 to 6 strands a tile (about 16), their middles at least 0.72 m apart where the tile has room; a clump's strands stand within about 0.2 m of its middle and lean out from it like a sheaf. Most strands are short (0.25 to 0.8 m, shorter toward a clump's edge); about half the clumps have a tall middle strand (0.95 to 1.35 m); the shorter a strand, the thinner.
  - The tendrils are alive. All their motion is in the vertex shader, from a clock and two small uniform lists, with no per-strand work on the CPU (`BlobCarpetMotion.cs`):
    - each strand sways as one slow, smooth curve: its root stays planted and its tip sways most (the sway grows with the square of the height); a wave runs up it from root to tip at about 0.45 a second (each strand its own phase, a pace within 20% either way, and a size of 0.7 to 1.3 times 10% of its height), sweeping a narrow ellipse; a slow field over the world (2.5 m a radian, turning at about 0.15 a second) leans neighbouring strands together by up to 10% of their height, so the motion ripples across the blob instead of each strand flickering on its own. Nothing in the idle motion is faster than that (the first version's writhe, waves of most of a turn up each strand plus a fast second field, looked jittery in the playtest);
    - a hit on a tile makes the strands within about 2 m of it (fully within 1.2 m) bristle like raised hackles, easing in over 0.2 s with no pop: their sway stops, they go rigid and dead straight with no curl, splay 23 degrees out from the hit so the patch visibly bristles, pull 18% taller (never past the ceiling), shiver about 17 times a second by up to 6 cm at the tip, and darken by up to 22% (never brighter or whiter); after 0.35 s they ease back into their sway over 0.6 s, with no wobble. The carpet itself does not react. A tile hit again and again (a laser every half second) stays bristled: the strongest hit counts, so hits in a row do not add up, and the splay is the ways out from the hits weighed by how stiff each leaves the strand, so it turns smoothly from one hit to the next; the shader keeps the last 8 hits. The client tells a hit with no wire change: tg's `play_attack_sound` heard at the tile (`attackblob`, `tap` or `welder`: a melee weapon, a lit welder, a thrown item), and for a shot, which plays no hit sound at the tile (tg's `/obj/bullet_act` takes the damage with `sound_effect` off, and the projectile plays its own hitsound where it stopped, beside the tile), the impact effect tg makes on the struck tile's turf (`impact_effect`, `impact_effect/red_laser` and the like, or a hitscan beam's `/obj/effect/projectile/impact`). A bare-handed punch does nothing to a blob in tg (`attack_hand` only interacts), so it is no hit;
    - the strands within 2 tiles of a living mob lean toward it, the nearest 26 degrees plus 14 of curl at the tip (40 degrees from root to tip, the tip bent further toward the mob, as if reaching to grab it), and stretch by up to half, never past the ceiling; the pull follows the mob as it walks. A strand's axis is kept 0.45 m plus its radius from the mob's middle, so none passes through it. The shader gets 4 mobs, the own mob first, then those nearest the eye. The client keeps its own list of living mobs as they come and go, so a tick looks at a few mobs, not at every entity;
    - a new tile's jelly, strands and carpet rise out of the floor over half a second (Q6);
    - the carpet itself ripples slowly.

    The hit and mob terms are reckoned only within 20 m of the eye, fading out from 15 m so nothing pops as the eye moves. However the motion adds up, a strand's surface stays 30 cm inside its tile's sides (the shader keeps the strand's axis that far in less its radius), so the strands stay inside the jelly; a strand reaching for a mob outside the blob leans as far toward it as the jelly lets it.
  - Performance: the jelly costs one pass of its shell: seen from outside only its front faces are drawn (its top seen from under it is culled), and the inside material, which draws the back faces too, is swapped in only while the eye is in the jelly, with the tendrils' dithered near fade (a discard) along with it. A pixel walks the view tile by tile through the level's layer of the cell texture (`BlobJelly.PackCells`: each tile's height, strength and which of its eight neighbours are bare floor), up to where it first leaves the jelly, meets the scene, or has counted enough jelly that nothing further shows; so stacked faces never walk the same jelly twice, and the columns follow the shell's rounded sides and corners (the same surface rule, `BlobJelly.EdgeShare` its C# twin, sampled six times along a stretch near bare floor). Near the lining the shell only gives inward as it breathes, so it never passes the lining (`BlobJelly.Breath`). The membrane's fine texture is worked out only within 16 m of the eye, and the light grid is read per vertex (eight a tile side) for the shell, the carpet and the lining. The ceiling's lining is its own mesh, hidden with the ceiling, so the orbit draws none. A tile deep in the jelly (every cell within two tiles blob or wall, `BlobJelly.IsDeep`) draws every second near tube of a clump, as much wider, since the murk in front hides most of them. Only the texels round the tiles that changed are written again and only their level is sent to the GPU, and a cell change beside the blob rebuilds its blocks only when the cell became or stopped being a wall. The lining and the veins are lit by the light grid alone, the lining's picture without anisotropic filtering (a ceiling's lining seen edge on cost more than the rest of the blob); the veins are drawn only within 20 m. Near the eye (blocks within 12 m) each strand is a round tube; farther, every third strand of a clump is an eye-facing ribbon (as before). Measured with the layer shown and hidden in turns of 2 s within one client, the median of about 20 turn pairs a run, three runs a view, the median of the runs given; 315 to 349 tiles, a laptop NVIDIA T550 at 1600x900, the server and another game client on the same PC: first person under the ceiling, as played, +2.23 ms GPU (runs 1.95 to 2.32); an orbit 12 m up looking 40 degrees down +2.59 ms (2.50 to 2.62); zoomed out (40 m straight down) +1.51 ms (1.46 to 1.65). The scratch harness grows its blob in a hall of 300 clear tiles between doors; let through the doors to 443 to 461 tiles, one round measured +3.27, +3.67 and +2.38 ms. Before the per-vertex light, the ceiling lining's hiding, the deep tiles' thinning and the nearer detail fade, the same views measured +2.22, +3.04 and +1.94 ms. The free camera hides the ceiling, so there the ceiling's lining has nothing behind it: +5.15 ms (5.09 to 5.30). Shown and hidden one part at a time in that free-camera view: the lining 3.07 ms lit by the scene's lights, 1.29 ms lit by the grid alone; the carpet 0.6 to 0.9 ms; the near tubes 0.6 ms; the veins 0.5 ms before they were thinned; the shell 0.35 ms (the parts interact: hiding what is inside the jelly makes its walk longer). The prototype before this work measured +2.9 ms in that view, +1.4 ms in orbit and +2.9 ms zoomed out, but its runs were swamped by the other client (turn pairs spread over about 10 ms), so only the zoomed-out view clearly improved. Shown and hidden one part at a time in the orbit: the shell 0.80 ms, the carpet 0.28 ms, the lining, the veins, the near tubes and the far ribbons within the noise (under 0.4 ms either way). The budget of about 1.5 to 2 ms is met zoomed out, close in first person (2.2) and in orbit (2.6) at 300 tiles, not at 450; the jelly at half resolution with a depth-aware upsample (for the shell's 0.8 ms in orbit) and the carpet lit by the grid alone are open.
  - Why the jelly: a shot stops at the first blob tile it meets, as in tg (the tile is dense; the projectile's step into it bumps it, whatever the shot's height). Over a low carpet, even with tendrils, a shot aimed at the core looked as if it should fly over, and the blob looked walkable; a tile filled to the ceiling does not, and stays see-through as tg's is.
  - Blob creatures walk through it inside the jelly: they stand on the floor as everyone does, and are seen through the jelly round them. Their height and the camera do not change.
  - The crew stop at its edge as at any dense thing.
  - Strong and reflective blobs are the same jelly, denser (they count 1.7 times and their membrane is thicker; a reflective blob's sheen is glossier), over a raised ridge of the carpet (0.32 m) with 4 to 6 clumps of thicker tendrils (about 22). The core, node, factory and resource blobs are tg's sprites standing in their low dip of the jelly, with no tendrils of their own.
  - The carpet's heights and the tendrils of each kind of tile are one table (`BlobCarpet.cs`); the jelly's shell, lining, veins and cell texture are `BlobJelly.cs`.

  *Mockup for the owner with B0; the owner signs off the look.*
- **Q6. How the crew see it spread.** As tg shows it:
  - the tiles appear without an animation: tg's successful expand plays no lunge (`blob_attack_animation` is for blocked expansions and attacks), and tg plays the splat when a blob dies or fails to spread into space, not when a tile appears;
  - the core's and nodes' lights;
  - the announcement and the status displays;
  - the analyzer readout and the medical HUD examine.

  The one port addition: a new tile's jelly, carpet and tendrils rise out of the floor over half a second (B2, DV916; approved by the user on 2026-12-04, as the owner left the blob's design decisions to the user). Only a tile that really just grew rises. The server already tells, with no protocol change: every spawn record carries `LastMoveTick`, the tick in which the entity's X, Y or Z last changed or it appeared (replication.md), and a blob tile never moves, so it is the tick the tile was made. The replicator makes a new entity's shadow in the tick it is made (it reads every new id that tick, with no budget), and a record sent later (the interest's spawn budget, a door, the join) carries the same tick. The client rises a tile made less than half a second before the tick it is at, from the moment it was made. These stand grown:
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
- **B2. The jelly blob** (client; about 2.5 days, and the look's rework). A blob render kind: each blob tile filled to the ceiling with murky see-through jelly joined between neighbouring blob tiles (section 3 Q5), its membrane carrying tg's animated texture tinted by the strain, dark veins and the tendrils inside it over a low carpet of flesh, the walls, closed doors, windows and ceiling round it lined with flesh; the tendrils alive in the vertex shader (they sway slowly in clumps, bristle when the tile is hit, reach for living mobs nearby, and rise in on a new tile), denser jelly and tendrils for strong and reflective blobs, the specials standing in low dips without tendrils. Budget: about 1.5-2 ms of GPU time in first person and orbit was the aim; the cost the contributor accepted is about +2.2 ms in first person, +2.6 ms in orbit and +1.5 ms zoomed out at about 300 tiles, and +3.3, +3.7 and +2.4 ms at about 450 (section 3 Q5). Also `required-models.md` entries. No protocol change: a new tile is told by its spawn record's LastMoveTick (section 3 Q6).
- **B3. The overmind plays** (4 days after a half-day spike).
  - The eye capsule (Q2) and the camera rule (Q1).
  - Clicks (Q3) and the marker (Q4).
  - The HUD (10 screen objects).
  - All powers, including relocate and the reroll radial.
  - Blob telepathy (`relay_to_list_and_observers`).
  - The `AntagInfoBlob` window and the "Blob" ghost ruleset made live, with the preference picture and the alert stinger.
  - Protocol: none expected; if one is needed, it gets its own commit and the owner's release.
  - Built (DV917, no protocol change): the eye is a ghost's capsule the server flies from the player's frames, not predicted (`LocomotionSeam.ServerFlown`: the private block carries no capsule), so a crossing tg's `Move` refuses never moves the client's view first; a refused crossing holds the eye at that border and it slides along it (`BlobEyeFlightGameplayTests`); the client sees it as a ghost (`ObserverVision.IsOvermind`) and aims and clicks from its drawn place. The `marker` lies flat by its look (`world_looks.json`). The "Blob" ruleset's base `prepare_for_role` takes any mob as the body (tg types it `/mob/living`, which DM does not check). The blobbernaut button calls `create_blobbernaut`, a live-partial row until B5.
  - Keys (DV918, no protocol change): the powers are rebindable keys in their own "Blob" group of Settings > Keybindings, 1 to 6 for blobbernaut, resource, factory and node blob, readapt strain and relocate core (the HUD's bottom row from the left), Q jump to core, E jump to node, R place blob core (tg's jump-to-core button before placement) and H blob help (the "Open Blob Information" action button). A key sends the click of that HUD button, so the server's checks apply; the keys are live only for the overmind, where they come before the body's Q, E, R, H and digits, and the HUD buttons show them in their corner.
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

