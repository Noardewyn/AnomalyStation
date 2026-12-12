# The interface and the admin tools' leftovers: group 2's plan (computer B)

The plan of D358's group 2 after the admin campaign (`admin.md`, D362, AD1 to AD13, done), worked by computer B
(`docs/ai/campaign/parallel.md`). Its items are the 346 group 2 rows of `leftovers-inventory.tsv` (section 4 of
`leftovers.md`, recount of 2026-12-09). Each package adds its result paragraph to section 7 when it lands.

## 1. What group 2 is

D358 orders the rest of the port in four groups; group 2 is the interface and the admin tools: the tgui windows not drawn,
other mobs' HUDs, tg's stat panel, the hotkeys, the minimap, the tutorials, the admin verbs and debug tools, the minigames
(deathmatch, CTF, basketball). D359 added the chat window's and the tgui kit's leftovers (once LO21 and LO22), the chat
icons (`icon2html`) and the achievements (D332's deferral lifted). D370 runs group 2 first, the admin tools from AD3 on;
the admin campaign is done, so what is left here is the interface and the admin campaign's own leftovers.

**The design choices already accepted (D360, on `leftovers.md` section 4's proposals):**
- **The chat icons.** tg inlines a picture made on the server. Here the server puts the atom's icon file, state and
  direction in the message and the client draws that sprite inline from its own copy of the `.dmi`, as the HUD and the
  windows do (no server picture, D104). The single-sprite case is on main already (`__HELPERS/icons.cs` `icon2html`,
  `godot/scripts/Hud/ChatText.cs`); what is left is the flattened pictures (`getFlatIcon` of a composite atom), sent as
  the list of its layers that the client stacks.
- **The achievements.** The server's SQLite database (D76, where D275's keys live) holds tg's `achievements` and
  `achievement_metadata` tables by key (made by AD13d2 for the admin panel, `src/Server/Admin/ServerDatabase.cs`); the
  BYOND hub's medals stay a seam (a C row); tg's Achievements window, its unlock message and sound and the round end's
  lines are ported as tg has them.

**The rules.**
- tg first (D86): its logic whole, its numbers and order of events. A mechanic ports with its visuals (D142: icon states,
  overlays, flicks, the `.dmi` sprites) and its sounds. tgui windows are ported as tgui windows; tg's HTML panels become
  the client's own windows backed by typed server commands (D362), each a deviation recorded when built; every admin
  verb stays a console command with its `ADMIN_VERB` rights (D275).
- **Owners of systems** (`parallel.md` section 1). An item that touches a group 4 antagonist is done by that
  antagonist's package (computer B's own group 4 work, later), or by computer A's sweep for the wizard and the blob. A
  package narrows such a row to the part it can do now and reclassifies the rest to its owner. An achievement award site
  inside an antagonist not ported yet waits for that antagonist; award sites in the wizard's code (the soulstone, the
  grand ritual) are computer A's sweep's, after B1 lands.
- **Work done on main** (helper-rules): main holds reworks made outside packages (the HUD styles and themes, the
  controls and keys with their presets (DV720), the settings window, the chat window rework (D366), the admin campaign).
  A leftover is ported onto the rework, never by reverting it. Section 5 lists the rows found done already.
- A package removes the rows it translates from `leftovers-inventory.tsv` and reclassifies the rest (B's own rows only,
  `parallel.md` section 3); closes its `not-translated.md` rows and opens one section for what it leaves; ticks its
  PORT-CHECKLIST rows; adds a CHANGELOG line when a player sees the change.
- Open questions go to the owner (section 6); a package whose proposal fails in practice stops and asks (D29).

## 2. The packages (in order)

Foundations first: the achievements system before its award sites, the stat panel before the verbs that fill its tabs,
the client's kit before the presentation that uses it; then the HUDs and the minimap; then the admin leftovers; the
minigames last (each a whole system). Items are inventory rows; a package matches its rows by their whole site text
(helper-rules), never by section alone.

