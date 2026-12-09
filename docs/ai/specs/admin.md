# The admin and debug tools campaign (D362)

The plan for porting the rest of tg's admin and debug functionality (`code/modules/admin`, the
`ADMIN_VERB` definitions across `code/`, `modules/buildmode`, the admin and debug tgui windows of
PORT-CHECKLIST 11.2 and section 13 "Admin and debug").

## 1. Where it starts

tg defines 298 admin verbs with `ADMIN_VERB` (snapshot `1d99bd7f`), 31 smites, View Variables, the
HTML player and game panels, build mode and about 40 admin and debug tgui windows. Ported before the
campaign (about 40 verbs): the console verbs of D275 (spawn, teleport, list, kick, bans, notes, the
watchlist, tickets and PMs), the dev commands (`DevCommandLine.DevVerb`: rejuvenate, gib, kill,
robotize, aiize, delete, outfit, antag, explode, weather, shuttle call/recall, start now, reboot,
change map, invisimin, godmode, ESP, possess and give control, lazy templates, area power...),
Check Antagonists, the traitor and team panels, the combo HUD, the Dynamic panel and tester, the
station traits panel, the circuits panel and Load Circuit, the skill panel, the adventure manager,
the fishing calculator and the Secrets panel's translated buttons (DV351).

## 2. Rules for the campaign

- **The interface (the owner, 2026-12-02).** tg's tgui windows are ported as tgui windows (the
  client's tgui renderer). tg's HTML panels (View Variables, the player panel, the game panel, build
  mode's options, the HTML lists) become the client's own in-game windows in its style, backed by
  typed server commands; each such window is a deviation recorded when it is built.
- **Every verb stays a console command too** (D275), with the right of its `ADMIN_VERB`
  (`ServerHost.RightsFor`), so tests and the server console reach it without a window.
- **Rights.** The verb's own `R_*` flags; `DEV_COMMANDS` on still opens everything (D322).
- **Visuals and sounds** of what a verb does come with it (D142): a smite's effects, an
  announcement's sound, a cinematic.
- **BYOND-only verbs are not translated** (translation-rules 13; listed in not-translated.md): Tracy
  and line profiling, the CDN and asset caches, browser inspect, the hub and guests toggles, the
  SendMaps profile, the TTS reconnect, Run Empty Query, Reestablish DB Connection.
- **Also ported (the owner, 2026-12-02):** the scripting consoles (SDQL2, the Lua editor, Advanced
  ProcCall), the panels backed by tg's SQL schema (polls, known alts, sticky bans, the VPN whitelist,
  the player ticket history, playtime, the achievements panel) on the server's SQLite database (D76),
  and Play Internet Sound with the jukebox upload. They are the last slice, AD13; each is a security
  surface (arbitrary code, outside downloads), so each keeps tg's rights and gets its own review.

## 3. Slices

Each slice ends with its tests, a gameplay test where an admin uses it on a real server, a review
against tg, a CHANGELOG line and a commit.

