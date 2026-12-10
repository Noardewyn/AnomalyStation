# The leftovers campaign: what is left inside the systems already ported (plan, 2026-11-30, D358)

The owner's porting order of 2026-11-30 (D358) puts the rest of the port in four groups: (1) the leftovers inside the systems
already ported; (2) the interface and the admin tools; (3) jobs and the character, the creatures, the round and off-station;
(4) everything else, the antagonists last. This is group 1's plan. It classifies every deferred leaf (`Dm.Deferred` in
`src/Core/Tg`, the generated `LivePartial` stubs aside), every row of `live-partial.txt`, every table row of
`not-translated.md` and the inert types that PORT-CHECKLIST's partial rows of sections 5 to 9 still name, each checked against
the code, the types index (`docs/ai/specs/generated/types-index.tsv`) and tg's source, not by its row's text alone; many rows
said "not ported" of things ported since (the pAI, the exosuits, the instruments, the ore silo, riding, butchering, the GPS).

Every item, with its class, its reason or evidence and its package, is in `docs/ai/specs/leftovers-inventory.tsv`. A package
takes its rows from there, and its landing removes them (the leaves it translates) or reclassifies them.

The rules for a package are the gaps campaign's (`docs/ai/specs/gaps.md`, after `docs/ai/specs/engineering.md` sections 2 and
3): one package a session on its own branch; the lead checks the branch and lands it on `leftovers-campaign`; nothing goes to
`main` without the owner's word. A package ports its mechanic with its visuals and sounds (D142): tg's icon states, overlays,
`flick`s and sounds that show the mechanic's state. It removes the `Dm.Deferred` calls it translates, their rows in
`not-translated.md` and the rows of `live-partial.txt` it translates (a regen of the types when it removes `live-partial.txt`
rows or adds a type: `tools/convert-tg.sh`), ticks its PORT-CHECKLIST rows and recounts the checklist with
`python3 tools/checklist/refresh-port-checklist.py`. A mechanic a player uses gets a gameplay test on a real server
(`tests/Anomaly.Server.Tests`, the sandbox world); a leaf with no player-facing use gets a core test. The estimates are the
lead's, at the gaps campaign's rate (about 0.1 h a proc with its test), and each package is one session's work.

## 1. The classes

- **A, portable now**: everything it needs is ported; the work is the leaf itself (or a small inert type, element or
  component that nothing else blocks). These are group 1's work, in the packages of section 3.
- **B, blocked**: it waits for a system of a later group, named as "group: system". Section 4 lists them for those campaigns.
- **C, never or not now**: a seam (rules 13: the database, rust-g, TGS, the BYOND skin and hub, logs and statistics), 2D
  presentation the 3D client replaces (emissives DV12, the field of view, plane masters, parallax, the see-through fades), the
  3D models still to make (art in `required-models.md`, not code), a licence rule (D80's Goon code, D343's Cards Against
  Spess) or a question the owner has answered (D355's MOD drill). Since D359 no owner deferral stays here: the deferred pieces
  are A or B like the rest. Section 5.
- **D, stale**: the row is done or obsolete; the evidence is the file that does it now. Section 6, cleaned up by LO0.
- **SITE**: a `not-translated.md` row that is only the register line of a current `Dm.Deferred` site; the site carries its
  class. **X**: the inert guard's dynamic `Dm.Deferred` (D132, DV27), a mechanism and not a leaf.

## 2. The counts

| Source | A | B | C | D | SITE | X | All |
|---|---|---|---|---|---|---|---|
| `Dm.Deferred` sites | 0 | 135 | 220 | 0 | 0 | 5 | 360 |
| `live-partial.txt` rows | 0 | 93 | 29 | 0 | 0 | 0 | 122 |
| `not-translated.md` rows | 2 | 355 | 210 | 0 | 224 | 0 | 791 |
| inert types of PORT-CHECKLIST rows, D356's items | 0 | 7 | 1 | 0 | 0 | 0 | 8 |
| All | 2 | 590 | 460 | 0 | 224 | 5 | 1281 |

| `Dm.Deferred` sites | 0 | 177 | 220 | 0 | 0 | 5 | 402 |
| `live-partial.txt` rows | 0 | 95 | 29 | 0 | 0 | 0 | 124 |
| `not-translated.md` rows | 3 | 356 | 211 | 1 | 254 | 0 | 825 |
| inert types of PORT-CHECKLIST rows, D356's items | 0 | 7 | 1 | 0 | 0 | 0 | 8 |
| All | 3 | 635 | 461 | 1 | 254 | 5 | 1359 |

| `Dm.Deferred` sites | 3 | 175 | 220 | 0 | 0 | 5 | 403 |

| `Dm.Deferred` sites | 0 | 175 | 220 | 0 | 0 | 5 | 400 |
| `live-partial.txt` rows | 0 | 97 | 29 | 0 | 0 | 0 | 126 |
| `not-translated.md` rows | 3 | 366 | 215 | 0 | 254 | 0 | 838 |
| inert types of PORT-CHECKLIST rows, D356's items | 0 | 5 | 1 | 0 | 0 | 0 | 6 |
| All | 3 | 643 | 465 | 0 | 254 | 5 | 1370 |

Counted after LO1 to LO29 (section 8), then recounted on 2026-12-09 against main after the campaigns that landed beside
this one: the admin and debug tools (D362, AD1 to AD13), off-station (D367, OS0 to OS6), the wizard, the blob and the dwarf. 291
items are gone (their sites, live-partial rows or register rows were translated or removed); 158 deferrals those campaigns and
group 1's own packages left are added, classed by the milestone their register row names (76 C, 42 B for group 2, 7 for
group 3, 15 for group 4, 18 SITE). Before the recount: A 6, B 767, C 401, SITE 366, X 5, 1,545 in all.
LO0 removed the 406 stale rows and moved two partly stale ones to A (s110 to LO19, s152 to
LO23); before them the counts were A 797, B 757, C 391, SITE 475, X 5, 2,425 in all. A `not-translated.md` row is counted once
even when it names several sites; a live-partial row is one proc. The A items left are in LO30 (LO21 and LO22 moved to
group 2 by D359, section 4).

## 3. The packages (in order)

The order is what a MetaStation player sees or uses most, then dependency. The packages' files are disjoint: where two themes
touch one file, they are in one package. "Sites and rows" is generated from the inventory; the tg file of a site is its tg
`file:line`, the port file is the same path under `src/Core/Tg` with `.cs`.

| Id | What | Items | Estimate | Regen |
|---|---|---|---|---|
| LO1 | The data HUDs, the cameras' visibility and the ghosts' leftovers (**done**, section 8) | 19 | 3 h | yes |
| LO0 | The register cleanup: the stale rows (D) and the drifted lines (**done**, section 8) | 408 rows | 2 h | no |
| LO2 | Screentips of the world: machines, structures, turfs, components (**done**, section 8) | 77 | 4 h | yes |
| LO3 | Screentips of the items (**done**, section 8) | 92 | 4 h | yes |
| LO4 | Particles: `generator()` and the deferred particle holders (**done**, section 8) | 98 | 4 h | yes |
| LO7 | Atmospherics and engineering machines: pipe gas colours, canisters, the suit storage unit, wires, headsets (**done**, section 8) | 29 | 4 h | yes |
| LO5 | Clothing and inventory elements (**done**, section 8) | 33 | 4 h | yes |
| LO6 | Structure and turf elements, wall clicks, falling tools, water (**done**, section 8) | 38 | 4 h | yes |
| LO8 | Medicine and chemistry: romerol, the inert reagents, the analyzer, the eyes, the brain (**done**, section 8) | 31 | 4 h | yes |
| LO9 | Suicide: every item's `suicide_act` (**done**, section 8) | 45 | 3 h | yes |
| LO10 | Cuffable items: cuffing an item to the wrist (**done**, section 8) | 26 | 3 h | yes |
| LO11 | The chaplain: the null rods' forms and the psyker's wall (**done**, section 8) | 23 | 3 h | yes |
| LO12 | NtOS and photos: image files, printing, disks, the apps left (**done**, section 8) | 18 | 4 h | yes |
| LO13 | Service: the holodeck, the holidays, crayons, toys, botany, the custom vendor, the tattoo kit (**done**, section 8) | 19 | 4 h | yes |
| LO14 | Station life and cargo: station traits, SSwardrobe, the flatpacker and mail sorter, the cargo packs (**done**, section 8) | 20 | 4 h | yes |
| LO15 | The creatures and their AI (**done**, section 8) | 21 | 4 h | yes |
| LO16 | Bodies and species: transformations, telekinesis, butchering, emotes (**done**, section 8) | 34 | 4 h | yes |
| LO17 | Exosuits, bots and the AI (**done**, section 8) | 20 | 4 h | yes |
| LO18 | Vehicles and riding: wheelchairs, skateboards, bicycles, the golf cart, the bots' riding (**done**, section 8) | 15 | 4 h | yes |
| LO19 | Combat and items: projectiles, parries, rigs, assemblies, storages (**done**, section 8) | 23 | 4 h | yes |
| LO20 | The world and effects: anomalies, hallucinations, lights, shuttles, cryo, bitrunning's domains (**done**, section 8) | 35 | 4 h | yes |
| LO23 | The leftovers of the ported antagonists' systems (traitor, nukies, malf AI) (**done**, section 8) | 21 | 4 h | yes |
| LO24 | The legacy skeleton stubs sweep (**done**, section 8) | 2 rows (about 85 stubs) | 3 h | yes |
| LO25 | Fantasy affixes (**done**, section 8) | 39 | 3 h | yes |
| LO26 | The fireman carry and the piggyback (D359) (**done**, section 8) | 7 | 3 h | yes |
| LO27 | The sleeper (D359, revising D216) (**done**, section 8) | 3 | 3 h | yes |
| LO28 | First-person design pieces: the psyker's echolocation, the riding minigame, Climb in's two steps, drags onto oneself (**done**, section 8) | 4 | 4 h | no |
| LO29 | The library archive, the MIDI instruments' sound, the wanted poster's picture (**done**, section 8) | 3 | 3 h | yes |
| LO30 | The fat sucker and the animal blood types (**done**, section 8) | 2 | 3 h | yes |
| A1 | The sweep of the wizard and the blob (group 4) (**done**, section 8) | 13 | 31 h | yes |
| A2 | The plan of group 3 | 3 | 0.5 d | yes |


About 101 hours in all. LO26 to LO29 are the pieces the owner had deferred, allowed by D359; LO28 and LO29 each wait for an
owner design choice, proposed in their entries.

### LO0. The register cleanup (first: small, and it makes the registers true for the rest)