| Id | What | Items | Size (h) | Status |
|---|---|---|---|---|
| B1 | The achievements system: SSachievements, the awards and scores, the Achievements window, the round end's lines | 11 | 6 | **done**, section 7 |
| B2 | The achievements given in play: the award sites | 37 | 5 | **done**, section 7 |
| B3 | tg's stat panel: the Status, MC, Tickets, SDQL2 and spell tabs | 19 | 6 | **done**, section 7 |
| B4 | Verbs: the object verbs, the Pull verb, the round-end report verbs and window | 19 | 5 | **done**, section 7 |
| B5 | tg's keybinding datums and the preferences still read as defaults | 12 | 5 | **done**, section 7 |
| B6 | The chat window's leftovers, the MOTD and the word filter | 10 | 7 || **done**, section 7 |
| B7 | The chat icons: flattened pictures, emoji, the language icon | 12 | 5 | done (3 parts), section 7 |
| B8 | The tgui kit's leftovers and the pet customization window | 11 | 5 || **done**, section 7 |
| B9 | The client's presentation of the world: held flicks, offsets, maptext, hover text, autoclick, title screens | 17 | 6 | done (4 parts; `title1.mod` stays removed, D432; the client checks for the lead's look at the shots), section 7 |
| B10 | Navigate: the verb, its path line and the HUD buttons; the area creator button | 6 | 5 | **done**, section 7 |
| B11 | Other mobs' HUDs: the floor changer, combat toggle, stamina, the ghost's toggles, the slime and soulscythe HUDs; the tutorials | 13 | 7 | done |
| B12 | The minimap's blips, the tacmap implant, tg's minimap display and table | 9 | 8 | **done**, section 7 |
| B13 | The ghosts' and the admin ghost's leftovers: the admin AI interaction, hotkeys, drags; the doom list | 14 | 4 | **done**, section 7 |
| B14 | The admin side of speech and of the client's login and logout: asay and dsay in say, mutes, bans, messages, interviews | 15 | 5 | **done**, section 7 |
| B15 | The admin panels on the database: permissions, the ban and unban panels, the known alts' ban, the shuttle name | 8 | 7 | deferred (D433: player content first) |
| B16 | View Variables' hooks on types: `vv_edit_var`, `vv_get_dropdown`, `vv_do_topic` | 21 | 4 | deferred (D433: player content first) |
| B17 | View Variables' windows: the dropdown actions that open pickers, the antagonist panel's rest | 11 | 5 | deferred (D433: player content first) |
| B18 | Map export (`get_save_vars`, the Map Export verb and build mode's mode) | 13 | 6 | deferred (D433: player content first) |
| B19 | The path debugger's path maps (`sssp.dm`, the Pathmap Test) | 10 | 4 | deferred (D433: player content first) |
| B20 | The events' admin setups left | 10 | 4 | deferred (D433: player content first) |
| B21 | The admin verbs left: tram reset, black market item, Make pAI, triumvirate, highlander, round end sound, jukebox, proc call circuit, newscaster | 14 | 7 | deferred (D433: player content first) |
| B22 | The smites and admin items left: hitsplat, immerse, puzzgrid, battle royale, admin outfits, admin goggles, debug items | 8 | 6 | deferred (D433: player content first) |
| B23 | Debug and serialization: the AI event log lines, Lua references, the atmos panel refresh, map verification, pickers, datum serialization | 9 | 4 | deferred (D433: player content first) |
| B24 | The CTF minigame | 2 | 8 | |
| B25 | The basketball minigame | 2 | 5 | |
| B26 | The deathmatch minigame | 2 | 8 | |

315 rows in packages (4 of them partly done, narrowed), 29 stale on main (section 5), 2 handed to computer A's wizard
sweep (section 4): 346 in all. About 147 hours. Each row's package id is in the inventory's
package column (`leftovers-inventory.tsv`, the last one; the stale rows carry B1, which closes them; the two rows handed to
computer A carry none). Beyond the inventory, three lists a package sweeps
too: the `give_award` calls left as comments in ported code (B2), the 55 `ADMIN_VERB`s with no translation (B15, B21,
B23 check theirs; the BYOND-only ones already have rows) and the `admin_deferred` sites the admin campaign left (B15,
B17, B21).

### Number ranges

Group 2 takes the lower part of computer B's ranges and leaves the rest to group 4's antagonists: decisions D430-D439
(D430 for the owner's answers to section 6), deviations DV1300-DV1429, test seeds 19000-19519, not-translated sections
360-385. Package Bn takes DV(1300+5(n-1)) to DV(1304+5(n-1)), seeds 19000+20(n-1) to 19019+20(n-1) and not-translated
section 359+n; each package's section repeats them.

## 3. The packages

### B1. The achievements system

- **Pieces.** `controllers/subsystem/achievements.dm` (SSachievements: enabled, `update_metadata`, `save_achievements_to_db`
  at the round end, the orphaned keys); `datums/achievements/_awards.dm` (`/datum/award`, the achievements, the scores and
  the progress scores, `LoadHighScores`, `on_unlock`'s message and sound); every award type (`boss_*`, `job_*`, `mafia_*`,
  `misc_*`, `progress_scores`, `skill_*`); `_achievement_data.dm` whole (row `_achievement_data.dm:14`, its load and save on
  the existing tables, `ui_interact`, the Check achievements verb `:132`); `client.give_award` and `get_award_status`
  (`client_procs.dm:1113`); `_globalvars/lists/achievements.dm` with the `sound_achievement` preference; the round end:
  `__HELPERS/roundend.dm`'s achievements line (`:744`), the speed round and other round-end achievements, the hardcore
  random score (`:189-212` and its report) (rows s82 "the speed round and other achievements", s84 "round statistics,
  achievements, medals", s299 `datums/achievements/*`); `award_service` of the cook and bartender with the tourist scores
  (`_job.dm:465`, `cook.dm:56`, `bartender.dm:38`, two live-partial rows); the score readers: the paraplegic's gold chair
  (`paraplegic.dm:50`), the virtual pet's hats (`virtual_pet.dm:453`, `:505-507`), the maintenance theme's progress award
  (`maintenance/themes.dm:44`); the `kill_achievement` element's live path (`elements/kill_achievement.cs` reads the
  subsystem as disabled now).
- **Visuals and sounds.** The Achievements tgui window (`Achievements.tsx`: categories, the icons from
  `icons/ui/achievements/achievements.dmi`, the high scores); the unlock line (`span_greenannounce`) and the three
  achievement sounds (`sound/effects/achievement/*.ogg`) by preference.
- **Left as C.** The hub medals (`unlock_medal`, `world.SetMedal`): a seam, D360. (tg at 1d99bd7f has none left to call.)
- **Tests.** Core: the data's load and save round trip on a test database, an unlock given twice saves once, a score's
  high scores. Gameplay: a joined player earns an achievement (a simple site, or the dev command), sees the line and gets
  the sound, opens the window with it unlocked; after a server restart it is still unlocked.
- **Numbers.** DV1300-DV1304, seeds 19000-19019, not-translated section 360.

### B2. The achievements given in play

- **Pieces** (each `give_award` or score site, `Dm.Deferred` or a register row): `minerals.dm:1263`, `toilet.dm:160`,
  `plushes.dm:237`, `cigarettes.dm:291`, `toys.dm:1759`, `his_grace.dm:316`, `autolathe.dm:352`, `arcade/_arcade.dm:90`,
  `arcade/orion.dm:132`, `item_attack.dm:252`, `contractor/syndicate_contract.dm:256`, `supermatter.dm:367`,
  `mafia/controller.dm:404`, `operations/_operation.dm:921`, `bibles.dm:134`, `boulder.dm:36` (the sisyphus awarder),
  `bitrunning/server/threats.dm:197`, `touch/_touch.dm:311`, `vendor/tilting.dm:234`, `cleanbot.dm:190`, `carp.dm:244`,
  `megafauna/bubblegum.dm:158`, `cat2_medicine_reagents.dm:80`, `pill.dm:401`, `modules_maint.dm:89`,
  `bag_of_holding.dm:48`, `pellet_cloud.dm:407`, `gunpoint.dm:79`, `clever_girl.dm:17`, `_mind.dm:561`,
  `vehicle_actions.dm:377`, `choke.dm:220`, `hand_items.dm:94` with `alert.dm:556`, `pda.dm:209-224`,
  `immovable_rod.dm:246`, `earthquake.dm:179`, `heart_attack.dm:72`. Then the sweep: every `give_award` still a comment in
  `src/Core/Tg` (for example `gastrolisis.cs`, `cowboy.cs`, `super_secret_room.cs`) and tg's other award sites in ported
  files (`grep -rn give_award ../tgstation/code`).
- **Not here.** `soulstone.dm:265` and `grand_ritual/grand_rune.dm:3` (the wizard: computer A's sweep); sites in
  antagonists not ported yet wait for them (a row naming the antagonist).
- **Tests.** Gameplay for a handful (the toilet swirlie, the vendor squish, the self-ouch hit, the Heimlich); core for the
  rest by type (each site's award type exists and unlocks once); the lifecycle sweeps.
- **Numbers.** DV1305-DV1309, seeds 19020-19039, not-translated section 361.

### B3. tg's stat panel

- **Pieces.** `controllers/subsystem/statpanel.dm` and `client.set_stat_panel` (`login.dm:129`); `client/New`'s stat
  panel, browser options and tgui chat panel start with the 30 s load check (`client_procs.dm:274`, `:423`); the MC
  tab's `stat_entry` lines (`npcpool.dm:9`, `pathfinder.dm:20`, `ai_controllers.dm:66`, `throwing.dm:14`,
  `explosions.dm:47`, `movement.dm:22`, `newtonian_movement.dm:11`, the TTS subsystem's, `admin_verbs.dm:26`); the SDQL2
  tab (`SDQL_2.dm:423` `generate_stat`, `statpanel.dm:143`, the statclick objects); the poll line (`polling.dm:330`); the
  spell list (`spell.dm:112`, `:116`); the verb tabs: `init_verbs` (`client_procs.dm:1132`) and `serialize_verb`
  (`verbs.dm:77`, a live-partial row); the Debug Stat Panel admin verb.
- **The form** waits for the owner (section 6, question 1). Proposed: one client window toggled by a key, with tg's tabs;
  the Commands window (SSverbs, silicons SI4) becomes its verb tabs.
- **Tests.** Core: each tab's data (`get_status_tab_items`, the MC lines' text); gameplay: a player opens the panel and
  reads the round time and map; an admin sees the MC tab and a ticket.
- **Numbers.** DV1310-DV1314, seeds 19040-19059, not-translated section 362.

### B4. Verbs

- **Pieces.** The Pull verb added and removed (`living.dm:17`, `:3169`, `:3171`) and typed without a target
  (`living.dm:532`); the object verbs (`set src in view`): Flip cap (`soft_caps.dm:24`, two live-partial rows), Rename
  photo (two live-partial rows and section "Gaps J3"'s row), Invert Pipe (`pipe/construction.dm:220`), Spin Chamber
  (`revolver.dm:60`), Empty Spray Bottle (`spray.dm:144`, `:147`); Jump to Mob and Observe in the verb list
  (`observer.dm:469-495`, `:538-565`); the character's verbs on a mind transfer (`_mind.dm:220`); the verbs the
  configuration enables (`client_procs.dm:526`); the round-end report verbs (`client_procs.dm:303`) with the report's
  action button and window (section 82's row, DV192); section 77's umbrella row on verbs and the stat panel.
- **Where they show.** In B3's verb tabs and in the right-click radial (an object's verbs on its menu), on top of the
  controls rework.
- **Tests.** Gameplay: a player flips a cap and renames a photo from the verb menu; the round-end report reopens.
- **Numbers.** DV1315-DV1319, seeds 19060-19079, not-translated section 363.

### B5. tg's keybinding datums and the preferences still read as defaults

- **Pieces.** `init_keybindings` and `GLOB.keybindings_by_name` (`keybindings.dm:2`), `keyDown` and `keyUp` over the
  bound datums (`bindings_client.dm:70`, `:100`), `init_emote_keybinds` (`keybindings.dm:24`); the admin hotkeys that open
  the Spawn Panel and Spawn Search's keys (`spawn_panel/admin_hotkeys.dm`); the key-combo input window
  (`action.dm:449`, `tgui_input_keycombo`); the tgui layout preference (`tgui/external.dm:107`); the preferences still read
  as their defaults: the recoil multiplier (`gun.dm:525`), the darkened flash (`heart_attack.dm:107`), the tgui input
  switch (`human_stripping.dm:139`), the sleep button's double click (`screen_objects.dm:636`); section 77's umbrella row
  (preferences, key bindings, the savefile, the changelog notice).
- **Onto the rework.** The client's Controls page and its presets (DV720) stay the binding UI; question 4 in section 6.
- **Tests.** Core: the registry has tg's datums by name; gameplay: a bound emote key emotes; a preference's value reaches
  its reader.
- **Numbers.** DV1320-DV1324, seeds 19080-19099, not-translated section 364.

### B6. The chat window's leftovers, the MOTD and the word filter

- **Pieces.** tg's chat page editor (`ChatPageSettings.tsx`, `use-chat-pages.ts`: add, remove, rename, reorder, type
  filters, mute); the chat settings (font, size, line height, light theme, the highlight sounds; the highlights
  themselves are on main, D366, `GameScene.ChatHighlights.cs`); the log kept across sessions and saved as HTML
  (`use-chat-persistence.ts`, `saveToDisk`); the lines' tooltips, links and the reconnect marker (`renderer.tsx`); the
  ping indicator, the Now Playing widget and the connection notices (`CommandBar.tsx`, `ping`, `audio`,
  `Notifications.tsx`; the input row stays the command bar, D259); the OOC colours and the admin's OOC line
  (`ooc.dm:77-93`); the MOTD (`configuration.dm:327`); the word filter config (`configuration.dm:443`,
  `chat_filter.dm:67`, `:79`) with the custom emote's filters (`emote.dm:756-763`, `:773-801`).
- **Tests.** Client tests of the page editor and the saved log; gameplay: a filtered word is blocked, the MOTD shows at
  login.
- **Numbers.** DV1325-DV1329, seeds 19100-19119, not-translated section 365.

### B7. The chat icons

- **Pieces.** The flattened pictures (`getFlatIcon`, sent as their layers): the TCG card (`tcg.dm:69`), the wallet
  (`wallets.dm:79`), the flesh ID (`changeling/powers/transform.dm:161`: the changeling is ported), the loot panel's
  search object (`lootpanel/search_object.dm:72`), the uplink purchase log's pictures in the round-end report
  (`uplink_purchase_log.dm:88`), the icon snapshot (`icon_snapshot.dm:14`), the crayon outline's mask (`crayon.dm:64`);
  the language icon over a speaker in runechat (`chatmessage.dm:177`); emoji (`emoji/emoji_parse.dm`); the pets'
  inline pictures (`corgi.dm`, `poly.dm`, `runtime.dm`); the reagents' impure and overheated messages' icons
  (`cat2_medicines.dm`, `medicine.dm`, `others.dm`); the ion law's picture (`ion.dm:51`).
- **Tests.** Core: a message carries its layers; client: a composite icon draws stacked in a line; gameplay: an emoji
  and a card picture in chat.
- **Numbers.** DV1330-DV1334, seeds 19120-19139, not-translated section 366.
- **Parts.** (1) `getFlatIcon` and the cached flat icons with their chat pictures (the ID card, the trading card, the wallet, the
  flesh ID, the bank card's message), the icon snapshot; the rows found done closed. (2) The other flattened sites: the loot
  panel's search object, the uplink purchase log's pictures, the crayon outline's alpha mask. (3) The language icon over a speaker
  in runechat (`chatmessage.dm:177`), the emoji and card gameplay check, the shots script.

### B8. The tgui kit's leftovers

- **Pieces.** NumberInput dragging (`step`, `stepPixelSize`, `tickWhileDragging`); the loading screen's spinning toolbox
  (the kit has `Spin` now: the Newscaster's `LoadingScreen` and the Hypertorus' screens use it); the outline icons
  (`-o`: load Font Awesome's regular face) and tg's icon font; the markdown viewer's HTML (`MarkdownViewer.tsx`); the
  fuzzy search (`useFuzzySearch`: the operating computer, the ore silo); the cult font (`LibraryConsole/Forbidden.tsx`);
  the Exodrone's logo; section 77's row of the machines' and items' tgui windows and inputs not drawn (the tank valve,
  the generator's breaker, the greyscale menu, the loot panel); the pet customization window and its pet
  (`neutral_traits.dm:558`, `:566`).
- **Tests.** Client tests of each kit piece; gameplay: Pet Day's window customizes the pet.
- **Numbers.** DV1335-DV1339, seeds 19140-19159, not-translated section 367.

### B9. The client's presentation of the world

- **Pieces.** A held item's `flick` in the hand slot and the view model (`item_attack.dm`); the stools' sitter offsets
  (`chair.dm:335`, `:374`); the drag gestures' limits and the radial's grab upgrade (`DragGestures.Applies`,
  `RadialExtras.Of`); the ghost's lighting cutoff (`observer.dm:984`, `observer/login.dm:18`, `mob.dm:1235`); the ticket
  machine's maptext numbers (`ticketmachine.dm:171`, `:256`) and the world maptext; the pie cannon's autoclick
  (`pneumatic_cannon.dm:86`); the signboards' hover text (`_signboard.dm:173-200`); the zipline's tilted body
  (`grapple_gun.dm:114-123`); a held aquarium's fish (`aquarium_content.dm:87`); the action buttons' and the screentip's
  view bounds (`hud.dm:620`, section 77's row); the mouse pointer icons (`drag_drop.dm:128`, `:141`; question 7); the
  title screens and the lobby's tracker music (SStitle; question 5); the chameleon EMP flash of nothing (a client bug to
  reproduce first); the two "seen in a real client" rows (the slime crossbreeds', rainbow, prism and blood gun visuals;
  the holodeck, arcade, slots, roulette and summons visuals): each checked in shots, fixed where wrong.
- **Tests.** Client tests where the logic is the client's; shots for the rest.
- **Numbers.** DV1340-DV1344, seeds 19160-19179, not-translated section 368.
- **Parts** (one helper each; `.claude/campaign/logs/b9/handoff.md`):
  1. The world's texts and held things: the ticket machine's and the tickets' numbers, the signboards' hover text, the pie cannon's
     autoclick, a held aquarium's fish. **Done.**
  2. Bodies: the stools' sitter offsets, the zipline's tilted body, the ghost's lighting cutoff, the drag gestures' limits and the
     radial's grab upgrade. **Done.**
  3. The HUD, the pointer and the lobby: the action buttons' and the screentip's view bounds, the mouse pointer icons (question 7), the
     title screens and the lobby's tracker music (question 5). **Done** (`title1.mod` stays removed, D432).
  4. The held item's `flick` in the hand slot and the view model (moved from part 2: a protocol bump, the vis child's flick), and the
     real-client checks: the chameleon EMP flash of nothing (reproduce first), the slime crossbreeds' and the rainbow, prism and blood gun
     visuals, the holodeck, arcade, slots, roulette and summons visuals; each in shots, fixed where wrong. **Done.**

### B10. Navigate

- **Pieces.** `modules/mob/living/navigation.dm` whole (the Navigate verb, `create_navigation`, the path line and its
  images, `find_nearest_stair_or_ladder`, the destinations `GLOB.navigate_destinations`); the landmarks that register
  destinations (`landmarks.dm:621-635`); the navigate button on the human, cyborg, pAI, alien and larva HUDs
  (`human.dm:9`, `robot.dm:9`, `pai.dm:9`, `alien.dm:17`, `alien_larva.dm:12`) with the human's area creator button. The
  client's Navigate key already sends the button's click (`GameScene.Interaction.cs`); nothing answers it yet.
- **3D.** The path line's images are laid on the floor for that client only, as LO1 laid the bot path HUD.
- **Tests.** Gameplay: a player navigates to a destination and sees the line; a cyborg too.
- **Numbers.** DV1345-DV1349, seeds 19180-19199, not-translated section 369.
- **Parts.** One part (the package is small).

### B11. Other mobs' HUDs and the tutorials

- **Pieces.** The floor changer on the cyborg, ghost, larva, guardian, alien and dextrous HUDs (`robot.dm:27`,
  `ghost.dm:15`, `alien_larva.dm:7`, `guardian.dm:4`, `alien.dm:15`, `generic_dextrous.dm:24` with its area creator) and
  the human's (`human.dm:12`; the client draws its own floor changer, LiveHud's `floor_change`, which the screen object
  then backs); the living HUD's combat toggle, stamina and floor changer (`living.dm:4`, `:6`); the ghost HUD's scanner
  and data HUD toggles (`ghost.dm:17`); the player slime's HUD and power display (`basic/slime/`); the soulscythe's HUD
  (`soulscythe.dm`); the tutorials (`modules/tutorials`, SStutorials, `item_attack.dm:79`: switch hands and drop, their
  instruction screens and hand animation; completions kept in SQLite as tg's `tutorial_completions`).
- **Tests.** Gameplay: a cyborg changes floors from its button; a slime player sees its power; a new player gets the
  switch hands tutorial once.
- **Numbers.** DV1350-DV1354, seeds 19200-19219, not-translated section 370.
- **Parts.** (1) the floor changers on every HUD, the dextrous HUD's area creator, the living HUD's combat toggle and stamina
  (done); (2) the ghost HUD's scanner and data HUD boxes, the player slime's HUD and power display, the soulscythe's HUD (done);
  (3) the tutorials (done). The handoff: `.claude/campaign/logs/B11/handoff.md`.

### B12. The minimap

- **Pieces.** `modules/minimap` beyond `load_z` (D315): `add_minimap_blip` and the tracking blips, the minimap display
  with its toolbar and drawing, the minimap action, the minimap table; the blips of the mechs (`gygax.dm:78`,
  `honker.dm:61`, `marauder.dm:196`), the stairs and ladders (`stairs.dm:126-164`, `ladders.dm`), the syndicate turret
  (`portable_turret.dm:788-791`), the nuke and the disk (`_nuclear_bomb.dm:600-604`, `nuclear_authentication_disk.dm:30`),
  the syndicate cyborg models (`robot_model.dm:935`, `:974`, `:1012`; the highlander's part is B21's); the tacmap implant
  (`implant_tacmap.dm`, the nuclear outfits `outfits.dm:19`, `:44`, `:101`, Cayenne's `carp.dm:232`).
- **The form** is D430's answer to question 2: D315's minimap draws tg's blips for those tg shows them to; tg's display opens as a
  window from the minimap action and the table.
- **Parts.** (1) The blips (`_minimap.dm`, the tracking blip, `get_minimap_for_z`), every blip site and the tacmap implant, drawn on
  D315's minimap (protocol 112, DV1355): done. (2) tg's minimap display as a window (`minimap_display.dm`, the toolbar, drawing, labels,
  the floor buttons and dimmer) opened by the minimap action's `Trigger` (protocol 113, DV1356; the stat panel opens under the minimap,
  DV1357): done. (3) The minimap table (`minimap_table.dm`) and its drawing for
  its users (protocol 114, DV1358): done. Nothing is left (not-translated section 371 is closed).
- **Tests.** Gameplay: a nuclear operative with the implant sees the nuke's blip; the table's drawing reaches its users.
- **Numbers.** DV1355-DV1359, seeds 19220-19239, not-translated section 371.

### B13. The ghosts' and the admin ghost's leftovers

- **Pieces.** `isAdminGhostAI` and the Toggle AI Interact verb, with its readers (`observer.dm:848`,
  `_onclick/observer.dm:56`, `:76-85`, `computer.dm:414`, `transport_module.dm:731`, `budgetordering.dm:48`,
  `market_telepad.dm:275`, `_production.dm:458`, `autolathe.dm:448`, `records.dm:11`, `integrated_circuit.dm:417`, `:680`,
  `shell/airlock.dm:43`); the admin observer's ctrl and ctrl-shift clicks, alt right click and the drag of a ghost into a
  body (four live-partial rows); SSaugury's doom list for the ghosts (`immovable_rod.dm:36`, `:57`, and its other callers).
- **Tests.** Gameplay: an admin ghost with AI interaction opens an autolathe and an airlock; a ghost sees a rod on the
  doom list.
- **Numbers.** DV1360-DV1364, seeds 19240-19259, not-translated section 372.

### B14. The admin side of speech and of the client's login and logout

- **Pieces.** asay and dsay reached from speech: `speech.dm:46`, `living_say.dm:123`, `:127`, `imaginary_friend.dm:234`,
  `:238`, `observer_say.dm:42` (the puppet keys too); section 70's umbrella row (the OOC line and colours, mutes, bans,
  the prayer's boxed message, the spam mute); the imaginary friend's mutes and ban (`imaginary_friend.dm:274`,
  `:366-373`); the drone's auto-deadmin (`_drone.dm:213`); `client/New`'s ban cache (`client_procs.dm:569`), the admins'
  messages for the player (`:581`) and the interviews (`:289`, `:633`); the admin logout notice (`:642`); the charter's
  REJECT link and sound (`charter.dm:60`).
- **Tests.** Gameplay: an admin's `:a` line from the say bar reaches the admins; a muted player cannot OOC; a charter
  rename reaches the admins with its link.
- **Numbers.** DV1365-DV1369, seeds 19260-19279, not-translated section 373.
- **Parts.** (1) speech and the admin's login and logout: the asay and dsay sites, the ghost's puppet key, the VV speech
  impediment (`living.dm:2821`), the drone's auto-deadmin, `adminGreet` and `handle_admin_logout` (`client_procs.dm:510`,
  `:642`), the charter's REJECT link (done); (2) bans and messages: `is_banned_from` with tg's ban cache (`sql_ban_system.dm`
  `retrieve_ban_cache`, `build_ban_cache`, SSban_cache, `client_procs.dm:569`) on the server's `ban` table, so the OOC and
  Emote role bans (`ooc.dm:29`, `imaginary_friend.dm:366-368`, `mob_say.dm:179`) hold; `addclientmessage` and
  `GLOB.clientmessages` (`client_procs.dm:581`, filled by IsBanned's bypass notices) (done); (3) the panic bunker's interviews
  (`interview.dm`, `interview_manager.dm`, their windows, `client_procs.dm:289`, `:633`, the Tickets tab's counts
  `statpanel.dm:115-141`). The handoff is in the campaign scratch (`logs/b14/handoff.md`).

### B15. The admin panels on the database

- **Pieces.** The permissions panel (`permissionedit.dm`, `topic.dm:75`, the rank's `pretty_print_source`, the Edit Admin
  Permissions verb); the ban and unban panels (`sql_ban_system.dm` `ban_panel`, `unban_panel`, `topic.dm:1218`, the
  known alts' offer `known_alts.dm:78` and section 298's row); Whitelist Player; section 83's umbrella row (the panels,
  memos, the login greeting); the round's shuttle name in the database and the Fly Shuttle verb (section 80); the talk
  logs and links of section 80's row (checked first: AD9 may have done most).
- **Tests.** Gameplay: an admin bans a key from the panel and unbans it; a rank edit survives a restart.
- **Numbers.** DV1370-DV1374, seeds 19280-19299, not-translated section 374.

### B16. View Variables' hooks on types

- **Pieces.** `vv_edit_var`, `vv_get_dropdown` and `vv_do_topic` of: the narsie roundender (`narsie.dm:131`), the deadchat
  control component (two live-partial rows), the space vines' controller (two live-partial rows, `vine_controller.dm:49`,
  `:54`), the carbon (`carbon.dm:955`, `:972`), the anomalies (`_anomalies.dm:59`), the energy and ballistic guns
  (`energy.dm:331`, `ballistic.dm:256`), the cleanbot and the label (sections "Gaps C3" and "Gaps S3"), the dynamic
  rulesets (`_dynamic_ruleset.dm:120` and kin), the lipstick (`cosmetics.dm:26`), `COMSIG_GLOB_VAR_EDIT`
  (`edit_complainer.dm:19`), the DNA injector, the law rack (`law.dm:198`), the pAI card (`card.dm:92`), the song
  (`_song.dm:403`), the language (`_language.dm:97`), the dreams sect (`religion_sects.dm:660`).
- **Owners.** The ninja's `ninjadrain_act` in the same rows (`energy.dm:574`, the mop) is the ninja's (group 4); the
  stealing objectives (`objective_items.dm:255`, the stamps and documents) are the traitor's, ported: done here.
- **Tests.** Core: each edit's side effect; a sweep that every hooked type's dropdown builds.
- **Numbers.** DV1375-DV1379, seeds 19300-19319, not-translated section 375.

### B17. View Variables' windows

- **Pieces.** The dropdown actions that open windows or pickers: the circuit's and Dynamic's variable editor
  (`admin_panel.dm:62`, `dynamic_admin.dm:137`), Add Mood Event (`living.dm:2248`), Add Fantasy Affix (`items.dm:487-538`),
  Copy Outfit (`human.dm:742`), Apply DNA Infusion (`human.dm:823`), the hallucination, delusion and guardian givers
  (`living.dm:2972`, `:2988`, `:3002`), the steal target type picker (`objective.dm:665`, `pick_closest_path` exists
  now); the admin-deferred ones (Modify Traits, the armour picker, the colour matrix editor and tester, the hiddenprints,
  Godmode, Offer Ghosts; Navigate To Marked after B10); the mind's antagonist panel's rest (`_mind.dm`, `antag.dm`,
  `_mind.dm:256` `open_antag_vv`); section 84's umbrella row.
- **Tests.** Gameplay: an admin adds a mood event and a fantasy affix from View Variables.
- **Numbers.** DV1380-DV1384, seeds 19320-19339, not-translated section 376.

### B18. Map export

- **Pieces.** `admin/verbs/map_export.dm` (the Map Export verb) and build mode's map export mode; `get_save_vars` and
  `on_object_saved` of the airlock, poddoor, atmospherics and their components, air alarm, portable atmospherics and
  canister, button, pipe item, photo, ore silo, noticeboard, photocopier (13 live-partial rows).
- **The format** waits for the owner (question 3).
- **Tests.** Core: an exported area reloads with the same objects and saved vars; gameplay: an admin exports a room.
- **Numbers.** DV1385-DV1389, seeds 19340-19359, not-translated section 377.

### B19. The path debugger's path maps

- **Pieces.** `__HELPERS/paths/sssp.dm` and the path maps of SSpathfinder (`swarmed_pathfind`, `path_map_cache`,
  `path_map_fill`, `build_map`, `can_pass_build_map`, `get_valid_map`, `get_valid_maps`), `can_pass_info.compare_against`,
  `get_swarm_path_to` and `get_sssp` (`path.dm:50`, `:63`); the Pathmap Test (`path_debugger.dm:182-251`) drawn on the
  admin's client.
- **Tests.** Core: a path map's distances against the A* path; gameplay: the Pathmap Test shows its map.
- **Numbers.** DV1390-DV1394, seeds 19360-19379, not-translated section 378.

### B20. The events' admin setups left

- **Pieces.** `/datum/event_admin_setup` of the stray and dark matter meteors, the sandstorm, the immovable rod, the stray
  cargo and syndicate pod, the shuttle catastrophe and loan, the heart attack, the mass hallucination, the wisdom cow
  (the carp migration's is done), the space vines (`tgui_input_checkboxes`), the disease outbreaks
  (`disease_outbreak.dm:73-247`), the bitrunning glitch (`event.dm:38-69`), and section 287's list (the supermatter surge,
  the department revolt, the scrubber overflow, the madness text).
- **Tests.** Gameplay: an admin forces a stray meteor of a chosen type and a sandstorm from a chosen side.
- **Numbers.** DV1395-DV1399, seeds 19380-19399, not-translated section 379.

### B21. The admin verbs left

- **Pieces.** Reset Tram (`transport/admin.dm`); New Black Market Item with the market crash event
  (`events/market_crash.dm`); Make pAI (`pai/debug.dm:1`); the AI triumvirate (`job_traits.dm:180`); the highlander event
  (`make_scottish`, the claymore, `highlander_datum.dm`); the gondola pod of the pod launcher (`supplypod.dm:385`); Set
  Round End Sound and the round end's sound (`playsound.dm`, `ticker.dm:786`, `:849`); the jukebox playing an uploaded
  track and Browse's Download (`components/jukebox.dm`, `jukebox_moderation.dm`); the admin proc call circuit component
  (`wiremod/components/admin/proccall.dm`); the admin newscaster's photos (`admin_newscaster.dm:72`, `:96`) and the
  SpaceBet app (`betting.dm:182-193`); the other untranslated `ADMIN_VERB`s of the admin campaign's areas
  (`create_or_modify_area`, `library_control`, `manage_sect`, `release`/`unprison`, `stealth`, `set_ooc_color`, ...),
  each ported or given a row.
- **Tests.** Gameplay: an admin resets the tram, adds a black market item, makes a pAI, sets the round end sound.
- **Numbers.** DV1400-DV1404, seeds 19400-19419, not-translated section 380.

### B22. The smites and admin items left

- **Pieces.** The Hitsplat and Stackout smites (`components/hitsplat.dm`, maptext damage numbers); Fully Immerse
  (`immerse_player`, manual breathing and blinking); Puzzgrid (`/datum/puzzgrid`, the window, Validate Puzzgrids); the
  battle royale (`devices/battle_royale.dm`, `implant_battle_royale.dm`); the admin, VV and VR outfits
  (`outfits/standard.dm`, `vv_outfit.dm`, `vr.dm`; the ERT's came with off-station); the admin goggles' blueprint view
  (`engine_goggles.dm:189`); the debug leash spawner (`leash.dm:189`); the field debug multitool (`multitool.dm:327-340`).
- **Tests.** Gameplay: each smite on a test mob; the goggles show the area colours.
- **Numbers.** DV1405-DV1409, seeds 19420-19439, not-translated section 381.

### B23. Debug and serialization

- **Pieces.** The AI event logger's lines left (`bot_subtrees.dm:49` and section 295's row); the hard delete's clear of a
  datum's Lua references (`garbage.dm:355`); SSair's tgui refresh of the Atmos Control Panel (`air.dm:217`); the map
  loader's verification report (`parsed_map.check_for_errors`, `mapping/verify.dm`); the hallucination debug pickers
  (`hallucinations.dm:172`, `:225`, `:238`); the nature map generator's debug verb (`mapGenerator.dm:139-206`); the datum
  serialization (`serialize_list`: `_martial.dm:46`, `/datum/memory`); section 84's umbrella row of moods, memories,
  honorifics and the lag switch (the lag switch is live; the rest checked).
- **Tests.** Core: a serialized martial art and memory round trip; the verification report on a broken map.
- **Numbers.** DV1410-DV1414, seeds 19440-19459, not-translated section 382.

### B24. The CTF minigame

- **Pieces.** `modules/capture_the_flag` whole (the controller, the game, the classes and equipment, the voting, the
  player component, the panel, the map loading) with its maps converted; the minigames menu's entry
  (`minigames_menu.dm:52`), the ghosts' CTF panel, Unload CTF (`debug.dm:658`), and the CTF parts of the Secrets row
  (section 287, classed "4: the CTF minigame") and of `stationCollision.dm`.
- **Tests.** Gameplay: two ghosts join the teams, one captures the flag, the round ends.
- **Numbers.** DV1415-DV1419, seeds 19460-19479, not-translated section 383.

### B25. The basketball minigame

- **Pieces.** `modules/basketball` beyond the ball (ported): the controller, the teams, the hoop, the referee, the map
  loading and its maps; the minigames menu's entry (`minigames_menu.dm:58`).
- **Tests.** Gameplay: two players score through a hoop and the controller counts it.
- **Numbers.** DV1420-DV1424, seeds 19480-19499, not-translated section 384.

### B26. The deathmatch minigame

- **Pieces.** `modules/deathmatch` beyond the pads, modifiers and scoreboard on main: the controller, the lobby and its
  window, the loadouts, the maps and modifiers (`deathmatch_modifier.dm:600`), the minigames menu's entry
  (`minigames_menu.dm:64`); the loadouts' pirate and cloner parts stay their owners'.
- **Beside the port's arena** (DV583-585): question 6.
- **Tests.** Gameplay: two ghosts join a lobby, pick a map and loadout, fight, and the winner is announced.
- **Numbers.** DV1425-DV1429, seeds 19500-19519, not-translated section 385.

## 4. Handed to computer A

The wizard's award sites (rows `soulstone.dm:265`, `grand_ritual/grand_rune.dm:3`) are computer A's wizard sweep's
(`parallel.md` section 1); A gives them once B1 has landed, or classes them as waiting for it.

## 5. Stale on main

Spot-checked on 2026-12-09 against `campaign` (= main plus the kit). The package that owns the theme removes the row (or
B1 does them at its start, with the inventory's other cleanup).

| Inventory row (site) | Done by |
|---|---|
| chat.md 3's Radio list and Message button (s72) | `godot/scripts/Hud/ChatWindow.cs` (`OpenRadioMenu`, the Message button) |
| the shuttle manipulator (s80) | `godot/scripts/Shared/Tgui/Interfaces/ShuttleManipulator.cs`, `controllers/subsystem/shuttle.cs` (AD6b) |
| `code/datums/ai/bt_viewer.dm`, `admin_ai_templates.dm` (s104) | `datums/ai/bt_viewer.cs` (AD11a), the AI templates (AD5a) |
| `code/datums/ai/` EVLOG lines, controller snapshot (s104) | the Event Logger (AD12); what is left is section 295's row (B23) |
| `code/__HELPERS/filters.dm:4` (s24) | `__HELPERS/filters.cs` `master_filter_info`, `view_variables/filterrific.cs` (AD12) |
| `chem_recipe_debug.dm` (s120) | `reagents/chemistry/machinery/chem_recipe_debug.cs` (AD12) |
| `admin/verbs/debug.dm:569` Colorblind Testing (s293) | `admin/verbs/color_blind_test.cs` |
| `admin/verbs/debug.dm:676` Toggle Pathfind Testing (s293) | `admin/verbs/path_debugger.cs` (its Pathmap Test is B19's) |
| `admin/verbs/light_debug.dm:15` (s294) | `admin/verbs/light_debug.cs` (AD12; the glow overlay is section 295's row) |
| `check_antagonists.dm:98-117`, `:8`, `:10`, `:33` (s131) | `admin/topic.cs` handlers, commit "Admin links: JMP, VV and the Round Status buttons reach their handlers" |
| `verbs/secrets.dm` (power-admin) | `admin/verbs/secrets.cs` (AD6a); what is left is section 287's Secrets row |
| `_nuclear_bomb.dm:676` lag switch (s148) | `nuclear_bomb/_nuclear_bomb.cs:890` (`SSlag_switch.set_measure`) |
| `pray.dm:80` nuke request (s148) | `admin/verbs/pray.cs:132`, `requests/request_manager.cs` |
| `pray.dm:58-60`, `:82-83` comms notification (s200) | `admin/verbs/pray.cs:91-96` |
| `admin/topic.dm:928` language menu (s173) | `admin/topic.cs:1477` |
| `admin/verbs/debug.dm:499`, `topic.dm:1040` station goals (s182) | `admin/topic.cs:1163`, `admin/verbs/debug.cs:770` |
| `admin_verbs.dm` virus panel (s228) | `admin/verbs/secrets.cs:260` (`AdminCreateVirus`), the Give Disease verb in `admin/admin_verbs.cs` |
| `manager.dm:86` Adventure Manager (s249) | `explorer_drone/manager.cs` (`datum_admin_verb_adventure_manager`) |
| `events/anomaly/anomaly_weather.dm` setups (s176) | `events/anomaly/anomaly_weather.cs` (AD6a) |
| `events/earthquake.dm` setup (s178) | `events/earthquake.cs:235` (AD6a) |
| `adminjump.dm:48`, `:77` (s283) | `admin/verbs/adminjump.cs:151`, `:189` (the Aghost verb) |
| `topic.dm:42` getplaytimewindow (s283) | `admin/topic.cs:538` |
| `topic.dm:361` showmessageckey (s283) | `admin/topic.cs:829` |
| `topic.dm:901` playsoundto (s283) | `admin/topic.cs:1376` |
| `topic.dm:910` individuallog (s283) | `admin/topic.cs:1461` |
| `topic.dm:981` borgpanel (s283) | `admin/topic.cs:1532` |
| `topic.dm:1002` spawn_panel (s286) | `admin/topic.cs:292` |
| `admin/smites/supply_pod.dm` (s284) | `admin/smites/supply_pod.cs` (AD6b) |
| `admin_investigate.dm:56` notes (s291) | `admin/admin_investigate.cs:56` (`browse_messages`, AD13d1) |

29 rows. Partly done, kept in their packages narrowed: the chat settings (highlights on main, B6), the carp migration's
setup (B20), section 83's panels (most done by the admin campaign, B15), the loading screen's spin (the kit has it, B8).

## 6. Open questions for the owner

Answered: the owner accepted every proposed answer on 2026-12-09 (D430).

1. **tg's stat panel in first person (B3).** Proposed: one client window toggled by a key (tg's F-key stat browser), with
   tg's tabs (Status, the verb tabs, MC and Tickets for admins, SDQL2, the spells); the Commands window becomes its verb
   tabs, so there is one place for verbs.
2. **tg's minimap beside D315's (B12).** Proposed: D315's minimap stays; tg's blips are drawn on it for those tg shows them
   to (by blip tag); tg's larger minimap display with its toolbar and drawing opens as a window from the tacmap implant,
   the minimap action and the minimap table.
3. **Map export's format (B18).** tg writes BYOND `.dmm`; the port's maps are `.as3dmap`. Proposed: write `.as3dmap` with
   tg's `get_save_vars` selection (a `.dmm` cannot carry the port's 3D data), saved through the client's file prompt
   (AD13e).
4. **tg's keybinding datums and the controls rework (B5).** Proposed: tg's registry and datums are translated as tg has
   them and run on the server; the client's Controls page and presets (DV720) stay the binding UI and send a datum's name;
   datums the client has no key for get one in the Classic TG preset (tg's default key) and none in the SS14 preset.
5. **The title screens and the lobby music (B9).** Proposed: the lobby keeps its layout; tg's config title screens
   (SStitle) are its background picture, chosen per round as tg does; the tracker `title1.mod` is rendered to Ogg once at
   conversion (as the MIDI samples were, D360), with a free tool. Withdrawn by D432: the track stays removed (D344).
6. **tg's deathmatch beside the port's arena (B26).** Proposed: tg's deathmatch minigame is ported whole (D358 names it):
   ghosts join its lobby from the minigames menu, its maps loaded as templates; the port's arena map (DV583-585) stays a
   round map as it is.
7. **The mouse pointer icons (B9, cannot be shown as tg does).** The first-person client has a crosshair and no pointer.
   Proposed: while tg sets a pointer icon (full auto, a press or release icon), the crosshair shows that icon instead.

## 7. Results

(one paragraph per package as it lands)

**B1, the achievements system.** SSachievements whole (enabled with the server's database, the metadata, the save at
the server's shutdown), `/datum/award` with every achievement, score and progress score (`LoadHighScores`, the progress tabs of the
Fishdex and the PDA themes), the achievement data and `client.give_award` / `get_award_status`, all on the server's SQLite tables
(`IAdminSql`, D360; the admin panel now reads SSachievements). The Achievements tgui window (`godot/scripts/Shared/Tgui/Interfaces/Achievements.cs`:
the categories, the icons of `achievements.dmi` locked and unlocked, the high scores, the progress entries drawn by the client,
DV1300), opened by the Check achievements verb; the unlock line and the chosen sound (`sound_achievement` is a client Setting,
DV1301). The round end: the speed round, the hardcore random score and its report, the service awards with the cook's and the
bartender's tourist scores, the achievements' report. The readers: the gold wheelchair, the virtual pet's locked hats, the PDA's
found themes, the maintenance theme's award; the `kill_achievement` element and the tendril give their awards. The 29 stale rows
of section 5 are closed. tg at this snapshot has no hub medals, so nothing is left as a seam. The other award sites are B2's; the
client's entry to the verb waits for B3's OOC tab. Tests: core `AchievementsTests`, `AchievementsRoundEndTests`; server
`AchievementsDatabaseTests`, `AchievementsClientTests`, `AchievementsGameplayTests`.
**B3, tg's stat panel (D430; DV1310-DV1312).** SSstatpanels is live whole but the interviews (the panic bunker's, not ported): each client gets the "statbrowser" tgui window at login with its load check, the Status tab (the round, the map, the times and the mob's own `get_status_tab_items`), the verb tabs (`init_verbs`, `serialize_verb`, `add_verb`/`remove_verb`'s lists), and for an admin the MC tab (every live `stat_entry`), the Tickets tab (`admin_help_tickets.stat_entry` with the ticket and ticket list statclicks) and the SDQL2 tab (`generate_stat` and its statclicks); the Debug Stat Panel admin verb toggles the debug tab. The client draws the page as one window toggled by F7 and the HUD strip's button (the Commands window became its verb tabs); the server keeps the page's state as the window's data and builds its links as statbrowser.js does, and the client follows only those (DV1312). The old version-78 verb list stays on the wire. Left: the interviews in the Tickets tab (statpanel.dm:115, waits for the interviews); the generated-only subsystems with a `stat_entry` that are not live (augury, ipintel, ping, profiler) have no MC line until they are. Tests: `StatPanelTests` (seeds 19040-19049), `StatPanelGameplayTests` (seed 19050).

**B2, the achievements given in play.** tg's `give_award` and `get_award_status` calls at the 37 sites of the inventory, each as
tg makes it (its award, value, conditions and place in the proc): the swirlie, the vendor squish, the self-ouch, the samaritan,
rule 8, the ascension, the autolathe's upgrade, the arcades, the souvenir, the red pill, God's wrath, the frenching, the
springlock, the sandman, the tram surfer, the bag of holding, clever girl; the sites with their own logic: the legendary miner,
the cigarette eaters (a round's count), the Intento's best game, theoretical limits, the mafia roles' awards, the Sisyphus awarder
component (live), the spicy handshake, the cleanboss, Cayenne's disk, helbital's janken, the maintenance pill score, look out sir,
the rocket holdup, desensitized; and the circle game, the too-slow high five, clickbait, the feat of strength, the earthquake
victim and the healthy heart. The sweep made the comments left in ported code live: the snail, time waste, hot damn (the cowboy
boots' table-slam yell with it), Kong, no parking, the meteor examine and punch awards, the legendary fisher and the Fishdex's
catches. DV1305 (clever girl gives the mob, where tg passes the element), DV1306 (the cigarette award passes its eater), DV1307
(Cayenne's `client?.`). The sites in code not ported yet (the cult, the heretic, the space dragon, the clown car, the style meter,
the Indebted quirk) are rows of not-translated section 361. Tests: core `AchievementsInPlayTests`; server
`AchievementsInPlayGameplayTests` (the swirlie, the vendor squish, the self-ouch and the samaritan, each once and saved).

**B4, verbs (no deviation; DV192 retired).** BYOND's `verbs` list on `/atom/movable` (lazy, from the type's declared verbs), read by
the stat panel's verb tabs and the right-click radial. The object verbs (`set src in`): Flip cap, Rename photo, Invert Pipe, Spin
Chamber, Empty Spray Bottle, Toggle Open, Move To Top, Pick up and Toggle Magboots on the radial and as typed commands; an obj's own
`verbs` list. The mob's: the Pull verb taken away and given back by the pull force, the context verbs (Pull, Examine, Point To) typed
without a target with SSverbs asking for the argument (`VERB_ARG` metadata), Jump to Mob and Observe by name, the verbs after a mind
transfer, `add_verbs_from_config`, Toggle hotkey buttons. The round end: the report in tg's "roundend" browser window, kept in the
player's and the server's files (over a reboot, in the host's memory), the "Show roundend report" action button (`round_end` of
`actions.dmi`) and its chat link, and the Your Last Round and Server's Last Round verbs. The verbs without a category stay out of the
stat panel as in tg's `init_verbs`: tg's command bar is B6's. Left: Export Preferences (the preferences download); section 107's
J3 umbrella row held no verb and went to B18 (the photo's `get_save_vars`). Tests: core `ObjectVerbsTests`, `MobVerbsTests`,
`RoundEndReportTests` (seeds 19060-19077); server `VerbsGameplayTests` (19078-19079: a cap flipped and a photo renamed from the
inventory wheel and the command line, the report reopened from its button and from Your Last Round in the next round), and
`AntagonistGameplayTests`, `TraitorGameplayTests`, `RoundEndGameplayTests` read the report window.

**B5, tg's keybinding datums and the preferences still read as defaults (D430; DV1320-DV1324).** tg's keybinding registry runs on the
server: `init_keybindings`, `init_emote_keybinds`, `GLOB.keybindings_by_name` and `GLOB.default_hotkeys`, every `/datum/keybinding` type,
`keyDown` and `keyUp` over the bound datums; the datums that drive BYOND's skin send their signal only (DV1320). The client's Controls page
stays the binding UI (DV720): the datums it has no action of its own for are its rows, in a folding group per tg category (the target keys,
look up and down, combat mode, block movement, the hands, give, the robot's, the AI's and the admin keys, one per emote), and their key
sends the datum's name with the crosshair's turf (protocol 109's NamedKeybinding, DV1322); Classic TG gives them tg's keys where the port
does not need the key to play (DV1321). The admin ghost's hotkeys (the player panel, a ghost made human) and Spawn Search's Alt keys work.
The preferences reach their readers: the darkened flash, the recoil multiplier, the double-click toggle (the sleep button as tg: a double
click sleeps) and the window layout (written by the layout toggle, read into the window's config, protocol 109); the tgui input switch keeps
the tgui window (DV1323). The savefile loads the key bindings, checks them for new datums and sanitizes them. The key-combo window
(`tgui_input_keycombo`, the client's KeyComboModal) binds a key to an action button with an alt-click; the key shows on the button and
fires it (the client sends every key in tg's form, protocol 109's KeyCombo, DV1324). Left: the target keys' game log (section 364), the
lobby music and the message of the day (B9, B6), the game preferences window (section 79). Tests: core `KeybindingRegistryTests`,
`PreferenceReadersTests`; server `ProtocolV109Tests`, `TgKeybindingKeysTests`, `ControlPresetTests`, `KeybindingDatumGameplayTests`.

**B6, the chat (DV1325-DV1327).** tg's word filter whole: `config/word_filter.toml` (shipped as tg's), the IC, OOC and PDA filters with their reasons, `is_ic_filtered`, `is_soft_ic_filtered`, `is_ooc_filtered` and the PDA filters at their call sites (say, emote, OOC, the dead chat, the PDA messenger, the signboards, the newscaster, the AI law modules), and the message of the day in the lobby and by the MOTD verb. The speech procs read each player's own preferences (`safe_read_pref`, `get_chat_toggles`, the typing indicator's); an inert toggle preference reads its default (DV161 narrowed). OOC skips a receiver who ignores the sender, with tg's Ignore and Unignore verbs. The chat window gets tg's page settings (add, rename, reorder, mute, types, remove), the saved log (pages and 1000 lines, tg's reconnected line) and the HTML export, the lines' tooltips and the linkified web addresses (opened in the browser, never sent to the server); the login's chat panel markers are closed (the client's chat window stands for tg's browser panel). DV1325 (a filter without word-bound words keeps tg's groups), DV1326 (the soft filter's log), DV1327 (the chat window's own look; the ping and connection notices elsewhere). Left: tg's command bar and the Now Playing widget (not-translated section 72), the highlight sound and the stat panel's text settings. Tests: core `ChatFilterTests`, `ConfigurationTests`; server `ChatFilterGameplayTests` (seeds 19110-19112), `ChatLogTests`, `ChatStylesTests`.

**B8, the tgui kit's leftovers (DV1335, DV1336).** NumberInput drags by its step and stepPixelSize past tgui-core's threshold and sends on release (DV1335: tickWhileDragging's mid-drag sends are left out, a data update rebuilds the field); the loading screens' toolbox, the greyscale menu's cog and the Spectre-Meter's ghosts spin (a progress bar draws its children); Font Awesome's regular face draws the outline "-o" icons and tg's icon font drawings the "tg-" icons (the icon converter copies both, with their attributions); a node's fontFamily carries to its children (the forbidden lore's copperplate, the Spectre-Meter's Comic Sans, the Exodrone's monospace and its Nanotrasen logo); Pet Day's pet designer whole (`pet_designer.dm`, the PetBuilder window, the pet in its carrier at the join; DV1336: the carriers' pictures are their GAGS icon). Closed as stale: the markdown viewer and section 77's row of undrawn machine windows. Left: tgui-core's fuzzy search (its source is not in the snapshot; the operating computer, the ore silo and the atmos handbook keep a substring search) and the greyscale menu's spinning file button. Tests: server `TguiKitLeftoversTests`, `NtosDeviceAppsWindowsTests`; core `PetDesignerTests` (seed 19140).

**B7, the chat icons (DV1330, DV1331; done in 3 parts).** `getFlatIcon` is the universal icon's flattening (`get_flat_uni_icon`, DV1330): the
recipe of an atom's underlays and overlays sorted by layer, each blended at its offset, which the client draws stacked from its own
icons. The ID card's, the trading card's, the wallet's and the flesh ID's `get_cached_flat_icon` (the cards cropped to tg's
`ID_ICON_BORDERS`) are their pictures in chat again, as tg has them: the examine title, the ID strings, the TCG card's and the card
binder's name chaser, the bank card's messages (DV937 narrowed); the icon snapshot's `makeImg` flattens. Found done on main and
closed: the emoji (`emoji_parse.cs`), the ion law's picture, the corgi's pinned card, the reactions' impure and overheated lines'
pictures. Tests: core `ChatPicturesTests`; server `ChatIconsGameplayTests` (a wallet's examine picture reaches the client, which
draws the card over the wallet). Part 2: `costly_icon2html` makes the loot panel's picture of a mob or a many-overlay thing (the
flat icon's recipe, drawn by the window as tg's `Image`); `icon2base64html` (DV1331: the icon's recipe in place of base64 PNG data)
gives an uplink purchase its picture in the round-end report, which a page now draws in its line when the `<img>` is an icon
(`class='icon'`, as in the chat) and as a block otherwise; the chalk outline masks out the flat icon of the body
(`crayon.dm:64`), so only the outline stays. Tests: core `ChatPicturesTests` (seeds 19123, 19124), `LootPanelTests`; client
`HtmlPageTests`. Part 3: the language icon over a speaker (`chatmessage.dm:177`): the server builds the language's icon as tg does
(the "unknown" mark over it for a partly understood language, scaled to 9 pixels, cached by language) and puts its picture tag in
front of the runechat text, after the emphasis so the recipe's separators stay intact; the client's runechat draws the line's
pictures before its first line, after the radio or emote icon, and the over-the-head translation keeps them in front. A dev command
`buy [WHO] TYPE` presses the uplink's buy button for a traitor (for the round-end report's shot). Tests: core `ChatPicturesTests`
(seed 19125); client `RunechatModelTests`, `ChatTranslationTests`; server `ChatIconsGameplayTests` (seed 19126: an OOC emoji reaches
the hearer's chat as the set's picture, a Draconic line's runechat carries the 9-pixel lizard icon). Section 366 closed.

**B9, the client's presentation of the world (done, 4 parts).** Part 1, the world's texts and held things: the client draws
a moving thing's own maptext on its picture card, turned, tilted and ordered with it (a ticket's number lying in the world; the machine's
and the hand slot's were drawn already, so DV301 is withdrawn), and a private image's maptext over the thing it hangs on (a written
signboard's text for the player hovering it, _signboard.dm:173-200). A held visual (a fish tank's fish, aquarium_content.dm:87) is part of
its holder's picture while the holder is not on a turf (a hand, a pocket, a bag), and an entity of its own on the floor as before. The pie
cannon's autoclick was live since protocol 34 (the client's MouseDown): a gameplay test now pins it. Tests: server
`PieCannonGameplayTests`, `WorldMaptextGameplayTests`, `AquariumGameplayTests` (seeds 19160-19164). Part 2, bodies: a standing mob's own
pixel_z (tg's `add_offsets` z: a stool's sitter 4, a bar stool's 7, chair.dm:336, :376) was lost in the picture's drop to the floor; the client
gives it back as height (`RiderPose.SeatLiftPixels`), with the mob's data HUD images and the own eye. The zipliner's turn (grapple_gun.dm:121-123)
is drawn as tg turns the picture (the compositor applies the root's transform); its far-side view is a question for the owner (section 368).
The radial's Grip, Choke or Strangle tightens the grip on a pulled body outside combat mode, where the ctrl-click lets go (DV66, DV1340), and
tg's own ctrl entry, which would let go there, is left out. Found done: the ghost's lighting cutoff (the vision of protocol 31 and the
ported `default_lighting_cutoff`) and the drag gestures' limits (tg's grabs landed; tg has no drag of a body onto a hand). Tests: client
`RiderPoseTests`; server `BodyPresentationGameplayTests` (seeds 19165, 19166); core `MiningGearTests` (the zipliner's transform). Part 3,
the HUD, the pointer and the lobby: tg's `client.mouse_pointer_icon` (the full-auto weapon pointer, the press and release icons of
drag_drop.dm:128/:141, an ability's or admin tool's target, `update_mouse_pointer`'s) reaches the client in protocol 111's PointerIcon, and
the crosshair shows that icon in its place, its BYOND state (`all`, `over`, the plain one) animated, the hotspot on the aim (question 7,
DV1341). SStitle is translated whole: the round's title is one of the server's `config/title_screens/images/` as tg picks it (not `exclude`
or `blank.png`, a map's own on its map, `rare+` at 1 %) or tg's default; a PNG one reaches the clients as a runtime image; the lobby draws it
as its background, the splash screens of the round's start and the splash turf show it, and the port's own lobby picture stands in for tg's
default title (question 5, DV1342). The action buttons' view bounds and the screentip's width are never (the view has no tile size, D361;
the screentip is the client's, DV28). `title1.mod` stays removed (D432: D344 removed it for having no licence; the lobby shows the owner's
picture). Tests: protocol `ProtocolV111PointerIconTests`; client `PointerIconsTests`, `TitleScreensTests`;
server `PointerIconGameplayTests` (seeds 19167, 19168); core `TitleScreenTests` (seeds 19169-19172). Part 4, the held flick and the
real-client checks: a held or worn item's `flick` (the analyzer's `health-scan` when it scans, health_analyzer.dm:73) rides its hand box's
vis_contents child in protocol 111 (the look's bit 6) and plays once over the item's picture in the hand slot and on the first-person view
model. The chameleon EMP's "flash of nothing" was reproduced in the code: a new look whose icon sheet still loaded in the background drew
nothing, until the next look on a floor item (the static builder kept no wait for a thing with nothing drawn) and for a few frames on a
moving one; both now keep the old picture until the new one is in. The crossbreeds' and the recreation machines' looks were checked in
the code (the HSL colour filter and its looping chain, the override image, the animated states, the tgui windows) and are shot by the B9
script; their rows wait for the lead's look at the shots, the holodeck and the summons for a real client on MetaStation (sections 243, 247).
Tests: protocol `ScreenChildFlickCodecTests`; server `HeldFlickGameplayTests` (seed 19173).

**B10, Navigate.** `mob/living/navigation.dm` whole: the Navigate verb (hidden, run by the HUD's navigate button, which the
client's Navigate key clicks), its list of destinations (the navigate destination landmarks, "(Above)" and "(Below)" on a multi-z
level, the nearest way up or down), the path by SSpathfinder with the navigator's access, the line of `navigation.dmi` images on
its tiles in the navigator's `client.images` alone, tg's 15 s and 5 s cooldowns, the cut by the verb again, on death and on a
change of level, `find_nearest_stair_or_ladder`. The navigate and area creator screen objects are live, the navigate button is on
the human's, the cyborg's, the pAI's, the alien's and the larva's HUDs and the area creator button on the human's (the client
already hid the human's buttons behind its keys and Tab). The client lays the line flat (HIGH_PIPE_LAYER on the game plane) and
plays tg's fade in and shine on it, as an image's animation is not replicated (DV1345). Left: the area creator for an admin ghost
with the AI interaction (`isAdminGhostAI`, B13; not-translated section 369); the dextrous guardian's area creator button stays
with its floor changer in B11's row. Tests: `NavigationTests` (core, 4), `NavigationShineTests` (client, 4),
`NavigationGameplayTests` (server: a human and a cyborg navigate, 2).

**B11, other mobs' HUDs and the tutorials (done, 3 parts).** Part 1, the floor changers and the living HUD: tg's floor
changer on the human's, the cyborg's, the ghost's, the larva's, the adult alien's, the guardian's, the dextrous HUD's and the
living HUD's screens at tg's places (the human's and the ghost's vertical one; the client's Docked changer, DV793, now has the
server's object behind it), the dextrous HUD's area creator (its screen type made live by B10), and the living HUD's combat
toggle and stamina display for basic mobs. The changer's click takes any mob as tg's untyped `user` does, so a ghost's changer
moves it a level. Tests: core `MobHudButtonsTests` (seeds 19200-19202); server `FloorChangerGameplayTests` (seed 19203).
Part 2, the ghost's boxes and the slime's and the soulscythe's HUDs: tg's seven toggle boxes on the ghost HUD, three to a row
(the health, chem and gas scanners, ghost vision and the data HUDs light up while on; the t-ray box scans, with the observer's
`tray_view` verb, and the darkness box cycles the cutoff); the player slime's hunger and power level displays (its power out of 10,
the shock picture from 7 up); the soulscythe spirit's blood level display and its combat toggle at the zone selector's place. tg's
spirit never refreshes its display (its `Life` skips the parent): it does here (DV1350); the vampire's display now counts too.
Tests: core `MobHudButtonsTests` (seeds 19204-19206); server `SlimeHudGameplayTests` (seed 19207).
Part 3, the tutorials: SStutorials and tg's two contextual tutorials, suggested by the melee attack chain when a player hits an item
with an item (`item_attack.dm:79`): with the other hand empty, the switch hands tutorial (the other hand's picture flies to its box,
then the instruction bar names the swap key, then "Pick something up!"), with it full, the drop tutorial (the drop button's picture,
the drop key); the "Remind me later" button hides one without finishing it. A finished tutorial goes into the server's database as
tg's `tutorial_completions` and is read back when the player connects, so it comes once; the player row's `firstseen` is tg's
`player_join_date`, so a player older than a tutorial's date never gets it, and without a database only the server's
`GIVE_TUTORIALS_WITHOUT_DB` setting gives them. The moving picture starts at the crosshair, the middle of the screen, where tg starts
it at the pointer (DV1351). Also fixed: a ghost in the first-person view no longer has its own sprite drawn in its face (the own mob is
left out of every first-person view). Tests: core `TutorialsTests` (seeds 19208-19212); server `TutorialsGameplayTests` (seed
19213); client `LookDownTests` (the own mob's hiding).

**B12, the minimap.** D430 question 2's form: D315's minimap stays and tg's minimap comes on top of it. Part 1, the blips: `_minimap.dm`,
the tracking blip, `get_minimap_for_z` and every blip site (the dark mechs, the stairs and ladders, the syndicate turret, the nuke and the
disk, the syndicate cyborg models, the nukie medbot, Cayenne) with the tactical map implant and the operatives' outfits; the client's
minimap draws tg's blips for those whose minimap action lists their tags (protocol 112, DV1355). Part 2, tg's minimap display as a window
of the client (protocol 113, DV1356): the minimap action's Trigger, the display with its blips, the drawing and labels shared by
annotation tag, the hover text, the floors, the toolbar's pens, eraser, clear and label buttons, the dimmer; the window's mouse comes
back as BYOND's mouse procs on tg's objects; the stat panel opens under the minimap (DV1357); a dev verb `action` presses an action.
Part 3, the reconnaissance platform (`minimap_table.dm` whole): a touch, or a click from up to three tiles, plays the hologram's startup
to every client and opens the station's nuclear display for the toucher 5.1 s later, with the pens for TRAIT_MINIMAP_TABLE_DRAW (the
leader's implant); the projecting table's hologram overlay (scaled to stand under the room's ceiling, DV1359); its light centred on its two tiles and pulsing as tg's loops (protocol 114,
the light flags' bit 3, DV1358); its viewers' blips on their minimap (`MinimapSeam.BlipTagsOf`); the window's close button, a second
touch or a walk out of range hides the map, and the hologram closes ten seconds after the last viewer or at a loss of power. The table's
drawing reaches every viewer and the operatives' implant maps by the nuclear annotation tag. Nothing of `modules/minimap` is left.
Tests: core `MinimapBlipTests`, `MinimapDisplayTests`, `MinimapTableTests` (seeds 19221-19236); server `MinimapBlipGameplayTests`,
`MinimapDisplayGameplayTests`, `MinimapTableGameplayTests` (19220, 19230, 19237), `ProtocolV113Tests`, `ProtocolV114Tests`.

**B13, the ghosts' and the admin ghost's leftovers.** `isAdminGhostAI` and the Toggle Admin AI Interact verb (TRAIT_AI_ACCESS on
the admin's client, as tg), with `HAS_SILICON_ACCESS` and `HAS_AI_ACCESS` reading it and every reader the port had left as a GAP
(about thirty sites: tgui's states, the machines' interaction and AI clicks, a ghost's click to `attack_ai`, the airlock, the APC,
the consoles, the lathes' drag, the circuits, the wires, the modular computers, the area creator, the telepad and more); the admin
observer's alt right click (tags the ghost itself, as tg) and the drag of a ghost onto a body (`cmd_ghost_drag`, with tg's Yes/No
alert); the ctrl and ctrl-shift clicks were already live. SSaugury whole: the meteors and the immovable rods on the doom list, the
ghosts' Auto Follow Debris action (`meteor.dmi` "flaming") while anything is on it, the watchers following the biggest doom, the MC
tab line. Kept tg bugs: the elevator's radial refuses a ghost, and the meteor's shake skips no watcher. Tests: core `AdminGhostTests`
(seeds 19240-19245) and `AuguryTests` (seed 19246); server `AdminGhostGameplayTests` (seeds 19248-19249). Not-translated section 372.

**B14, the admin side of speech and of the client's login and logout (part 1 of 3).** asay and dsay are live from the say
window's Admin channel, which tg's admin say key opens for an admin (the client's key for the `Admin` keybinding datum, F3
in Classic TG, DV1365), and from the say keys of the living (`:d`; `:p` is tg's entertainment radio key, which takes the
letter from asay in tg's own table), the ghost (with `:j`, the body it left speaks) and the imaginary friend; the admins' VV "Impede Speech" (`admin_give_speech_impediment`); the drone's silicon auto-deadmin
(`AUTO_DEADMIN_SILICONS` or the admin's own toggle); `adminGreet` with `handle_admin_logout` (the server writes tg's shipped
`ANNOUNCE_ADMIN_LOGOUT`, so the admins read "Admin logout" during the round; the TGS relay stays a row, section 373); the
charter's proposal to the admins with the proposer's links, the REJECT link (`topic.dm:879`, `reject_custom_name`) and the gong.
Section 70's umbrella row was mostly done already (the OOC mutes, the prayer, the spam mute, the admin say macro, DV1320); it
narrows to the OOC role ban, part 2's. Next: part 2 (the bans and messages), then part 3 (the interviews). Tests: `AdminSpeechGameplayTests` (19260-19265), `TgConfigTests`. Deviation DV1365.

**B14 part 2 of 3: the role bans and the messages for a player.** `is_banned_from` is tg's: a connected player's ban cache
(`retrieve_ban_cache`, `build_ban_cache`, built at `client/New` and by SSban_cache's batch when the subsystem starts) and, for a
key without a client, tg's query, both on the server database's `ban` table through the admin SQL seam; a ban that does not
apply to admins leaves an admin out. So the OOC ban (`ooc.dm:29`), the Emote ban (the custom say emote `mob_say.dm:179`, the
imaginary friend's custom emote), the ghost control's role ban (`ghost_direct_control.dm:129`, which had a comment for it) and the
callers that already asked (jobs, antagonists, polls, pAI, posibrains, the urgent ahelp) now hold; DV194 loses "without role
bans" (the ban panel that writes them is B15). `addclientmessage` and `GLOB.clientmessages` (`message.dm`, `client_procs.dm:581`)
are live, filled by the host's IsBanned when an admin passes a server ban or a sticky ban (`IsBanned.dm:105`, `:240`; the
whitelist's `:62` waits for the whitelist, DV194, section 373). The host's queries never sleep, so `retrieve_ban_cache`'s wait
for a running build never starts. No migration (the `ban` table has its role column). Tests: `RoleBanGameplayTests`
(19266-19267). Next: part 3 (the interviews).

**B14 part 3 of 3: the panic bunker's interviews.** `interview.dm` and `interview_manager.dm` are live whole (`GLOB.interviews`).
With the panic bunker and its interviews on, a new player under the bunker's living minutes (the playtime table's Living time, as
tg's `get_exp_living`) becomes an interviewee at the lobby's Login (`login.dm:17`; as in tg it runs inside `client/New`'s
`..()`, before the admin's holder attaches, so an admin without the minutes is interviewed too): `register_for_interview` takes his verbs,
gives him the Open Interview verb and opens tg's questionnaire (the lobby menu was already hidden from an interviewee); the host's
direct late join (D270) skips him. The Interview window (the welcome or the status, the questions with Save, Submit, and for an
admin Admin PM, Approve, Deny and Check Centcom; the interviewee cannot close it until approved, tgui's `canClose`) and the
InterviewManager window are ported; the client's Esc and close-windows key leave a window that cannot be closed. A submitted
interview queues with tg's admin notice, sound and link (`topic.dm:1356`, `:1363`); the stat panel's Tickets tab shows the
interviews (`statpanel.dm:115-141`, `update_interviews`: the manager's link, the counts, the queued interviews' links). Approval
reconnects the player five seconds later (BYOND's `.reconnect`, DV1366: a fresh session on the same connection, the waiting
screen meanwhile); denial puts him on tg's 18 second cooldown. `client_procs.dm:289` and `:633` keep the interviews' owners across
a disconnect. The server ships tg's `config/interviews.txt` questionnaire; its markdown links show their address (DV1367). The
CentCom ban database stays out (no outside HTTP). The bunker's refusal with the interviews off (`set_client_age_from_db`) stays
section 290's row. Tests: `InterviewGameplayTests` (19268-19270), `InterviewWindowsTests`, `TgConfigTests`. Deviations DV1366,
DV1367. B14 is done.

## Progress

Planned 2026-12-09: B1 to B26. Done: B1, B2, B3, B4, B5, B6, B7, B8, B9, B10, B11, B12.
