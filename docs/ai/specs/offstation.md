# The off-station campaign: space levels and ruins, CentCom, the shuttles, Lavaland's leftovers (plan, 2026-12-04, D367)

D358's group 3 names off-station content (Lavaland, space ruins, CentCom, the shuttles); D367 moves it ahead of the rest of
group 2 and group 3. Gaps SH1 (D354) is folded in here. This file is the plan; each package adds its result paragraph to
section 4 when it lands.

## 1. Where it starts (survey of 2026-12-04)

- **CentCom** (D299): `CentCom.dmm` is converted and loaded as z2 (DV239) with its real docks; the ferry, the cargo
  shuttle's CentCom side, the emergency shuttle's arrival and the cascade rift's arrival are live. Of the 748 types on the
  map 21 are inert: the ERT spawn landmarks (`datums/ert.dm` and the ERT outfits are not ported), the thunderdome and
  prisonwarp landmarks, the thunderdome motion camera, `fakeglass`, `rupee`, `speaking_tile`, the CTF landmark, the
  splashscreen, the supply pod loading areas.
- **Space levels**: none load. `mapping.cs` skips tg's `#ifndef SKIP_SPACE_LEVELS` block; `space_transition.dm`'s
  `set_neigbours` is deferred and `setup_map_transitions` is not called; `datums/ruins/space.dm` is not translated; no
  `SpaceRuins` map is converted (DV635). tg's defaults: 7 space ruin levels and 1 empty level (`maps.dm:185-186`).
  `seedRuins` and the ruin placement are live (gaps LV6).
- **Space ruins' code** (`mapfluff/ruins/spaceruin_code`, 3,694 DM lines in 39 files): `TheDerelict`, `hauntedtradingpost`,
  `hilbertshotel`, `meateor` and two of `oldstation/` are translated; about 2,000 lines in 33 files are not.
- **Shuttles**: the ferry, the navigation computer, the emergency console's authorizations and the transit events are
  live. Missing: the whiteship (`white_ship.dm`, `whiteship_meta` not converted), `spaceship_navigation_beacon.dm`,
  `shuttle_remote.dm`, custom shuttles (`variants/custom/`, 986 lines, the ShuttleBlueprints window, the construction
  lattice at `_open.dm:647,664`), `misc/special.dm`'s energy cannon, luxury gate and wabbajack statue, the Arena
  (`the_arena.dmm`, its level) and Scrapheap (modular map roots) templates (DV188), the unsold pod and cramped templates.
- **Lavaland**: done by L1-L6 and LV1-LV6. Left: the geysers (the plumbing pump finds none), the mineral scanner's ping
  (`mineral_scanner.cs:95`), the survival pod's stasis unit, the vents' GPS signal and wave defence leftovers
  (`lavaland.md` 98-107); not-translated.md rows of ore generation and the vents are stale.
- **Infrastructure**: `add_new_zlevel`, reserved and transit levels are live; `MapGrid` carries every level; the
  protocol caps levels at 80 and their sides at 255 (`Limits.cs:85,91`).

Not in this campaign (not named by D367; asked of the owner): the away missions behind the gateway (8 maps, about 2,455
DM lines, `load_new_z`) and the ice moon (IceBoxStation is another station map; its 32 ruins and caves).

## 2. Rules

Each package: tg first (D86), its visuals and sounds (D142), its tests with a gameplay test where a player meets it on a
real server, a review against tg, a CHANGELOG line, the registers (not-translated.md, live-partial.txt, the leftovers
inventory) brought up to date, a commit. Context under about 200k; a WORKLOG handoff at each stop.

## 3. Packages (in order)

