# The character, the creatures and the round: group 3's plan (computer A)

D358's group 3 (`leftovers.md` section 4: jobs and the character, the creatures, the round, off-station; 97 items in
`leftovers-inventory.tsv`, class B, owner column `3:` or `3/4:`) is what waits for whole systems not ported yet. D359 allowed
them (the Quirks tab, the loadout, the personalities, persistence between rounds); off-station's own campaign (D367,
`offstation.md`, OS0-OS6) took Lavaland, the space ruins, CentCom and the shuttles and left out the away missions and the ice
moon. This file is the plan; each package adds its result paragraph to section 6 when it lands.

## 1. Where it starts (survey of 2026-12-10, `campaign` at 82429ac7, main has nothing newer)

- **The character setup** is tg's tgui `PreferencesMenu` translated into the client's tgui renderer
  (`godot/scripts/Shared/Tgui/Interfaces/PreferencesMenu.cs`, 981 lines, D267): the Character, Species, Occupations and
  Antagonists pages, the character preview (DV210), inputs disabled in the round (DV215). The page buttons `Loadout` and
  `Quirks and Personality` are there but not ported (not-translated.md 79). The middlewares ported: antags, jobs, random,
  species, tts. tg's game preferences window is the client's own Settings window (D282, DV204; group 2's B5).
- **Quirks.** tg: `code/datums/quirks/` (98 files, 4,342 lines: 54 negative, 2,467; 16 neutral, 727; 26 positive, 826),
  `_quirk.dm` 250, `_quirk_constant_data.dm` 72, `SSquirks` (`subsystem/processing/quirks.dm`, 240), the quirks middleware
  (157), `QuirksPage.tsx` (584), the quirks' preferences (addict, chipped, food allergy, glasses, hemiplegic, paraplegic,
  phobia, prosthetics, scarred eye, blindfold and heterochromatic colours, language, CSL, spacer height; about 390 lines).
  Ours: `/datum/quirk` is a skeleton (`_quirk.cs`, name and value only); 23 subtypes are live as pure data (clumsy, frail, mute,
  vegetarian...), 97 are inert; partial files for `put_in_wheelchair`, the allergy blacklist, the pyrophobia and pyromania mood
  events and prosopagnosia; no `SSquirks`; `add_quirk`, `remove_quirk`, `transfer_quirk_datums` are stubs. 81 of 87 brain
  traumas are live (the trauma quirks need them). Items: 21 (section 3).
- **Personalities.** tg: `code/datums/personality/` (13 files, 682 lines), `SSpersonalities` (`processing/personality.dm`),
  the personality middleware (65), `PersonalityPage.tsx` (374). Ours: the base `/datum/personality` and `SSpersonalities` are
  live (they came with the veteran advisor's job), 27 subtypes live, 17 inert (the reaction files' ones with procs);
  `add_personality`, `add_personalities`, `remove_personality`, `get_parsonality_string` are stubs. Items: 9.
- **The loadout.** tg: `code/modules/loadout/` (1,631 lines, 132 items, all inert here; `loadout_helpers.cs` only) and the
  Loadout page (838 tsx lines). It closes the umbrella row of section 79 with the quirks.
