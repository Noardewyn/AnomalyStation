# Open notes: what to check by hand in the real client

Found by the shot reviews of group 1's packages and not fixed; each is small. The owner checks or fixes them; a computer that
fixes one removes its line.

- The fireman carry (LO26): the carried body draws slightly above the carrier's head; from the side the flat body reads as from the front; a clipped
  "Rew" label; the rider's head hides the carrier's name label.
- The sleeper (LO27): the HUD's "ANOMALY STATION / TEST ROOM" title overlaps the minimap box; the Sleeper window is ~90 px taller than its content.
- First-person pieces (LO28): the echoes fading after walking were not caught in a shot; riding-2 is much darker than riding-1; the raptor is barely seen
  under the hearts; the arrows are olive, not grey; riding-east's arrows overlap the asteroids. `outline.gdshader` (D298) has the same
  border-wrap sampling issue the echo shader had (dark, probably invisible).
- The library, MIDI and the poster (LO29): the MIDI instruments' loudness next to the piano and guitar, and the resampled top violin notes, need a real-client listen;
  a printed wanted poster needs a manual check (`spawn /obj/machinery/computer/records/security 3 6`, `give me
  /obj/item/card/id/advanced/gold/captains_spare`, log in, pick a record, print a missing poster and hang it: it shows the
  record's photo under the header); Meta server tests may shift seeds
  (random books no longer roll tg's prob(5) apology).
- The lipid extractor (LO30): running, its lamp reads olive under its own red light rather than green, and the smoke overlay
  was not seen in the shot; check both in the real client (spawn it, feed a man to 1000 nutrition, shut him in). It has no 3D
  model yet (required-models.md).
- The wizard and blob sweep (A1): check in the real client the soul core's MODsuit sanity bar and crafting a core from a soulstone,
  the midround wizard run from the Dynamic panel, the paper robe's tiny Summon Stickmen button, and the wish granter's avatar
  window covering the view. The 224x224 reality tear is 14 m tall and the 2 m ceiling hides most of it (DV49). The Stat Panel
  floats over the chat where tg docks it above (DV1311). The honk staff did not fire at a floor tile five tiles away, only at a mob.
- The character and round leftovers (A3): the veteran cloak preference's checkbox and tooltip, and the Blood Brother's
  preference picture, need a real-client look.
- The quirks (A4): the Character Setup's Quirks and Personality page (the quirk cards, the balance, a positive quirk's
  "You need a negative quirk" tooltip, Phobia's cog and dropdown) needs a real-client look; roundstart quirks are now on
  (ROUNDSTART_TRAITS), so joined characters carry their quirks. The quirk items' shot shows them small three tiles off.
- The creatures (A10): the morph's disguise needs a hand check (spawn a morph and a toolbox, possess the morph from the dev menu,
  Shift+click the toolbox: a second toolbox lies on the morph's tile; another player's examine within three tiles adds "It doesn't
  look quite right..."). In the meanie shot the player held a "Wand of nothing" that nothing in the script gave (a roundstart
  station trait or event, not traced).
- The negative quirks (A5): the shots show them working (the wheelchair, the eyepatch, the glasses, the quirk items, the
  heirloom in the opened backpack, the junkie's craving). In the wheelchair shot the backrest overlay clips the sitter's name
  label. The quirk-picking page with the 13 new preferences still needs a real-client look.
- Persistence (A8): checked across a real round end (the `endround` dev command, then `reboot now`): round 2's museum piggy
  bank rattles with round 1's money and the bar fish mount shows round 1's fish. A camera click asks tg's photo customization
  question first. The round-end report reads "The the restaurant/bar served..." (a doubled "the"): check it against tg's text.
- The personalities (A6): the Personality tab works in the real client (the random picks, the count, the trash button, a
  click on a card). The Character Setup window's background is see-through there (the lobby's buttons show behind the "You
  are..." line) and the "N / max" count is faint grey text with no visible box. A new character's random picks can hold two
  clashing personalities (Compassionate and Misanthropic): tg's inverted `is_incompatible` test, kept on purpose.
- Persistence (A8): the photo clicked into a picture frame draws as a black square in the frame, not the photographed scene.
  Needs a look: the picture's PNG, or the frame's overlay.
- The away missions (A11): checked in the real client on MetaStation with the museum loaded at round start: its gateway
  (a low dark frame with cyan lights in the hedge garden), the catwalk over the chasm hall and the balloon nuke exhibit, the
  academy wizard, Mr Corporate's Buy/Sell/Talk radial menu, the lumbermill, the pit grate, the plasma airlock and the museum
  toilet. The museum's level is secret (its ztrait injector), so tg lets only an admin jump there: the console's `tp` now says
  so. The museum's mirage strips (DV1192) are not noticeable: plain black beside the chasms. The rune ladder stands upright
  where tg lays it on the floor. An admin's stat panel does not hide with the Toggle Stat Panel key (F6 pressed after the join,
  the panel stays open) and its Status tab still reads "Map: MetaStation" on the museum level (tg's is the station's name too:
  check). Spawning the plasma airlock and the museum toilet raised a `_SendSignal` runtime: a listener whose signal procs were
  cleared (a deleted datum that did not unregister). Open (owner): the gateway console's picture of its destination (since done,
  D383); a level added after players joined (an admin's Load Away Mission) disconnected every client: fixed (D384, protocol 110),
  the joined clients get the grown map and keep playing.
- The mid-round level (D384): checked in the real client: an admin joined on MetaStation, the museum loaded mid-round as level
  13, the client stayed connected and, teleported onto its arrival tile, drew its floor, walls, lighting and gateway. The
  minimap in the top-left corner is blank on the new level: check whether the minimap learns of a level added after the join.
- The loadout (A7): checked in the real client: the Loadout page (the tabs, the Preview with Job Clothes, the Head catalog in
  tg's sprites), the search, selecting the beanie (listed, worn in the preview) and its modify panel with Recolor. The panel's
  close cross and Done sat on the left: the tgui renderer ignored a row's justify flex-end and center (fixed, every window).
  A character whose skin tone reads "Dark brown" was drawn deep maroon in the Character page's preview: check the skin tone
  colours. A hover tooltip stays over the catalog after the page opens; the "Other" tab's icon is a plain "?".
- The map vote (A9): checked in the real client: at the shuttle's departure the map vote starts ("Map vote started by Map
  Rotation"), Tramstation wins 6-5 over NorthStar, the stat panel shows "Next Map: Tramstation" and the reboot loads Tram. Not
  seen in a shot: the vote window itself (tg's "<3?" kindness question popped over it at the same moment) and Tram's look
  (the round-two client spawned on a dark shuttle). Tram's load hits two runtimes: `rustg_read_toml_file` finds no file for
  its modular map pieces (modular_map_loader load_map: the pieces' .toml are not in the assets), and `set_pipenet` goes out
  of bounds (index 0) in a loaded piece's `setup_template_machinery`.
- Earlier: the disco floor draws one colour; the meateor eyeball is a flat disc; floor items drawn inconsistently; the WT-550's
  bayonet overlay on the floor; FPS with binoculars (2.5x reach); the open sleeper's model; a not-translated runtime in the curse of
  polymorph.
- The piggyback rider's own eye sits above the ceiling (LO26G): the owner fixes it.
- The chat pictures (B7): runechat text is large at 1280x720; the language icon's line overlaps the name tag slightly;
  logging out after the loot panel closed hits a null reference in `_lootpanel.cs:71` (tg's code would hit it too).
- The client's presentation of the world (B9): the zipliner's turn is drawn in the screen plane, not seen from the side;
  a bar stool's 7 px lift of its sitter needs a look; the crossbreeds', guns', arcade's, Orion's, slots' and roulette's looks
  wait on their shots (`ONLY=xbreed ... roulette` in B9's shot script); the holodeck's and the summons' need MetaStation.