| Slice | What | tg sources |
|---|---|---|
| AD1 | The verb registry and the Admin Verb Panel (win: AdminVerbPanel), ASay and DSay, Admin notice, Stop All Sounds, DeAdmin/ReAdmin, Reload Admins | `admin_verb_panel.dm`, `admin_verbs.dm`, `adminsay.dm`, `deadsay.dm`, `diagnostics.dm` |
| AD2 | View Variables: the window, edit, mark, tag, the dropdown (`vv_get_dropdown`) with its common actions, Mass Edit, Delete | `view_variables/*` |
| AD3 | The player panel and the people verbs: jumps and gets, Send Mob, Check Contents, Drop Everything, Rejuvenate, Respawn Character, mute, the narrates, Subtle and Headset Message, OSay, Announce, Show Tip, Player Panel list | `topic.dm`, `adminjump.dm`, `admin.dm`, `adminevents.dm`, `admingame.dm` |
| AD4 | Smites (31) and the fun verbs: Smite, Gib, Dust, EMP, Explosion, Drop (DynEx) Bomb, Polymorph All, Mass Zombie, Make Everyone Random, Mass Modify Traits, Create Mob Worm | `smites/*`, `adminfun.dm`, `admin_verbs.dm` |
| AD5 | Spawning: Spawn Panel and Search (win: SpawnPanel, SpawnSearch), PodSpawn, Spawn Cargo, Object-Mob, the Beaker Panel, Select Equipment, the Outfit Manager and Editor, Manipulate Organs, Give Spell/Action/Disease/AI Controller | `admingame.dm`, `admin.dm`, `beakerpanel.dm`, `selectequipment.dm`, `outfit_*.dm`, `manipulate_organs.dm` |
| AD6 | The round's events: Trigger Event (ForceEvent), Command Report and its content and footnote, Change Command Name, Set Security Level, the rest of Secrets, Run/Stop Weather, Summon ERT, Cinematic, Toggle Nuke, the shuttle verbs and the Shuttle Manipulator, the CentCom pod launcher | `force_event.dm`, `commandreport.dm`, `adminevents.dm`, `secrets.dm`, `ert.dm`, `adminshuttle.dm`, `centcom_podlauncher.dm` |
| AD7 | Silicons and communications: the Law and Borg panels, Check AI Laws, Add Custom AI Law, List Law Changes, the admin PDA and fax, the newscaster | `lawpanel.dm`, `borgpanel.dm`, `admin_pda_message.dm`, `admin_fax_panel.dm`, `admin_newscaster.dm` |
| AD8 | The server and the round: Game Panel, Delay Pre-Game, End Round, Delay Round End, Cancel Reboot, the OOC, entering, respawn, random events and AI toggles, the panic bunker, Manage Job Slots, Show Manifest, Lag Switches, Ghost Pool Protection, the sentience balloon, the playsounds | `server.dm`, `admingame.dm`, `panicbunker.dm`, `ghost_pool_protection.dm`, `playsound.dm` |
| AD9 | Investigation: Investigate, the round's logs and the log viewer, List Bombers, Signalers, DNA, Fingerprints, the Requests Manager (prayers, CentCom and Syndicate requests), the policy panel, the trophy and painting managers | `admin_investigate.dm`, `log_holder.dm`, `requests.dm`, `admin_verbs.dm` |
| AD10 | Build mode (`modules/buildmode`, 102 procs) | `modules/buildmode/*` |
| AD11 | Debug: Air Status, Debug Air Status, Check Plumbing and Power, the powernets, counts and Del-All, View Runtimes, the MC Controller Overview and Debug/Restart Controller, the Atmos Control Panel, the Behavior Tree Viewer, Test Areas, the camera and intercom range displays, the light debug, Tweak Component Ratings, Grant Full Access, the map templates and ruins, Load Away Mission, Modify Goals, Fix Air, Set Server FPS, Reload Configuration and the rest of `debug.dm` and `mapping.dm` | `debug.dm`, `diagnostics.dm`, `atmosdebug.dm`, `mapping.dm`, `controllers/*` |
| AD12 | The debug tgui windows that fit a 3D client: the light controller, the colour-blind tester, the event logger, the timer view (each judged when reached: plane, filter and appearance debuggers are BYOND's renderer and have no meaning in Godot) | section 13 "Admin and debug" |
| AD13 | The scripting consoles (SDQL2, the Lua editor, Advanced ProcCall), the SQL-backed panels on SQLite (polls, known alts, sticky bans, the VPN whitelist, the player ticket history, playtime, the achievements panel), Play Internet Sound and the jukebox upload | `SDQL2/*`, `lua/*`, `callproc/*`, `poll_management.dm`, `known_alts.dm`, `stickyban.dm`, `ipintel.dm`, `player_ticket_history.dm`, `playsound.dm`, `jukebox_moderation.dm` |

## 4. Progress

The work log has each slice's handoff. Done: AD1 (the registry and panel, ASay, DSay, Admin notice, Stop All Sounds, DeAdmin and the `readmin` console command, Reload Admins), AD2a (View Variables: the window, edit, mark, tag, delete, the dropdowns), AD2b (every ported type's vv_edit_var, Mass Edit), AD2c (View Tags, the header links). AD3 waited for the owner's go-ahead, given by D370 (2026-12-07). AD3 (the people verbs, the Player Panel list and the individual player panel, their `topic.dm` links) is done. AD4 (the smites, the fun verbs, the bombs and DynEx, Create Mob Worm) is done; its deferrals are not-translated section 284. AD5a (Spawn, PodSpawn, Spawn Cargo, Spawn Object-Mob, the Give and Remove verbs, Give AI Controller with the admin AI templates, Manipulate Organs, their View Variables hooks) is done. AD5b (the Spawn Panel and Search, the Beaker Panel, Select Equipment, the Outfit Manager and Editor) is done. AD6a (Trigger Event with the events' admin setups, Command Report, the rest of `adminevents.dm`, weather, Cinematic, Secrets) is done. AD6b (Summon ERT, the shuttle verbs and Shuttle Manipulator, the CentCom pod launcher, the Supply Pod smite) is done. AD7 (the Law and Borg panels, Check AI Laws, List Law Changes, the admin PDA message, the Fax Panel, the admin newscaster) is done. AD8 (the Game Panel, the `server.dm` verbs, Manage Job Slots, the lag switches, the panic bunker, ghost pool protection, the admin sound verbs, Show Manifest) is done. AD9 (Investigate, View Round Logs, the List verbs, the Requests Manager with the prayers, messages and faxes, the individual logging panel, the Policy, Trophy and Paintings managers) is done. AD10 (build mode: the verb, the View Variables entry, the pod launcher button, the screen buttons and thirteen of its fifteen modes) is done. AD11a (the debug verbs of `debug.dm`, `diagnostics.dm` and `atmosdebug.dm`, Restart and Debug Controller, the Controller Overview, the Atmos Control Panel, the Behavior Tree Viewer, View Runtimes) is done; AD11b (`mapping.dm`, Map Template - Place, Load/Jump Lazy Template, Load Away Mission up to the load, Fix Air, Tweak Component Ratings, Test Nature Map Generator, the light debug toggle, AGhost) is done. AD12 (the light debugger's windows and buttons, Colorblind Testing, the Event Logger, Filterrific, the Chem Recipe Debug machine, Toggle Pathfind Testing, the Atmos Control Panel's tile display) is done. AD13 is split in five slices, each with its own review: AD13a (Advanced ProcCall, Atom ProcCall, View Variables' Call Proc and Add/Remove Component, build mode's proc call mode) is done; AD13b (SDQL2) is done; AD13c (Lua, on a native Luau build, D371) AD13d1 (notes, known alts, ticket history, playtime) and AD13d2 (polls, sticky bans, the VPN whitelist, the achievements panel) are done; AD13e (Play Internet Sound, the jukebox upload, the client file prompt) is done. The campaign's slices are all done.