| Package | What | tg sources |
|---|---|---|
| OS0 | The registers' stale off-station rows; Lavaland's small leftovers: the geysers with the plumbing pump, the scanner's ping, the survival pod's stasis unit, the vents' GPS and defence leftovers | `plumbing/plumbers/pumps.dm`, `structures/lavaland/geyser.dm`, `mineral_scanner.dm`, `survival_pod.dm`, `ore_vent.dm` |
| OS1 | The space levels: Meta's config takes tg's defaults (7 ruin levels, 1 empty), tg's `SKIP_SPACE_LEVELS` block, `space_transition.dm` whole (the transition points, `set_neigbours`, `setup_map_transitions`, the crossing at a level's edge), `datums/ruins/space.dm`, every SpaceRuins map converted and seeded by tg's budgets; the client's drawing of levels not linked to the station checked; the server's memory and tick measured with the new levels | `mapping.dm`, `space_management/*`, `datums/ruins/space.dm`, `_maps/RandomRuins/SpaceRuins` |
| OS2 | The whiteship and its kin: `whiteship_meta` at Meta's dock, `white_ship.dm`, the navigation beacons, the shuttle remote, `special.dm` left (the energy cannon, the luxury gate, the wabbajack statue, the manipulator and medisim bits), the Arena with its level and the Scrapheap's modular maps, the pod and cramped templates (retires DV188 where it is converted) | `shuttle_consoles/white_ship.dm`, `misc/*`, `shuttle/misc/special.dm`, `emergency.dm:168-301` |
| OS3 | The space ruins' code, first half: the ruins with machines, mobs and loot (`commsbuoy`, `caravanambush`, `cyborgmothership`, `forgottenship` with the Cybersun vault, `listeningstation`, `meatderelict`, `garbagetruck`, `waystation`, `dangerous_research`, `anomalyresearch`) | `spaceruin_code/*` |
| OS4 | The space ruins' code, second half: the rest of `spaceruin_code` and `oldstation/` (the R&D server, the MOD, the fluff), and the ruins' types the OS1 census finds inert | `spaceruin_code/*`, `oldstation/*` |
| OS5 | Custom shuttles: the shuttle blueprints with the ShuttleBlueprints window, the custom console and docking port, the construction lattice and the baseturf skipover | `mobile_port/variants/custom/*`, `_open.dm:647-664` |
| OS6 | CentCom's inert types: `datums/ert.dm` with the ERT outfits and MOD suits and the spawn landmarks (the admins' Summon ERT verb is AD6's), the thunderdome and prisonwarp landmarks and camera, the fake glass, the rupees, the speaking tile, the splashscreen, the supply pod loading areas | `datums/ert.dm`, `outfits/ert.dm`, `mod_types.dm`, `effects/landmarks.dm` |

## 4. Results

(one paragraph per package as it lands)

