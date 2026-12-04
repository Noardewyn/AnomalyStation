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