- **What**: `not-translated.md` section 1's 106 rows whose tg line no `Dm.Deferred` names any more (translated since):
  remove them; the 29 whose line drifted from their site's (the site sits a few lines off): fix the line. The later sections'
  stale rows (section 6's list): remove them, or close the section where nothing is left. The site texts that name a blocker
  ported since (the pAI, the exosuits, the instruments, "not ported" of a live type: the inventory's A sites name them) are
  reworded by their own packages, not here.
- **Tests**: none (docs); the build and `tools/test-quick.sh` stay green (a test reads `not-translated.md`).
- **PORT-CHECKLIST**: section 1's deferred leaves row gets its numbers recounted.
- **Regen**: no. **Estimate**: 2 h.

### LO1. The data HUDs, the cameras' visibility and the ghosts' leftovers

- **The player sees**: the medical HUD's health bar and status icon follow a hurt or healed body at once (`living.dm:832`'s
  `med_hud_set_health` and `med_hud_set_status` in `updatehealth`, the heart attack's status); a ghost's data HUDs toggle; the
  launch pad's target indicator on the diagnostic HUD; the bots' path HUD. The AI's and the camera consoles' view loses and
  regains what an opaque object hides as it is built, opened or destroyed (SScameras' `update_visibility`, the turf change's
  chunk refresh) and a monitored area's motion alarm. A ghost's jump-to-interact, its darkness and ghost-vision toggles, the
  revival alert with its source, the orbiters following a mind.
- **tg to read**: `game/data_huds.dm`, `modules/mob/living/living.dm` (updatehealth), `controllers/subsystem/cameras.dm`,
  `datums/components/monitored_area.dm`, `modules/mob/dead/observer/observer.dm`, `datums/mind/_mind.dm` (transfer_to).
- **Tests**: gameplay: a medical HUD wearer sees a beaten body's health image change; an AI's camera view through a closet
  that opens; a ghost's toggles. Core: SScameras' visibility refresh on an opacity change.
- **PORT-CHECKLIST**: section 1's deferred leaves; section 4's ghosts row where it names the ghost toggles.
- **Sites and rows**:
  - Deferred sites (13): `game/area/areas.dm:228`; `game/turfs/change_turf.dm:198`; `game/objects/objs.dm:70,76`; `game/machinery/launch_pad.dm:39,59`; `modules/lighting/lighting_atom.dm:88`; `modules/mob/living/living.dm:832`; `modules/mob/dead/observer/observer.dm:822,827`; `datums/mind/_mind.dm:192`; `datums/status_effects/debuffs/heart_attack.dm:61,133`
  - not-translated.md rows (6): section 16: `code/modules/mob/dead/observer/observer.dm:801` (jump_to_interact: target.attack_ghost still NotTranslated; attack_ghost is live since E2); section 16: `code/modules/mob/dead/observer/observer.dm:421-433` (send_revival_notification with a source still NotTranslated; notify_ghosts translated); section 16: `code/modules/mob/dead/observer/observer.dm:497-536`, `:667-685`, `:725-760` (toggle_ghostsee, toggle_darkness, _pointed still not declared; ghost menu and pointing ported); section 55: `code/game/data_huds.dm:490-513` (/image get_cached_width/height still not declared (DV108)); section 84: ghosts beyond D151's scope (orbit, the spawners menu, observing through eyes, de (ghost leftovers beyond D151 (observing through eyes, dead chat notices); orbit, spawners menu done); section 109: `bot_hud.dm:35` (diagnostic HUD bot path built on the server, not drawn by the client)

### LO2. Screentips of the world

Screentips are live (`register_context` in about 175 files, the radial's entries D125 and the hints of the crosshair, PRs #18
to #23). The owner (D359) makes LO2 and LO3 group 1's work: they finish tg's screentips (`add_context`) for the remaining types
on top of them, lifting D264's and D291's deferral.
- **The player sees**: the crosshair's hints and the radial's entries on the machines, structures and turfs below (the
  conveyors, the plumbing, the chemistry machines, the tram, the air alarms, the closets, the signs, the walls, the tables).
- **tg to read**: each type's `add_context`, `datums/screentips/`, `datums/elements/contextual_screentip_*.dm`.
- **Tests**: core: a sweep test that every live type with `register_context` answers `add_context` for a held tool and an empty
  hand; gameplay: the radial over a conveyor switch and a chem master lists tg's labels.
- **PORT-CHECKLIST**: section 1's owner-deferred row (the screentips part). **Regen**: yes (live-partial rows).
- **Sites and rows**:
  - Deferred sites (22): `game/turfs/closed/walls.dm:62`; `game/atom/_atom.dm:979`; `game/objects/structures/railings.dm:75`; `game/objects/structures/safe.dm:53`; `game/objects/structures/grille.dm:34`; `game/objects/structures/tables_racks.dm:80,83`; `game/machinery/PDApainter.dm:40`; `game/machinery/portagrav.dm:53`; `game/machinery/deployable.dm:81`; `game/machinery/photobooth.dm:45`; `game/machinery/spaceheater.dm:59`; `game/machinery/firealarm.dm:77`; `game/machinery/computer/atmos_computers/_air_sensor.dm:30,174`; `modules/power/lighting/light.dm:117`; `modules/surgery/surgery_tray.dm:36`; `modules/atmospherics/machinery/components/unary_devices/outlet_injector.dm:24`; `modules/atmospherics/machinery/components/unary_devices/vent_pump.dm:53`; `modules/atmospherics/machinery/air_alarm/_air_alarm.dm:135`; `datums/screentips/screentips.dm:8,30`
  - live-partial rows (55): `/obj/structure/grille add_context`; `/turf/closed/wall add_context`; `/obj/structure/table/reinforced add_context`; `/obj/structure/sign/poster add_context`; `/obj/machinery/atmospherics/components/unary/outlet_injector add_context`; `/obj/machinery/airalarm add_context`; `/obj/machinery/portable_atmospherics add_context`; `/obj/machinery/portable_atmospherics/canister add_context`; `/obj/machinery/atmos_shield_gen add_context`; `/obj/machinery/atmospherics/components/binary/crystallizer add_context`; `/obj/machinery/electrolyzer add_context`; `/obj/machinery/big_manipulator add_context`; `/obj/machinery/plumbing add_context`; `/obj/machinery/plumbing/buffer add_context`; `/obj/machinery/plumbing/disposer add_context`; `/obj/machinery/iv_drip/plumbing add_context`; `/obj/machinery/vending add_context`; `/datum/component/toggle_icon on_adding_context`; `/datum/component/butchering add_item_context`; `/obj/structure/desk_bell add_context`; `/datum/element/disarm_attack add_item_context`; `/obj/structure/closet/body_bag add_context`; `/obj/structure/closet/crate/grave add_context`; `/obj/machinery/smoke_machine add_context`; `/obj/machinery/hydroponics add_context`; `/obj/machinery/hydroponics/constructable add_context`; `/obj/machinery/seed_extractor add_context`; `/obj/structure/fermenting_barrel add_context`; `/obj/machinery/fax add_context`; `/obj/effect/weakpoint add_context`; `/atom/movable/screen/alert/poll_alert add_context`; `/obj/machinery/chem_heater add_context`; `/obj/machinery/chem_mass_spec add_context`; `/obj/machinery/chem_master add_context`; `/obj/machinery/reagentgrinder add_context`; `/obj/structure/chem_separator add_context`; `/obj/machinery/medipen_refiller add_context`; `/datum/component/effect_remover add_item_context`; `/obj/structure/bedsheetbin add_context`; `/obj/machinery/conveyor add_context`; `/obj/machinery/conveyor_switch add_context`; `/obj/machinery/ai_law_rack add_context`; `/obj/machinery/transport add_context`; `/obj/machinery/transport/tram_controller add_context`; `/obj/machinery/transport/destination_sign/indicator add_context`; `/obj/machinery/transport/crossing_signal add_context`; `/obj/machinery/transport/guideway_sensor add_context`; `/obj/structure/tram add_context`; `/obj/structure/tram/spoiler add_context`; `/obj/structure/sign/tram_plate add_context`; `/obj/machinery/ltsrbt add_context`; `/obj/machinery/computer/camera_advanced/xenobio add_context`; `/obj/machinery/restaurant_portal add_context`; `/obj/machinery/pdapainter add_context`; `/obj/machinery/photobooth add_context`

### LO3. Screentips of the items

- **The player sees**: the hints and the held-item strip of the items below (clothing, storage, toys, folders, the PDA, the
  surgery tray, the grenades' and the transfer valve's).
- **tg to read**: each item's `add_item_context` and `add_context`.
- **Tests**: core: the sweep test of LO2 over items; gameplay: the strip over a transfer valve in hand.
- **Sites and rows**:
  - Deferred sites (6): `game/objects/items/handcuffs.dm:227`; `game/objects/items/holosign_creator.dm:161`; `game/objects/items/stacks/rods.dm:64`; `game/objects/items/stacks/sheets/sheet_types.dm:190`; `game/objects/items/stacks/tiles/tile_iron.dm:111`; `modules/clothing/under/_under.dm:58`
  - live-partial rows (59): `/obj/item/air_sensor add_context`; `/obj/item/stack/ducts add_context`; `/obj/item/stack/ducts add_item_context`; `/obj/item/clothing/accessory add_context`; `/obj/item/clothing/head/fedora/det_hat add_context`; `/obj/item/clothing/neck/tie add_context`; `/obj/item/storage/fancy/cigarettes add_context`; `/obj/item/toy/crayon/spraycan add_context`; `/obj/item/toy/crayon/spraycan add_item_context`; `/obj/item/reagent_containers/cup/glass/bottle add_context`; `/obj/item/reagent_containers/cup/glass/bottle add_item_context`; `/obj/item/camera add_context`; `/obj/item/barcodescanner add_context`; `/obj/item/barcodescanner add_item_context`; `/obj/item/plant_analyzer add_item_context`; `/obj/item/inhand_desk_bell add_item_context`; `/obj/item/book add_context`; `/obj/item/card/id/advanced/prisoner add_context`; `/obj/item/card/id/advanced/plainclothes add_context`; `/obj/item/storage/lockbox add_context`; `/obj/item/pet_carrier add_context`; `/obj/item/universal_scanner add_context`; `/obj/item/grown/log add_context`; `/obj/item/storage/bag/plants/portaseeder add_context`; `/obj/item/surgery_tray add_context`; `/obj/item/folder add_item_context`; `/obj/item/folder add_context`; `/obj/item/folder/biscuit add_context`; `/obj/item/folder/biscuit/unsealed add_context`; `/obj/item/papercutter add_context`; `/obj/item/melee/energy/sword/surplus add_context`; `/obj/item/storage/toolbox/guncase/traitor add_context`; `/obj/item/food/pizza add_context`; `/obj/item/pizzabox add_context`; `/obj/item/earthcracker add_context`; `/obj/item/jammer add_context`; `/obj/item/storage/portable_chem_mixer add_context`; `/obj/item/bedsheet add_context`; `/obj/item/bedsheet add_item_context`; `/obj/item/slimepotion/sentience add_context`; `/obj/item/transfer_valve add_context`; `/obj/item/transfer_valve add_item_context`; `/obj/item/food/baguette add_context`; `/obj/item/toy/singlecard add_context`; `/obj/item/toy/cards/deck add_context`; `/obj/item/toy/cards/cardhand add_context`; `/obj/item/syndicrate_key add_item_context`; `/obj/item/borg/cyborg_omnitool add_context`; `/obj/item/assembly/control/transport/remote add_context`; `/obj/item/newspaper add_context`; `/obj/item/clothing/shoes add_context`; `/obj/item/clothing/under add_context`; `/obj/item/boombox add_context`; `/obj/item/vaporizer add_context`; `/obj/item/machine_remote add_context`; `/obj/item/fishing_rod add_context`; `/obj/item/fishing_rod add_item_context`; `/obj/item/survivalcapsule/fishing add_context`; `/obj/item/modular_computer/laptop add_context`
  - not-translated.md rows (27): section 76: the `add_context` of objects tagged M9 (airlocks, fire doors, windoors, windows, (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 77: objects' `add_context` and `register_context`, the tool and bare-hand screentip (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 88: `turbine.dm:60`, `:422` (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 89: `atmos_field_gen.dm:58` (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 94: `big_manipulator.dm:179` (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 96: `code/modules/plumbing/plumbers/_plumb_machinery.dm:37`, `destroyer.dm:27`, `plu (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 105: `code/datums/components/toggle_suit.dm:74` (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 105: `code/modules/clothing/under/accessories/_accessories.dm:216`, `head/jobs.dm:222 (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 111: live-partial rows of section "Gaps C5" (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 116: `smoke_machine.dm:47` (`add_context`) (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 119: the hovering screentips (`contextual_screentip_item_typechecks`) and `add_contex (screentips are live (register_context in ~175 files, the hints); D264/D291's deferral to confirm); section 135: screentips (add_context) of the surplus sword, gun case, pizza, pizza box, earth (screentips system ported (register_context, PR #18); these are live-partial add_context stubs); section 139: alert.dm:999 (screentips system ported; poll alert add_context stub); section 136: live-partial rows of section "Syndicate G3c" (screentips system ported; poster, bedsheet, intelligence potion, linen bin add_context stubs); section 136: live-partial rows of section "Syndicate G3d" (screentips system ported; card, deck, hand of cards add_context stubs); section 120: live-partial rows of section "Gaps P5" (screentips system ported; chem machines add_context stubs (the condiment suicide_act: suicide verb ported too)); section 137: live-partial rows of section "Syndicate G4c" (screentips system ported; syndicrate key add_context stub); section 152: ai_core/law.dm:66, :198 (screentips of the law rack (its VV part: 2: admin VV)); section 154: robot/items/tools.dm (screentips of the omnitool); section 163: the add_context of the tram's machines, structures, remote and plate and the con (screentips of the tram's machines (the controller's VV: 2: admin VV)); section 170: market_telepad.dm:75 (screentips of the LTSRBT); section 171: newspaper.dm:60, :73 (screentips of the newspaper (its suicide: suicide verb ported)); section 174: beacon.dm:26 (screentips of the beacon); section 209: shoes/_shoes.dm:38, under/_under.dm:74 (screentips system ported; shoes and under add_context stubs); section 242: xenobio_camera.dm:79 (screentips of the xenobiology console); section 251: fishing_rod.dm:101, :109, fishing_equipment.dm:606 (screentips of the fishing rod and capsule); section 256: machinery/PDApainter.dm:100, computers/item/laptop.dm:40 (screentips of the PDA painter and laptop)

### LO4. Particles

DV687 draws a particle set at its atom, but `generator()` is not made (72 initializers of the particle types defer it) and the
leaves below never create their holders.
- **The player sees**: the steam over the coffee makers' and the stove's pots, breath fog in the cold, the smoke of a burning
  body and turf, the acid and the toxic acid's bubbles, the food's stink lines, the wet stacks' drops, the mushroom pollen, the
  boombox's notes, the MOD pollen, the gravity field's particles; the sparks' light fading through its middleman (DV688).
- **Work**: `generator()` in the shim (`/generator` is a registered type) and the types converter (the 72 generated
  initializers), sent with the particle set (a protocol change: the client draws each particle's value from the generator's
  distribution, box, circle, sphere, vector, num); then the holders.
- **tg to read**: `game/objects/effects/particles/*.dm`, `shared_particle_holder.dm`, the sites' files; BYOND's reference on
  `generator()`.
- **Tests**: core: generator() draws inside its bounds; the coffee maker's steam holder exists while brewing. Gameplay: a
  burning human carries the burning particles; a screenshot of the steam to the owner.
- **Regen**: yes (the converter). **Protocol**: yes.
- **Sites and rows**:
  - Deferred sites (96): `game/objects/items/devices/boombox/boombox.dm:118`; `game/objects/effects/effect_system/effects_sparks.dm:33,58`; `game/objects/effects/decals/cleanable/toxic.dm:50`; `modules/surgery/organs/internal/lungs/_lungs.dm:830,850`; `modules/atmospherics/gasmixtures/reactions.dm:1196`; `modules/food_and_drinks/machinery/stove_component.dm:269`; `modules/food_and_drinks/machinery/coffeemaker.dm:418,670`; `modules/mob/living/living_defense.dm:631`; `modules/mob/living/carbon/human/species_types/mushpeople.dm:84`; `modules/mob/living/basic/lavaland/bileworm/bileworm_actions.dm:203,261,262,263`; `modules/mob/living/basic/guardian/guardian_types/gaseous.dm:133`; `modules/mod/mod_core.dm:478`; `modules/mod/modules/modules_supply.dm:778,794`; `datums/components/burning.dm:34,37`; `datums/components/food/decomposition.dm:112`; `datums/components/acid.dm:77,82`; `datums/proximity_monitor/fields/gravity.dm:95,103`; `datums/status_effects/debuffs/fire_stacks.dm:355`; `datums/components/unusual_effect.dm:13,14,16,18`; `datums/weather/weather_types/ash_storm.dm:41,44,49`; `datums/weather/weather_types/rain_storm.dm:82,85`; `game/objects/effects/particles/acid.dm:14,15,24,25,28`; `game/objects/effects/particles/brimdust.dm:12,13,15,17`; `game/objects/effects/particles/echo.dm:12,13,14`; `game/objects/effects/particles/fire.dm:13,14,16,18,32,33,34,35,48,49,50`; `game/objects/effects/particles/food.dm:12`; `game/objects/effects/particles/gravity.dm:11,28,42,43`; `game/objects/effects/particles/note_particles.dm:22,23`; `game/objects/effects/particles/plant.dm:13,14,16,18`; `game/objects/effects/particles/slime.dm:14,15,22`; `game/objects/effects/particles/smoke.dm:13,84,85,128,129,130,131`; `game/objects/effects/particles/water.dm:12,13`; `modules/antagonists/heretic/items/crimson_cleaver.dm:426,427`; `modules/antagonists/voidwalker/voidwalker_particles.dm:11,12,27,28`; `modules/antagonists/voidwalker/voidwalker_window.dm:27,28,29`; `modules/antagonists/wizard/equipment/teleport_rod.dm:235,236,243,244`
  - not-translated.md rows (2): section 107: `code/game/objects/items/cigarettes.dm:533`, `:645`, `:650`, `:340` (cigarette smoke particles: particle_holder skeleton, the client draws no particles); section 119: `hydroponics.dm` (pollen), `beekeeping/bee_smoker.dm` (bee smoke) (pollen and bee smoker smoke: no particles in the client)

### LO5. Clothing and inventory elements

- **The player sees**: pepper spray dirtying a visor (`clothing_dirt`, its tint), the mesh texture on the head and chest under
  space suits and MOD parts (`equipment_bodypart_texture`, drawn on the composed body), the spray can recolouring GAGS
  clothes, the clown's shoes lighting matches, swabbing clown cell lines, dressing another by attacking with clothing
  (`attack_equip`), reaching into a worn bag through the strip menu (`strip_accessible_storage`), the welder's worn overlay,
  the suit sensors' repair with a cable, the ethereal clothes, the horrific necktie and the monkey mind helmet (their ghost
  polls), the pearl necklace.
- **tg to read**: `datums/components/clothing_dirt.dm`, `datums/elements/equipment_bodypart_texture.dm`,
  `datums/elements/gags_recolorable.dm`, `attack_equip.dm`, `strip_accessible_storage.dm`, the sites' clothing files.
- **Tests**: gameplay: spraying pepper at a gas mask wearer dims the view; strip menu storage access; dressing by attack.
- **PORT-CHECKLIST**: section 8's clothing rows.
- **Sites and rows**:
  - Deferred sites (25): `game/objects/items/tools/engineering/weldingtool.dm:64`; `game/objects/items/storage/belt.dm:32`; `game/objects/items/storage/wallets.dm:17`; `game/objects/items/storage/backpack.dm:33`; `modules/power/cable.dm:654`; `modules/clothing/clothing.dm:77`; `modules/clothing/suits/utility.dm:206,207,239`; `modules/clothing/suits/armor.dm:481`; `modules/clothing/gloves/plasmaman.dm:86`; `modules/clothing/spacesuits/_spacesuits.dm:50,54,136`; `modules/clothing/spacesuits/plasmamen.dm:426`; `modules/clothing/shoes/costume.dm:93`; `modules/clothing/shoes/clown.dm:17`; `modules/clothing/under/skirt_dress.dm:12`; `modules/clothing/under/_under.dm:59`; `modules/clothing/under/costume.dm:509`; `modules/clothing/under/jobs/Plasmaman/civilian_service.dm:154`; `modules/clothing/masks/gasmask.dm:48`; `modules/mining/equipment/explorer_gear.dm:203`; `modules/mod/mod_clothes.dm:19,44`
  - not-translated.md rows (8): section 114: `code/modules/clothing/suits/bio.dm:22`, `suits/utility.dm:41`, `:153`, `head/ha (clothing_dirt component and equipment_bodypart_texture element still inert); section 209: suits/ethereal.dm, under/ethereal.dm (ethereal species live; raincoat and lustrous jumpsuit inert); section 209: neck/horrific_necktie.dm (SSpolling ported (X2); horrific necktie (tie/disco) inert); section 209: head/mind_monkey_helmet.dm (SSpolling ported (X2); monkey mind magnification helmet inert); section 209: neck/pearl.dm (/datum/species/human/cerulean is live (SP2); the pearl necklace (inert) swaps the legs for a fish tail); section 234: explorer_gear.dm:201 (bone armour live now; equipment_bodypart_texture inert); section 237: mining_loot/megafauna/ash_drake.dm:43, :53 (drake armour and helm: equipment_bodypart_texture inert); section 258: greyscale_modify_menu.dm:354 (the spray can GAGS recolouring (gags_recolorable, spraycan/gags not ported))

### LO6. Structure and turf elements, wall clicks, falling tools, water

- **The player sees**: clicking a light switch, a fire alarm or an airlock from the tile beside it
  (`redirect_attack_hand_from_turf`); the tables' and crates' elevation traits (what lava, foam and swimming read; DV154 keeps
  the drawing), the tables' turf traits, the soapbox crate, the all-in-one mainframe's blocked tools; shoving someone into a
  locker and the knock unlock signal; a tool falling on a head from above (`falling_hazard`); the water turfs' wetting,
  scooping and swimming with drowning (`watery_tile`, `reagent_scoopable_atom`, `swimming_tile`), the water hater; the
  diamond, uranium and snow walls; the generated shuttle ceiling; the improvised coolant's slapcrafting.
- **tg to read**: `datums/components/redirect_attack_hand_from_turf.dm`, `datums/elements/elevation.dm`, `give_turf_traits.dm`,
  `datums/components/soapbox.dm`, `falling_hazard.dm`, `watery_tile.dm`, `swimming_tile.dm`, `reagent_scoopable_atom.dm`,
  `game/turfs/open/water.dm`, `closed/wall/mineral_walls.dm`.
- **Tests**: gameplay: a light switch toggled from beside it; a wrench dropped down an open space hits a head; a mob in deep
  water swims and tires.
- **Sites and rows**:
  - Deferred sites (29): `game/turfs/change_turf.dm:127`; `game/turfs/open/water.dm:48,53,76`; `game/objects/structures/safe.dm:65`; `game/objects/structures/tables_racks.dm:96,110,552,1029,1352`; `game/objects/structures/crates_lockers/closets.dm:165`; `game/objects/structures/crates_lockers/crates.dm:45,66,122,134`; `game/objects/items/crayons.dm:811`; `game/objects/items/tools/engineering/screwdriver.dm:64`; `game/objects/items/tools/engineering/crowbar.dm:35`; `game/objects/items/tools/engineering/weldingtool.dm:66`; `game/objects/items/tools/engineering/wrench.dm:35`; `game/objects/items/tools/engineering/wirecutters.dm:58`; `game/objects/items/storage/toolboxes/_toolbox.dm:48`; `game/objects/effects/spawners/random/structure.dm:138`; `game/machinery/lightswitch.dm:28`; `game/machinery/telecomms/machines/allinone.dm:70`; `game/machinery/doors/door.dm:710`; `game/machinery/doors/airlock.dm:187`; `modules/atmospherics/machinery/portable/portable_atmospherics.dm:64`; `modules/reagents/reagent_dispenser.dm:63`
  - live-partial rows (1): `/obj/machinery/door/airlock on_magic_unlock`
  - not-translated.md rows (8): section 7: `code/game/turfs/closed/wall/mineral_walls.dm`, `misc_walls.dm`, `material_walls (most mineral and cult walls live; diamond, uranium, snow walls and cult/artificer still inert); section 179: mineral_walls.dm:176, misc_floor.dm:276 (wood wall (/turf/closed/wall/mineral/wood) and rust element (/datum/element/rust, plating/rust) are live now; ); section 221: swimming_tile.dm:96, :99, :152 (skills ported (SL1); the swimming tile element (/datum/element/swimming_tile) inert); section 223: turfs/open/water.dm:292, :315 (water turfs are base (skeleton); the water hater's dislike); section 227: game/turfs/open/water.dm:293-318 (the hot spring, inert) (the hot spring turf (/turf/open/water/hot_spring) inert, water turfs base); section 227: machinery/computer/arcade/_arcade.dm, machinery/roulette_machine.dm, machinery/s (recreation ported (RC1); the hot spring's mood is the one left (row duplicates the previous)); section 240: turfs/open/water.dm:225-330 (the hot spring turf inert; water turfs are base); section 251: game/turfs/open/water.dm:213-330 (hot springs (/turf/open/water/hot_spring) inert; fishing ported)

### LO7. Atmospherics and engineering machines

- **The player sees**: pipes tinted by the gas in them (the gas visuals: a client change, the pipe model's colour); a canister's
  shielding cell put in and pried out, a damaged canister leaking and exploding, the window's access check; the suit storage
  unit's wires, its grid charging and its access-type list; the radio's, the C4's and the APC's wires windows; the bowman
  headsets' ear protection and the mining headset's callouts; the tram collision count on the incident display; the engine
  goggles' shuttle mode; the telecomms frequency colour picker.
- **tg to read**: `modules/atmospherics/machinery/datum_pipeline.dm` (gas visuals), `portable/canister.dm`,
  `game/machinery/suit_storage_unit.dm`, `datums/wires/suit_storage_unit.dm`, `radio.dm`, `apc.dm`, `devices/radio/headset.dm`,
  `datums/components/callouts.dm`, `tgui_input/list.dm`.
- **Tests**: gameplay: a pipe with plasma draws its colour; a pulsed wire of the suit storage unit; a bowman headset blocks a
  flashbang's bang. Core: the canister's cell (a GAP(types) fix: the generated var holds a type, needs the regen).
- **PORT-CHECKLIST**: section 5.1's rows that name these.
- **Sites and rows**:
  - Deferred sites (21): `game/objects/items/devices/radio/headset.dm:179,203,286,312,353,396`; `game/objects/items/devices/radio/radio.dm:200`; `game/machinery/suit_storage_unit.dm:185,517,566,664,693`; `modules/tgui_input/alert.dm:30`; `modules/atmospherics/machinery/portable/canister.dm:63,79,83,115,419`; `modules/atmospherics/machinery/datum_pipeline.dm:307,319,325`
  - live-partial rows (1): `/datum/wires/radio interactable`
  - not-translated.md rows (7): section 10: `code/modules/atmospherics/machinery/portable/canister.dm:440` (canister crowbar_act: shielding cell removal still NotTranslated; power cells ported); section 14: `code/game/objects/items/grenades/plastic.dm:63` (C4 attackby wires.interact still NotTranslated; the wires window is live (_wires.cs ui_interact)); section 27: `code/datums/wires/apc.dm:18`, `:25`, `:89` (APC wires interactable and get_status translated; can_reveal_wires still not declared); section 41: `code/modules/clothing/glasses/engine_goggles.dm:104` (show_shuttle still NotTranslated; shuttles ported (section 80)); section 73: `devices/radio/radio.dm:143`, `:200`, `intercom.dm:125-135`, `:170`, `wires/radi (radio wires interactable still a stub (wires window live); saboteur handgun absent from the index); section 73: `machine_interactions.dm:316`, `:335` (frequency colour still NotTranslated; tgui_color_picker translated now); section 85: `incident_display.dm:102` (incident display tram collision count not registered (incident_display.cs:79); SStransport and trams live now)

### LO8. Medicine and chemistry

- **The player sees**: romerol turning the dead into zombies (the reagent and the Romerol surgery's tumour; the zombie species
  is live, SP3) and the uplink's Romerol kit; the mutation toxins of the species live since D349; the inert reagents' own
  effects and the bugkiller; the health analyzer's husk lines and time of death, the sequence scanner's mutations; eye damage
  into nearsightedness and blindness, the eye blur and washing the eyes; the brain item's use and the brain mob's emotes; the
  choke on a cigarette, the bronchodilation alerts, a disabled hand dropping what it holds, fire spreading on touch and oil
  blood that a flame lights; the CMO's hypospray and the chemical backpack tank; the moods and the lost crew's rolls left.
- **tg to read**: `modules/reagents/chemistry/reagents/other_reagents.dm` (romerol, mutation toxins), `toxin_reagents.dm`,
  `organs/zombie_infection`, `health_analyzer.dm`, `_eyes.dm`, `brain_item.dm`, `status_effects/debuffs/choke.dm`, `_lungs.dm`.
- **Tests**: gameplay: romerol in a body that dies rises as a zombie; the analyzer's time of death; eye damage blurs the view.
- **PORT-CHECKLIST**: section 5.2's reagents row (romerol), the medical rows.
- **Sites and rows**:
  - Deferred sites (12): `game/objects/items/cigarettes.dm:320`; `game/objects/items/devices/scanners/health_analyzer.dm:181,472`; `game/objects/items/devices/scanners/sequence_scanner.dm:96`; `modules/surgery/organs/internal/lungs/_lungs.dm:1142,1144`; `modules/surgery/operations/operation_zombie.dm:71`; `modules/surgery/bodyparts/default_parts.dm:202`; `modules/mob/living/living.dm:187`; `modules/mob/living/blood_types.dm:311`; `modules/reagents/chemistry/recipes/others.dm:1158`; `modules/reagents/chemistry/reagents/other_reagents.dm:3611`
  - not-translated.md rows (16): section 5: `code/modules/reagents/chemistry/reagents/other_reagents.dm:180`, `:184` (water expose_obj: hairless hide -> wethide (wethide live); carp part done); section 54: `effects_chemspray.dm` (`blob_act`), the `suicide_act` of the medipen, the clean (live-partial stubs: suicide_acts (suicide is live), freezer crate air, DNA syringe gun; blob_act waits for 4: ); section 55: `code/modules/mob/living/brain/brain_item.dm:204-300` (brain item attackby, feel_for_damage, attack still not declared (examine done); surgery ported); section 77: vision (eye damage into nearsightedness and blindness, the eye blur, washing the (eye damage into nearsightedness/blindness, eye blur, washing eyes (FOV is C)); section 114: `code/game/objects/items/tanks/watertank.dm:370` (/obj/item/reagent_containers/chemtank still inert; chemistry and the watertank ported); section 119: `germ_sensitive` (germs), `bugkiller_reagent`, `equipment_bodypart_texture` (the (bugkiller_reagent element and the beekeeper suit's bodypart texture still inert; germ_sensitive live); section 136: uplink_kits.dm:578 (the zombie species is live (SP3); romerol inert, so the Romerol kit waits); section 120: the reagents' own procs (chemistry/reagents/*.dm: the few inert ones left are ro (chemistry ported; the inert reagents' own effects are leftovers (rows of section 226)); section 223: reagents/other_reagents.dm:695-760 (species live now; mutation toxins whose species was inert (GAP(D338))); section 224: alcohol_reagents.dm:2227 (bugkiller_reagent element inert (toxins ported)); section 226: other_reagents.dm:695-760 (species live now; mutation toxins whose species was inert (GAP(D338))); section 226: other_reagents.dm:2679-2720 (the zombie species is live (SP3); romerol and its zombie infection organ inert); section 227: clothing/neck/pearl.dm, status_effects/debuffs/choke.dm, elements/art.dm:70-86 ( (pearl necklace (cerulean: 4), choking and the proletarian art's moods); section 227: clothing/neck/pearl.dm, clothing/suits/reactive_armour.dm, status_effects/debuff (duplicate of the previous row (the reactive armour's came with gaps OR2)); section 227: carbon/life.dm:322-391 (/mob/living/carbon check_breath is a skeleton (the human's is full)); section 229: lost_crew/character/_character.dm:13-16, scenarios.dm:56, flavor.dm:13, damages/ (ethereal, moth, pod species live now (DV561 left them out); quirk flavour is 3, heretic blades 4)
  - inert types (3): `/datum/reagent/romerol (reagents/other_reagents.dm; PORT-CHECKLIST 5.2)`; `/obj/item/reagent_containers/hypospray/cmo (hypospray.dm:93; the CMO's locker)`; `/obj/item/reagent_containers/chemtank (tanks/watertank.dm:371)`

### LO9. Suicide

The suicide verb is live (`modules/client/verbs/suicide.cs`); the items' own `suicide_act`s are stubs.
- **The player sees and hears**: each item's suicide message, sound and effect in place of the generic one (the medical
  wrench, the signaler and timer, the airlock painter, the guardian, the brain).
- **tg to read**: each type's `suicide_act` and `manual_suicide`, `client/verbs/suicide.dm`.
- **Tests**: a sweep core test that every live `suicide_act` returns a damage type; gameplay: a suicide with a held wrench.
- **PORT-CHECKLIST**: section 1's MetaStation row (the medical wrench's suicide).
- **Sites and rows**:
  - Deferred sites (1): `modules/mob/living/living.dm:903`
  - live-partial rows (36): `/obj/item/storage/toolbox suicide_act`; `/obj/item/storage/box suicide_act`; `/obj/item/weldingtool suicide_act`; `/obj/item/wrench suicide_act`; `/obj/item/screwdriver suicide_act`; `/obj/item/crowbar suicide_act`; `/obj/item/wirecutters suicide_act`; `/obj/item/tank suicide_act`; `/obj/item/clothing/head/helmet/space suicide_act`; `/obj/item/extinguisher suicide_act`; `/obj/item/tank/jetpack suicide_act`; `/obj/item/pipe suicide_act`; `/obj/item/assembly/igniter suicide_act`; `/obj/item/grenade suicide_act`; `/obj/item/grenade/c4 suicide_act`; `/obj/item/storage/belt suicide_act`; `/obj/item/reagent_containers/hypospray/medipen suicide_act`; `/obj/item/reagent_containers/spray/cleaner suicide_act`; `/obj/item/reagent_containers/spray/pepper suicide_act`; `/obj/item/storage/medkit/regular suicide_act`; `/obj/item/storage/medkit/fire suicide_act`; `/obj/item/storage/medkit/toxin suicide_act`; `/obj/item/storage/medkit/o2 suicide_act`; `/obj/item/storage/medkit/brute suicide_act`; `/obj/item/storage/pill_bottle suicide_act`; `/obj/item/assembly/signaler suicide_act`; `/obj/item/assembly/signaler manual_suicide`; `/obj/item/airlock_painter suicide_act`; `/mob/living/basic/guardian can_suicide`; `/obj/item/reagent_containers/condiment suicide_act`; `/obj/item/reagent_containers/condiment/saltshaker suicide_act`; `/obj/item/newspaper suicide_act`; `/obj/item/assembly/timer suicide_act`; `/obj/item/assembly/timer manual_suicide`; `/obj/item/assembly/signaler/anomaly manual_suicide`; `/obj/item/wrench/medical suicide_act`
  - not-translated.md rows (8): section 22: `code/modules/mob/living/brain/brain.dm:43-50`, `:55`, `:94`, `:104` (brain suicide procs not declared (suicide is live); blob_act waits for 4: blob); section 73: `modules/assembly/signaler.dm:32`, `:40`, `:189`, `:177` (signaler suicide_act still a stub (suicide live); mail translated; chat icon owner later); section 84: suicides (the suicide verb, `suicide_act`) (item suicide_acts (44 stubs); the suicide verb is live); section 93: `code/game/objects/items/tools/engineering/painter/airlock_painter.dm:73`, `:120 (airlock painter suicide_act still a stub; its examine and the blueprints objective translated); section 139: guardian.dm:377 (the suicide verb is ported (/mob/living can_suicide full); the guardian's is a live-partial stub); section 228: spacesuits/_spacesuits.dm:393 (the suicide verb is ported (/mob/living can_suicide full); the space helmet's suicide); section 254: research/anomaly/anomaly_core.dm:27 (the suicide verb is ported; the anomaly core's manual_suicide stub); section 255: tools/engineering/wrench.dm:70 (the suicide verb is ported; the medical wrench's suicide_act stub)

### LO10. Cuffable items

- **The player sees**: handcuffing a briefcase, a toolbox, a medkit, a cane or a drink to a wrist (`cuffable_item`,
  `cuffed_item`, `chained_together`), its alert and its examine; the cutlass.
- **tg to read**: `datums/elements/cuffable_item.dm`, `datums/status_effects/cuffed_item.dm`, `game/objects/items/handcuffs.dm`.
- **Tests**: gameplay: cuffing a briefcase to a wrist keeps it in hand through a disarm and stun, and uncuffing.
- **Sites and rows**:
  - Deferred sites (22): `game/objects/structures/beds_chairs/chair.dm:419`; `game/objects/items/plushes.dm:51`; `game/objects/items/tools/medical/cane.dm:49,72`; `game/objects/items/weaponry/melee/sabre.dm:28,136`; `game/objects/items/weaponry/shields.dm:47`; `game/objects/items/storage/medkit.dm:32`; `game/objects/items/storage/lockbox.dm:25`; `game/objects/items/storage/briefcase.dm:26`; `game/objects/items/storage/basket.dm:12`; `game/objects/items/storage/toolboxes/_toolbox.dm:49`; `game/objects/items/devices/transfer_valve.dm:27`; `game/objects/items/devices/flashlight.dm:53`; `modules/mining/equipment/mining_tools.dm:79`; `modules/jobs/job_types/chaplain/chaplain_nullrod.dm:224`; `modules/reagents/reagent_containers/cups/_cup.dm:618`; `modules/reagents/reagent_containers/jerrycan.dm:74`; `modules/reagents/reagent_containers/cups/drinks.dm:182,81,97`; `modules/reagents/reagent_containers/cups/mauna_mug.dm:17`
  - not-translated.md rows (4): section 46: `code/datums/elements/cuffable_item.dm`, `code/datums/status_effects/cuffed_item (cuffable_item, cuffed_item, chained_together still inert; handcuffs and their hosts ported); section 67: `code/datums/status_effects/cuffed_item.dm:254`, `code/datums/elements/strip_acc (cuffed_item status effect and strip_accessible_storage still inert); section 115: `cuffable_item.dm` on the drill and the lockbox (cuffable_item on the drill and lockbox (element and status effect inert)); section 206: weaponry/melee/claymore.dm:55-79, :107-260 (cutlass inert (cuffable_item); the highlander claymore is 2: admin events)

### LO11. The chaplain

- **The player sees**: the null rod's forms whole: the right click's pointy attack, the talking blade's spirit, butchering, the
  walking-aid canes with their waddle, the knee-jerk hammers, the chainsaw arm, the carp plushie and the vorpal scythe; the
  psyker's psychic wall.
- **tg to read**: `modules/jobs/job_types/chaplain/chaplain_nullrod.dm`, `chaplain_vorpal_scythe.dm`,
  `datums/components/spirit_holding.dm`, `datums/elements/chemical_transfer.dm`, `religion/burdened/psyker.dm`.
- **Tests**: gameplay: each form picked from the null rod's radial with its attack.
- **PORT-CHECKLIST**: section 5.4's chapel row.
- **Sites and rows**:
  - Deferred sites (18): `modules/jobs/job_types/chaplain/chaplain_nullrod.dm:106,205,278,283,345,403,429,443,454,500,578,638,676,716,738,782,844`; `datums/components/walking_aid.dm:91`
  - not-translated.md rows (4): section 106: `code/modules/jobs/job_types/chaplain/chaplain_nullrod.dm:5` (carp-sie plush and holy skateboard rods still inert (divine bow, katana live)); section 121: chaplain/chaplain_vorpal_scythe.dm:9 (the chaplain is ported (gaps CH1); the vorpal scythe and its arm shard are inert); section 227: jobs/job_types/chaplain/chaplain_vorpal_scythe.dm (chapel ported (CH1); the vorpal scythe and its moods inert); section 245: religion/burdened/psyker.dm:390 (chapel ported (CH1); the psyker's psychic wall (forcewall) inert)
  - inert types (1): `/obj/item/toy/plush/carpplushie/nullrod (the null rod's carp form)`

### LO12. NtOS and photos

- **The player sees**: photos and paintings as NtOS image files (the camera app, NanoPaint, the virtual pet's photo), printing
  from the file manager, disks' file operations and the photo scan-in, the flashlight colour, the restock tracker, betting and
  the maintenance camera apps; the detective board's and the records' photos (DV685's pictures); reading a paper through a
  camera; the command report's printout at the consoles and its logo.
- **tg to read**: `modules/modular_computers/file_system/` (`image_file.dm`, `programs/`), `computer.dm`, `file_browser.dm`,
  `__HELPERS/priority_announce.dm:119`.
- **Tests**: gameplay: a photo saved to a PDA and printed; the restock tracker's window.
- **PORT-CHECKLIST**: section 13's NtOS windows it draws.
- **Sites and rows**:
  - Deferred sites (3): `game/objects/structures/detectiveboard.dm:107`; `modules/modular_computers/file_system/programs/virtual_pet.dm:197`; `modules/modular_computers/file_system/programs/portrait_printer.dm:83`
  - live-partial rows (2): `/datum/computer_file/program/filemanager try_print`; `/datum/sprite_editor_workspace to_icon`
  - not-translated.md rows (13): section 20: `code/modules/mob/living/carbon/carbon.dm:141` (carbon Topic show_paper_note still NotTranslated; paper and AI cameras live); section 73: `__HELPERS/priority_announce.dm:119` (command report printout at the comms consoles left out (priority_announce.cs:13); consoles live); section 74: the other `file_system/programs/*.dm` (66 NtOS programs live; betting, nanopaint, restock tracker, maintenance camera still inert); section 74: `computer.dm:935`, `:949`, `:1087`, `computer_files.dm:88`, `:108`, `:128`, `pro (photo scan-in and computer disk file ops still NotTranslated; disks live); section 74: `computer_ui.dm:172` (NtOS flashlight colour still NotTranslated; tgui_color_picker translated now); section 74: `file_browser.dm` `try_print` (NtOS try_print still NotTranslated; the printer and paper live (gaps S3)); section 80: the round-start command report's logo picture (the report itself with SSdynamic' (round-start command report's logo picture); section 103: `modules/modular_computers/file_system/programs/restock_tracker.dm` (NtosRestock program still inert); section 136: file_browser.dm:178 (photography ported (DV685, PNG pictures); PRG_usbprint/PRG_print NotTranslated, /datum/computer_file/image ine); section 164: maintenance/camera.dm, nanopaint.dm, file_system/image_file.dm (photography ported (DV685); camera app and NanoPaint image files (computer_file/image, camera, nanopaint inert); section 170: restock_tracker.dm (cargo and vending ported; restock tracker app (ui_data not declared)); section 198: computer/records/records.dm:137-160 (photos are PNG pictures (DV685); the records window, photos and poster mugshot still draw a mob appearance); section 233: wiremod/components/action/camera.dm:62-120 (circuit_component/mod_program/camera (photography ported (DV685); the camera app's circuit component waits for NtOS image files)

### LO13. Service

- **The player sees**: the holodeck's fish and props, the holidays' reads (the morgue, the signs, the bat, the posters, the
  Moth Week teleporter), the crayons' face spray, robotic limb restyling, outlines and crafting tool, the arcade's prizes,
  the foam dart insert, the botany leftovers (plant mutation products, the glowshroom acid, the gene's
  reagent name), the custom vendor with its owner's stock and prices, the tattoo kit.
- **tg to read**: `modules/holodeck/`, `modules/holiday/`, `game/objects/items/crayons.dm`,
  `modules/vending/custom.dm`, `datums/memory/tattoo_kit.dm`, `modules/hydroponics/`.
- **Tests**: gameplay: a custom vendor stocked and bought from; a tattoo; a crayon's face spray.
- **PORT-CHECKLIST**: section 5.4's recreation and service rows.
- **Sites and rows**:
  - Deferred sites (7): `game/objects/items/crayons.dm:867,925,1022`; `game/objects/effects/decals/crayon.dm:60`; `modules/fishing/fish/types/holographic.dm:28,45`; `modules/reagents/reagent_containers/syringes.dm:29`
  - not-translated.md rows (12): section 11: `code/datums/components/crafting/tools.dm:108` (crayons live; the crude shuttle blueprints' check_tools still NotTranslated); section 101: `code/datums/memory/tattoo_kit.dm` (tattoo kit and tattoo component still inert; memories ported); section 103: `code/modules/vending/custom.dm`, `runic_vendor.dm`, `subtype.dm`, `mapfluff/rui (custom vendor (players' stock and prices) still inert; economy ported. Runic vendor waits for 4: wizard); section 106: `code/modules/hydroponics/plant_genes.dm:79` (plant_genes still reads the reagent name from its type; GLOB.chemical_reagents_list is built now); section 119: `effects/glowshroom.dm:263` (glowshroom acid_act still a live-partial stub; /atom acid_act translated); section 119: the products of the genes and mutations that are other packages' types (plant mutation products of other packages (walking tree, spiderlings, worms...): per-item sweep); section 117: `pen.dm:43`, `:88-104`, `:300-331`, `:379-433`, `:505-528` (dart_insert component still inert; pen dart procs translated); section 137: _globalvars/arcade.dm:2 (arcade prizes: 50 of 70 inert toys; toys ported (gaps TY1)); section 183: morgue.dm:434, signs_interactive.dm:24, baseball_bat.dm:36, posters/official.dm: (holidays on (D332, gaps R3); the other files' check_holidays / GLOB.holidays reads (morgue, sign, bat, poster,); section 199: machinery/teleporter.dm:87-88 (/datum/species/moth is live and holidays are on: the Moth Week jump can make a moth); section 244: rites.dm:226 (chapel ported (CH1); the greed sect's custom vendor (/obj/machinery/vending/custom/greed) inert); section 247: the holodeck's programs (holodeck ported; chaplain suit (chaplainsuit inert); the shuttle bar table and mass driver are live now)

### LO14. Station life and cargo

- **The player sees**: the radioactive nebula trait (its subsystem, immunity and shielder), Ian's extra lives, the cybernetic
  revolution's organ, the traits' gear; SSwardrobe's stock and recycling (the belts' and the dummies'); the flatpacker and the
  mail sorter; the cargo packs' own fills; the RCD's ore silo link; the flat satchels under the floor; the toolbox's
  `GLOB.tool_items`.
- **tg to read**: `datums/station_traits/`, `controllers/subsystem/radioactive_nebula.dm`, `wardrobe.dm`,
  `game/machinery/flatpacker.dm`, `modules/vending/mail.dm`, `modules/cargo/packs/`.
- **Tests**: gameplay: a flatpack made and unpacked; the RCD reads the silo. Core: the nebula trait's irradiation.
- **PORT-CHECKLIST**: section 2's station traits, 5.3's flatpacker, 5.5's cargo.
- **Sites and rows**:
  - Deferred sites (13): `game/objects/items/rcd/RHD.dm:55,126`; `modules/mob/living/carbon/human/dummy.dm:35,42,69,141`; `controllers/subsystem/minor_mapping.dm:63`; `datums/station_traits/positive_traits.dm:316`; `datums/station_traits/negative_traits.dm:626,635,650,681`; `datums/station_traits/neutral_traits.dm:77`
  - not-translated.md rows (6): section 32: `code/game/objects/items/storage/belt.dm:56-77`, `:79-98`, `:120-138`, `:140-158 (SSwardrobe still an inert stub (wardrobe.cs:34): no stock, queue, recycling); section 32: `code/__DEFINES/inventory.dm:350` (GLOB.tool_items still the toolbox's local copy (_toolbox.cs:182 tool_items__gap)); section 84: station life: holidays, station traits, the round-start command report (the RETA (station life leftovers (7 sites): holidays and traits live; the command report bits left); section 168: livestock.dm, imports.dm:92, :138, :380, costumes_toys.dm:294, organic.dm:209 (cargo ported; the packs' own fills (critters, dumpster corpse, imports, gift crate, pizza anomalies)); section 184: (the traits' gear) (station traits ported; their gear arrives as props: recount which items are live now); section 218: game/machinery/flatpacker.dm, modules/vending/mail.dm (fabricators and cargo ported; the flatpacker (inert) and the mail sorter (/obj/machinery/mailsorter))
  - inert types (1): `/obj/machinery/flatpacker (Meta 2; win: Flatpacker; PORT-CHECKLIST 5.3)`

### LO15. The creatures and their AI

- **The player sees**: the vibebot playing the piano, the bots' pAI slot, the carp with the disk, a player lightgeist's ghost,
  the butter bear and the bread dog's players, a mothroach fleeing the wardrobe, a creature's spent casing fading, the paw
  attacks on floors and airlocks, the consumable mobs, the cake cat, the minebot's sentience, the player rats' posters and the
  spiders' player elements, a player mob's full auto; the AI's instrument, targeted-ability and hydroponics behaviours.
- **tg to read**: `datums/ai/generic_behaviors/`, `basic_mobs/targeting_strategies/`, `mob/living/basic/` files of the sites.
- **Tests**: gameplay: the vibebot plays; a monkey's paw on an airlock.
- **Sites and rows**:
  - Deferred sites (5): `modules/vending/wardrobes.dm:37`; `modules/mob/living/basic/space_fauna/carp/carp.dm:250`; `modules/mob/living/basic/space_fauna/lightgeist.dm:69`; `modules/mob/living/basic/pets/dog/dog_subtypes.dm:102`; `datums/components/ranged_attacks.dm:96`
  - live-partial rows (4): `/turf/open/floor attack_paw`; `/obj/machinery/door/airlock attack_animal`; `/obj/machinery/door/airlock attack_paw`; `/mob/living/basic/bear/butter on_craft_completion`
  - not-translated.md rows (12): section 104: `code/datums/ai/generic_behaviors/hunt_target.dm:76`, `pet_commands/pet_use_targ (targeted-ability AI leaves still inert (/datum/action/cooldown is live)); section 104: `generic_behaviors/keep_playing_instrument.dm`, `play_instrument.dm`, `setup_ins (instrument AI behaviours and two ventcrawl behaviours still inert; instruments live (SI6c), paper and eye heal); section 104: `basic_mobs/targeting_strategies/` `beamable_hydro`, `befriendable_cultist`, `em (beamable/sniffable/treatable hydro and finished_stove strategies inert; hydroponics live (befriendable_cultist); section 108: `code/modules/mob/living/basic/pets/cat/keeki.dm`, `datums/ai/basic_mobs/targeti (the cake cat (keeki) and the finished_stove strategy still inert; ovens live); section 108: `code/datums/elements/nerfed_pulling.dm`, `cliff_walker.dm`, `basic_allergenic_a (nerfed_pulling inert, cliff_walker absent; allergenic attack and web ability live); section 110: `components/ranged_mob_full_auto.dm` (ranged_mob_full_auto live, but COMSIG_CLIENT_MOUSEDOWN still NotTranslated (client sends left MouseDown)); section 110: `components/ghost_direct_control.dm`, `poster_tearer.dm` (poster_tearer still inert; ghost_direct_control live); section 110: `elements/swabbable.dm`, `food_storage`, `elements/consumable_mob.dm`, `mood_eve (consumable_mob inert, swabbable absent; food_storage live); section 110: `food_storage`, `elements/consumable_mob.dm`, `raptor_food.dm`, `mood_events` (consumable_mob inert (butter bear); food_storage and raptor food live); section 110: `generic_behaviors/keep_playing_instrument.dm`, `play_instrument.dm`, `setup_ins (instrument AI behaviours still inert; instruments and playable_synthesizer live); section 111: `generic_behaviors/keep_playing_instrument.dm`, `play_instrument.dm`, `setup_ins (instrument AI behaviours still inert; instruments live); section 242: minebots/minebot_upgrades.dm:40 (minebots and Lavaland gear ported (LV1); the minebot's sentience potion upgrade)

### LO16. Bodies and species

- **The player sees**: the instability meltdowns' corgi, crab, slime and organ-vomit transformations, the plasma fist's
  apotheosis, the pod person from the replica pod, the monkey mutation, radiation's random mutation; telekinesis on walls,
  filing cabinets and the loot panel; butchering a person's limb, the neck slice, the bloodletter; the moth's wings emote, the
  ink spit's cooldown, the hulk's punch on a turret cover, the human's `check_block`; the golem's food and shell, the species
  organs and the oozes.
- **tg to read**: `modules/mob/transform_procs.dm`, `datums/instability_meltdown.dm`, `datums/components/butchering.dm`,
  `datums/mutations/telekinesis.dm`, `golem_food/`.
- **Tests**: gameplay: a corgize meltdown; telekinesis pulls a paper from a cabinet.
- **Sites and rows**:
  - Deferred sites (11): `modules/hydroponics/grown/replicapod.dm:179`; `modules/mob/living/carbon/human/_species.dm:718`; `modules/mob/living/carbon/human/species_types/monkeys.dm:46,50`; `datums/instability_meltdown.dm:34,55,87,101`; `datums/martial/plasma_fist.dm:109`; `datums/components/butchering.dm:128,305`
  - live-partial rows (10): `/turf/closed/wall attack_tk`; `/obj/item/gun animate_atom_living`; `/obj/item/knife/bloodletter afterattack`; `/datum/component/butchering create_replacement_limb`; `/obj/structure/filingcabinet attack_tk`; `/obj/structure/filingcabinet attack_self_tk`; `/obj/structure/filingcabinet/security attack_tk`; `/obj/structure/filingcabinet/medical attack_tk`; `/datum/golem_food_buff/gibtonite apply_effects`; `/datum/golem_food_buff/bluespace apply_effects`
  - not-translated.md rows (13): section 71: `code/modules/mob/living/carbon/human/emote.dm:207`, `:284`, `:300`, `:317` (wing emote still inert (moth live); glow live); section 71: the emotes of the silicons, the slimes, the brain and the animals (the imaginary (brain mob emotes inert (silicon and slime emotes live)); section 75: `living/emote.dm:296` (ink spit cooldown still NotTranslated; ink_spit action and mutations live); section 98: `code/modules/lootpanel/_lootpanel.dm:85` (lootpanel telekinesis branch still a GAP (_lootpanel.cs:115); mutations live); section 143: code/modules/surgery/organs/external/wings/moth_wings.dm:34 (/datum/species/moth is live (SP2) and falls are ported (D325): burnt moth wings soften no fall); section 137: live-partial rows of section "Syndicate G4d" (turret cover hulk punch stub; genetics (hulk) ported); section 209: mob/living/carbon/human/human_defense.dm:79 (/mob/living/carbon/human check_block not declared; the balloon vest, durability suits hit_reaction wait for it); section 214: stacks/golem_food/ (golem_food_buff.dm, golem_hand_actions.dm, golem_status_effe (golem species live; golem food mostly full: gibtonite hand, bluespace finger, two buffs left; stack.cs Deferre); section 229: brain_item.dm:528, :581, species_types/ (cerulean, dullahan, mushpeople, vampire (species live now (cerulean, mushpeople...); recount the species' organs; antagonists' organs are 4, Lavaland's); section 237: simple_animal/hostile/ooze.dm (cytology ported (XB1); the gelatinous and grape oozes inert); section 242: cell_lines/common.dm gelatinous and grape oozes (cytology ported; the oozes inert); section 243: charged.dm:271 (golems live (SP3); the golem servant ghost role spawner inert); section 240: ghost_roles/golem_roles.dm, species_types/golems.dm, podpeople.dm (golem and pod species live (SP3); the free golems' shells and the lifebringer's spawners)

### LO17. Exosuits, bots and the AI

- **The player sees**: an AI taking an exosuit (and the malf AI's domination), an MMI pilot, recovering an AI from a wreck,
  building a chassis from its parts (the construction paths), the mech syringe gun, the mech taser; riding the ED-209 and the
  MULE (with LO18's riding).
- **tg to read**: `modules/vehicles/mecha/mecha_ai_interaction.dm`, `mecha_mob_interaction.dm`, `mecha_construction_paths.dm`,
  `mecha_wreckage.dm`.
- **Tests**: gameplay: an AI carded into a Ripley drives it; a chassis built step by step.
- **PORT-CHECKLIST**: section 5.3's robotics row (the mechs' parts and equipment).
- **Sites and rows**:
  - Deferred sites (7): `modules/projectiles/projectile/energy/stun.dm:155`; `modules/mob/living/basic/bots/_bots.dm:698,738`; `modules/mob/living/basic/bots/ed209/ed209.dm:58`; `modules/mob/living/basic/bots/mulebot/mulebot.dm:74`; `modules/mob/living/basic/bots/vibebot/vibebot_ai.dm:25`; `modules/mob/living/silicon/ai/ai.dm:476`
  - live-partial rows (7): `/obj/vehicle/sealed/mecha attack_ai`; `/obj/vehicle/sealed/mecha transfer_ai`; `/obj/vehicle/sealed/mecha ai_enter_mech`; `/obj/vehicle/sealed/mecha mmi_move_inside`; `/obj/vehicle/sealed/mecha mmi_moved_inside`; `/obj/vehicle/sealed/mecha/odysseus mmi_moved_inside`; `/obj/structure/mecha_wreckage transfer_ai`
  - not-translated.md rows (6): section 54: `code/modules/projectiles/ammunition/special/syringe.dm:35` (mech syringe gun ready_proj still NotTranslated; mechs ported); section 140: mecha_ai_interaction.dm (attack_ai, transfer_ai, ai_enter_mech), mecha_wreckage. (mechs and the AI are live; attack_ai, transfer_ai, ai_enter_mech are live-partial stubs); section 140: mecha_mob_interaction.dm:63-110 (mmi_move_inside, mmi_moved_inside), odysseus.dm (/obj/item/brain_processor live; mmi_move_inside, mmi_moved_inside stubs); section 140: mecha_construction_paths.dm (mechs ported; chassis construction from parts (mecha_construction_paths.dm) left); section 162: malf_ai_modules.dm:924 (mechs and malf AI live; mech domination (can_dominate_mechs, ai_enter_mech stubs)); section 195: random_scanning.dm:33 (mech construction paths (TRAIT_MECHA_CREATED_NORMALLY) not ported, mechs live)

### LO18. Vehicles and riding

- **The player sees**: wheelchairs (manual, motorized, gold; the cerulean's, the paraplegic meltdown's, the TTV and the bell on
  them), skateboards, the hoverboard and the wheelys with their kickflips and falls, the scooter, the bicycle, the speedbike, the
  golf cart; the bots' riding offsets.
- **tg to read**: `modules/vehicles/` (`wheelchair.dm`, `scooter.dm`, `bicycle.dm`, `speedbike.dm`, `cars/golfcart/`),
  `datums/components/riding/riding_vehicle.dm`, `riding_mob.dm`.
- **Tests**: gameplay: a wheelchair driven by hand; a skateboard's kickflip; the holodeck skate park's board.
- **Models**: wheelchairs, skateboards, bicycle and golf cart in `docs/ai/required-models.md` if missing.
- **PORT-CHECKLIST**: section 5.4's recreation row (the skateboards).
- **Sites and rows**:
  - Deferred sites (6): `game/objects/items/devices/transfer_valve.dm:96`; `modules/mob/living/carbon/human/species_types/cerulean.dm:131`; `modules/paperwork/desk_bell.dm:196`; `datums/instability_meltdown.dm:27`; `modules/mob/living/basic/bots/ed209/ed209.dm:58`, `modules/mob/living/basic/bots/mulebot/mulebot.dm:74` (moved from LO17: they wait for the `ed_bot` and `mulebot` riding components)
  - not-translated.md rows (8): section 61: `code/modules/vehicles/wheelchair.dm`, `code/datums/components/riding/` (wheelchair still inert; riding component and the ridden vehicles live); section 109: `datums/components/riding/riding.dm`, `riding_mob.dm`, `datums/elements/ridable. (riding component live; mulebot and ED-209 riding components still inert); section 110: `components/riding/riding_mob.dm` `human`, `mulebot`, `ed_bot`, `vatbeast`, `glu (human, mulebot, ED-209, leaper riding components inert (human ones are D263); vatbeast live); section 110: `components/riding/riding_mob.dm` `human`, `mulebot`, `ed_bot`, `guardian`, `gol (duplicate of the row above (mulebot, ED-209, leaper riding inert; human carry D263)); section 193: riding/riding_vehicle.dm:110-541 (but :355-377, the secway's, gaps SE1, and :143 (riding ported; vehicles partly live (ATV live; skateboards, wheelchairs inert): the other vehicles' riding); section 209: shoes/wheelys.dm (riding ported; wheelys/rollerskates skateboard inert); section 240: computer/arcade/battle.dm, orion.dm, slotmachine.dm:736, cards/deck/cas.dm, item (arcade, syndicate slot machine and dodgeball live now; left: the hoverboard (inert) and CAS (C, D343)); section 247: holodeck/items.dm:167-173 (riding ported; the holographic skateboard (scooters and skateboards inert))
  - inert types (3): `/obj/vehicle/ridden/wheelchair (+ motorized, improved, gold)`; `/obj/vehicle/ridden/scooter and the skateboards (10 types; the holodeck's skate park)`; `/obj/vehicle/ridden/bicycle, speedbike (2), golfcart (3)`

### LO19. Combat and items

- **The player sees**: a projectile setting off a held grenade, the shot spread, the tracer's bounce, the flamethrower's tank
  stopping a bullet, the rifles' bayonets, the parries of the slap and the kinetic accelerator, the rigged welder, CQC's hand
  hit, the table slam signals, the jammed laser pointer's blink, the machine remote's range, an item hitting a mess, the
  flasher's button, the trapdoor, the puzzle plates, the cursed duffel bag, the storage kinds, the crate mimic's loot.
- **tg to read**: the sites' files; `datums/components/trapdoor.dm`, `curse_of_hunger.dm`, `datums/helper_datums/teleport.dm`.
- **Tests**: gameplay: a shot held grenade detonates; a bayonet fixed to a rifle.
- **Sites and rows**:
  - Deferred sites (10): `game/objects/items/hand_items.dm:582`; `game/objects/items/tools/engineering/weldingtool.dm:201`; `game/objects/items/weaponry/ranged/flamethrower.dm:243`; `game/objects/items/devices/laserpointer.dm:112,143`; `modules/tgui/states.dm:107`; `modules/projectiles/guns/energy/kinetic_accelerator.dm:217`; `modules/projectiles/guns/ballistic/automatic.dm:90,52`; `datums/martial/cqc.dm:43`
  - live-partial rows (3): `/obj/effect/decal/cleanable attackby`; `/obj/item/assembly/control/flasher activate`; `/obj/item/grenade hit_reaction`
  - not-translated.md rows (10): section 34: `code/game/objects/items/grenades/_grenade.dm:286`, `code/game/objects/items/wea (grenade hit_reaction still a live-partial stub (flamethrower's translated)); section 45: `code/modules/projectiles/projectile.dm:1192` (`generate_tracer`) (hitscan tracer segments before a ricochet drawn with the restarted line (ShotGeometry.CopyLine)); section 47: `code/modules/projectiles/ammunition/_firing.dm:99` (spread still NotTranslated; gaussian() is translated now); section 147: datums/martial/_martial.dm:308-311 (table slams ported (gaps L1) but nothing sends COMSIG_LIVING_TABLE_(LIMB_)SLAMMING; only _martial.cs registers); section 205: datums/components/trapdoor.dm:330-380 (assemblies ported (gaps AS1); trapdoor component and trapdoor assembly inert); section 207: abandoned_crates_loot.dm:126-136 (crate mimic live (BR2); the mimic loot's crate still deletes itself); section 208: storage/dufflebags.dm:109-121 (cursed duffel bag and the curse of hunger component inert); section 208: datums/storage/subtypes/others/ (carpskin_bag.dm, fish_case.dm, misc.dm's Easter (storage kinds outside items/storage (carpskin bag and Easter basket live now; recount)); section 208: species_types/snail.dm, events/holiday/easter.dm, heretic/items/unfathomable_cur (storage types outside items/storage (snail shell, Easter basket, tape box...); the heretic curio and hunters' ); section 217: pressureplates.dm:107- (/obj/item/pressure_plate/puzzle) (puzzle pieces (gaps OD1) ported since? recheck the puzzle plate's doors and hologrid)

### LO20. The world and effects

- **The player sees**: the alternate appearances' overlays and ghost versions, the anomalies' leftovers (the disco floor, the
  pyroclastic slime's player, the food themes), the mother hallucination and the fake shuttle alert, the farsight view, the
  overlay lights' signals, the radar tower's GPS, the console's GPS imprint, the evac's cancel broadcast and the cargo shuttle's
  trade blockades, the cryo cell's explosion and z-change, the detective scanner's note of a transforming item, the area
  contents view, the virtual speaker's display signals, the greenscreen, the ordnance experiments, bitrunning's domain props and
  terrain, the cytology swabs, the area godmode.
- **Tests**: gameplay per item where a player reaches it (the farsight view, the trade blockade); core otherwise.
- **PORT-CHECKLIST**: section 5.5's bitrunning row.
- **Sites and rows**:
  - Deferred sites (16): `game/atom/alternate_appearance.dm:117,126,159`; `game/objects/effects/anomalies/anomalies_dimensional_themes.dm:446`; `game/objects/effects/anomalies/anomalies_pyroclastic.dm:43,50`; `game/machinery/mining_weather_monitor.dm:77`; `modules/hallucination/mother.dm:22`; `modules/hallucination/station_message.dm:32`; `modules/client/client_procs.dm:591`; `controllers/subsystem/shuttle.dm:467`; `datums/mutations/farsight.dm:45,50`; `datums/components/overlay_lighting.dm:224,241`; `datums/components/transforming.dm:169`
  - live-partial rows (6): `/obj/machinery/computer imprint_gps`; `/obj/machinery/cryo_cell contents_explosion`; `/obj/machinery/cryo_cell on_changed_z_level`; `/datum/controller/subsystem/shuttle registerTradeBlockade`; `/datum/controller/subsystem/shuttle clearTradeBlockade`; `/datum/controller/subsystem/shuttle checkTradeBlockade`
  - not-translated.md rows (13): section 31: `code/modules/unit_tests/mouse_bite_cable.dm` (mice and their cable chewing live (mouse.cs); tg's unit test not ported); section 38: `code/game/objects/effects/anomalies/anomalies_dimensional_themes.dm:39`, `:232` (meat and pizza materials are live now, but the themes keep the GAP (no material on tiles)); section 44: `code/game/machinery/computer/_computer.dm:121` (computer imprint_gps still a live-partial stub; GPS component ported); section 57: `modules/atmospherics/machinery/components/unary_devices/cryo.dm:148` (cryo cell contents_explosion still a live-partial stub); section 100: `code/modules/mapping/mapping_helpers.dm:693` (area.contents lists turfs only (RULE-GAP, Builtin/area.builtin.cs); the engine's computed view is due); section 141: status_display.dm greenscreen types (greenscreen_location_indicator, greenscreen (greenscreen effects live (greenscreen_location_indicator); the captain-caster camera came with the brig timers); section 141: status_display.dm send_status_display_alert, post_status sources (/atom/movable/virtualspeaker is full now; the display signal's source can be one); section 195: types/ordnance.dm (scientific papers, doppler array and the NT Frontier app are live (OR1); recheck the ordnance experiments' com); section 230: the domains' maps: turfs/open/sand.dm, water.dm:107-120, grass.dm, planet.dm, ic (beach sand and jungle grass live now; recount the domains' terrain); section 230: the domains' maps (props of other systems on the maps; many live now (laptops, ATV, photobooth...): recount); section 230: the domains' maps (duplicate of the previous row); section 230: basic/alien/maid.dm:36-62 (the barmaid is live; the area-based godmode component inert); section 236: polar_bear.dm:46 (cytology ported (XB1) and swabable live; the polar bear's swab)

### LO23. The leftovers of the ported antagonists' systems

The traitor, the nuclear operatives, the malfunctioning AI and the uplink are ported (the syndicate and silicons campaigns);
these are their leftovers, not new antagonists.
- **The player sees**: the steal targets left (the CMO's hypospray, the black box, the functional AI, the supermatter sliver),
  the destroy-the-AI objective, CRAB-17, the harpoon gun and the clandestine pistol, the bioterror darts and the ant dart, the
  syndicate intelliCard, the collar bomb, brainwashing (the implant chair and the brainwash surgery's antag datum), the
  plasmaman operatives' outfits, the emag acts of types live since, the meteor ruleset, the No Escape beacon's black hole, the
  drone's chameleon, the black market uplink's recipe, the muffled spellcast.
- **Tests**: gameplay: a brainwash surgery gives its objective; CRAB-17 drains accounts.
- **Sites and rows**:
  - not-translated.md rows (21): section 70: `code/datums/elements/muffles_speech.dm:52` (muffled spell invocation still NotTranslated; spells live (97 spell types)); section 130: objective.dm:483-498, :571-581, :866-897 (robot army and survive/malf full; only the destroy-the-AI objective is inert, the AI is live (SI4)); section 130: objective_items.dm:554-581 (the AI is live (SI4): functionalai steal target (inert); the supermatter sliver (nuke_core/supermatter_sliver ); section 130: objective_items.dm:181, :361, :399, :450, :461, :514, :613, :683, :740, :983 (most procs full now; left: CMO hypospray (:450, type inert) and the black box (:613, type inert)); section 130: objective_items.dm:361, :399, :450, :461, :489, :514, :613, :683, :740, :983 (duplicate of the previous row: left the CMO hypospray (:450) and the black box (:613)); section 135: syndicatebeacon.dm:194 the No Escape beacon's black hole (shuttle events live; the no_escape black hole subtype is inert (4 procs, blackhole.dm:35-71)); section 132: dynamic_ruleset_roundstart.dm:500-509 (Dynamic (A3) and the meteors (E2b) are ported; the meteor roundstart ruleset is inert); section 134: 54 emag_act procs of inert types (sleepers, pAIs, the tram, research consoles, . (emag ported (G1); 54 emag_act of inert types come with their machines; many machines ported since: recount); section 134: generic_chameleon_clothing.dm:159-170, :250-264, chameleon_drone.dm (drones ported (SI7); camogear hat and mask (chameleon/drone inert)); section 134: (client) (client GAGS compositing flicker during EMP scramble (open client bug)); section 148: outfits.dm:30-35, :49-54, :104-115 (/datum/species/plasmaman is live now; the plasmaman operatives' outfits); section 149: nukeops.dm (syndicate silicons ported (SI8, SI9); /obj/item/aicard/syndie inert, the AI upgrade disk entries hidden); section 167: account.dm:120-139 (traitor uplink ported; CRAB-17 checkout machine (crab17.dm) not declared); section 170: crafting/recipes/radio_containing.dm (the black market uplink), disk/computer/bl (black market disk live; the uplink's crafting recipe (radio_containing.dm) not ported); section 209: neck/collar_bomb.dm (traitors and wires ported; collar bomb and its wires inert); section 215: guns/ballistic/rifle.dm:134-160 (traitor uplink kits ported (uplink_kits.dm gives it); harpoon gun inert); section 215: guns/ballistic/pistol.dm:74-125 (traitor kits ported (uplink_kits.dm); clandestine/fisher pistol inert); section 215: ammunition/ballistic/shotgun.dm:226 (nukies ported (N1-N2); bioterror dart shells inert); section 215: projectile/bullets/junk.dm:48-60 (/datum/reagent/ants live; the improvised ant dart projectile inert); section 216: implants/implant_abductor.dm, crab17.dm, devices/aicard_evil.dm (with /obj/item/ (traitor and syndicate silicons ported: CRAB-17 phone and checkout machine, syndicate intelliCard; the abductor); section 216: implantchair.dm:195 (/obj/machinery/implantchair/brainwash live; brainwash() and /datum/antagonist/brainwashed not ported)

### LO24. The legacy skeleton stubs sweep

- **What**: `not-translated.md` section 77's two catch-all rows: the about 85 skeleton stubs tagged "not in M2 (...)" in
  `living.cs`, `human_helpers.cs`, `living_defense.cs`, `carbon.cs` and the "the rest" row; each is checked, translated where
  its system is live now, or given its own row with its class.
- **Tests**: per stub translated.
- **Sites and rows**:
  - not-translated.md rows (2): section 77: legacy `not in M2 (...)` tags naming M9 among other milestones (scars, heights, (mixed bag of legacy "not in M2" skeleton stubs (85); needs a per-site sweep); section 77: the rest: stripping a worn storage, attack_equip, the cuffable item, hats on hel (mixed rest (strip storage, attack_equip, cuffable items, hats on helmets, bag collection...): per-item sweep)

### LO25. Fantasy affixes (late: no MetaStation player meets one but by a mythril item)

- **The player sees**: a mythril coin's or sheet's fantasy affix (its name, its bonuses), the items' fantasy bonuses (grenades,
  guns, clothing, mops, containers, restraints, storage, ID cards). The RPG loot event is the wizard's (group 4).
- **tg to read**: `datums/components/fantasy/` (`_fantasy.dm`, `affix.dm`, `prefixes.dm`, `suffixes.dm`),
  `datums/materials/basemats.dm:541`, the items' `apply_fantasy_bonuses`.
- **Tests**: core: a mythril coin gets an affix and loses it; a grenade's bonuses applied and removed.
- **Sites and rows**:
  - Deferred sites (2): `datums/materials/basemats.dm:541,547`
  - live-partial rows (30): `/obj/item/storage apply_fantasy_bonuses`; `/obj/item/storage remove_fantasy_bonuses`; `/obj/item/grenade apply_fantasy_bonuses`; `/obj/item/grenade remove_fantasy_bonuses`; `/obj/item/grenade apply_grenade_fantasy_bonuses`; `/obj/item/grenade remove_grenade_fantasy_bonuses`; `/obj/item/grenade/c4 apply_grenade_fantasy_bonuses`; `/obj/item/grenade/c4 remove_grenade_fantasy_bonuses`; `/obj/item/clothing/gloves apply_fantasy_bonuses`; `/obj/item/clothing/gloves remove_fantasy_bonuses`; `/obj/item/clothing/gloves/color/yellow apply_fantasy_bonuses`; `/obj/item/clothing/gloves/color/yellow remove_fantasy_bonuses`; `/obj/item/restraints/handcuffs apply_fantasy_bonuses`; `/obj/item/restraints/handcuffs remove_fantasy_bonuses`; `/obj/item/clothing/suit/armor apply_fantasy_bonuses`; `/obj/item/clothing/suit/armor remove_fantasy_bonuses`; `/obj/item/reagent_containers apply_fantasy_bonuses`; `/obj/item/reagent_containers remove_fantasy_bonuses`; `/obj/item/mop apply_fantasy_bonuses`; `/obj/item/mop remove_fantasy_bonuses`; `/obj/item/grenade/flashbang apply_grenade_fantasy_bonuses`; `/obj/item/grenade/flashbang remove_grenade_fantasy_bonuses`; `/obj/item/grenade/chem_grenade apply_grenade_fantasy_bonuses`; `/obj/item/grenade/chem_grenade remove_grenade_fantasy_bonuses`; `/obj/item/grenade/clusterbuster apply_grenade_fantasy_bonuses`; `/obj/item/grenade/clusterbuster remove_grenade_fantasy_bonuses`; `/obj/item/grenade/hypnotic apply_grenade_fantasy_bonuses`; `/obj/item/grenade/hypnotic remove_grenade_fantasy_bonuses`; `/obj/item/gun/magic apply_fantasy_bonuses`; `/obj/item/gun/magic remove_fantasy_bonuses`
  - not-translated.md rows (7): section 46: `code/game/objects/items/handcuffs.dm` (handcuffs' fantasy bonuses still stubs; /datum/component/fantasy inert (leftover, D356); vv_edit_var waits for); section 54: `code/modules/reagents/reagent_containers.dm` (`apply_fantasy_bonuses`, `remove_ (reagent containers' fantasy bonuses still stubs; /datum/component/fantasy inert); section 84: fantasy affixes (fantasy affixes (16 stubs); /datum/component/fantasy inert); section 109: `game/objects/items/mop.dm:30` (mop fantasy bonuses (fantasy component inert)); section 137: live-partial rows of section "Syndicate G4b" (fantasy affixes of the magic guns; VV part is 2: admin VV; transfer valve screentips); section 167: cards_ids.dm:134, :704, :1034 (the card's fantasy bonuses (VV part: 2: admin VV; update_honorific partial)); section 215: game/objects/items.dm:1851, :1868 (modify_fantasy_variable and reset_fantasy_variable are skeletons; the fantasy component is inert)

### LO26. The fireman carry and the piggyback (D359)

- **The player sees**: tg's fireman carry of a lying body over the shoulders (the grab, the delay, the carrier's slowdown) and
  the piggyback of a standing player, with tg's messages; the carried body moves with the carrier.
- **tg to read**: `modules/mob/living/carbon/human/human.dm:871-931` (`fireman_carry`, `piggyback`, `can_be_firemanned`),
  `datums/components/riding/riding_mob.dm` (`/datum/component/riding/creature/human`), `datums/elements/ridable.dm`.
- **Design choice**: tg draws the carried body with pixel offsets on the carrier. Proposed: the client draws the carried
  body's model at tg's offsets on the carrier, lying across the shoulders or on the back, and the carried player's eye rides
  with the carrier (as a vehicle's rider does).
- **Tests**: gameplay: a carrier picks up a lying body, walks slower, sets it down; a piggyback.
- **PORT-CHECKLIST**: section 1's owner-deferred row (the fireman carry and piggyback).
- **Sites and rows**:
  - Deferred sites (1): `modules/mob/living/carbon/human/human.dm:27`
  - not-translated.md rows (6): section 6: `code/modules/mob/living/carbon/human/human.dm:874` (the fireman carry and the piggyback (allowed by D359; riding and grabs are live)); section 61: `code/modules/mob/living/carbon/human/human.dm:874` (the fireman carry and the piggyback (allowed by D359; riding and grabs are live)); section 67: `code/modules/mob/living/carbon/human/human_stripping.dm:26` (the fireman carry and the piggyback (allowed by D359; riding and grabs are live)); section 75: `carbon/human/human.dm:871-891`, `datums/components/riding/riding_mob.dm` (the fireman carry and the piggyback (allowed by D359; riding and grabs are live)); section 77: leaning (the leanable component), the table slam, the fireman carry, the piggyba (the fireman carry and the piggyback (allowed by D359; riding and grabs are live)); section 221: human.dm:898, :931 (the fireman carry and the piggyback (allowed by D359; riding and grabs are live))

### LO27. The sleeper (D359, revising D216)

- **The player sees**: tg's sleeper (Lavaland's base and the ruins, the syndicate's; MetaStation maps none) with its Sleeper
  window: the chems by the occupant's health, the door, the occupant's stasis; its icon states and sounds.
- **tg to read**: `game/machinery/sleepers.dm`, tgui `Sleeper.tsx`.
- **Tests**: gameplay: a body put in, a chem injected through the window.
- **Models**: the sleeper in `required-models.md` if missing. **PORT-CHECKLIST**: section 12.2's sleepers row.
- **Sites and rows**:
  - not-translated.md rows (3): section 57: `code/game/machinery/sleepers.dm` (the sleeper (allowed by D359, revising D216)); section 241: game/machinery/sleepers.dm:118 (the sleeper (allowed by D359, revising D216)); section 240: game/machinery/sleepers.dm (the sleeper (allowed by D359, revising D216))

### LO28. First-person design pieces (D359)

Each needs an owner design choice for first person; the proposed answers:
- **The psyker's echolocation** (`religion/burdened/psyker.dm:20`, `datums/components/echolocation.dm`): tg blinds the psyker
  and shows fading echo images of what is around. Proposed: the view goes black but for the surfaces within the echo's range,
  drawn as pale outlines (an edge shader over the 3D world) that fade over tg's echo time and refresh at each pulse.
- **The riding minigame's arrows and hearts** (`riding_minigame.dm:44-61`, D356 (1)): tg shows the rider arrows to press and
  hearts for the mount's mood. Proposed: the arrows and hearts as HUD images over the centre of the rider's screen, the keys
  the movement keys.
- **Climb in's two steps** (DV640, closets): proposed as tg's: Climb in steps the player onto the closet's tile and closes it
  in one action, the two steps tg's drag makes.
- **Drags onto oneself in first person** (section 6's row): tg drags a thing onto one's own sprite. Proposed: the radial's
  entries for those receivers on the held or looked-at thing ("onto yourself"), as FX1 did for Climb in.
- **Tests**: gameplay per piece; screenshots of the echolocation and the minigame to the owner.
- **Sites and rows**:
  - Deferred sites (1): `modules/religion/burdened/psyker.dm:20`
  - not-translated.md rows (2): section 6: (first person) (drags onto oneself in first person (allowed by D359; a design choice)); section 241: game/objects/structures/crates_lockers/closets.dm:987 (Climb in's two steps (DV640; allowed by D359))
  - inert types (1): `code/datums/components/riding/riding_minigame.dm:44-61`

### LO29. The library archive, the MIDI instruments, the wanted poster (D359)

- **The library archive** (D332, D356 (3); `library/random_books.dm:71-90`, the library computer): tg stores the books in
  its SQL `library` table. Proposed: the server's SQLite (D76) holds the table, so the archive's uploads and random books last
  across rounds.
- **The MIDI instruments' sound** (DV391): proposed: the sound tool renders tg's MIDI instrument samples to Ogg once, so the
  instruments play as the others do.
- **The wanted poster's picture** (DV498): proposed: raise the resource size cap to fit the photo (the owner's earlier
  alternative, flat pictures, stays the fallback).
- **Tests**: gameplay: a book uploaded and found next round; a MIDI instrument plays a note; a wanted poster with its photo.
- **Sites and rows**:
  - not-translated.md rows (3): section 159: instrument_data/hardcoded.dm (the mid instruments), items.dm:131, :159, :190 (the MIDI instruments' sound (DV391; allowed by D359; a design choice)); section 198: effects/wanted_poster.dm:71 (DV498) (the wanted poster's picture size (DV498; allowed by D359)); section 204: library/random_books.dm:71-90 (the library archive without tg's SQL table (D332, D356 (3); allowed by D359; a storage choice))


### LO30. The fat sucker and the animal blood types

Two pieces found unassigned by LO23 (the fat sucker's emag, recounted in not-translated s134) and LO25 (the blood types the
init skips), ported in two parts.

- **The animal blood types** (`blood_types.dm:251-258`, `_globalvars/lists/mobs.dm:72`): `init_blood_types` took only the
  written blood types (`typesof_written`), so the generated-only `/datum/blood_type/animal` and
  `/datum/blood_type/universal/vampire` were never registered and every animal's `get_bloodtype` (`blood.dm:529`) was null: it
  bled no blood and left no blood DNA. Both become written types and are registered as tg does.
- **The fat sucker, whole** (`game/machinery/fat_sucker.dm`, the type inert until now): the machine and its occupant, the
  nutrition it drains into its meat, the fat facts, its emag (`fat_sucker.dm:204`: it starts at 100 nutrition and drains to 0), its
  icon states and overlays and its sounds (D142).
- **Tests**: an animal bleeds with its type (Y-, "Animal DNA"); a mob in the fat sucker loses nutrition into meat; the emagged
  fat sucker's effect; the lifecycle sweeps, RegenerationTests, the machinery, emag and blood tests.
- **Sites and rows**:
  - leftovers-inventory.tsv: not-translated s134, the fat sucker's emag_act (`fat_sucker.dm:204`).
  - not-translated.md section 134: the fat sucker's part of the "2 `emag_act` procs of inert types" row.

### A1. The sweep of the wizard and the blob (computer A, docs/ai/campaign/parallel.md)

The wizard (#45) and the blob (#34, #35, #44, docs/ai/specs/blob.md) were ported on main by contributors, outside the campaign,
yet group 4 still listed 58 items naming them. The audit (part 1) sorted each: 24 were live (rows removed, their register rows
closed), 13 are portable now (class A, package A1), 10 wait for the blob plan's own packages (B5: the spores, zombies and
blobbernauts; B7: the blob infection, the independent spore, the brain's `blob_act`), 2 the blob's port left out on purpose
(the stat panel numbers, blob.md Q7, now group 2's; the victory's area recolour, Q8), 9 stay blocked by another system with
their owner corrected (the cult's constructs and runes, the revenant, the other antagonists' rulesets and lazy templates, the
ninja's outfit), and one is never reached in tg (space's `replace_floor`). The ports, on the wizard's code as it is on main
(its spellbook, HUD and reworks stay), about a day each:
- **Part 2, the Die of Fate** (8 h): `items/dice.dm:267-446` whole (the eight kinds, the twenty outcomes with the cold), the
  servant spell (`summon_mob`, `summon_mob/dice`, `/datum/antagonist/magic_servant`), `make_wizard`, the random spellbook
  (`_spell_granter.dm:61`).
- **Part 3, the small pieces** (8 h): the true random spellbook and the Summon Cheese book with its spell (`conjure/cheese`),
  Lesser Heal (`basic_heal`, the ability disk's), the seven inert staves and wands with the booze bolt, the paper robe's Summon
  Stickmen, and wizarditis' dead not-ported guards (DV560 retired).
- **Part 4, the veil renders and the wish granter** (8 h): `artefact.dm:6-160` (the veil, veal, honk and honk hulk renders, the
  rend, the tear in reality and its sanity blow), `machinery/wishgranter.dm` with `/datum/antagonist/wishgranter` and the wish
  granter's gift.
- **Part 5, the soul shard core and the midround wizard** (7 h): `mod_core.dm:501-656` (lifting the enchanted suit's TEMPORARY
  SEAM), `dynamic_ruleset_midround.dm:288` (weight 0, a host executes it: D380, as DV1016 gives the roundstart one).
- **Sites and rows**: the inventory's class A rows of package A1 (13); the register rows say "the wizard sweep". The wizard
  port's own untranslated pieces the audit found with no row got rows only (D380): not-translated.md section 311.

## 4. Blocked (B): for the later groups' campaigns

The items wait for a system of a later group. Every item with its tg where is in the inventory (class B, the owner column).
The tables are generated from the inventory (recount of 2026-12-09). Systems ported since keep the items their port left:
the wizard's and the blob's items were sorted and their portable ones ported by the sweep A1 (section 3, done): those left in
group 4 are the blob plan's B5 and B7, the other antagonists' parts of shared rows, and the wizard port's own untranslated
pieces the sweep registered (section 311: the team's and the slaughter demon's round-end reports, the minion's objectives, the
teleport rod's flux particles, the roman outfit; D380); the admin campaign's own leftovers are group 2's "admin: the admin campaign's leftovers".

### Group 2: the interface and the admin tools (260 items)

### Group 2: the interface and the admin tools (347 items)

D359 adds to this group: the chat window's leftovers and the tgui kit's (planned as LO21 and LO22 before D359: tg's chat page
editor, the chat settings and highlights, the log kept across sessions, the lines' tooltips and links, the Radio list and
Message button; tgui's number drag, spinner, icon faces, markdown viewer, fuzzy search and window sizing, the preferences still
read as defaults, the held item's flick, the stools' offsets, the signboards' hover text, the world maptext, the drag gestures,
the radial's grab upgrade, the autoclick, the lighting cutoff, the title screens); the chat icons (`icon2html`, allowed by
D359); the achievements (D332's, allowed by D359).
- **Design choice, the chat icons**: tg inlines a picture made on the server. Proposed: the server puts the atom's icon file,
  state and direction in the message (no picture: D104), and the client draws that sprite inline from its own copy of the
  `.dmi`, as the HUD and the windows do.
- **Design choice, the achievements**: tg keeps them in its database (`achievements` table, SSachievements, the medals on the
  BYOND hub). Proposed: the server's SQLite database (D76, where D275's keys live) holds tg's table by key; the hub medals stay a
  seam; the Achievements window and the round-end and award messages as tg's.

| System | Items | Examples |
|---|---|---|
| interface: the tgui kit and the client's presentation | 25 | `code/modules/mob/dead/observer/observer; tgui-core's `NumberInput` dragging (`ste; `tgui/packages/tgui/interfaces/common/Lo; `code/modules/projectiles/gun.dm:525` ... |
| admin VV | 23 | `code/modules/mob/living/carbon/carbon.d; `code/game/objects/effects/anomalies/_an; `code/modules/projectiles/guns/energy.dm; `code/modules/projectiles/guns/ballistic ... |
| admin: the admin campaign's leftovers | 15 | code/modules/admin/known_alts.dm:78; code/modules/client/client_procs.dm:289; `code/modules/admin/topic.dm:75`; `code/modules/admin/topic.dm:1218` ... |
| admin verbs | 15 | pai/debug.dm:1; robot/robot.dm make_scottish, claymore.d; code/modules/transport/admin.dm; events/market_crash.dm, admin_verbs new_ ... |
| admin: map export | 13 | /obj/machinery/door/airlock get_save_var; /obj/machinery/door/poddoor get_save_var; /obj/machinery/atmospherics get_save_var; /obj/machinery/atmospherics/components g ... |
| interface: chat icons | 12 | code/game/objects/items/tcg/tcg.dm:69; code/game/objects/items/storage/wallets.; code/game/objects/effects/decals/crayon.; code/modules/antagonists/changeling/powe ... |
| interface: verbs | 9 | code/modules/mob/living/living.dm:17; code/modules/mob/living/living.dm:3169; code/modules/mob/living/living.dm:3171; code/modules/client/client_procs.dm:303 ... |
| admin: the path debugger's path maps | 9 | /datum/can_pass_info compare_against; /datum/controller/subsystem/pathfinder s; /datum/controller/subsystem/pathfinder p; /datum/controller/subsystem/pathfinder b ... |
| minimap | 9 | code/modules/mob/living/basic/space_faun; gygax.dm:78, honker.dm:61, marauder.dm:1; code/game/objects/structures/stairs.dm:1; portable_turret.dm:788, :789, :791 ... |
| interface: achievements | 7 | code/modules/antagonists/wizard/equipmen; code/modules/antagonists/wizard/grand_ri; `antagonists/cult/cult_items.dm:668`, `c; `antagonists/heretic/heretic_knowledge.d ... |
| admin: view variables | 7 | code/modules/power/singularity/narsie.dm; code/modules/wiremod/core/admin_panel.dm; code/controllers/subsystem/dynamic/dynam; /datum/component/deadchat_control handle ... |
| admin ghost AI | 7 | code/modules/transport/transport_module.; budgetordering.dm:48; market_telepad.dm:275; _production.dm:458, autolathe.dm:448 ... |
| interface: the floor changer HUD button | 6 | code/_onclick/hud/human.dm:12; code/_onclick/hud/robot.dm:27; code/_onclick/hud/ghost.dm:15; code/_onclick/hud/alien_larva.dm:7 ... |
| interface: the chat window's leftovers | 5 | `code/modules/client/verbs/ooc.dm:77-93`; `tgui-panel/chat/ChatPageSettings.tsx`, ; `tgui-panel/settings` (font, font size, ; `tgui-panel/chat/use-chat-persistence.ts ... |
| admin: asay | 4 | code/modules/tgui_input/say_modal/speech; code/modules/mob/dead/observer/observer_; code/modules/mob/living/living_say.dm:12; code/datums/brain_damage/imaginary_frien |
| interface: tg's keybinding datums | 4 | code/_globalvars/lists/keybindings.dm:2; code/modules/keybindings/bindings_client; `code/modules/admin/spawn_panel/admin_ho |
| interface: the navigate HUD button | 4 | code/_onclick/hud/robot.dm:9; code/_onclick/hud/pai.dm:9; code/_onclick/hud/alien_larva.dm:12; code/_onclick/hud/alien.dm:17 |
| verb panel/right-click verb menu | 3 | `code/game/machinery/pipe/construction.d; `code/modules/projectiles/guns/ballistic; `code/modules/reagents/reagent_container |
| interface: other mobs' HUDs | 3 | code/_onclick/hud/living.dm:4; code/_onclick/hud/living.dm:6; _onclick/hud/soulscythe.dm |
| admin tools | 2 | brain_damage/imaginary_friend.dm:274, :3; clothing/outfits/ (standard.dm, ert.dm,  |
| admin: datum serialization | 2 | code/datums/martial/_martial.dm:46; /datum/memory serialize_list |
| admin: dsay | 2 | code/modules/mob/living/living_say.dm:12; code/datums/brain_damage/imaginary_frien |
| admin: the admin ghost's hotkeys | 2 | /mob/dead/observer CtrlClickOn; /mob/dead/observer CtrlShiftClickOn |
| minigames: basketball | 2 | code/datums/minigames_menu.dm:58; modules/basketball/controller.dm, basket |
| minigames: deathmatch | 2 | code/datums/minigames_menu.dm:64; deathmatch_modifier.dm:600 |
| admin tooling | 2 | `__HELPERS/hallucinations.dm:172`, `:225; devices/battle_royale.dm, implants/impla |
| interface: the tgui chat panel at login | 2 | code/modules/client/client_procs.dm:274; code/modules/client/client_procs.dm:423 |
| admin: the interviews | 2 | code/controllers/subsystem/statpanel.dm:; `code/controllers/subsystem/statpanel.dm |
| admin: one item each | 27 | code/game/objects/items/charter.dm:60; code/game/gamemodes/objective.dm:665; code/modules/mob/living/basic/drone/_dro; code/modules/client/client_procs.dm:569 ... |
| interface: one item each | 12 | code/_onclick/hud/human.dm:9; code/_onclick/hud/ghost.dm:17; code/_onclick/hud/generic_dextrous.dm:24; code/_onclick/hud/hud.dm:620 ... |
| debug: one item each | 4 | `code/game/objects/items/devices/multito; leash.dm:189; procedural_mapping/mapGenerator.dm:139-2; `stat_entry` of SSaugury, SSipintel, SSp |
| one item each | 19 | code/datums/minigames_menu.dm:52; capture_the_flag/ctf_equipment.dm, awaym; `code/modules/mob/living/living.dm:532`; `code/modules/clothing/head/soft_caps.dm ... |

| admin: one item each | 33 | code/game/objects/items/charter.dm:60; code/game/gamemodes/objective.dm:665; code/modules/mob/living/basic/drone/_dro; code/modules/client/client_procs.dm:569 ... |
| interface: one item each | 14 | code/_onclick/hud/human.dm:9; code/_onclick/hud/ghost.dm:17; code/_onclick/hud/generic_dextrous.dm:24; code/_onclick/hud/hud.dm:620 ... |
| debug: one item each | 4 | `code/game/objects/items/devices/multito; leash.dm:189; chem_recipe_debug.dm (/obj/machinery/che; procedural_mapping/mapGenerator.dm:139-2 |
| one item each | 21 | code/datums/minigames_menu.dm:52; capture_the_flag/ctf_equipment.dm, awaym; `code/modules/mob/living/living.dm:532`; `code/modules/clothing/head/soft_caps.dm ... |

### Group 3: jobs and the character, the creatures, the round, off-station (97 items; planned in `character-round.md`)

D359 allows here what the owner had deferred: the quirks (the Quirks tab), the loadout and the personalities (jobs and the
character); persistence between rounds (D332, the round: SSpersistence's paintings, photo albums and frames, trophy fish and
cases, piggy banks, messages in bottles, engravings and tattoos, the persistent scars); the shuttles' hold is lifted: gaps SH1
(D354, held by D356) is off-station's, with the Arena's and the Scrapheap's maps (DV188).
- **Design choice, persistence**: tg keeps most of it in JSON files under `data/` and some in its database. Proposed: the
  server keeps tg's JSON files in its own data folder (the host's, beside the config), the database parts in the server's
  SQLite (D76); the tests' worlds keep none.

| System | Items | Examples |
|---|---|---|
| round: persistence between rounds | 30 | code/game/objects/items/piggy_bank.dm:47; code/game/objects/items/piggy_bank.dm:64; code/game/objects/items/piggy_bank.dm:98; code/modules/fishing/fish_mount.dm:56 ... |
| quirks | 15 | code/modules/mob/dead/new_player/new_pla; code/datums/status_effects/neutral.dm:56; `code/datums/status_effects/debuffs/spee; `negative_quirks/prosopagnosia.dm:1-20` ... |
| personalities | 9 | code/modules/antagonists/nukeop/datums/o; fearful.dm:88; art/statues.dm:416-419, :79, :94; art/paintings.dm:651-654 ... |
| creatures | 4 | `components/riding/riding_mob.dm` `muleb; __HELPERS/mobs.dm:327 (create_random_mob; stabilized.dm:130 |
| offstation: space ruins | 4 | `code/modules/mapfluff/ruins/spaceruin_c; mapfluff/ruins/spaceruin_code/oldstation; syndicate_assault.dm map, mapfluff/ruins; mapfluff/ruins/spaceruin_code/hauntedtra |
| offstation: away missions | 4 | the other consoles that show a map view ; `mail.dm:365`, `stationCollision.dm:87-1; mission_code/Cabin.dm:89-140; awaymissions/mission_code/heretic/naval_ |
| quirks: asthma | 2 | code/modules/surgery/operations/operatio |
| round: the map rotation and vote | 2 | code/controllers/configuration/configura; code/controllers/subsystem/mapping.dm:10 |
| offstation: shuttle construction | 2 | `code/game/turfs/open/_open.dm:647`; `code/game/turfs/open/_open.dm:664` |
| round: random events | 2 | uplink_items/stealthy_tools.dm:124, :138; uplink_items/job.dm:41 |
| round: map rotation and map vote | 2 | datums/votes/map_vote.dm, controllers/su; emergency.dm:245 |
| offstation: one item each | 7 | shuttle consoles and navigation computer; the rest: the parity tier's beacons, saf; structures/toiletbong.dm, museum.dm:174,; stairs_and_cliffs.dm:22, turfs/open/lava ... |
| quirks: one item each | 4 | code/game/objects/items/devices/scanners; code/modules/antagonists/obsessed/obsess; code/modules/jobs/job_types/station_trai; code/controllers/subsystem/ticker.dm:516 |
| one item each | 10 | the other species features (the hair, fa; playtime_reward_cloak.dm:9, :15; transformation.dm:299 (/datum/disease/tr; cell_lines/common.dm the tree, the mega  ... |

### Group 4: everything else, the antagonists last (197 items)

| System | Items | Examples |
|---|---|---|
| antag: ninja | 40 | /obj/machinery/door/airlock ninjadrain_a; /obj/machinery/door/window ninjadrain_ac; /obj/structure/cable ninjadrain_act; /obj/structure/cable ninjadrain_charge ... |
| antag: heretic | 26 | code/game/objects/items/grenades/_grenad; code/game/objects/items/devices/transfer; code/modules/hallucination/station_messa; code/modules/surgery/organs/internal/cyb ... |
| antag: cult | 25 | code/game/turfs/open/floor/reinforced_fl; code/modules/library/bibles.dm:325; code/datums/elements/nullrod_core.dm:14; code/datums/elements/nullrod_core.dm:32 ... |
| antag: abductors | 7 | camera_advanced.dm:150; construction_con; projectile/beams.dm:430; implants/implant_abductor.dm; abductor/equipment/glands/heal.dm, viral ... |
| blob plan B5 | 7 | code/modules/antagonists/blob/structures; /mob/eye/blob create_spore; /mob/eye/blob create_blobbernaut; /mob/eye/blob pick_blobbernaut_candidate ... |
| antag: traitor stealing objectives | 6 | `code/game/gamemodes/objective_items.dm:; `code/game/objects/items/weaponry/melee/ |
| antag: revenant | 5 | code/game/objects/structures/mirror.dm:6; code/modules/photography/camera/other.dm; `code/modules/mob/living/basic/space_fau; mob_movement.dm:190-252 ... |
| antag: wizard | 5 | `wizard.dm:450`; `wizard.dm:68`; `teleport_rod.dm:129`, `:171`, `:181`; `slaughter_antag.dm:45`, `:69` ... |
| antag: pirates | 3 | pirate_shuttle_equipment.dm:1-171, :423-; antagonists/pirate/ silverscales, deathm; pirates.dm map |
| antag: cult constructs | 3 | code/modules/power/singularity/narsie.dm; code/modules/mob/living/basic/cult/const |
| antag: slaughter demon | 3 | code/modules/reagents/chemistry/reagents; game/objects/effects/decals/cleanable/fo |
| antag: spiders | 3 | code/modules/reagents/chemistry/reagents; spiderwebs.dm:137-end, spider_abilities/; slime_extracts.dm:140 (slimemobspawn/spi |
| antag: spy | 3 | uplink_items.dm:188-218; spy_bounty.dm:228; guns/ballistic/shotgun.dm:121-190 |
| blob plan B7 | 3 | `code/modules/mob/living/brain/brain.dm:; cell_lines/common.dm blob spore, blobber; `code/modules/antagonists/blob/blob_anta |
| antags | 2 | dynamic_ruleset_roundstart.dm, dynamic_r; mod_types.dm (the ninja's, the wizard's, |
| antag: blood worms | 2 | code/modules/antagonists/changeling/powe; antagonists/blood_worm/blood_worm_mob.dm |
| antag: nuclear operatives' minimap | 2 | code/modules/research/xenobiology/xenobi; code/modules/mob/living/basic/bots/medbo |
| antag: nukies' battlecruiser | 2 | emags.dm:227-252, computer/communication; communications.dm:122-135 |
| antag: space dragon | 2 | dna_probe.dm:189-193; space_dragon.dm:112-127, meteor_deflecti |
| per type | 2 | `code/controllers/subsystem/points_of_in; `code/game/objects/effects/anomalies/ano |
| the experimental cloner | 2 | experimental_cloning_record.dm:31, :66; game/machinery/experimental_cloner/exper |
| the CTF minigame | 2 | `code/modules/admin/verbs/secrets.dm`; `code/modules/admin/verbs/debug.dm:658` |
| antag: one item each | 34 | code/modules/antagonists/changeling/powe; code/modules/paperwork/paperwork.dm:65; code/controllers/subsystem/minor_mapping; `code/game/turfs/closed/wall/misc_walls. ... |
| one item each | 8 | the products of the genes and mutations ; cannonball.dm:90-170; /obj/vehicle/sealed/car (base, speedwago; uplink_items/job.dm:88, :280 ... |

## 5. Never or not now (C)

| Reason | Items | Examples |
|---|---|---|
| DV12: emissives (the client lights, D24) | 105 | /obj/item/clothing/head/utility/hardhat/welding/atmos worn_o; /obj/item/clothing/suit/hazardvest worn_overlays; /obj/item/clothing/suit/utility/fire worn_overlays; _onclick/hud/hud.dm:109 ... |
| logs, statistics and profiling (rules 13) | 43 | /datum/picture log_to_file; __HELPERS/guid.dm:6; __HELPERS/roundend.dm:12; _onclick/hud/screen_objects/screen_objects.dm:829 ... |
| 2D render planes, parallax, starlight (D24, rules 13) | 33 | (client); _onclick/hud/hud.dm:113; _onclick/hud/hud.dm:261; _onclick/hud/hud.dm:307 ... |
| 3D models (required-models.md) | 29 | `modules/projectiles/projectile.dm:623` (`can_hit_target`); crossbreeding/_misc.dm:127 (icons/obj/science/slimecrossing.; fulton.dm:121-129, :138-196 (client); game/objects/structures/crates_lockers/closets.dm:314 ... |
| D104, DV44: the server renders and sends no icons | 29 | /datum/paintable_decal_category generate_all_spritesheet_ico; /datum/paintable_decal_category generate_colored_decal_sprit; /datum/paintable_decal_category generate_independent_decal_s; /datum/paintable_decal_category/warning generate_colored_dec ... |
| seams: TGS, rust-g, cross-server, ftp, the wiki, unreachable code (rules 13) | 22 | /datum/controller/subsystem/shuttle Recover; /datum/fish_source generate_wiki_contents; /datum/fish_source/aquarium generate_wiki_contents; /datum/fish_source/holographic generate_wiki_contents ... |
| the BYOND skin and hub (rules 13) | 16 | Thermometer.jsx; __HELPERS/game.dm:204; `modules/tgui_input/say_modal/modal.dm:44-47`, `:57-61`, `:7; controllers/subsystem/polling.dm:98 ... |
| the 2D field of view (first person is its own) | 15 | /datum/component/scope process; datums/components/fearful/effects.dm:123; datums/components/fearful/effects.dm:133; datums/components/fearful/effects.dm:140 ... |
| the database (rules 13) | 14 | /obj/docking_port/mobile/emergency ShuttleDBStuff; antag_datum.dm:308; antags.dm:67-75; controllers/subsystem/dbcore.dm:266-301, :363, :371 ... |
| DV499, DV460: the 2D see-through fades | 10 | _megafauna.dm:69, boss.dm:44; `datums/components/seethrough_mob.dm`; elephantgraveyard.dm:15; elites/elite.dm:34 ... |
| the client draws it (DV685, DV686, DV13, DV127, DV-F1a) | 7 | clothing.dm:545; datums/cogbar.dm:24; modules/admin/greyscale_modify_menu.dm:190; modules/admin/greyscale_modify_menu.dm:208 ... |
| DV98: the scope zooms by the field of view | 6 | /atom/movable/screen/fullscreen/cursor_catcher MouseEntered; /atom/movable/screen/fullscreen/cursor_catcher MouseMove; /atom/movable/screen/fullscreen/cursor_catcher calculate_par; /atom/movable/screen/fullscreen/cursor_catcher/scope Click ... |
| DV262: the clients synthesize speech | 4 | /datum/controller/subsystem/tts Shutdown; /datum/controller/subsystem/tts establish_connection_to_tts; /datum/controller/subsystem/tts fire; `modules/clothing/masks/hailer.dm:64` |
| DV529: an /image has no ref() in the shim | 2 | pressureplates.dm:41; puzzle_pieces.dm:186 |
| one item each | 56 | 2D scope view (pixel offset panning, cursor catcher): first-person cli; 3D client billboards: the neckerchief's sprite widening transform; 3D client composition limit (one held visual per holder); no ported ho; 3D client input: right/middle MouseDown not sent; no mechanic needs it; 3D client: batched map decals keep one picture; no ported caller anima; 3D sound placed by the client (threed_sound not needed); BYOND client version notice: the 3D client is no BYOND client; D127: the client draws the thrown tumble; D24: 3D client draws no see-invisible layers beyond the observer layer; D32: the client draws the weather; D343: Cards Against Spess taken out (licence); D343: Cards Against Spess taken out (license); D355 (3): the MOD drill digs as the pickaxe does, no bump dig (DV354); D80: Goon-derived (hulk swing); D80: Goon-derived (wrestling); DV106: dizziness wobble sent as a view turn; DV15 client prediction of a confused step, none planned; DV150: browse_rsc of the jewel icon; DV157: climber's aimed shot leaves from the floor-standing eye; DV217: input() is tgui's text prompt; DV247: foam drawn as a 3D volume; DV309: lazy chemical_reagents_list, deliberate deviation; DV358: tile view size has no first-person counterpart; DV619: the client draws the pictures from icon states; DV623: deliberate fix of a tg bug; DV624: deliberate deviation; DV675: deliberate deviation; DV683: deliberate deviation; DV687: deliberate subset of BYOND particles; DV7: SSgarbage hard deletes not ported; DV85, D24: the client draws the light; lighting object replaced by the; DmShim note: BYOND /icon procs added with their callers, not a mechani; SDQL2 not ported (admin query language); SSmouse_entered and SSping are BYOND client presentation and latency; TTS (paid/external service, not ported); UNIT_TESTS-only check, inactive as in tg; config: tg's config ships no word filter (rules 13 config); debug only: light sheet dump (never); debug only: lighting corner overlays (never); legacy Punpun.sav converter: no such file; not in the snapshot (sentient disease); one server: no linked servers (send2otherserver) and admin links never; presentation: 2D see-inside images; first-person view by design; presentation: z pillars (3D client draws every level); rules 10.7: no vars list; tg /client/Topic replaced by ClientSeam.Topic (rules 13, D154, DV59); tg runtime skipped on purpose; tg's bug kept; tg's own behaviour (bug) kept; tg's own behaviour kept (badge's accessory_equipped skips its parent); tg's own code disabled at the snapshot (TEMP DISABLED proximity field); tg's own gap (observer ClickOn sends alt-click to base_click_alt); tg's own runtime skipped (barrelmelon ferment; open question); tg's runtime bug (typepath read) kept out on purpose; the 2D hover outline filter (the client has its own highlight); the client's action bar draws no maptext (presentation) |

## 6. Stale (D)

LO0 removes these rows. The evidence of each later-section row (the file that does it now) is in the inventory. Done: LO0 removed
them (section 8); the 29 "drifted" rows were translated too, and two later rows were only partly stale.

| Evidence | Rows | Examples |
|---|---|---|
| later sections: stale rows (evidence per row in the inventory) | 273 | (the spawned things); AI, cyborgs and telekinesis; AI_modules/ai_upgrades.dm, hacked.dm:24 ... |
| no Dm.Deferred site names this tg line any more: translated since | 106 | _globalvars/lists/mobs.dm:154; _globalvars/lists/mobs.dm:163; _onclick/click_alt.dm:116 ... |
| the row's tg line drifted from its site's: rewrite the row | 29 | _onclick/hud/hud.dm:103; _onclick/hud/human.dm:16; game/area/areas.dm:236 ... |

## 7. Open questions for the owner

Answered by the owner on 2026-12-01 (D359): the screentips are group 1's (LO2, LO3); the client's chat and tgui leftovers
(LO21, LO22) are group 2's; SH1 is back in group 3; every earlier deferral may be ported (LO26 to LO29 and section 4).

The design choices of LO26, LO28, LO29 and section 4 (the echolocation, the riding minigame's arrows and hearts, the drags
onto oneself, the MIDI sound, the wanted poster's size, the library archive's storage, the chat icons, the achievements'
and persistence's storage): the owner accepted every proposed answer on 2026-12-01 (D360). Nothing is open.

## 8. Results

(one paragraph per package as it lands)



**LO0, the register cleanup (2026-12-01).** Each row was checked against the code (`Dm.Deferred` sites, the translated procs and
`types-index.tsv`). `not-translated.md` section 1 lost 135 rows: the 106 whose site is gone and the 29 counted as drifted. None of
those 29 had drifted: each sat a few lines from another site that has its own row, and the leaf it named is translated (the
client's preferences and its dead chat notices, `reload_huds`, the area's terrain generation, the starlight of a changed turf, the
screentip object, the rest and sleep buttons, the strip menu, the death's clock, death rattle and medical HUD, the living's data
HUDs, the eye stab, the table smash and the climbable elements of tables, crates, tanks and portable machines, the airlock's nav
icon, the fire alarm's wires, the light blocking element and the turf's directional opacity); so no line was rewritten. The later
sections lost 271 of their 273 stale rows, and ten sections are closed with a line saying why (4, 9, 13, 15, 19, 26, 40, 50, 65,
155). Rows whose leftover is still inert but registered by another row were dropped as duplicates (the cult's barriers, the blob,
the constructs, the tacmap and battle royale implants, the sleeper of D216, the energy katana, the highlander claymore and the
cutlass, the uranium wall of section 7's mineral walls, the cycler shotgun and the bioterror dart of section 215, the console apps
left). Two rows were only partly stale: narrowed to what is left and reclassified A in the inventory, section 110's spess knife
(LO19) and section 152's infected AI module (LO23). The inventory lost its 406 D rows (one of them was section 1's row template,
`code/path.dm:123`, not a row), and the ids of section 1's 212 SITE rows now give their rows' new lines. The register keeps 1,305
table rows (it had 1,710); the inventory 2,424 items.

**LO1, the data HUDs, the cameras' visibility and the ghosts' leftovers (2026-12-01).** Every living mob's medical HUD images follow its
health at once (`updatehealth`), and a heart attack shows on the status when it becomes visible and goes away with it. SScameras
follows what hides a tile: an opaque object made or deleted, an opacity change (an airlock opening and closing) and a turf change
refresh the camera chunks, so the AI's static and the camera consoles' views lose and regain the tile; a motion-monitored area hands
an intruder to its motion camera (`/datum/component/monitored_area`, `/datum/motion_group` live). The launch pad's target is on the
diagnostic HUD, on its target tile, and the client lays it on the floor (DV798); the bots' paths reach the bot path HUD (the ghosts',
an implant's, a visor's; tg's diagnostic glasses do not show them) and the client lays them flat too. The ghost: its data HUDs (the
medical, security, diagnostic and bot path HUDs, on from the start and switched by the ghost menu), the ghost-see, darkness and
manifest verbs, pointing in dead chat's colours, jump-to-interact (`attack_ghost`), the revival alert with its source's picture,
and the ghosts orbiting a body follow its mind into a new one (a tg runtime in the transfer guarded, DV799). An atom's cached size
for its HUD's offsets is its icon file's (`IconSizes`; DV108 retired). Left: the `/image` size procs (no caller but the human's wide
sprites) and the view range verbs (DV390), as C rows. Tests: core `DataHudImagesTests`, `CameraVisibilityTests`,
`GhostTogglesTests`; server `DataHudsGameplayTests`, `CameraVisibilityGameplayTests`, `GhostTogglesGameplayTests`.

**LO2, the world's screentips (2026-12-01).** tg's `add_context` is translated, statement for statement, for the 55 world rows of
`live-partial.txt` (the grille, the wall, the reinforced table, the poster, the outlet injector, the air alarm in its own mirror file
`air_alarm_contextual_tips.cs`, the portable atmospherics and the canister, the shield generator, the crystallizer, the electrolyzer,
the big manipulator, the plumbing machines and the plumbing IV drip, the vendors, the desk bell, the body bag, the grave, the smoke
machine, the hydroponics trays, the seed extractor, the fermenting barrel, the fax, the weakpoint, the poll alert, the five chemistry
machines and the medipen refiller, the linen bin, the conveyor and its switch, the law rack, the tram's machines, structures and
plate, the LTSRBT, the xenobiology console, the restaurant portal, the PDA painter and the photobooth) and for the item contexts of
the butchering, effect remover and disarm-attack components and the toggle-icon component, whose signals are now registered as tg
registers them. LO2's 18 translated deferred sites registered them: `register_context` on the wall, grille, table, PDA painter,
photobooth, air alarm, outlet injector (with its tools element), air sensor item and surgery tray, and the tool and bare-hand
elements of the table (Flip), railing, safe, portagrav, wooden barricade, space heater, light, vent pump and air sensor. The fire
alarm's and the portable atmospherics' `register_context` were split from their deferred neighbours, which stay (the fire alarm's
floor redirect is LO6's wall clicks, the portable machines' elevation LO6's structure elements), and the hydroponics tray's
item-typecheck element, a comment only, is added. Four more registrations that had only a comment (the linen
bin, the LTSRBT, the xenobiology console, the restaurant portal) are translated. The air sensor item's and the surgery tray's
`add_context` (LO3's rows) went with their LO2 register sites. No converter change; the regen removed the 57 stubs and moved the
procs to translated in `types-index.tsv`. Reclassified: `_atom.dm:979` (`set_hover_maptext`) and `screentips.dm:8`, `:30` (the
cursor-hint icons) to C, presentation the 3D client draws itself (DV28; the hints' key chips); the fire alarm's site to LO6. Kept
from tg: the desk bell rolls `prob(1)` for "Annoy" on every hover; the guideway sensor's and the destination sign's `add_context`
are translated but, as in tg, never registered; the air alarm's "Detatch Alarm". `not-translated.md` lost the 24 rows of these
sites and narrowed 11 shared rows to what is left (the items' screentips, LO3); the inventory lost 98 items. Tests: core
`WorldScreentipsTests` (a sweep over the 55 types for an empty hand and seven tools, and tg's labels); server
`WorldScreentipsGameplayTests` (a conveyor switch, a ChemMaster, a wall and a table over a real server). Two pins of the old state
moved: the world wheel's grinder now offers tg's "Remove beaker" for its right click (`WorldWheelRadialGameplayTests`), and the port
status's example of a type with a deferred stub is the bedsheet, the linen bin's stub being gone (`PortStatusTests`).

**LO3, the items' screentips (2026-12-01).** tg's `add_context` and `add_item_context` are translated, statement for statement, for
the 57 item rows of `live-partial.txt` (the duct stack, the accessory, the detective's fedora, the tie, the cigarette pack, the spray
can, the glass bottle, the camera, the barcode scanner, the plant analyzer, the hand bell, the book, the prisoner's and the
plainclothes ID, the lockbox, the pet carrier, the universal scanner, the log, the portaseeder, the folders and the paper biscuits,
the paper cutter, the surplus sword, the traitor's gun case, the pizza and the pizza box, the earthcracker, the jammer, the portable
chemical mixer, the bedsheet, the sentience potion, the transfer valve, the baguette, the cards, the syndicrate key, the omnitool, the
tram remote, the newspaper, the shoes, the jumpsuit, the boombox, the vaporizer, the machine wand, the fishing rod and capsule, the
laptop), with the `register_context` and `register_item_context` calls that were comments (the cigarette pack, spray can, bottle,
camera, barcode scanner, plant analyzer, hand bell, lockbox, pet carrier, bedsheet, sentience potion, newspaper, shoes). The 6
deferred sites are translated: the jumpsuit's and the holofan projector's `register_context`, the rods', iron sheet's and iron
tile's welder tools element and the cable restraints' item-typecheck element (iron sheet: "Craft bola"); with section 119's row the
plant analyzer's item-typecheck elements of the seed, the graft and the glowshroom, and the rolled poster's (a shard: "Booby trap
poster"). Kept from tg: the surplus sword's and the vaporizer's `add_context` are translated but never registered, as in tg; the
universal scanner's sales mode writes its Alt line twice (the second, "Change payout %", wins); the bottle's `add_context` answers
through the cup's registration. No written name of `HintNames.cs` covered these items' clicks, so none went; the held-item strip now
shows tg's own line where an item names its in-hand click or its alt-click (the jumpsuit's "Wear casually", the valve's "Remove
[tank]", the deck's "Dealer mode" and "Shuffle"). Found done: section 88's turbine and section 174's beacon (`add_context` translated
before the plan, reclassified D). No converter change; the regen removed the 57 stubs and moved the procs to translated. The
inventory lost 80 items and reclassified 2; `not-translated.md` lost 19 rows and narrowed 9 shared rows to what is left. Tests: core
`ItemScreentipsTests` (a sweep over 55 item types for an empty hand, the item in hand, 15 held things and 4 targets, the
unregistered pair, and tg's labels); server `ItemScreentipsGameplayTests` (the held-item strip of a transfer valve with a tank and of
a jumpsuit, each alt-click doing what it names, and a welder over rods). The port status's example of a type with a deferred stub is
the photo (`PortStatusTests`), the bedsheet's stubs being gone.

**LO4, the particles (2026-12-01).** BYOND's `generator()` is the shim's `/generator` (`DmShim/generator.cs`: the `num`, `vector`, `box`,
`color`, `circle`, `sphere`, `square` and `cube` shapes with the four distributions, `Rand()` from the world RNG, nothing drawn when one
is made), and the types converter writes `generator()` as `Dm.generator` (`CSharpValues.Call`), so the 72 generated initializers of the
particle sets are live. A set's generators travel with it (protocol version 102, `protocol.md` section 105: a JSON object per generator,
the bounds too), and the client draws each particle's values from them with the server's own sums (`GeneratorSpec`), picks each
particle's icon state by its weight, adds the drift every tick and ends a particle past the bounds (`ParticleSet`, `ParticleSim`: BYOND's
ticks run as continuous time, one MultiMesh of camera-facing quads per set, DV810). The things the map renderer draws and the turfs now
draw their sets too (`MapRenderer.Particles.cs`), as the entity layer's do, up to four sets a picture, and a set that leaves a picture
lets its particles end their lives (a breath's fog, a missile's impact). The sites: the coffee makers' and the stove's steam with their
positions over the pot, the cold breath's fog at the mouth (`emit_breath_particle`, turned by the breather's dir), the burning smoke of
an object (the burning component, on a movable and on a turf) and of a body burnt past 100 by a shock (taken away ten seconds on), the
acid's bubbles (on a movable and on a turf) and the industrial waste's, the food's stink lines, the wet stacks' drops, the dead
mushroomperson's pollen (and its removal when the mushrooms sprout, a line the port had dropped), the boombox's notes, the lavaland MOD
core's pollen, the gravity field tile's motes, the bileworm's bile splash, the gaseous guardian's gas cloud in its gas's colour (the
client tints a holder's particles by the holder's colour), the micromissile's impact with its box generators, the pollinating tray's
pollen and the bee smoker's smoke (not-translated section 119), and proto-nitrate's nuclear particles (`fire_nuclear_particle`, a live
projectile). The spark's light middleman is made, and its fade (`decay_in`) is sent with the spark's light (a light state's fade,
protocol version 102) and played by the client's lamp along tg's curve (DV688). `can_shatter` draws its scatter from the shim's
generator. Reclassified: section 107's cigarette row, stale since main's `a1f52fe4` (D, `cigarettes.cs`, `Render/ParticleEmitter.cs`).
`not-translated.md` lost 19 rows (sections 1, 31, 94, 102, 107, 119, 139, 153, 191, 216, 219, 222, 235; two sections are closed with a
line), and section 258's client row is narrowed to BYOND's gradient, colour change and transform; the inventory lost its 97 LO4 items
and 17 SITE rows of the closed register rows. Kept from tg: `set_wet_stacks(0)` removes the wet stacks without `cache_stacks`, so their
drops stay until another update (tg's drying through `adjust_stacks` takes them away). Kept from tg too: the cold breath's fog never
shows, because `handle_breath_temperature` returns when the breath is above `cold_level_1` *or* below `heat_level_1` (`_lungs.dm:798`),
which every temperature is, so its cold and hot breath (the damage, the lung damage, the messages and the fog) never run in the snapshot;
`emit_breath_particle` is translated and works when called. Turning the guard into tg's evident `&&` would start the breath's cold and heat
damage too, so it waits for the owner. Tests: core `ParticleGeneratorTests` (every shape
and distribution in its bounds, the distributions' lean, no draw when made, tg's sets hold their generators), `ParticleHolderTests` (the
coffee maker's steam while it brews, a sweep over the sites, the wet drops, the breath guard's pin); server `ParticleGameplayTests` (a shocked, badly burnt
body's smoke and a brewing coffee maker's steam with its generator reach a joined player), `ProtocolV102ParticleGeneratorTests`. A pin of the stream moved: the Outpost's round test (Meta) asked every lamp to be lit, but tg breaks a mapped tube now and then as
the map loads (`prob(2)`), and the new particle objects shift which; it now allows tg's broken tubes (at most two) and asks the others to be lit
(`OutpostRoundTests`). The protocol change needs a release (`tools/release.sh`): until then `Anomaly.Protocol` builds with ANOMVER01 and
`BuildInfoTests.TheVersionNamesTheProtocolItSpeaks` fails, as `docs/versioning.md` says.

**LO7, the atmospherics and engineering machines (2026-12-01).** The gas visuals are translated (`datum_pipeline.dm:298-361`:
`GetGasVisual`, `UpdateGasVisuals`, `CalculateGasmixColor` with `BlendHSV`, the `/obj/effect/abstract/gas_visual` and its `ChangeColor`;
the pipes put their pipenet's visual in their `vis_contents`, `pipes.dm:104`): a pipe's gas colour reaches the clients as an entity field
(protocol version 102, `NetField.GasColour`, section 106 of protocol.md, DV822), and the client lays the pipe's white gas overlay over it as
its own quad in that colour with tg's 0.5 s fade (`MapRenderer.GasVisuals.cs`). The canister's shielding cell is live (the converter's
`ObjectHoldingVars` types `internal_cell` as its cell: a map's canister starts with a high-capacity cell, the hatch takes one and a crowbar
pries it out, the examine, the window's charge and the shielding's draw read it), with its leak and volatile storage (`gas_leaker`,
`volatile_gas_storage`) and its window's access check. The suit storage unit's wires (`datums/wires/suit_storage_unit.dm` whole), its
wires window, the burnt wires of a hacked cycle, its stored cells' grid charging and its card reader's access type list; the radio's wires
(`interactable`, the live-partial row) and the unscrewed radio's wires window; C4's wires window; the APC's wires `interactable`,
`get_status` and `can_reveal_wires` (the APC wires were inert until then); `tgui_alert`'s fall back to `tgui_input_list`; the bowman
headsets' ear protection; the mining headset's callouts (`datums/components/callouts.dm` whole: the shift-middle-click radial of markers and
the coloured point visual); the incident display's tram collisions; the engine goggles' shuttle view (`show_shuttle`, drawn flat on the
floor in the client, DV823) and the telecomms server's frequency colours (`tgui_color_picker`). Stale: the intercom's `attack_ai` and
`attack_robot` (translated in silicons SI2; the file's comment said otherwise). `not-translated.md` lost 22 rows (sections 1, 10, 14, 27,
41, 73, 85) and `live-partial.txt` one; the inventory lost its 29 LO7 items and 15 SITE rows. Tests: core
`EngineeringMachineLeftoverTests` (the pipenet's colour and its visual, `BlendHSV`, the canister's cell in and out, the SSU's wires, a
flashbang against a bowman headset, the radio's and APC's wires, the mining headset's callouts, a sweep over the types made live); server
`PipeGasAndWiresGameplayTests` (a pipe with plasma sends its colour to a joined player; the SSU's wires window pulses its hack wire),
`ProtocolV102GasColourTests`.

**LO5, the clothing and inventory elements (2026-12-01).** Six elements and a component are live as tg has them: `clothing_dirt`
(pepper spray, sprayed or puffed, and spray paint in the face add up to three levels of dirt to a pepperproof visor's tint, so the
wearer's view darkens through tg's "tint" fullscreen; a helmet over a mask shields it; the dirt overlay on the item and on the wearer;
washing clears it; the gas masks, the space, bio, bomb and radiation hoods), `equipment_bodypart_texture` with the mesh textures (and
the checkered one) whose filters the client's compositor draws on the limbs' textured overlays (the space suits and helmets, the MOD
helmet and chestplate, the bio, bomb, fire and radiation suits and hoods, the atmospherics welding hardhat, the riot and heavy armour,
the bone and drake armour; the beekeeper suit's, which already asked for it), `gags_recolorable` with the spray can's colour menu
(`greyscale_modify_menu/spray_paint`; the glow shoes, the striped dress, the gi and Bubblegum's loot), `attack_equip` (clothing, belts
and backpacks used on another, aimed at the slot's zone out of combat mode, dress them after the item's `equip_delay_other`;
`compare_zone_to_item_slot` translated), `strip_accessible_storage` (the strip menu's "Open" on a worn backpack, belt or wallet opens it
after the strip delay; the client's StripMenu already drew the button), and `update_icon_updates_onmob` on the welder and the jumpsuit.
The cable coil mends broken suit sensors, the clown shoes light matches, the plasmamen's clown gloves, helmet and suit swab clown cell
lines. Live types: the ethereal raincoat, hood and tunic with their trailwarden kinds (an ethereal's colour; their glow is DV12, a
comment), the horrific necktie with its tie spirits and the change name action (their ghost poll, the spawners menu's entry, the
speech only the wearer hears), the monkey mind magnification helmet (its poll, its failures' sparks, smoke and malfunctions), the
pearl necklace (the legs swapped for a cerulean tail while wet). Kept from tg: the necktie's `equipped` compares the mob with a mind,
so only a necktie nobody woke offers itself to ghosts; the spray can's menu opens unlocked (its `New` passes the can on as the base's
`unlocked`). Outside the package's files: the spawners menu took its joinable entries as mobs (`each_cast<mob>`), which a necktie is
not; it reads them as atoms, as tg's `as anything` does. `not-translated.md` lost 27 rows and narrowed five shared ones (the cuffed
item's alternate action, the syndicate monkey row, the germs row, two mood rows); the inventory lost its 33 LO5 items and 19 SITE rows,
and the LO8 and LO10 rows that named these elements were narrowed. No converter change, no deviation. Tests: core
`ClothingElementsTests` (the visor's dirt, its shield and the spray paint, the mesh on and off and its filters, dressing by attack,
the strip menu's reach, the spray can's recolouring, the sensors' repair, the pearl necklace, the monkey helmet, the trailwarden
tunic, a sweep over the types made live); server `ClothingElementsGameplayTests` (pepper on a gas mask darkens the wearer's own
client, the strip menu's Open on a worn backpack, shoes put on another by a click aimed at a leg).

**LO6, the structure and turf elements, the wall clicks, the falling tools and the water (2026-12-01).** A click on the wall a light
switch, a fire alarm, an airlock's or a morgue door's button hangs on reaches the thing (`redirect_attack_hand_from_turf`, with the
fire alarm's "Turn on alarm"/"Turn off alarm" hints fed to the turf's screentips and the doors' drag check as `interact_check`). The
`elevation` element is on the tables (and off when flipped), the racks, the crates (open and shut), the safe, the portable atmospherics
and the reagent dispensers, and the tables give their turf tg's traits (no slowdown or slip, no immersion, whispers carried); a mob's
elevation offset is zero on a solid tile, where the client already stands him on the model's top (DV818, DV154 amended; it also zeroes
the offset of the dense structures already elevated, such as the platform, the space heater, the altar, the barricade and the piano,
which were lifted twice). A crate's tile is a soapbox (`/datum/component/soapbox`). The indestructible all-in-one mainframe blocks the screwdriver and the
crowbar (`tool_blocker`). A shove into a locker shuts the target in or bursts it open on him (`locker_living`), and the knock spell
unlocks and opens lockers and unbolts airlocks (`on_magic_unlock`, its live-partial row gone). The wrench, crowbar, screwdriver, welder,
wirecutters and toolboxes are falling hazards (a fall on a head for force times levels, a hard hat of 15 melee armour takes it). The
maintenance loot crate fills when its contents initialize. Water: what enters is immersed (`/datum/element/immerse`, its mask an inverse
alpha filter, DV819), wetted and put out while it stays (`watery_tile`), a container scoops it (`reagent_scoopable_atom`, salt water on
the beach), deep water slows a swimmer, drains his stamina on entry and every five seconds and drowns him lying or small
(`swimming_tile`, the `swimming` status, tg's clothing weight kept with its `ispath` slip), and the hot spring washes, warms and pleases
a bather (a water hater less) with its pools and waves (the cursed spring's wabbajack too); lava immerses again. The diamond, uranium
(the touch, bump and hulk pulse, passed on to uranium neighbours) and snow walls, the material wall and the meat walls are live. The
shuttle's ceiling: `area_shuttle.place_on_top_react` sets the generate flag and a shuttle landing under open space roofs itself. The
spray can's improvised-coolant slapcraft is registered. Kept from tg: the `closet_empty` spawner opens half its crates before the loot
one registers, so those stay empty. `not-translated.md` lost the 30 rows of these sites and section 7's row is narrowed to the
artificer's wall (cult, group 4); the inventory lost its LO6 items and their SITE rows, section 7 reclassified B (cult) and section
179's wood wall, rust element and rusted plating D (stale, live already). Tests: core `WallClickTests`, `StructureElementTests`,
`FallingToolTests`, `WaterTests`, `TurfElementSweepTests` (and the door click of `PortedTgTests` completed); server
`StructureAndWaterGameplayTests` (a light switch flipped by a click on its wall, a wrench put down over the open space onto a head, a
player swimming in deep water, drawn sunk to another and tired). One pin moved: `BucklingTests`' operating table now elevates its turf.

**LO8, medicine and chemistry (2026-12-01).** Romerol is live (`expose_mob`, `can_infect`): any dose by injection, ingestion, a
patch or a breath, or a touch of a unit or more, plants the dormant `zombie_infection/nodamage` tumour that raises its dead host
as a zombie (the zombified status of SP3); the Romerol surgery grows the tumour and the uplink's Romerol kit is sold (its
`UplinkWaits` entry is gone). The mutation toxins lost their inert-species guard (every species is live, D349): the moth, ethereal,
pod, jelly, golem and the rest transform. The health analyzer reads the husk causes (desiccation, flesh loss, zombification,
mysterious causes, burns, with tg's tooltips) and "Subject died ... ago" (`DisplayTimeText`); the sequence scanner saves a body's
mutations and names them (`gene_scan`, `get_display_name`) and links to the DNA console's research and makeup buffer. A brain hit
by a forceful item fails (`attackby`), feels for its damage, and goes into an empty head (`attack`); the brain mob's emotes in a
processor are live. The cigarette swallowed on a heavy hit chokes (`status_effects/debuffs/choke.dm` whole: mute, breath loss,
the cough loop, the shaking view as a camera shake (DV96), the mood, the flaming ash, the Heimlich and its broken ribs, the
vomit that throws it up); the commoner's art's moods; the lungs throw the bronchodilation alerts; a disabled hand drops what it
holds; fire spreads on a capsule contact; oil blood and every `easy_ignite` holder burn up under a hot tool, a burning shot
or a welder (a decal's own `fire_act` deletes it without the signal, as in tg); the pest killer and the bug spray hurt bugs and kill a small one with a spasm (`bugkiller_reagent`,
`bugkiller_death`); the backpack chemical injector injects its wearer; water wets a hairless hide; the carnivorous blood keeps
the DNA it is mixed with; the CMO's hypospray is live and a steal target. Found done or stale: eye damage into nearsightedness and
blindness, the eye blur (drawn by the game plane's blur) and the face wash were translated already (section 77's vision row kept
only the field of view, C); the lost crew's ethereal, moth and pod corpses roll again by themselves since the species are live
(DV561 narrowed to the quirks and the heretic); the carbon `check_breath` (`carbon/life.dm:145-399`) is dead code in tg (every
carbon is a human or an alien, and both override it): never. Left (not-translated.md section 266): polyjuice's `wabbajack` (the
random transformation, 268 lines shared with the wizard's staff of change) and the Heimlich's samaritan achievement. Tests: core
`MedicineLeftoversTests`; server `EyesAndRomerolGameplayTests` (a hard flash blurs a joined player's view and impairs it; a body
dosed with romerol rises as a zombie in front of another player).

**LO9, the items' suicide acts (2026-12-01).** Every `suicide_act` the inventory named is translated statement for statement
with its message, sound, effect and returned damage type: the toolbox, the box (the head shut in it), the belt, the welder, the
wrench, the screwdriver, the crowbar, the wirecutters, the gas tank (a full one inflates and gibs its holder), the jetpack, the
space helmet (cold air: the freon and a cold), the extinguisher, the pipe fitting (twenty bloody retches), the igniter, the
grenade (eaten, armed), the C4 (with its syndicate cry, `shout_syndicate_crap`, a B row found portable: no antagonist datum
gives "FOR NO RAISIN!!"), the medipen, the cleaner and pepper sprays, the five medkits, the pill bottle, the condiment and the
salt shaker (the name swap), the newspaper (the whiskey), the airlock painter (the lungs thrown up, coloured; tg's call of the
item's generic `use()` that spends no toner is kept), the signaler and the anomaly core (eaten; the signal kills or gibs the
eater), the timer (the holder dies when it runs out) and the medical wrench (the prayer, the light, the servitude overlay, the
dust and the name it remembers). The guardian cannot suicide; the brain mob's suicide messages and its no-damage
`apply_suicide_damage`; `revive` clears the suicide flag (`living.dm:903`). Found missing and translated: the carbon's
`set_suicide` (the brain keeps the flag, which the defibrillator and the head's examine read) and `can_suicide` (no suicide while
immobile), `carbon/death.dm:98-111`. The verb had no way in from the client: the escape menu's leave-body page now has tg's
Suicide button beside Ghost (its server action calls the verb, as tg's; the clown icon over the button is not drawn). Left: the
brain mob's `blob_act`, mech mouse pointer and policy keywords (B, reclassified) and the signaler's beep chat icon (C). Tests:
core `ItemSuicideTests` (a sweep over the 34 translated acts, the wrench, the welder, the signaler, the timer, the medical wrench,
the extinguisher, the guardian and the immobile body, the brain flag and the revival, the brain mob); server
`SuicideGameplayTests` (a joined player with a wrench suicides by the escape menu: a bystander reads the wrench's line and the
body dies).

**LO10, the cuffable items (2026-12-01).** A pair of handcuffs used with the right click on a cuffable item binds it to the other
wrist after the cuffs' time (`datums/elements/cuffable_item.dm` whole: its examine-more hint, its "Cuff to your wrist" screentip,
the refusals of a second item on a wrist and of an item cuffed to another); the `cuffed_item` status effect
(`datums/status_effects/cuffed_item.dm` whole) slows the arm's clicks by a quarter, blocks storing the item, shows the item and the
cuffs on its alert (a click on it, the examine link of the item or of its owner, or the strip menu's "remove_item_cuffs" takes the
cuffs off after one and a half times the cuffs' time, twice that for another), and ends when the item, the cuffs or the arm is
gone (a limb swapped by surgery passes it to the new arm). A cuffed item that leaves the hand stays with its owner through
`chained_together`: a leash, a tug and a "chain" beam on the item on the floor, or on a thief who picks it up (who is chained to
the owner). Live on every tg host: the briefcase, toolboxes, medkits, the lockbox, the basket, the crutch and the white cane, the
shields, the chair item, the plushes, the sabres, the cutlass and its old kind (with which `claymore.dm:55-79` is live), the
flashlights with a closed handle, the transfer valve, the drill, the talking chainsword (with its butchering), the bucket, the
jerrycan, the mug, the gold and silver cups, the mauna mug and the pet carrier (section 114's row); the energy cutlass and the stove
already added it. Kept from tg: a stun or a knockdown drops what the hands hold (`handle_fall`, `on_handsblocked_start`) and a shove
knocks an item out of a lying hand, so a cuffed item is not kept in the hand through these: it is chained to its owner instead; the
examine-more hint's `length(held_items) < 0` is never true. Left: the collar bomb's element waits with its type (traitors, D333,
section 209's row narrowed); the highlander claymore stays section 206's row. `not-translated.md` lost 13 rows (sections 1, 46,
54, 67, 107, 112, 114, 115, 136, 137, 192, 211, 217) and narrowed seven (sections 10, 77, 106, 110, 206, 209, 230); the inventory lost its 26 LO10 items and 10 SITE rows.
No converter change, no deviation. Tests: core `CuffedItemTests` (cuffing, the stun and the shove with the chain and the thief,
the alert's click, the strip menu, the refusals, the end on the item's destruction, a sweep over the hosts); server
`CuffedItemGameplayTests` (a joined player cuffs a held briefcase with a right click, his client draws the alert with the
briefcase and the cuffs, a stun and a shove leave it chained, the alert's click frees it).

**LO11, the chaplain (2026-12-01).** The null rod's forms are whole: the claymore, the high frequency blade, the tribal knife and the
nullblade stab with the point on a right click (`alternative_sharpness`, the force less three); the high frequency blade, the
armblade, the tribal knife, the chainsaw hand and the vorpal scythe butcher; the staves, the bo staff, the pitchfork, the egyptian
staff, the spear and the scythe are walking aids, and a waddling aid (the crutch) makes its user waddle (`walking_aid.dm:91`); the
war hammers tap knees; the chainsaw hand takes the arm's place when picked or held (`make_item_prosthetic`, the `mounted` in-hand
state); the pride hammer passes its wielder's reagents to the victim three times in ten (`datums/elements/chemical_transfer.dm`
whole, DV838). The possessed blade polls the ghosts for its spirit, a shade inside the blade that names itself and speaks, and a
bible exorcises it (`datums/components/spirit_holding.dm` whole; DV839, and DV841: the polled ghost's key moves into the shade). The carp-sie plushie blesses a priest with the carp's
friendship (`datums/components/faction_granter.dm` whole). The sinister shard conjures the vorpal scythe, which bites a reaper who
sheathes it hungry, is sated by a hit and empowered by the death knell (a right click on a head: the beheading, the haunted head
of a mindless victim, the morbid reaper's mood; `chaplain_vorpal_scythe.dm` whole, DV840). Found stale: the psyker's psychic wall
(`psyker.dm:390`) was live already, with its forcefield. Left (not-translated.md section 269): the holy skateboard form, a
skateboard that waits for the skateboards and their riding (LO18). Tests: core `NullRodFormsTests`; server `NullRodGameplayTests`
(a joined chaplain picks the possessed blade from the radial, an observer becomes its spirit and speaks to him, he cuts a dummy,
then picks the war hammer from a second null rod and hits with it).

**LO12, NtOS and photos (2026-12-01).** NtOS's PNG files are live (`file_system/image_file.dm` whole): a photo clicked on a PDA is
scanned into one (`computer.dm:985` `photo_act`), the PDA's Camera app takes, names, saves and prints a picture
(`programs/maintenance/camera.dm` whole, its NtosCamera window and the circuit component of `wiremod/components/action/camera.dm`),
the virtual pet's photos and the portrait printer's paintings become image files, and the file manager copies them to and from a
disk and prints them (`file_browser.dm` whole: `GLOB.print_types`, the photo paper sizes and the canvases, `try_print`, its print
dialog in NtosFileManager): printed whole, the photo is the source's own picture; otherwise a white printout with the image laid on
at the chosen offset. NanoPaint (`programs/nanopaint.dm`, `data.dm`'s paint project, the workspace's `to_icon`) opens, edits and saves
projects and PNGs in its NtosNanopaint window (the layers laid over each other, the pencil, eraser, bucket and eyedropper, undo and
redo, the New, Open, Save As, confirm and error dialogs). The restock tracker (`restock_tracker.dm`, NtosRestock), space betting
(`betting.dm` with `/datum/active_bet`, NtosSpaceBetting) and the flashlight's colour picker (`computer_ui.dm:172`) are live. The
messenger attaches a stored photo, shows a message's photo and previews it (tg's ChatScreen photo parts; the image files' asset name
leads to the image's resource). The detective board shows its evidence photos; a record made from a photo shows the photo in the
records console's preview; a person watching a security camera reads a paper held up to it (`carbon.dm:141`; the AI's link of
`ai.dm:501` located nothing before and works now too); the round-start command report's paper shows tg's Nanotrasen logo (the icon
converter copies `icons/ui/logos/nanotrasen-logo.png`; the paper's page and browse pages draw an `<img>` of a plain icon PNG).
Deviations DV842 (the photo paper at 64 pixels a metre, the server-drawn printout, the records' preview scaled to a tile), DV843
(an image file waits for a photo's image still being rendered; a picture's asset is its resource), DV844 (`to_icon` as a server
PNG) and DV845 (the logo's path). The command report's printout row (section 73) was stale: `send_message` already printed it.
Kept from tg: the camera app commits an edited name only when its file could not be stored (`camera.dm:160`), so a saved file keeps
the picture's own name and the edit waits for the print. Left: nothing of LO12's rows; a silicon's photo attachment
(`messenger_program.dm:324`) stays with the silicons' camera. `not-translated.md` lost 13 rows (sections 20, 73, 74 four, 80, 103,
136, 164, 170, 198, 233); the inventory lost its 17 other LO12 items and the logo's Deferred site, and section 73's row is marked
stale. No converter change. Tests: core `NtosImageFileTests` (a scanned photo waiting for its image, the disk copy and the prints,
the printout's pixels, the camera app, the messenger's photo, the records' preview, the restock data, a sweep over the types made
live) and `PaperThroughCameraTests`; server `NtosPhotoGameplayTests` (a joined player scans a photo into his PDA and prints it from
the file manager's window; the restock tracker's window lists a half-empty vendor) and the client's `NtosWindowsTests` (the
messenger's photos, NanoPaint) and `PhotoClientTests` (a page's logo picture).

**LO13, service (2026-12-01).** The custom vendor (`modules/vending/custom.dm` whole): an ID swipe links it to its owner's
account (and unlinks it), the owner loads items that carry a custom price through its compartment (the hologram, the stack and
the unpriced item refused with its spoken line, twenty at most), the products are keyed by tg's item hash (name, price, type) and
drawn in tg's Vending window from the stored item's sprite (DV846), a buyer's account pays the owner's at the owner's price with
the vendor's thanks and the bank card's message, the owner takes his own stock for free, the departmental card is refused, an
unlinked vendor taken apart puts its stock in its canister (and a canister refills a new one), a linked one taken apart with a
crowbar warns and blows up; the greed sect's consecrated vendor (its rite spawns it live now) and the indestructible one; the
admins' subtype vendor (`vending/subtype.dm`) and the museum's hotdog vendor (`museum.dm:162`). The tattoo kit and the tattoo
component (`datums/memory/tattoo_kit.dm`, `components/tattoo.dm`): a memory chosen in a list is engraved on the selected limb after
five seconds, shown in the limb's examine and, uncovered, in its owner's, the limb counting as art; toner refills it. The spray
can's paint in a face (the face decal, on suicide too) and its restyling of a robotic limb by tg's radial of the four augment
styles; the crayon outline of a non-human copies its overlays; the crude shuttle blueprints' crayon check. The dart insert
component (`components/dart_insert.dm` whole): a pen or a syringe pushed into a modified foam dart rides in its projectile with
its overlays and its damage, speed, wounds and embedding, comes out by using the dart in hand and follows the dart a projectile
drops. The holographic fish join the holodeck's spawned list (derezzed with the program, the suicide's user too); in Moth Week the
uncalibrated teleporter makes a moth; the chapel's robes, hoodies and holy armours (`chaplain_costumes.dm` whole: the suit
storage list, the armours' rustle and limb textures; the holodeck's chapel court has them live); the walking pine tree
(`basic/tree.dm`: its oxygen, its knockdown). Found done already (stale): the morgue's creamatorium, the calendar's holidays, the
bat's and the poster's April Fools' odds, the glowshroom's acid, the gene's reagent name (read from the type, DV309), 69 of the
70 arcade prizes (the wheelys are LO18's). Left: the runic vendor (4: the wizard), a tray's hunter spiderlings (4: the spiders)
and the jungle's seedling (3: creatures). `not-translated.md` lost 9 rows (sections 11, 101, 106, 117, 119, 137, 199, 244, 247)
and narrowed three (sections 103, 119, 183); the inventory lost 14 LO13 items, reclassified three as stale and two as blocked.
No converter change; DV846. Tests: core `ServiceTests` (the custom vendor linked, stocked, bought from at the owner's price,
taken back free and emptied into its canister; a tattoo engraved, shown and hidden by a jumpsuit; a face sprayed and a robotic
arm restyled; the blueprints' crayon check; a syringe in a foam dart and out; a sweep of the live types); server
`CustomVendorGameplayTests` (a joined player stocks a custom vendor and another buys from its window drawn in her client, then a
spray can paints her face in both clients).

**LO14, station life and cargo (2026-12-01).** The radioactive nebula's system (`controllers/subsystem/radioactive_nebula.dm`,
`datums/components/radioactive_exposure.dm`, `game/machinery/nebula_shielding.dm` whole, the spawn immunity of `buffs.dm:610-626`):
what drifts in the nebula glows green (a drop_shadow filter the client draws), a carbon in it gets the radioactive area alert and an
exposure that irradiates it on tg's chances, the engineers' shielder spends power and breathes tritium for four levels of shielding,
the care package drops an emergency shielder that blocks it all for ten minutes and blows; the trait joins the random pool. Ian's
Adventure gives him two extra lives (`components/multiple_lives.dm`), the cybernetic revolution hands every job its organ.
`SSwardrobe` is tg's whole but the admins' speed test (row, section 272): the job outfits' (`get_types_to_preload` of `/datum/outfit`
and `/datum/outfit/job`), the species' and the belts' items are canonized, stocked in the lobby, handed out by `provide_type` with
their organ and survival box callbacks, inspected, and the preference dummies' organs and items go back to it (DV850: a world without a
station map stocks nothing). The flatpacker (`game/machinery/flatpacker.dm` whole) takes a board, the materials of its parts and the
components to insert by hand, and packs them after its time with tg's bar flick and sound; its Flatpacker window is drawn (DV851: the
board's machine is its icon and state). The mail sorter (`modules/vending/mail.dm` whole) takes envelopes and mail bags, ejects one,
dumps them or sorts out a department's with its lights and sounds (tg's slot slip of `check_sorted` kept). The cargo packs' own fills:
the livestock's extra animals, cat and corgi variants and stasis crate, the dumpster corpse, the mafia pack, the shuttle air upgrade
with the flaps' landmarks, the costume crate's clown tank, the toy, card and sticker crates, the Christmas gifts, the pizza crate's
infinite box, bomb and romerol, the raw anomaly cores' packs. The RCD's ore silo link (`RHD.dm`; DV852: the silo's log names the typepath material tg's log runtimes on), the flat satchels under the floor
(`minor_mapping.dm:63`), `GLOB.tool_items` and the consistent human's "John Doe". Left: the gimmick assistants' skateboard, wheelys
(LO18) and wand of nothing (4: wizard). Tests: core `StationLifeCargoTests`, server `FlatpackerGameplayTests`.

**LO15, the creatures and their AI (2026-12-02).** The AI's leaves are live: the instrument behaviours
(`generic_behaviors/setup_instrument.dm`, `play_instrument.dm`, `keep_playing_instrument.dm`; the vibebot plays its song on a piano,
a mouse finds a synthesizer on the floor and plays it), the targeted-ability leaf (`hunt_target.dm:76`, its pet command; the
festivus pole, its only user, is live), the ventcrawling behaviours with their nearest-vent targeting, and the targeting strategies
of the hydroponics (beamable, sniffable, treatable), the befriendable cultist and the finished stove. The paws: a monkey's paw opens
an airlock and drags what it pulls onto a floor (`airlock.dm:883`, `floor.dm:100`), an animal claws an airlock after its shock check
(`airlock.dm:878`). Cayenne carries the nuke disk in her mouth and shows it (`nuclear_bomb_operator.dm` whole, `carp.dm:250`); a
creature's spent casing fades after 30 seconds (`ranged_attacks.dm:96`); the mothroaches flee a damaged wardrobe (`wardrobes.dm:37`);
the edible mobs feed a biter (`consumable_mob.dm` whole); Keeki the cake cat regenerates and decorates the donuts beside her when she
spins. The players' creatures: a pAI card slotted into a bot with its panel open uploads the pAI into the bot, and the bot ejects it
(`_bots.dm:697`, `:738`); the butter bear, the cake cat and the bread dog crafted from a brain with a mind are played by that mind
and may be renamed (their `on_craft_completion`); the regal rat tears posters down (`poster_tearer.dm` whole); a spider pulls and
pushes canisters and dispensers slowly (`nerfed_pulling.dm` whole); a lightgeist dies when its player ghosts out of it (DV854: tg's
override reads the Ghost verb's return value, always null since the verbs went through SSverbs, so tg's never dies). Found done
already: `cliff_walker.dm` (gaps C4) and a player mob's full auto (the client sends MouseDown before each click; the click catcher
branches stay with section 139). The bots' pAI slot and the vibebot's song were LO17's Deferred sites, done here because LO15 names
them: their rows are marked stale. Left: the minebot's sentience upgrade (`minebot_upgrades.dm:40`): the minebot itself is inert and
comes with Lavaland (LV1-5, D353), its row reclassified B. Kept from tg: an animal at an electrified airlock is never shocked
(`electrocute_mob` shocks carbons only); the pAI eject's inverted mind check (`_bots.dm:743`). `not-translated.md` lost 18 rows
(sections 104, 108, 109, 110, 111) and narrowed two (Cayenne's tacmap, the minebot); `live-partial.txt` lost the four paw and
crafting rows; the inventory lost 20 LO15 items and reclassified six. No converter change. Tests: core `CreatureAiBehaviourTests`
(the instrument plays a song, the targeted ability is used, the vent and hydroponics strategies, a sweep), `CreatureLeftoverTests`
(the paws on an airlock and a floor, the bear at a shocked airlock, Cayenne's disk, the casing, the wardrobe, the edible mobs, Keeki)
and `PlayerCreatureTests` (the pAI in a bot, the lightgeist's ghost, the three crafted mobs, the rat's poster, the spider's pull, a
player trooper's full auto, a sweep); server `VibebotGameplayTests` (a joined player hears the vibebot play) and
`MonkeyPawGameplayTests` (a player monkey opens an airlock with its paw).

**LO16, bodies and species (2026-12-02).** The instability meltdowns' transformations are live: corgize and crabize
(`transform_procs.dm`), the slime meltdown (its toxin in the blood does nothing, as in tg) and the organ vomit that animates the
organs it throws (`animate_atom_living` of an item, a gun, a head, an arm, a leg; the gun mimic came with it); the plasma fist's
apotheosis makes a plasmaman, the replica pod grows a pod person with the donor's look and a random chemical blood type, monkeys
carry the monkey gene and radiation's random mutation lands. Telekinesis reaches filing cabinets (a random paper at range; the
security and medical cabinets file the crew's records first) and walls (a no-op, as in tg); the loot panel, tgui's distance check
and `can_interact_with` ask the real telekinesis gene. A cut-open limb is butchered into meat with a skeleton limb left in its
place, a pinned victim's throat can be slit (the neck slice status effect), the bloodletter stacks its bleeding, and the human's
`check_block` runs every worn and held item's `hit_reaction` (held shields and swords block, the balloon vest pops, the durability
suits wear). The wing emote opens and closes wings that have an open sprite, an ink kiss puts the ink spit on its cooldown, the
golem's gibtonite fist launches the primed ore and its bluespace knot teleports it near where it points; the golem shell is
finished with ten sheets of a golem's mineral into a shell a ghost takes (a free golem gets that mineral's buff and the hazard
area that keeps it home off the station, the adamantine one the radio cords, a servant golem serves its creator; the charged
adamantine extract makes a servant shell); the gelatinous cube devours what it pulls and speeds up, the Sholean grapes fire
mending globules and wrap a pulled person in a healing gel cocoon, both with their nutrition HUD. Stale: the hulk's punch on the
turret cover (done before), a moth's burnt wings softening no fall (`moth_wings.cs` already), the animals' emotes (all live, pure
vars). Reclassified B: the organs still inert are only the antagonists' 24 (16 abductor glands, 7 heretic corrupted organs, the
slaughter demon's heart; D333), the species' own are all live. Deviations DV858 (the random chemical blood type keyed by its own
id) and DV859 (the organ vomit removes the organ from the victim; tg passes the meltdown datum). Kept from tg: `butcher_limb`
checks the limb's own consciousness (always the slow case), `dismember` puts the wound type in the silent slot, the neck slice's
`do_after` precedence, the gelatinous cube's consume action registering its death signal on a null owner (a dying cube does not
drop its meal), the gel cocoon's message naming the ooze twice, and the adamantine extract handing the species in the creator slot
(its servant shell has no owner). No converter change. Tests: core `BodyTransformationTests`, `TelekinesisButcheringBlockTests`,
`EmotesGolemsOozesTests` (each with a sweep over the types made live); server `TransformationGameplayTests` (a joined player's
corgize meltdown: the client follows the corgi) and `TelekinesisGameplayTests` (a paper pulled from a cabinet at range).

**LO17, exosuits, bots and the AI (2026-12-02).** An intelliCard uploads its AI into an AI-compatible exosuit (the Ripley MK-II and up:
tg's MK-I is neither AI nor MMI compatible) and takes it back out through the open maintenance panel; the AI drives it with its
movement keys and its eye rides inside (`mecha_ai_interaction.dm` whole). A malfunctioning AI with the domination module seizes an
occupied exosuit its cameras see, throws its pilot out, leaves an inactive core behind and goes back to it when it leaves
(`ai.dm:476`, the malf modules' domination). An MMI pilots an
exosuit and the Odysseus (`mecha_mob_interaction.dm:63-110`, `odysseus.dm:25`); a wreck keeps its AI behind a recovery beacon until a
card recovers it (`mecha_wreckage.dm`; DV862: `mmi_moved_inside` returns TRUE; DV863: a gibbed AI is not handed to the wreck). The
chassis are built from their limbs in any order (each one a "+o" overlay) and then step by step along their construction paths
(`datums/components/construction.dm`, `mecha_construction_paths.dm` whole: 19 component types live), each step drawn with
mech_construction.dmi's state and played with its tool's sound, the H.O.N.K.'s horns honking; a mech built so carries
TRAIT_MECHA_CREATED_NORMALLY for the scanning experiments. The Odysseus' syringe gun fills each dart from its own store, one
syringe's volume at a time (`syringe.dm:35`), and the mounted taser's tase draws on the chassis' cell and lets go when the chassis
ejects or its equipment is disabled (`stun.dm:155`). Riding the ED-209 and the MULE (`ed209.dm:58`, `mulebot.dm:74`) moved to LO18:
they wait for the `ed_bot` and `mulebot` riding components. The bots' pAI slot and the vibebot's song came with LO15. The dev
`pilot` command uploads an AI into the mech beside it. Tests: core `MechPilotTests` (5), `MechConstructionTests` (11), `MechWeaponsTests`
(2); server `AiMechGameplayTests`, `MechConstructionGameplayTests`.

**LO18, vehicles and riding (2026-12-02).** Every ridden vehicle of tg but the admin speedwagon is live, in three parts. The
wheelchairs (`wheelchair.dm`, `motorized_wheelchair.dm`): the hand-pushed chair rolls at its rider's hands' pace (one hand at half
speed), draws its armrests over him and folds into an item; the gold one; the motorized one drives on its cell at its servos'
speed, opens its panel to a screwdriver, takes the emag's bomb (set off when it hits a wall or someone) and throws its rider off
when it hits something too fast; a desk bell rings on one (the
bell's action) and a TTV rides one; the paraplegic meltdown leaves a chair and `put_in_wheelchair` sits the cerulean in one. The
scooter, the skateboards, the hoverboards and the wheelys (`scooter.dm`, `skateboards.dm`, `shoes/wheelys.dm`): the ollie hops
onto a table or rail to grind it with sparks and the kickflip flips the board into the hand, both with their stamina costs and their
crashes; the hoverboards fly over solid ground (the holy board as the null rod's form), the wheelys, roller skates and ski shoes pop
out as a vehicle under their wearer, the holodeck's skate park board lives in its program; the station traits' skater gear and the
arcade's hoverboard prize came with them. The bicycle (`bicycle.dm`), fried for good by the tesla's or the supermatter's zap and
welded back while it is not; the speedbike (`speedbike.dm`), flying through space with its cover over the rider and its trail;
the golf cart (`cars/golfcart/`), a two-tile vehicle whose bed follows it and backs up at half speed, runs on a lead cell or, with
a V8 engine wrenched and welded under its hood, as a hotrod that flings who it hits and runs over who lies in its way (with its
blood trail), carries a crate or two passengers on its bed (kicking out of a crate drops it), and comes as a parts kit screwed
together in seven seconds. The bots' riding components (`riding_mob.dm` `mulebot`, `ed_bot`, `ed_bot/nukie`) close the MULE's and
the ED-209's deferred sites: a mob loaded on a MULE rides 12 px up on its platform, an ED-209 lets a rider on only while it is on
and emagged (the operatives' one, its own faction). Kept from tg: the ollie's and failed kickflip's bang played at the action
datum (no turf: silent), the scooter's own pixel offsets overwritten at once by its riding component's, the wheelchair bell's
cooldown keyed by its var's name, the golf cart's alt-click telling a non-rider to sit down for the key before popping the hood.
The generator types the golf cart's cell as a path, so the cart is in hand mode (its constructor kept in `golfcart.cs`); tg's
`vector()` offsets are tuples and number lists. No deviation, no converter change. Left (`not-translated.md` section 276): the
gold chair of `put_in_wheelchair` and the tram surfer award (the achievements, D332); the speedwagon's riding waits with the cars
(B); the human riding is the fireman carry's (LO26) and the leaper's waits for the jungle mob (B). Tests: core `WheelchairTests`
(5), `SkateboardTests` (7), `GolfCartAndBikesTests` (8), each with a sweep over the types made live; server
`WheelchairGameplayTests` (a joined player drags himself onto a chair and drives it with his keys) and `SkateboardGameplayTests`
(a kickflip through the HUD button; the holodeck skate park's board).

**LO19, combat and items (2026-12-02).** A shot that hits a man holding a grenade can set it off (15 %, a damaging projectile,
not stamina) and bursts a held flamethrower's tank; the C-20r and the WT-550 take a knife as a bayonet and stab with it; the kinetic
accelerator's bolt and the blown kiss are parriable projectiles (only the style meter, not ported, grants the miners' parry); a hitscan
tracer that turned off a floor or ceiling draws each segment with its own line (`ShotGeometry.MarkPoint`). The trapdoor is whole
(`datums/components/trapdoor.dm`: the remote links a trapdoor within four tiles, drops it open to the level below, shuts it after five
seconds unless autoclose is off, a lattice jams it, a conspicuous one shows its black border; the parts kit and the mapped placer);
the flasher button flashes its id's flashers; a jammed laser pointer blinks its user or itself away; a machine remote keeps its
machine's window interactive at any range. A welder rigged with plasma blows up when switched on; a CQC user twists a touch spell
back onto its caster; an item swung at a mess in combat mode stops there; the living duffel bag carries the curse of hunger
(`curse_of_hunger.dm`, `elements/cursed.dm` and the cursed item AI whole: the bag sticks, makes its wearer clumsy and peaceful, eats
the food it holds or he carries, bites him when there is none, and lets go, vomiting, when poisoned food has made it sick twice); the
spess knife is whole (its radial unfolds a knife, screwdriver or wirecutters, now and then the wrong tool); the carpskin bag and the
Easter basket have their storage kinds, and the storages' numbered view gets its entries (`datums/numbered_display.dm`, inert
before: a numerically stacked storage listed no samples). Stale: the crate mimic's loot, the puzzle plates, the table slam signals
(the table smash element sends them; a CQC slam breaks the table), the snail shell, the music tape box and the Easter basket among
the storage types outside `items/storage/`. Never: tg's casing `spread()` (`_firing.dm:99`, nothing calls it; our reworked 3D spread
is kept). Left in not-translated.md section 277: the wizard's duffel bag curse spell, the fantasy affix of hunger, the heretic's
curio and void cloak pockets, the poster boy's box. No deviations (DV870-DV873 unused), no converter change. Tests: core
`CombatItemLeftoverTests`, `TrapdoorTests`, `MachineButtonLeftoverTests`, `ItemAndStorageLeftoverTests` (each with a sweep over the
types made live); server `HeldGrenadeAndBayonetGameplayTests` (a shot held grenade detonates, a bayonet fixed to a rifle).

**LO20, the world and effects (2026-12-02).** The cargo shuttle obeys trade blockades (`SSshuttle` registerTradeBlockade,
clearTradeBlockade, checkTradeBlockade: a blockade strands it with tg's console message; the pirates' scrambler that raises one waits
with the pirates). The dead hear the evac called and recalled (`shuttle.dm:392`, `:467`). The cryo cell passes an explosion to its
occupant and lets go of it on a z-level change (`cryo.dm`); the radar tower and the consoles imprint their GPS signals
(`mining_weather_monitor.dm:77`, `_computer.dm:121`). An alternate appearance copies its target's overlays when asked to, and one shown
to everyone alive gives the ghosts a half-transparent version (`alternate_appearance.dm:117`, `:126`, `:159`; `basic/observers` live).
The dimensional anomaly's disco theme lays light floors each of a random colour and the meat and pizza themes put their material on
what they change; the pyroclastic anomaly polls the ghosts and leaves an enraged red or orange slime played by the volunteer, with its
antagonist datum (`pyro_slime.dm` whole). Mother follows her hallucinator on a leash and the fake shuttle alert reads as the real one;
overlay lights send their applied and removed signals to themselves and their holder (DV874: a delusion's image keeps the masks off,
the client draws the light); the detective scanner notes that a transforming item changes state. Zoomed views see further (D361): the
farsight mutation zooms like binoculars (tg's view growth, 1.2 for `setTo(1)`, through `ViewZoom`), and while any zoom is up (farsight,
binoculars, the scopes) the client draws its distance fog and far plane back by the zoom (capped at 2.5) and the server widens the
viewer's interest radius alike (DV875; `client_procs.dm:591` stays DV349). The status alerts are posted from a virtual speaker and the
status signals from tg's own senders, the radio taking any datum as its source as DM does. The lights-off helper finds its switch with
`locate() in` its area. The virtual domains' terrain and props are live: the abductor ship's plastitanium windows, the pirates' jungle
rock, the Syndicate hull that refuses the RCD, the wasteland dirt (`planet.dm` whole), the claw hammer, the old computer, the broken
television, the tomato smudge, the damaged window helper, the Blood Geometer poster, the signposts with the salvation signpost's way
home (`houlihan_teleport.dm` whole), and the meateor's fluff with its lit, blinking beady eyes (`meteor_eyeball.dm` whole). The escape
shuttle's barmaid holds the captain's access and is invulnerable while aboard (`area_based_godmode.dm` whole; the bardrone that also
uses it waits with the special shuttles, section 240). The polar bear's biopsy gives the bear's cell line; the ordnance experiments and
the greenscreen were done already; tg's unit test `mouse_bite_cable.dm` is translated. Left: the staff of the honk and the Cards
Against Spess decks on the domains' maps (the wizard; the recreation row). Tests: core `CryoAndGpsLeftoverTests` (4),
`WorldEffectsLeftoverTests` (8), `DomainPropsLeftoverTests` (7), tg's `mouse_bite_cable`; server `TradeBlockadeGameplayTests`,
`FarsightGameplayTests`, `ScopeZoomTests`.

**LO23, the ported antagonists' leftovers (2026-12-02).** In three parts. The last steal targets and objectives: the supermatter
sliver is scraped off the crystal with the supermatter scalpel, carried in the tongs (anything else it touches turns to dust with
it) and sealed in its bin, which completes its steal; a carded AI completes the functional-AI steal while it lives; the black box
and the CMO's hypospray are found by theirs; the destroy-the-AI objective targets the station's AI (`objective.dm:866-897`,
`objective_items.dm:539-613`, `theft_tools.dm` whole). The syndiCard (`aicard_evil.dm` whole) brings a ghost in as the
operatives' AI and its upgrade disk widens the AI's reach; the nukeops uplink shows both. CRAB-17 (`crab17.dm` whole): the phone
calls the market down on its landing zone, the checkout machine unfolds and drains every crew account into its own until it is
destroyed or its time is up, printing the money and paying out a swiped ID. The collar bomb (`neck/collar_bomb.dm`,
`wires/collar_bomb.dm`): it locks on a neck, and its button or a pulsed wire counts five seconds down and takes the head off.
Brainwashing (`brainwashing.dm`): global `brainwash()`, the brainwashed datum with its AntagInfoBrainwashed window (it serves the
hypnotized victim too), reached by the brainwash surgery, the implant chair, the lobotomy and the organ repair's brain surgery.
The weapons and the small leftovers: the ballistic harpoon gun's lore; the Ansem/SC, whose right click fires its underbarrel
SC/FISHER and whose blows and throws disrupt lights; the bioterror dart with its five toxins; the ball of ants; the infected AI
module (`AI_modules/hacked.dm` whole: a traitor makes an AI, or the first one linked to a core law rack, a malfunctioning AI serving
them, with 50 more processing power, and the board breaks); the meteor roundstart ruleset (weight 0 as in tg) starts the meteor
mode controller; the No Escape beacon's black hole (`shuttle_events/blackhole.dm`): a minute more of flight and the Orion Trail
announcement, its chance climbing while the powered beacon rides the escape shuttle and falling otherwise; the snowflake drone's
camogear hat and mask (undroppable, random at first) swap into each other and randomise every look (`chameleon_drone.dm` whole);
the radio recipes (the radio gloves and the black market uplink) keep headsets and intercoms out; a muzzled caster's shouted or
whispered spell fails with its garbled invocation and a two-second cooldown (`muffles_speech.dm` whole). Stale on arrival: the
plasmaman operatives' outfits and the CMO's hypospray. The emag row is recounted: five inert types keep an `emag_act` (the
sleeper's is LO27's, the clown car's waits with the cars, the magical energy cannon's with the wizard, and the fat sucker and the
luxury shuttle's scanner gate are portable machines, a new A row); the client's chameleon flicker under an EMP is a client bug
(B, interface). Deviations: DV878 (the syndiCard's AI is made on the card's turf, not in nullspace), DV879 (a market whose phone
user is gone still drains), DV880 (the No Escape black hole spawns at most once a process, skipping tg's runtime). Left (`not-translated.md`): the abductors' implant (B, group 4). Tests: core `StealTargetsTests` (7),
`Crab17Tests` (3), `CollarBombTests` (3), `BrainwashingTests` (3), `AntagonistLeftoverItemsTests` (9), each with a sweep over the
types made live; server `BrainwashSurgeryGameplayTests` (the directive typed into the surgery shows in the victim's window) and
`Crab17GameplayTests` (the market drains a joined player's account, its overlays reach the client, the cash is printed).

**LO25, fantasy affixes (2026-12-02).** The fantasy component is live (`datums/components/fantasy/` whole): an item's quality, rolled
by tg's weights or given, raises or lowers its force, throw force, wound bonuses and tool speed through `modify_fantasy_variable`
(`items.dm:1851-1895`), puts +N or -N after its name, and its affixes add words and components: the 9 prefixes (with the igniter, soul
stealer and chain lightning they need) and the 11 suffixes (with the summoning, MIRV and curse of polymorph components, the curse
announcement and its outline, the slow-click element and its status effect). A mythril item rolls its own and keeps its bonuses
against other magic (`basemats.dm:541`, `:547`); the cosmetic suffix's glow (`unusual_effect`, particles at +15) and the curses'
outlines are drawn by the client. Every item's own bonuses are live: storage's slots and sizes, the grenade base's blast with C4's, the
flashbang's and hypnotic grenade's range, the chem grenade's threat scale, the clusterbuster's count, the gloves' conductivity, the
handcuffs' speed, the armor's slowdown (its wearer is updated at once), the containers' volume,
the mop's speed and the magic guns' charges; the ID card's (and the other items' that came before) were translated already. tg's
quirks are kept: storage's -15 branch is never reached after the -10 one, venomous', the curses' and the insulated gloves'
`RemoveElement` without arguments leave the venom, re-announce and keep the gloves' fishing malus, the curse announcement puts "The" before an improper name, the click-delay slows stack.
DV886 (the bane suffix's check as a callback) and DV887 (summoning picks only written mobs, as DV25). The dev command `fantasy WHO|ID|X
Y Z QUALITY [AFFIX]` stands in for the admin's Add Fantasy Affix. Left (section 281): that view variables entry and the wizard's RPG
loot event; the curse of polymorph's transformation waits for the wabbajack (section 266). Tests: core `FantasyAffixTests` (11),
`FantasySuffixTests` (10), `FantasyItemBonusTests` (11, with tg's unit test `modify_fantasy_variable` over the item types that
declare their own bonuses); server `DevCommandTests`.

**LO24, the legacy skeleton stubs sweep (2026-12-02).** `not-translated.md` section 77's two catch-all rows are closed: the 51
`not in M2 (...)` stubs from the first port of the mob tree (the row said about 85) and its "the rest" row, each checked against
the code. Translated (tg's procs whole): the carbon's accident with a held item (a slip drops it), throwing up a bite without a
stomach, the footprint sprite (with the human's), touching acid and burning things, the hand of a held item, the scars' save
string and loading, the full copy of a human, the item heal of a limb (sheets and cable mend robotic limbs), the death log's
reagents readout, the skeleton, the slap's glove, the relic mobs' count, a gas mixture's string; the camera tracking
(`can_track`), the error room, escaping a storage (with the human's), the experience list (with the human's and
`GLOB.exp_specialmap`), the tram's slam (it smashes plating and lattices and hurts the chest), the ominous nosebleed (with the
carbon's, which was missing), a shot's block (`block_projectile_effects`: the matrix taunt skillchip reaches it, so section 34's
row closed; blocking.dmi's overlay with a fwoosh) and the painful scream; then the bags' collection (`handle_mass_pickup`,
`collect_on_turf`, `collect_on_turf_loop`: a trash bag or satchel clicked on a pile collects it, or only its type, with a
rustle), the role policy texts (`LoadPolicy` with `safe_json_decode`: `get_policy` was live and read nothing; a class B row of
the interface group, done here because its reader was live), the skittish element (a running mob with `TRAIT_SKITTISH` dives
into a locker it bumps and shuts it) and the blood of slimes, plants, lizards and robotic mobs (`get_bloodtype`). The rest of
"the rest" was ported since by other work (stripping a worn storage, attack_equip, hats on helmets, the candle, cooking, the
anomaly cores' signalers, ethereals, suit sensors, the wardrobe). Left, in section 280: saving the persistent scars (B,
persistence), the wabbajack (B, the wizard), looking up and down (C, DV882: the first-person camera's pitch), the three
admin_give procs (B, admin VV), the quirks and personalities (B, D359), the carbon `check_breath` and `handle_suffocation` (C,
dead code in tg), the fireman carry and piggyback (B), the blackbox's manifest reports (C, the SQL database); the tutorials and
the revival's taskbar flash keep their rows. Deviation DV882 (DV883-DV885 unused); no converter change. Tests: core
`MobEarlyStubTests` (25 facts, seeds 17201-17225) and two in `ConfigurationTests` (the policy loaded, a broken policy file).

**LO27, the sleeper (2026-12-02).** `game/machinery/sleepers.dm` is translated whole: the parts set the chems (the servos' tiers of
`possible_chems`), the dose cap (`20 * efficiency`, the matter bins) and the minimum health below which only epinephrine is given;
the door opens and shuts with the `-anim` flick and greets the occupant, the occupant resists or moves out, an EMP throws him out,
the maintenance hatch needs the pod shut and empty, the wrench turns it and the crowbar pries it; the emag scrambles the buttons
(each injects another of the pod's chems, and the window warns now and then). The syndicate, Nanotrasen (fully upgraded and
self-controlled), old and party pods are live, the party pod with its lead acetate and its spray chems given by vapour with
`spray2.ogg`; so is the survival pod's sleeper. Climb in puts a player in an open sleeper (`mouse_drop_receive`). The client draws
the Sleeper window (tg's `Sleeper.jsx`: the occupant's state, the health bar from the dead threshold, the four damages and the brain,
and a button per chem, sorted by name, off while the occupant may not take it), and tg's sprites with the flick; the open base
sleeper is drawn by the showcase's damaged cryo exhibit model (required-models.md asks for the pod's own). tg's sleeper has no
stasis (no stasis trait, beaker or syringe at 1d99bd7f, as D206 found): the occupant only lies inside, so none was added. The
window's chem names come from the reagent types' initial names (tg reads `GLOB.chemical_reagents_list`, built lazily here, DV309).
A tg bug is kept: the "You climb out" message goes to the sleeper itself, so only witnesses see one. No deviation and no row left
(the rows of sections 57, 234, 240 and 241 closed). Tests: core `SleeperTests` (16: the chems by tier and health, the cap, the door, the emag, the
EMP, the hatch, the party pod, a sweep over the eight types), `ClimbInTests`; server `SleeperWindowTests` (3) and
`SleeperGameplayTests` (a doctor drags a hurt patient in, both clients see the pod shut with its flick, morphine is injected
through the window and the door button lets him out).

**LO26, the fireman carry and the piggyback (2026-12-02).** In three parts. Every human is ridable (`human.dm:27`, the ridable
element: dead men cannot be buckled to). tg's `mouse_buckle_handling`, `can_piggyback`, `can_be_firemanned`, `fireman_carry`,
`piggyback` and `is_buckle_possible` are translated (`human.dm:870-958`), with tg's checks, traits, messages and delays: the carry
of a lying body held in an aggressive grab takes five seconds (less with the quick-carry traits, the athletics level and a
spine implant, and it trains athletics), the climb onto a grabber's back a second and a half. The human riding component
(`riding_mob.dm:217-327`, `/datum/component/riding/creature/human` whole): the carrier's `human_carry` slowdown (0.35), the carried
body lying (`buckle_lying` 90) and the piggyback rider upright and undense, tg's offsets (on the rider's `pixel_z`: 12 over a lying
body's -6, 8 on the back), the carrier's right click that shoves a rider off, the carrier's fall that brings the rider down, the
offhands (one for the carrier, two for the piggyback rider) whose drop sets the body down, `force_dismount`. Drawing (protocol 103,
DV890): the server names the mob a mob rides (`NetField.Mount`) and sets the posture's buckled bit for it, because a carrier's tile
cannot tell him from a table, a bed or a passer-by there; the client draws the rider at the carrier's drawn spot, raised by tg's
offsets and moved behind the carrier's facing, and the carried player's own body and eye ride there too, so his view glides with
the carrier instead of stepping with his snapped capsule; a rider is no capsule obstacle, its mount's capsule stands for both
(DV892: a piggyback rider's standing capsule held his carrier in place). How a player starts them (DV891, LO28's accepted proposal for the drags
onto oneself, D360): the radial offers Carry on a lying human held in an aggressive grab and Piggyback on the human who holds the
player in one; each sends tg's drag, so the server checks it all again. Left: none. Tests: core `FiremanCarryTests` (8, with the
radial's entries and their drops) and tg's `mutant_hands_consistency`; server `ProtocolV103MountTests` (2), `RiderPoseTests` (8),
and `FiremanCarryGameplayTests` (2: a carrier grabs a lying player, picks Carry, walks at tg's slower speed with the body and sets
it down by dropping the offhand; a grabbed player picks Piggyback, rides and is shoved off; in both the carried client draws its
own body where it draws the carrier every frame, moving evenly).

**LO28, the first-person design pieces (2026-12-02).** In four parts, each in the form D360 accepted. Climb in's two steps needed no
code: DV640 already steps onto the closet's tile and shuts it in one action; its owner question is closed and its rows removed. The
drags onto oneself (DV898, `Infrastructure/OntoSelf.cs`): a radial entry per tg receiver of a drag of the held or looked-at thing onto
the own mob, labelled by what it does (a storage's Open, Pick up for `drag_pickup`, a holdable grabbed mob and the skateboard, Use in
hand for `drag_to_activate` and the headset, a wheelchair's Fold up, the pH booklet's Take a page, the desk bell, a pet's Strip, the
alien's Devour, the MULEbot's Load, a cyborg's Give a ride), sent as tg's real drop. The riding minigame's arrows and hearts (DV899,
`riding_minigame.dm:44-61`): the server sends the vis_contents of a player's own HUD-plane images as his own screen objects from the
screen's middle, so the rider's HUD draws tg's arrows a tile right of the middle and the hearts a tile below it with their flicks and
animate() chains; the client turns each arrow to the movement key that wins it (`RidingMinigameHud.cs`). The psyker's echolocation
(DV900): `datums/components/echolocation.dm` whole (the blindness with the sight bypass while he hears, the echo fullscreen with its
particles, the hidden names, each fast-process pulse's echo images with tg's times, the focus action and its EcholocationFocus
window), given by the psyker brain (`psyker.dm:20`); first person draws the view black (the fullscreen's own picture and drifting
particles) but for the surfaces within five tiles of the eye as pale outlines, an edge shader over the 3D world
(`echolocation.gdshader`, `Render/EcholocationPass.cs`, `Shared/Play/EchoView.cs`): each tile in range is echoed at every 0.2 s
pulse and fades in, lingers and fades out with tg's image times, the door and danger marks drawn on their tiles, the private images
hidden while it is on. Outside the files: the echo fullscreen's severity takes tg's text, the shim's image copy keeps
`mouse_opacity`. Nothing is left: no section 284. Deviations DV898-DV900 (DV901 unused); no converter change. Tests: core
`DragOntoSelfTests` (7) and `EcholocationTests` (5), seeds 17601-17612; server `DragOntoSelfGameplayTests` (2),
`RidingMinigameHudGameplayTests` (2), `EcholocationGameplayTests` (2), `EcholocationFocusWindowTests` (1), seeds 17651-17656; client
`RidingMinigameHudTests` (5) and `EchoViewTests` (6).

**LO29, the library archive, the MIDI instruments' sound and the wanted poster's picture (2026-12-03).** In three parts, each in the
form D360 accepted. The library archive: tg's `library` and `library_action` tables are migration 2 of the server's SQLite database
(`ServerDatabase`, D76), and the library's queries (`lib_machines.dm`'s search, page count, upload and print, `admin_only.dm`'s search,
view, history, hide and restore, `random_books.dm:71-90`'s random books) answer through a host seam (`LibraryArchiveSeam`,
`ILibraryArchive`) with tg's columns and conditions; uploads last across rounds, and the replay log records the archive's answers
(world input, D31). The wanted poster's picture: the hung poster blends the record's mugshot and the header's letters into its paper as
tg does (`wanted_poster.dm:71`, `:100`), and a resource's cap is 8192 bytes since protocol version 104 (DV498 retired). The MIDI
instruments: the sound tool's render mode (`--render-midi --soundfont <sf2>`) synthesizes tg's 531 `sound/runtime/instruments/**/*.mid`
notes once with MeltySynth 2.4.1 (MIT, https://github.com/sinshu/meltysynth) and the GeneralUser GS 2.0.3 soundfont by S. Christian
Collins (https://github.com/mrbumpy409/GeneralUser-GS, GeneralUser GS License v2.0: use in music and software, commercial included, is
allowed), and encodes them with libvorbis through FFmpeg (OggVorbisEncoder 1.2.2 wrote setup headers libvorbis rejects) as dry mono
44.1 kHz Ogg Vorbis, the tail trimmed at -60 dB, one gain per instrument (its median note to the median loudness of tg's own Ogg
instrument notes, the peak at most -1 dBFS); 5.1 MB of renders are committed in `tools/Anomaly.Tools.Sounds/rendered/` (the soundfont
is not). The violin's four highest notes (F8, G♭8, G8, C9) have no sample in the soundfont and are resampled from the nearest note
that sounds. The copy indexes each `.mid` under its own tg path with its render, so the server's `fexists` finds the note
(`play_legacy.dm`) and the client plays the render; the violin, saxophone, recorder, accordion, glockenspiel, xylophone, harmonica and
trombone and the spectral instruments' doots are heard (DV391 retired). No row left: the not-translated rows of sections 159, 198 and
204 closed. Tests: core `LibraryArchiveTests`, `RecordsSC2Tests`, `SoundToolTests` (the renders' index, the encoder, the gain, the
committed renders); server `LibraryArchiveGameplayTests` (a book uploaded and found after a reboot), `WantedPosterGameplayTests`,
`ProtocolV104ResourceTests`, `MidiInstrumentGameplayTests` (a violin's notes reach a listener as their `.mid` paths, which his index
resolves to the renders).

**LO30, the fat sucker and the animal blood types (2026-12-09).** In two parts; both pieces were found unassigned by LO23 and LO25.
The animal blood types: `/datum/blood_type/animal` (Y-, "Animal DNA") and `/datum/blood_type/universal/vampire` (the hemovores' V)
are written types and `init_blood_types` registers every concrete blood type as tg's `valid_subtypesof` does
(`_globalvars/lists/mobs.dm:72`), so an animal bleeds and leaves its blood type and DNA (`blood.dm:529`, `_atom.dm:522`); DV25 no
longer lists the init. The fat sucker (`game/machinery/fat_sucker.dm`) is live whole: the machine shuts a carbon in (anything else
is put out), starts two seconds later when the subject is over 450 nutrition (else "Subject not fat enough." and a buzz), drains
`bite_size` a second (7.5 plus 2.5 per micro laser tier) into its store with the microwave loop, a red light and a fat fact every
ten processes with a chime, and opens at 150 nutrition (the microwave's end) or by a click when the hatch is free; the store comes
out as slabs of the subject's meat and raw cutlets with mob-meat materials, a cookie in hand for twice a slab's worth. Alt-click
locks the hatch for kitchen access, the breakout takes a minute, the screwdriver and crowbar act as tg's, and the emag
(`fat_sucker.dm:204`) drops the access check and sets 100 and 0 as the thresholds. Its door, stack, smoke, lamp and panel overlays
are drawn on tg's sprite (no model yet: required-models.md). Its gameplay test on MetaStation hit a timer bug of tg's (the microwave loop's start
timer invoked twice among the station's machine loops): DV1100 puts looping client-time timers back after the walk. The not-translated s134 row keeps only the clown car's emag; no
section 310 was needed. Tests: core `AnimalBloodTypeTests`, `FatSuckerTests` (seeds 18000-18011); server
`FatSuckerGameplayTests` (two players on MetaStation: a player drained into meat and a cookie, then the emagged machine locked on
a thin one and draining him to nothing).

**A1, the sweep of the wizard and the blob: part 1, the audit (2026-12-09).** Docs only. Of the 58 group 4 items naming the
wizard or the blob: 24 live now (removed: the summon rituals, the runic vendor, the wizard's events, the guardian deck and the
time stop, the frog statue, the scrolls, the staves', wands' and bolts' bulk, the magic pie, the small supermatter, the blob's
zap and chemical spray acts, the smoke and foam, and more; their not-translated rows closed), 13 class A for A1's parts 2-5
(about 31 h, section 3), 10 kept B for the blob plan's B5 and B7, 2 kept B as the blob's port left them (Q7 moved to group 2's
stat panel, Q8), 9 kept B with their owner corrected, 1 to C (space's `replace_floor`, unreachable in tg). Section 311 holds
the midround wizard, the one item with no row. The stale fireman carry row of section 280 (live since LO26) closed too.

**A1 part 2, the Die of Fate (2026-12-09).** `dice.dm:267-444` whole (the die and its one-use, cursed and stealth kinds: the
cooldown, the human-only roll and pickup, the twenty outcomes), the servant summon (`spell_types/summon/servant.dm`, with its
dice kind) and the magic servant antagonist, the mind's `make_wizard` and the random spellbook (`_spell_granter.dm:63`). The
servant's poll runs detached from the grant (tg sleeps in it; the mind-transfer re-grant may not sleep). Inventory rows of the
Die of Fate, its cold and `make_wizard` removed, the random spellbook's and the one-use die's parts of two rows dropped; their
not-translated rows closed. Tests: `DieOfFateTests` (core), `DieOfFateGameplayTests` (server).

**A1 part 3, the small pieces (2026-12-09).** The true random spellbook (`_spell_granter.dm:81`; it leaves out the spells still
inert, DV1110) and the Summon Cheese book's recoil with its spell (`conjure/cheese.dm`: the ref-spelling invocation), Lesser Heal
(`self/basic_heal.dm`; the ability disks' tier 1 programs are whole now), the staves of the honk, flying, necropotence and
possession, the wands of safety (with its debug kind) and booze (`wands/wand_booze.dm`, with its bolt) and the holy staff's mimic
(`wand.dm:378`), the paper robe's stickmen (`wiz_robe.dm:287-305`), and wizarditis' not-ported guards removed (DV560 retired).
Inventory rows 342-344, 812, 1042, 1065, 1098, 1108 removed, the veil render row and the domains' maps row trimmed; their
not-translated rows closed. Tests: `WizardSmallItemsTests` (core), `WizardSmallItemsGameplayTests` (server).

**A1 part 4, the veil renders and the wish granter (2026-12-10).** `artefact.dm:3-160` whole: the veil, veal, honk and honk
hulk renders' one blow, the rend that pours out its creatures while no mob stands in it (a null rod seals it; the singularity
leaves it be), and the tear in reality, a stage-four singularity that eats within three tiles, whose telekinetic touch zeroes
the sanity, gives every severe trauma and kills ten seconds later. The cube ruin's wish granter (`machinery/wishgranter.dm`: the
stir, the wish, the antagonists spurned, the silence once spent), its avatar (`antagonists/wishgranter/wishgranter.dm`: the
hijack objective, the hulk, X-ray, pressure adaptation and telekinesis) and the wish granter's gift (`buffs.dm:76`, which tg
grants nowhere). The veil row of the inventory and its not-translated row closed. Tests: `VeilRenderAndWishGranterTests`
(core), `VeilRenderAndWishGranterGameplayTests` (server).

**A1 part 5, the soul shard core and the midround wizard (2026-12-10); the sweep done.** `mod_core.dm:501-656` whole: the soul
shard core and its wizard kind draw on the wearer's sanity (a standard cell's charge is ten sanity), warn with a mood or torment
a wearer the core's theme rejects (a cult or heretic core the ordinary crew, a holy core the cult, heretics and, less, the
wizard; the cult's and heretic's checks read false while those antagonists are not ported), power nothing for the soulless,
and take a crafted soulstone's theme, colour and description and eject its shade; the charge bar is red, blue, purple or green.
The enchanted suit's TEMPORARY SEAM is lifted: the wizard's suit is made with its core and runs. The midround wizard
(`dynamic_ruleset_midround.dm:288`) weighs 0 and a host executes it from the Dynamic panel (D380, DV1016): the ghost who signs
up wakes as a wizard in the den. The wizard port's own untranslated pieces with no rows got rows in section 311 (8: two group 4
reports, the minion's objectives, the flux particles, the roman outfit, and three never reached in tg: the academy wizard, the
imp, the shuffle base). Tests: `SoulShardCoreAndMidroundWizardTests` (core), `SoulShardCoreGameplayTests` (server),
`MidroundWizardGameplayTests` (server, Meta). A1 whole: of group 4's 58 wizard and blob items, 24 were live, 13 ported in
parts 2-5 (about 31 h), 10 wait for the blob plan's B5 and B7, 2 stay as the blob's port left them, 9 stay blocked by other
systems and 1 is never reached.