- **Persistence between rounds.** tg: `subsystem/persistence/` (13 files, 804 lines), `json_database.dm` (138, inert here),
  and the items' own load and save sites. Ours: `_persistence.cs` loads and saves only the delamination and tram counters
  (DV220: in `data/persistence/`, mounted on the host's `--persistence-saves` folder, memory without one) and the exploration
  drones' adventures; `trophies.cs` is partial; the paintings are whole (`persistent_paintings.cs`, SI4d) but no host folder is
  mounted at `data/paintings/` (A8 checks whether they outlive a round on a real server). Already on disk through mounts:
  `data/player_saves/` (the preferences) and `data/npc_saves/` (Poly, Runtime, Ian, Pun Pun). Live and waiting for their save
  and load: the piggy banks,
  the fish mounts and cases, the picture frames and albums, the trophy display case, `engraved.cs`, `tattoo.cs`, the randomized
  recipes. tg keeps every piece of it in files (JSON, BYOND `/savefile` for the scars), none in its database; the database
  pieces tg has (playtime, the library, polls) are already on the server's SQLite (D76, `AdminSqlSeam`, LO29). The photos are
  the owner's rework (DV685: the client renders the shot and sends its PNG): their persistence ports onto it. The shim has no
  BYOND `/savefile`. Items: 30.
- **The round.** The vote subsystem is live (`vote.cs`, 628 lines; the restart and custom votes; the client's VotePanel);
  `/datum/vote/map_vote` is inert, `SSmap_vote` (200) is not translated, `loadmaplist` and `config.defaultmap` are deferred.
  The map is the host's `--map` or the admin's Change Map (`ServerHost.Round.cs`, tg's `next_map_config` held in memory).
  Converted station maps: MetaStation, TramStation, NorthStar (DV796); tg's `maps.txt` rotates Delta, IceBox, Catwalk, Meta,
  Tram, Nebula and Kilo. `force_event` and all three events the uplinks force (communications blackout, grid check,
  bureaucratic error) are live. Items: 4 map, 2 events.
- **Creatures.** Inert: the morph (`space_fauna/morph.dm`, 209; its antagonist datum and transformation disease are live, its
  Dynamic ruleset is inert), the mega arachnid (150) and the seedling with the meanie (421), the jungle cell lines' mobs.
  Items: 6.
- **Off-station.** The gateway machines and the Gateway window are live, `load_away_mission` is translated (its custom file is
  a seam); `createRandomZlevel` is a guard;
  none of tg's 8 away mission maps (`_maps/RandomZLevels`, code 30 files, 2,455 lines) is converted; 40 types of
  `awaymissions/` are inert. tg's shipped `awaymissionconfig.txt` enables none, so the maps reach a round through the host's
  config or an admin's Load Away Mission (AD11). The ice moon loads only with IceBox (not converted; DV635); its mobs are
  LV1-5's (D348). Items: 17, 8 of them stale.

### Stale and portable now (checked against the code and `types-index.tsv`)
- Stale, closed by off-station: `_open.dm:647` and `:664` (OS5); the haunted trading post's AI shield and its other gimmicks
  (OS4: all 30 types of `hauntedtradingpost.dm` live); the old station's R&D server (OS4); the Cybersun vault door (OS3);
  the glacier's plasma lava (OS4); the shuttle consoles' and construction umbrella row of section 84 (OS2, OS5; the only stub
  left in its files is the admin goggles' blueprint view, `engine_goggles.cs:259`).
- Stale otherwise: both riding rows of section 110 (every creature riding component is live, the roughrider multiplier reads
  the moods); the species features of section 79's umbrella (every species feature preference is live, SP1; the row stays for
  the loadout and quirks pages); the dreams and memories of section 77's umbrella (6 of 7 dream types live).
- Portable now: the three uplink entries that force an event (`stealthy_tools.dm:124`, `:138`, `job.dm:41`; two rows); the
  Blood Brother's preview icon (`brother.dm:136`: the ethereal and the moth are live); the veteran's playtime reward cloak
  (`_job.dm:388`, `playtime_reward_cloak.dm:9`, `:15`: playtime is tracked on SQLite, `job_exp.cs`); the makeshift limbs
  (`ghetto_parts.dm`, the last non-antagonist limbs of the bioscrambler's DV89).
- Other groups': the gold extract rows (`mobs.dm:327`, `stabilized.dm:130`): the only gold-core mobs still inert are six giant
  spider subtypes, group 4's spiders; the bioscrambler's organs left are the abductors' glands, the heretic's corrupt organs and
  the slaughter demon's heart (group 4); the species cookie (`admin/topic.dm:824`) is group 2's; the hardcore random's score
  and the paraplegic's gold chair are B1's (interface.md); the away missions' hostile wizards (`/mob/living/basic/wizard`)
  are checked against A1's sweep first.

## 2. Rules

- Each package: tg first (D86), the mechanic with its visuals and sounds (D142), no silent narrowing (D29: what is left gets a
  row), its tests (core with its seeds; a gameplay test on a real server where a player meets it), a review against tg, the
  registers (not-translated.md, live-partial.txt, the inventory rows matched by their whole site text, PORT-CHECKLIST), a
  CHANGELOG line, one commit. `helper-rules.md` binds every helper; one part per helper with a handoff.
- D332's persistence and achievements deferral is lifted by D359 for this group; the achievements themselves are B1's.
- **The client side follows the character setup as it is built**: the Quirks and Personality page and the Loadout page are
  tg's tsx translated into `PreferencesMenu.cs` (tgui, as D267 and the species page did), backed by tg's middlewares on the
  server; pictures through the constant data as the species page (DV44); the preview (DV210) shows the loadout's items; in the
  round the pages are only looked at (DV215). No new windows of our own.
- A quirk's or personality's screen effect goes through what is live: the client colours (monochromacy), the fullscreen
  overlays, the height filters' scale of the body and eyes (the dwarf's `BodyEyes.cs`).
- **Onto the reworks**: photos (DV685), Change Map (`ServerHost.Round.cs`), the host's file mounts (DV220) for every file
  persistence writes.
- Numbers (computer A's ranges; LO30 and A1 hold DV1100-DV1129, seeds 18000-18299, sections 310-311): each package below
  names its own.

## 3. Packages (in order)

| Id | What | Items | Size |
|---|---|---|---|
| A3 | The stale rows and the portable-now items (done) | 22 | 0.5 d |
| A4 | Quirks: the system, the page, the neutral and positive quirks (done) | 9 | 1 d |
| A5 | Quirks: the negative quirks and their preferences (done) | 12 | 1.5 d |
| A6 | Personalities (done) | 9 | 0.5 d |
| A7 | The loadout and the character page's last preferences (done) | 1 | 1 d |
| A8 | Persistence between rounds (done) | 30 | 1.5 d |
| A9 | The map rotation and the map vote (done) | 4 | 0.5 d |
| A10 | The creatures: the morph, the mega arachnid, the seedling (done) | 2 | 0.5 d |
| A11 | The away missions (done; the gateway console's picture with D383) | 7 | 1.5 d |
| A12 | IceBox and the ice moon (only if Q4 says now) | 1 | 2 d |

About 8.5 days, 10.5 with A12. A4-A6 share the Quirks and Personality page and `status_procs`: in this order, not in parallel.

**A3. The stale rows and the portable-now items.** Reclassify section 1's stale rows (with the file that does each now) and
the other groups' rows (to group 4 and group 2 and B1, with the reason); recheck the `3/4` mechanism rows (section 6's
drag receivers, two duplicate rows; section 85's `attack_ghost` of inert types) and section 84's parity-tier umbrella (43
stubs) by grep, splitting what is left to the packages below. Port: the three event-forcing uplink entries (narrowing DV343's
hidden list), the Blood Brother's preview, the playtime reward cloak with its character preference on the Character page, the
makeshift limbs. Tests: core (each uplink entry forces its event; the brother's preview icon is made; a veteran with the
preference gets the cloak; the limbs in the bioscrambler's list). Visuals: the preview icon in the Antagonists page, the cloak
worn. Numbers: DV1130-DV1139, seeds 18300-18349, section 312.

**A4. Quirks, first part.** `_quirk.dm` whole (add, remove, the item quirks' give and the medical record), `_quirk_constant_data`,
`SSquirks` (AssignQuirks, `randomise_quirks`, the blacklists, the balance check), `status_procs.dm`'s quirk procs, the quirks
middleware and the Quirks half of the page (`QuirksPage.tsx`: the balance, the positive and negative lists, the customization
popups), the 16 neutral and 26 positive quirks with their preferences (language and `bilingual`, `spacer_born`'s height), and
the sites: `new_player.dm:247` (late join), `ticker.dm:516` (round start; the hardcore random's setup, its score is B1's),
the eigenstasium's `randomise_quirks`, the health analyzer's quirk lines, the admin's `applyquirks`, the lost crew's
`add_quirk`, the poster boy's posters. Tests: core (each quirk adds and removes clean, a lifecycle sweep over every quirk
type, tg's `unit_tests/quirks.dm` if the harness takes it), gameplay (a player picks a quirk in the page, joins, has it; a
late joiner too). Visuals: the page; the monochromatic colour; the item quirks' items. DV1140-DV1149, 18350-18419, section 313.

**A5. Quirks, second part.** The 54 negative quirks with their preferences: the trauma quirks (phobia and `_sources.dm`'s
fears, insanity, narcolepsy, monophobia, paraplegic with the veteran advisor's wheelchair, hemiplegic, brain problems),
asthma with its surgery's inflammation (`operation_asthma.dm:43`, `:57`), chronic illness, the medicine and food allergies,
prosopagnosia, social anxiety (`speech_debuffs.dm:113`), the family heirloom (the species' `family_heirlooms`, the obsessed's
steal target, `obsessed.dm:290`), the prosthetics, quadruple amputee, the addictions, CSL, the rest. Tests: core per quirk with
a behaviour (fixed seeds), gameplay (a paraplegic joins in a wheelchair; an asthmatic's surgery lowers the inflammation).
Visuals: the heirloom, the wheelchair, the scarred eye, the glasses. DV1150-DV1159, 18420-18489, section 314.

**A6. Personalities.** `datums/personality/` whole (the 17 inert subtypes), `status_procs.dm`'s personality procs, the
personality middleware and the Personality half of the page (`PersonalityPage.tsx`), and the sites: the nuclear operative's
callous (`operative.dm:48`), `fearful.dm:88`, the sculptors' moods (`statues.dm:79`, `:94`, `:416-419`), the paintings'
(`paintings.dm:651-654`), the landmarks' mood (`mood.dm:109`), the revolution handler, `drunk.dm:122`, `:169`, the moodlets
(`neutral.dm:848-895`). Tests: core (each personality's reaction moods), gameplay (a picked personality reaches the joined
mob's mood). DV1160-DV1164, 18490-18529, section 315.

**A7. The loadout.** `code/modules/loadout/` whole (the categories, the 132 items, the menu, the preference, equipping over
the job's outfit), the Loadout page (`loadout/*.tsx`) with the preview showing the items, and the character page's inert
preferences no other package takes (the height, the PDA theme and ringtone). Closes section 79's umbrella row with A4-A6.
Tests: core (equip and the job's conflicts), gameplay (a loadout item spawns on the joined character). Visuals: the page's
item pictures; the preview. DV1165-DV1169, 18530-18569, section 316.

**A8. Persistence between rounds.** `subsystem/persistence/` whole and `json_database.dm`, with the items' sites: the piggy
banks (`piggy_bank.dm:47`, `:64`, `:98`), the trophy fish (`fish_mount.dm:56`, `:80`, `:137`), the picture frames and albums
(`frame.dm:80-113`, `album.dm:20-75`, the picture's `serialize_list` and `deserialize_list` on DV685's PNGs), the messages in
bottles (`glassbottle.dm:92`, `paper.dm:83`, the spawner), the wall engravings, the prisoner tattoos (`prisoner.dm:77`), the
trophy cases, the randomized recipes and their secret recipe papers, the custom outfits, the recent maps (for A9), the scars
(`human_helpers.dm:149`, `:196`, `:222`) with the `persistent_scars` preference; the host's storage as Q1 decides; the
paintings checked to outlive a restart. Tests: core (a save then a fresh world's load for each kind; the test worlds keep
nothing), gameplay (two rounds on a real server: money in a piggy bank and a framed photo are back in the second round).
DV1170-DV1179, 18570-18639, section 317.

**A9. The map rotation and the map vote.** `loadmaplist` and `maps.txt` (`configuration.dm:378`), `config.defaultmap`
(`mapping.dm:108`), `SSmap_vote` (its cache, the valid choices, the tally, `set_next_map` onto Change Map's next map),
`/datum/vote/map_vote`, the vote at the emergency shuttle's departure (`emergency.dm:245`), the `preferred_map` preference,
the recent maps' cooldown. Tests: core (the vote's choices from `maps.txt` and the player count), gameplay (the shuttle
leaves, the vote opens in the VotePanel, the next round builds the winner). DV1180-DV1184, 18640-18679, section 318.

**A10. The creatures.** The morph whole (`space_fauna/morph.dm` with its disguise and eating, its Dynamic ruleset, the
transformation disease's morph then live), the mega arachnid and the seedling with the meanie (the jungle cell lines, the
tray's seedling of section 119's shared row). Tests: core (lifecycle, the morph's disguise, the cell lines grow them),
gameplay (a morph disguised as an object is examined). Visuals: their sprites as models or billboards by the creature rules,
rows in `required-models.md`. DV1185-DV1189, 18680-18719, section 319.

**A11. The away missions.** The 8 maps converted (the Maps tool's `RandomZLevels` list), `zlevel.dm`'s `createRandomZlevel`
(`mapping.dm:155`) with tg's config (`awaymissionconfig.txt`, the gateway delay and chance), the 40 inert types of
`awaymissions/` (the away start landmarks, the step triggers' thrower and teleporters, the Cabin's lumbermill, rune ladder
and snow generator, the museum's toilet, the heretic mission's 40 mm shell, the station collision's safe hints, guns and
safe, the murderdome, the away props: one-way, wind, path blockers, invisible walls, pit grates; the trader), the gateway's
map view (section 78), the away part of section 117's papers. Tests:
core (each map loads and every type on it is live), gameplay (a player steps through the gateway to a loaded mission and
back). DV1190-DV1199, 18720-18779, section 320.

**A12. IceBox and the ice moon** (only if Q4 says now). IceBoxStation converted, `IcemoonCaves.dm`, the 32 ice ruins and
`icemoonruin_code/` (336 lines); the ice moon's mobs stay LV1-5's (D348) and are checked there first. Retires DV635.
DV1200-DV1209, 18780-18839, section 321.

## 4. Questions for the owner

Answered by the owner on 2026-12-10 (D381): Q1 (a), Q2 (a), Q3 (a), Q4 (b), Q5 as proposed.

1. **Q1. Where persistence keeps its data.** tg writes every piece as a file under `data/` (JSON; the scars as a BYOND
   `/savefile`). (a) One host folder: the existing `--persistence-saves` folder (DV220) gets tg's persistence paths mounted in
   it (the paintings, `photo_frames.json`, `photo_albums.json`, the piggy banks, trophy fish, message bottles, engravings,
   tattoos, trophies, recipes, custom outfits, recent maps, the map vote's cache, the picture files), in tg's JSON formats;
   the scars in `data/player_saves/` as now, written as JSON with the savefile's keys (a deviation; the shim has no
   `/savefile`). (b) Everything in the server's SQLite (D76), new tables per kind. (c) Files for tg's files, SQLite for tg's
   database pieces (leftovers.md's proposal). Recommended: (a). tg itself keeps none of this in its database, (c) comes out the
   same as (a), DV220's mount already works this way, and a host can back up or wipe one folder. Without the folder
   everything stays in memory as now; the tests' worlds keep none.
2. **Q2. The maps in the rotation and the vote.** tg's `maps.txt` names seven stations; three are converted (Meta, Tram,
   NorthStar, the last removed from tg, DV796). (a) A `maps.txt` of the three with tg's settings (NorthStar with the
   settings tg last gave it), the others joining as they are converted; (b) convert tg's other stations first (Delta, IceBox,
   Catwalk, Nebula, Kilo: a map campaign of its own); (c) Meta only, the vote off. Recommended: (a); the port's own maps
   (Armory, Outpost, Showroom, the deathmatch arena) stay out of the rotation.
3. **Q3. The away missions** (D367 left them out). (a) Port all 8 with tg's config (none enabled by default, as tg ships it;
   a host enables them, an admin loads one); (b) not now. Recommended: (a), as A11.
4. **Q4. IceBox and the ice moon.** The ice moon loads only under IceBox, which is not converted. (a) Now, as A12, IceBox
   joining the rotation; (b) later, with Q2's map conversions. Recommended: (b): it is a station map's worth of conversion and
   checking, and A9's rotation works without it.
5. **Q5. The hardcore random.** D332 kept its score out with the achievements. Proposed: its setup (random negative quirks
   at round start for those who opt in) comes with A4; its score and report come with B1 on computer B. Recommended: as
   proposed; until B1 lands the option gives the quirks and no score.

## 5. What stays elsewhere

Group 2 (`interface.md`): the game preferences window (B5), the achievements and the hardcore score (B1), the species cookie.
Group 4: the giant spider subtypes, the abductors' glands and papers, the heretic's corrupt organs and away pieces of cult
and heretic, the slaughter demon's heart. LV1-5 (D348): the ice moon's mobs. A1: the hostile wizard mobs, if its sweep
takes them. The admin goggles' blueprint view stays with the blueprints.

## 6. Results

(one paragraph per package as it lands)

**A3 (done, 2026-12-10).** Ported: the three uplink entries that force a round event (the telecomms blackout, the grid check,
the bureaucratic error: no longer hidden by DV343), the Blood Brother's preference picture, the veteran's playtime reward cloak
with its preference on the Character page (the checkbox and tg's description as the label's tooltip; offered from 5,000 hours
living), an outfit's undershirt, underwear and socks (`outfit.dm:221`, found by section 84's recheck), the peg limbs
(`ghetto_parts.dm`: they attach without surgery; tg's bioscrambler leaves the peg body type out, so they never were in its list,
and every bodypart type it can pick is live now). Inventory: 6 rows removed (the uplink pair, the brother, the cloak pair, the
duplicate drag row), 11 reclassified stale (D) with the file that does each now, 7 rewritten to what is left and its owner (the
gold extracts, the bioscramble organs and the drag receivers to group 4, the inert `attack_ghost` types to groups 2 and 4, the
s77 and s79 umbrellas to A4-A7). Section 84's parity tier has no beacon, safe, planet, alternate appearance, holodeck or shelter
stub left. Found: Hilbert's hotel door is inert though the hotel is translated (not-translated.md 312). Tests:
`CharacterRoundLeftoverTests` (seeds 18300-18306).

**A4 (done, 2026-12-10).** Ported: the quirk datum whole with the item quirks, the constant data, SSquirks (the setup, the
assignment, the reroll, the blacklists and the balance), `status_procs`' add, remove and transfer, the hardcore random setup and
its notice, every site (the round start, the late join, the eigenstasium, the health analyzer, the admin's `applyquirks`, the
savefile's validation, the lost crew), the 16 neutral and 26 positive quirks (phobia included: its fears were live) with their
preferences and the poster boy's posters, the quirks middleware and the Quirks half of the Quirks and Personality page (the
positive count, the balance, the search, the cards with the reason a quirk can't be given or removed as their tooltip, the
customization popups of the quirks' own preferences, opened under the card). SSquirks leaves out the quirk types whose own procs
are not translated, so the negative quirks (A5) join the page as their package ports them; until then a positive quirk can't be
balanced with the quirk points on. The server's tg config turns on `ROUNDSTART_TRAITS` as tgstation ships it (off, the round start and the late join gave no quirks). A dev console command, `quirk [WHO] TYPE`, is tg's admin Add/Remove Quirks. tg bugs kept and
commented: the reroll's blacklist and point checks that never hold, filter_invalid_quirks comparing typepaths with names, the bald
quirk's `any_head`, the transhumanist's removal, the empathy component's p_s(). Chipped returns when no chip was picked (tg runtimes
on `new null`): no gameplay difference, a comment only. Inventory: 8 rows closed in part 1, 1 in part 2, the s77 and s79
umbrellas rewritten to A5 and A6; not-translated.md 313 lists what is left. Tests: `QuirkSystemTests`,
`NeutralAndPositiveQuirkTests` (with the add and remove sweep over the 42 quirks), tg's `unit_tests/quirks.dm` (adapted to skip the
inert quirks), and the gameplay test `QuirksGameplayTests` (a player picks two quirks on the page, customizes the phobia, starts
with them; a late joiner gets his; the dev command) (seeds 18350-18370).

**A8 (done, 2026-12-10).** Ported: `json_database.dm` whole and the host storage (tg's `data/` persistence paths
in the `--persistence-saves` folder, `src/Server/PersistenceFiles.cs`); SSpersistence's `Initialize` and `collect_data` with the
recent maps; the piggy banks (DV1170); the photo frames and albums with the picture logs (DV1171); the bar's trophy fish
(`trophy_fishes.dm`); the messages in bottles (`message_bottles.dm`, the bottle tossed in the sea, the papers' and photos' queue, the
message in a bottle spawner of the fishing catches and the beach); the wall engravings (`engravings.dm`, 15 to 25 a round on the
walls of maintenance and the prison) and the prisoner tattoos (`tattoos.dm`, put on a prisoner by the crime's count); the trophy
cases' trophies (`trophies.dm`); the randomized recipes (`recipes.dm`: saved at the round's end, read back by the reactions'
build until they expire) with the rock and uranium recipe papers live; the admins' custom outfits (`custom_outfits.dm`, back in the
outfit manager); the persistent scars (`scars.dm`, `human_helpers.dm:149-240` and the character's Persistent Scars toggle on the
preferences page: a survivor's scars are back on that character next round, a dead one's slot is wiped; DV1172, a JSON savefile in
place of BYOND's), with `collect_data` waiting for the scars' save at the round's end as tg's does. Inventory: the closed rows of
sections 79, 120, 154, 280 and 317 removed. Left (not-translated.md 317): Poly's phrase export, a log tg ships off. Tests:
`PersistenceTests` (seeds 18570-18593), server `PersistenceGameplayTests` (18580).

**A9 (done, 2026-12-10).** Ported: `loadmaplist` over the config folder's `maps.txt` (D381: MetaStation, Tram and the North Star with
tg's settings, `config/maps.txt`; the host puts every converted map's json and map files at tg's paths, `src/Server/RotationMapFiles.cs`),
SSmapping's `config.defaultmap`, `SSmap_vote` and `/datum/vote/map_vote` whole (the choices by the population and A8's recent maps, the
tallies with tg's weight, flat bonus, reset and carry-over in the persistence folder's `map_vote_cache.json`, the one-choice rotation),
the vote at the emergency shuttle's departure, the restart vote's revert, the Status tab's Next Map, the Show Map Vote Tallies verb and the
`preferred_map` preference datum (its control waits for the game preferences page, section 79). The winner's `next_map.json` is read by
the host at the reboot and the next round is built on that map (DV1180: kept in the host's memory). Change Map goes through
`set_next_map` with the admin override (the dev command keeps the maps folder's maps as its choices); new dev commands `endround` (tg's
End Round, R_SERVER) and `revertmap` (Revert Map Vote, R_SERVER). Inventory: the four rows removed (`configuration.dm:378`,
`mapping.dm:108`, s142, s186). Left (not-translated.md 318): the preferred map's control, Change Map's custom map, the hub status. Open
(owner): with tg's minimum players (25, 35, 50) a server under 25 players never gets the map vote (tg keeps Kilo without a minimum
for that). Tests: `MapVoteTests` (seeds 18640-18645), server `MapVoteGameplayTests` (18650) and the departure's vote in
`ShuttleGameplayTests`.

**A10 (done, 2026-12-10).** Ported: the morph whole (`space_fauna/morph.dm` and `actions/mobs/assume_form.dm`: the disguise copies
the clicked object's or mob's look, name and description, with the weaker bite, the faster walk, tg's tell within three tiles on
examine, the reset on itself, on a shift-click and on death; the eating of items and corpses that heal it), its Dynamic ruleset
(weight 0 as tg ships it: a host executes it) and its `AntagInfoMorph` window; the transformation disease's morph form and the
wabbajack's morph are live with it. A disguised morph is drawn by the clients as the thing it copied (DV1185: the entity is sent
again with the copied type, the chameleon projector's seam of DV376). The mega arachnid (`jungle/mega_arachnid/`: its ambush at
alpha 40, the acid trail, the fleshy snare's legcuff) and the seedling with its meanie (`jungle/seedling/`: the volley and the solar
beam with the petal states, the tray tending, the watering can, the pet commands); the jungle cell line and the seedling seed packs
grow live creatures. Inventory: the s228 and s242 rows removed, the morph and the seedling taken out of the s110 and s119 rows. Left
(not-translated.md 319): the arachnid's see-through toggle (the inert component, DV460). Tests: `MorphTests` (seeds 18680-18688),
`JungleCreatureTests` (18690-18697), server `MorphGameplayTests` (18698).

**A5 (done, 2026-12-10).** Ported: 53 of the 54 negative quirks whole with their preferences and the lists of
`_globalvars/lists/quirks.dm` (the whole file): the sensory, illness, mood and trauma quirks (part 1, with
`components/manual_blinking.dm`), the body and item quirks (part 2: the paraplegic in the veteran advisor's wheelchair too, the
prosthetics, the scarred eye, the family heirloom with `components/heirloom.dm` and the obsessed's heirloom target, the medicine
and food allergies, prosopagnosia, pyrophobia), the addicts (the junkie's drug, the smoker's brand and smoker lungs, the
alcoholic's drink and weaker liver, their wrong brand moods), asthma with `diseases/asthma_attack.dm` and the bronchial
dilatation's inflammation (`operation_asthma.dm:43`, `:57`), the common second language (`csl_strength`) and social anxiety with
the anxious stutter (`speech_debuffs.dm:113`); the Quirks page names and draws every new preference (13 of them) in its popups.
With the negative quirks offered, a positive quirk can be balanced with the quirk points on. Left (not-translated.md 314):
Erratic, which needs SSpersonalities (A6). Outside the quirk files: the steal objective's target holds an item too
(`objective.dm`), the outfit's fingerprints cover the held items (`outfit.dm:351`). tg bugs kept and commented: bad back's
remove, insanity's remove, the paraplegic's cerulean check, the heirloom's obsessed examine line, the food allergy's dogtag
without a client, the alcoholic's remove without `..()`. Tests: `NegativeQuirkTests`, `BodyAndItemQuirkTests`,
`AddictionBreathingSpeechQuirkTests` (seeds 18420-18449, with tg's `blood_deficiency_mail` and `quirk_initial_medical_records`)
and the gameplay tests `NegativeQuirksGameplayTests` (a paraplegic picked on the page with a positive quirk starts in a
wheelchair; a surgeon's bronchial dilatation takes the inflammation off an asthmatic's windpipe) (seeds 18460-18461). Open:
whether GunSight's spread cone should show Stormtrooper Aim's spread (our rework of the guns' sight, not tg).

**A6 (done, 2026-12-10).** Ported: `datums/personality/` whole (the 17 personalities: the mood power and length ones change the
mood modifiers, the paranoid counts the people in view, the loyalist and the disillusioned see the company's signs, the aloof
dislikes a helping hand with the annoyed mark, the department and slacking ones get their moodlets in their areas, with the moodlet
in an area status effect and the mind's work areas), SSpersonalities' incompatibility check and random pick, the preference
(a new character gets random personalities, as tg's), the middleware and the Personality half of the Quirks and Personality page
(the sentence naming the picks, the count against the maximum, the trash button, the search, the cards coloured by state with the
reason a card can't be picked as its tooltip), the Erratic quirk (now offered), and the sites (the operative's callous, the fear
multipliers, the sculptors' and framers' moods, the grave robbing). Found done before: the personality procs of
`status_procs.dm`, the revolution handler's, the landmarks' and the drinks' personality reads (their rows reclassified stale).
tg bugs: SSpersonalities' inverted incompatibility test kept and commented (the server never refuses two clashing
personalities; the page keeps them apart); the page's unlimited maximum, which in tg disables every unselected card, disables
none here. Inventory: s148 (`operative.dm:48`), s150, s157, s227, s313's Personality row, s314's Erratic and the s77 umbrella
removed; s184, s188, s224, s280 stale; s154 rewritten to the glowing eyes (DV12); the s79 umbrella rewritten to the loadout
(A7). not-translated.md 315: nothing is left. No deviation. Tests: `PersonalityTests` (seeds 18490-18499), and the gameplay test
`PersonalitiesGameplayTests` (a player clears the random personalities, picks Apathetic on the page, sees Sensitive refused, and
starts the round with the dulled mood) (seed 18500).

**A7 (done, 2026-12-11).** Ported: `code/modules/loadout/` whole (the item datum with its colour, name, reskin and layer
buttons and the lipstick's style and colour, the eight categories with their 132 items, `equip_outfit_and_loadout` dressing the
loadout over the job's outfit with tg's conflicts: an item that takes a slot the outfit fills moves the outfit's item to the bag, a
species that needs its own outfit keeps it and gets the item in the bag, the clown keeps his shoes; the preference with its
sanitizing, the menu's middleware), the `/datum/preference_middleware` base (the preferences datum makes the loadout's middleware
and loops over it, tg's Destroy with it), the pinup poster's `Initialize`, the height and the PDA ringtone and theme preferences
(the `/datum/preference/text` base; the PDA reads them), and the Loadout page (`loadout/*.tsx`: the search and the tabs, the item
pictures from the constant data (DV44), the selected items with Clear All, the preview with Job Clothes and its arrows, the modify
panel with the styles and the buttons, the Recolor button opening the GreyscaleModifyMenu) with the height, PDA theme and ringtone on
the Character page. The preview's turns and Job Clothes, served by the preferences datum before, are the middleware's now (DV210's
text updated; the Character page keeps its arrows and Job Clothes). Inventory: the s79 umbrella rewritten to the game preferences
window (interface B5). not-translated.md 316: the savefile updater `quirk_loadout_migration.dm` and tg's unit-test-build check
`reskinnable_atom.dm:150-158`, both never. No new deviation. Tests: `LoadoutTests` (seeds 18530-18541), and the gameplay test
`LoadoutGameplayTests` (a player finds the beanie by the search, selects it on the page, opens its modify panel, and starts the
round wearing it) (seed 18542).

**A11 (done, 2026-12-11).** Ported: tg's eight away missions (`_maps/RandomZLevels`, converted to `maps/RandomZLevels` and mounted
at tg's paths), `zlevel.dm` whole (`createRandomZlevel`, `generateMapList` over `config/awaymissionconfig.txt`, shipped as tg's
with every map commented out, the away start landmarks and the gateway's point destinations with tg's delays), SSmapping's
round-start away mission (`ROUNDSTART_AWAY`, `GATEWAY_DELAY`, `CONFIG_GATEWAY_CHANCE` in the server's config), Load Away Mission's
list, `load_all_away_missions` and `validate_z_level_loading`; every type on the eight maps but the antagonists': `away_props.dm`,
`Cabin.dm`, `stationCollision.dm` (the safe code, hint papers, bible, guns and safe), `murderdome.dm`, the step triggers' thrower
and teleporters, the heretic mission's 40 mm shell and shrink ray (with the abductors' shrink ray base and alien pin), the
academy's wizards (`basic/ruin_defender/wizard`), Mr Corporate with the trader whole (`basic/trader`, `components/trader`),
`museum.dm` (with `elements/mirage_border.dm`), the mapping helpers, the plasma airlock and two posters. Deviations: DV1190 (the
config folder's `away_missions/` is not mounted), DV1191 (the icon smoothing skips an atom off the map, a runtime in tg too),
DV1192 (the museum's mirage strips are not drawn: the client draws no world `vis_contents`). Inventory: the `mapping.dm:155` row,
the s190, s240 (two) and s253 rows removed; s117 and s215 rewritten without the away missions' papers and guns; s294's
`mapping.dm:614` keeps only Custom. Left (not-translated.md 320): the antagonists' types on the maps (D333) and the config folder's
own maps. The gateway control console's picture of its destination: done, D383 (the owner chose the renderer feature): the server
sends the map's 3 by 3 tiles as its view area, and the client draws a map view's level wherever it is, another level than the own
stack on a render layer only the map views' cameras hold (`LightLayer.MapViewLayer`, DV1193; the pod launcher's CentCom bay and a
camera console's cameras on other levels with it). Tests: `AwayMissionMapTests` (seeds 18720-18732), `AwayMissionPropTests` (18733-18742), server
`AwayMissionGameplayTests` (18743: a player activates the gateway at its console, steps through to the round start's museum and
back). Found (owner): a level added after the players joined disconnected every client (the replicator sent no grown map), so an
admin's Load Away Mission mid-round kicked everyone. Fixed (D384, protocol 110): the joined clients get the new cells as a growth
MapGrid before the Delta that names them and keep playing (`MidRoundLevelGameplayTests`, 18746; `AwayMissionGameplayTests`, 18745).