**OS0, the stale rows and Lavaland's small leftovers (2026-12-04).** `structures/lavaland/geyser.dm` is whole: the geysers
(every subtype; the cave generator's random geyser picks a random reagent and names itself after it) fill to 500 units, wake on
SSplumbing when drawn from and stop when full; a mining scanner discovers one once, renames it, puts it on the GPS and pays its
points to the ID's account. The plumbing pump on a geyser's tile now draws from it. `mineral_scan_pulse` is whole: the ore vents
in range show their minerals and the scanner plays tg's sonar ping (or the radar ping with its balloon, by tg's own test of a
discovered vent) and shakes. Found already live: the survival pod's stasis unit, ore generation with the random rocks and
`spread_vein`, the vents' code (no stub left); their rows were stale and are gone. The cascade rift's CentCom arrival is live
where CentCom loads; its `Dm.Deferred` is a guard for worlds without the level (now class C). Tests: `Offstation/GeyserTests`
(tg's `unit_tests/geyser.dm` over every type, the pump, the discovery, the ping). No gameplay test: a geyser stands only in
Lavaland's caves, and the core tests reach every path.

**OS1, the space levels (2026-12-04).** SSmapping's Initialize runs tg's `SKIP_SPACE_LEVELS` block: Meta's config takes tg's
defaults, so the round makes 7 space ruin levels (`ZTRAITS_SPACE`) and 1 empty level, all crosslinked with the station level; the
wilderness branch is translated (no map loaded here sets it); the round-start away mission is a guard (`createRandomZlevel`, the
`ROUNDSTART_AWAY` flag is off). `space_transition.dm` is whole: the transition points, `set_neigbours`, the maze of crosslinked
levels and the grid of gridlinked ones with the wrap-around, and `setup_map_transitions` setting `destination_x/y/z` on each
level's edge strip (`TRANSITIONEDGE`), which `transfer_occupant` already carried across. The mirage border is not made (DV999). A station smaller than tg's 255 x 255 world (the port's own maps, the test maps: loaded at the
world's corner) gets neither the space levels nor the transitions (DV932; found by the review: their floors lay in the strips).
`datums/ruins/space.dm` has no procs: its 86 templates were live and come in through `preloadRuinTemplates` now that their maps are
converted (the Maps tool's `SpaceRuins` list: the 86 maps and the DJ station's 13 modules, `maps/RandomRuins/SpaceRuins`); DV635
now covers only the ice moon. With seed 5 the round seeded 15 space ruins. Measured on Meta, seed 5, Release, the same machine,
with and without the levels: heap at boot 3,540 MB against 1,939 MB, settled after 4 minutes 3,198 MB against 2,046 MB (about
145 MB a level, about 2.2 KB a turf); SSmapping's init 30.2 s against 24.0 s, SSatoms' 16.9 s against 14.5 s; the scheduler's
average tick 1.64 ms against 1.42 ms. The memory is the cost to watch (a space turf is a full object here, where BYOND keeps a
level of plain space nearly free). Found by the gameplay test and fixed: the flight seam kept advancing a thrown body's old arc after the edge moved it to the
other level (134 tiles in one tick); `Advance` now stops when its body was let go, and the throw launches again from the new
spot on its next tick, as tg's thrownthing goes on. Tests: `Offstation/SpaceTransitionTests` (the maze, the grid, the edge crossing),
`SpaceLevelsGameplayTests` (a player thrown off the station's west edge comes out on the neighbouring level and the client
follows). Census of the space ruin maps for OS3-OS4: 4,097 types, 99 inert (by `types-index.tsv`):
the ruins' terminals (`computer/terminal` and its subtypes in 11 ruins), the hollow window spawners (`spawner/structure/
window/hollow/*`, 6 ruins: their windows are missing until they are live) and the rusted reinforced wall (4 ruins), the
experimental cloner, the old station's ghost roles, MOD installer and R&D server, the haunted trading post's traps and AI core, the
meat derelict's puzzle and living floor, the cult pieces of the outlet, the dangerous research's heretic set, the spider
structures of garbage truck 4, the Cybersun ghost roles and vault door, the posters' directional Donk subtypes.

**OS2, the whiteship and its kin (2026-12-05).** `shuttle_consoles/white_ship.dm`, `misc/spaceship_navigation_beacon.dm`,
`misc/shuttle_remote.dm` and `misc/special.dm` are whole (the energy cannon, the wabbajack statue and altars, the sleeper's dream,
the bardrone, the escape shuttle's godmode, the luxury gate, the hammer and sickle), with `admin/fun_balloon.dm` (the sentience,
emergency shuttle and scatter balloons with the SentienceFunBalloon window; the station crash marker) and the Arena's portals
(`areas/shuttles.dm:271-330`). `map_template/load_new_z` is translated (the Arena's post_load loads `the_arena.dmm` on a new level).
The Maps tool converts the eleven white ships the whiteshipdock ruin's dock picks from, the five ruin shuttles the space ruins'
docks load at round start (without them the cyborg mothership's dock CRASHed at boot), and the rest of the emergency catalogue:
the Scrapheap Challenge with its ten modular pieces, the Arena with its level, the pod and cramped shuttles (DV188 narrowed; the
emergency catalogue was also missing from this repository and is checked in now). TgStrings mounts `DJstation.toml` (OS1's DJ
station ruin could not load its rooms) and `emergency_scrapheap.toml`. Fixed on the way: the deployable component read the
deployed thing's name through an item cast, so a deployable that unfolds into a machine or structure failed its setup. OS1 never
ran the Meta core tests; four expected four z-levels or only Lavaland's ruin landmarks and are updated (12 levels; station-level
mass drivers; Lavaland's landmarks). Tests: `Offstation/WhiteshipAndBalloonTests` (5), `Offstation/ShuttleMiscTests` (19),
`Offstation/OffstationShuttlesMetaTests` (the templates mounted; the Scrapheap filled in; the Arena's level and both portals).
Inert on the new maps, for later packages: the caravan and cyborg mothership dockers (`spaceruin_code/`, OS3-OS4), the hostile
juggernaut, the scrawny tarantula, the abductor posters, the Cas card decks.

**OS3, the space ruins' code, first half (2026-12-06).** `spaceruin_code/` `caravanambush.dm`, `cyborgmothership.dm`,
`forgottenship.dm`, `meatderelict.dm`, `garbagetruck.dm` (the eyesnatcher), `anomalyresearch.dm` are whole; `commsbuoy.dm`,
`listeningstation.dm`, `waystation.dm` and `dangerous_research.dm` are pure data, live through their generated vars. With them:
`computer/terminal.dm` and its Terminal window (the messages drawn as pages on the theme's colours), `meteor_heart.dm`,
`meteor_heart_ai.dm`, `spine_traps.dm` and the rest of `chasing_spikes.dm`, the 18 hollow window spawners
(`effects/spawners/structure.dm`) and `r_wall/rust`. The caravan and mothership dockers join `GLOB.jam_on_wardec`; the Cybersun
password (`GLOB.fscpassword`) is on the ship's pamphlet and opens its voice door (DV939: an empty word in a world without tg's
strings). `opens_puzzle_door.id` is hand-declared as `object`, as `puzzle_pieces.cs` does. Tests:
`Offstation/SpaceRuinsCodeTests` (19). Still inert on the space ruin
maps: about 40 small subtypes of live types (ghost roles, spider structures, posters, cards, papers, the haunted trading post's
traps) and the old station (OS4, first part); the ruin defenders (living floor, flesh, mad piano, Cybersun AI core), the
experimental cloner and the minebot (OS4, second part); the heretic and cult pieces, which wait for those antagonists.

**OS4, first part: the rest of the space ruins' code and the old station (2026-12-06).** The rest of `spaceruin_code/` is
whole (twenty pure-data files, live through their generated vars), with `oldstation/oldstation_fluff.dm`, `oldstation_mod.dm`
(the MOD installer) and `oldstation_rnd.dm` (the R&D server on its shared `techweb/oldstation`); `TheDerelict.dm`'s vault
controller (with its VaultController window), vault airlock and captain's log tape, `hauntedtradingpost.dm`'s AI shield, Cybersun SMES, invisible tripwire,
self-destruct button and overloader trap, and `meateor.dm`'s corpse and flesh pod are finished. Made live for the ruin maps: the
space and unused ghost roles, the spider structures and the viper (with `bonus_damage` and `defensive_mode`), the element
injector and broken machine helpers, the contraband posters' `examine_more`, the institute note, cybernetics pamphlet and
secret recipe, the cult robes, whetstone, pylon and emergency shield, the indestructible grille, the CTF table, the material
airlock, the meat floor, sandy dirt and plasma lava. The CAS card decks stay inert (D343). Tests:
`Offstation/SpaceRuinsCodeTests2` (29), one of them checking that every type the space ruin maps place is live but the excluded
ones: the heretic and cult antagonist pieces and the CAS decks (the ruin defenders, the cloner and the minebot until
the second part).

**OS4, second part: the ruin defenders, the experimental cloner and the minebot (2026-12-06).** The ruin defenders
(`basic/ruin_defender/`: the living floor, the flesh limbs and the mass of flesh, the mad piano, the Cybersun AI core with its
spells, lightning and shield queue), `machinery/experimental_cloner/` (the console with its ExperimentalCloner window, the pod,
the scanner, the records and the cloning mistakes) and `basic/minebots/` (the minebot with its MineBot window, abilities, AI,
remote control and upgrade chips) are whole, with their behaviour trees. Brought along: the evil clone antagonist,
`regenerative_shield`, `living_limb_initialiser` and the four flesh limb types. The minebot's window draws its picture from the
icon and state (DV496). Fixed tg bugs: the flesh limb's `owner_shocked` read its zone after the detach cleared it; the pod's
`get_cloning_mistake` deleted a typepath instead of the new mistake. The ooze's consume action, which the mass of flesh
shares, reads its owner as any living mob, as tg's typed var does. Kept: the `psykerize` mistake does nothing (tg defines its `post_emerged` twice). The
minebot's access read is guarded, as the maid's, for worlds without `SSid_access`. Tests: `Offstation/RuinDefendersTests` (24).

**OS5: custom shuttles (2026-12-06).** `mobile_port/variants/custom/` is whole: the shuttle blueprints (the crude ones and the
cyborg database) with their ShuttleBlueprints window and frame visualizer, the custom docking port and the custom shuttle and
docker consoles with their boards; with them `__HELPERS/shuttle.dm` (the shuttle frames), the shuttle construction lattice and
turf elements, `connect_inventory`, and the skipover baseturfs. Rods laid in space make the construction lattice, and a floor
built in a shuttle area gets the shuttle skipover (the two calls `_open.cs` had left out). ChangeTurf moves the frame and
shuttle bookkeeping kept by turf to the new turf, since a replaced turf is a new object in the port. Tests:
`Offstation/CustomShuttleTests` (15), `Client/Tgui/ShuttleBlueprintsWindowTests` (3).

**OS6: CentCom's inert types (2026-12-06).** `datums/ert.dm` (the 15 ERT teams) and `outfits/ert.dm` (the ERT, official, intern,
death commando and other CentCom outfits) are whole; the admins' Summon ERT verb stays AD6's. Live with them: the ERT spawn,
prisonwarp, thunderdome and new player landmarks, the wizard's start and the 44 navigate destinations (the Navigate verb that
reads them is not ported), the thunderdome motion camera, the fake glass, the speaking tile and the rupee, the CTF spawner
landmark (`ctf_controller.setup_rules` left out: the CTF game controller is not ported), the intern corpse and the supply pod
loading bays (`GLOB.supplypod_loading_bays`). The splash screen turf keeps its blank icon (no `SStitle`; the port's lobby is
its own) and its examine picks from `strings/splashes.json`, now shipped. The speaking tile's time-waste achievement is left
out (achievements are not ported). The intern corpse joins the bitrunner corpses in the create-and-destroy skip list (its ID
trim reads `SSid_access`). Every type `CentCom.as3dmap` places is live but the CAS decks. Tests: `Offstation/CentcomTypesTests`
(13).

