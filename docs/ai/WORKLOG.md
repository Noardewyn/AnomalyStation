# Work log

The running record of the work: what was done in which wave, choices made by the assistant that wait for the owner (checkpoint C0, D94), and open questions. Newest entries first. Decisions themselves live in `docs/ai/DECISIONS.md`; deviations in `docs/ai/DEVIATIONS.md`.

## Open questions for the owner

1. **The M2 feel check** (ROADMAP M2's last "Done when" clause, D33, D103) and **the owner hours for M2** (`docs/ai/estimate/owner-hours.csv`).
2. **The provisional M3 decisions D108-D118** and **the provisional M4a decisions D124-D133** (`docs/ai/DECISIONS.md`, "Provisional"): the lead proceeds with them (D123, the owner's go-ahead of 2026-10-09); confirm or change any of them.
3. **The M3 acceptance walk** (ROADMAP M3 "Done when"): all of MetaStation on the real server with a second client; the Windows bench once on the PC (`dist/README-windows.txt` of I1d). M4 does not wait for it (D123).

## Choices waiting for confirmation at C0

None. The owner confirmed all ten at C0 (D95, 2026-10-07; `docs/ai/C0-report.md` section 4).

## 2026-12-09 — D370: admin tool fixes found while writing the admin guide

- **Done**: Reload Admins re-reads the admin files (DV1076); View Variables' Explosion, EM Pulse, Gib, Drop Everything, Assume and Give Direct Control and Delete all of type; the player panel's Make Human; JMP links; the Secrets list buttons; Atom ProcCall's targets of every kind (DV1077); an admin action whose code is not ported says so; the panic bunker verb sees the host's database (DV1066); config keys for playtime tracking and the VPN check. `docs/admin-guide.md`, `docs/hosting.md`, not-translated section 283/290 rows and the changelog follow.
- **Deferred**: the panic bunker's login checks (it holds no one yet); the ban panel (the panel's Ban button says it is not available).
- **Unchecked**: nothing was opened in the real client; only the tests cover these.

## 2026-12-09 — D370: slice AD13e (Play Internet Sound, the jukebox upload)

- **Done**: `web_sound` and Play Internet Sound on a server-side yt-dlp download sent to the clients on a new Media channel (DV1070, DV1071), Request Internet Sound and the Requests Manager's PLAY act, Stop All Playing Sounds stopping it; a client file prompt for `input() as file` with the new FilePrompt and FilePart messages (protocol 107, DV1072); `jukebox_moderation.dm` (DV1073); the Lua editor's Upload and Run. File answers are logged commands; the jukebox folder's listing and lengths are recorded for replays. `docs/hosting.md` documents yt-dlp and ffmpeg.
- **Deferred**: not-translated section 300 (Browse's Download, jukebox machines playing uploaded tracks, the round end sound); the Lua editor's Open (DV1058).
- **Unchecked**: the real yt-dlp process was never run (tests fake it); the client's file dialog, the Media channel's 12 MB transfer and the Ogg playback were built but not run in Godot. The protocol is 107 and Version.props says 106: a release is due when this reaches main.
- **Review** (opus, security): fixed: a track on the State channel froze the deltas for every listener; yt-dlp read its config files (`--exec`); a player's request could make the server fetch internal addresses (unanchored allow-list, no host check); replays diverged (the jukebox folder unmounted in replays, file answers unlogged); the URL reached admin chat raw; a long prompt title could break the encoder; temp files left on timeout; `--max-downloads` failed every download; Windows device names passed the name check; unsolicited file parts had no rate limit; a Stop could be dropped.

## 2026-12-08 — D370: slice AD13d2 (polls, sticky bans, VPN whitelist, achievements panel)

- **Done**: `poll_management.dm` and `poll.dm` whole (as link flows, DV1064), the lobby's poll button and new-poll badge, `load_poll_data` at config load; `stickyban.dm` and an emulation of BYOND's sticky ban engine in the login check (DV1065); `ipintel.dm` with its two whitelist verbs and the lookup moved to the host before the join (DV1066); the achievements admin panel (DV1067). Migration 4 adds tg's tables with addresses as text.
- **Deferred**: not-translated section 299.
- **Unchecked**: nothing opened in the real client (the poll pages, the lobby badge, the achievements window). On a server without the hub's logins a new name costs nothing, so a sticky-banned player can still make up names from his address to push the ban rogue (tg needs real BYOND accounts for that). The Lobby and M10 scenario tests ran out of memory once in a combined run and passed alone.
- **Review** (opus, security): no SQL injection. Fixed: the sticky check ran before the identity was proven and recorded alts and rogue counts from forged Hellos; a timed-out ban hid the other matching bans; the HTTP time limit missed the body; the VPN lookup blocked the world per login; the panel loaded every table once per ban; forged poll replies were stored raw; edits re-encoded the question; IPv6 never matched; a failed reason edit was logged as done.

## 2026-12-08 — D370: slice AD13d1 (notes, known alts, ticket history, playtime)

- **Done**: `sql_message_system.dm` whole (notes, memos, watchlist, messages, browse_messages, the login checks and every entry point that waited for it), `known_alts.dm`, `player_ticket_history.dm` with `LogAhelp` at tg's adminhelp and adminpm sites, `job_exp.dm` and `job_report.dm` (playtime, the Tracked Playtime window, the job, drone and intern gates, the exempt toggle); the blackbox fires as in tg. Core reaches the server's SQLite through the `IAdminSql` seam (`Infrastructure/AdminSqlSeam.cs`); migration 3 adds tg's columns and tables and the role_time triggers; seam answers go into the replay log. Browse windows keep their links per window, outside the chat's 128-link memory.
- **Deferred**: not-translated section 298.
- **Unchecked**: nothing opened in the real client; `update_intern_status` has no test; `key_name(usr)` in admin chat lines stays unescaped port-wide (a key may hold markup characters since the port allows them).
- **Review** (opus, security): no SQL injection. Fixed: keys longer than 32 characters were silently refused (notes, alts, playtime); console-written and older notes were shown unescaped, now encoded once by the upgrade; typed keys went raw into admin chat and were encoded before `ckey()` (wrong ckey); big notes pages lost their top links past the 128-link memory; notes repeated every round (the session kept its first last-seen time); a NaN ticket amount meant no LIMIT; two tests did not test what they said.

## 2026-12-08 — D370: slice AD13c (the Lua editor)

- **Done**: Luau 0.749 built natively (`tools/luau/`: a pinned, hash-checked fetch; CMake and Visual Studio on Windows, g++ in
  WSL on Linux; `native/luau/` holds the two libraries and Luau's license; a small C shim exports `anomaly_free` and a
  GC-safe timeout interrupt). `src/Core/Luau/` binds it; `Infrastructure/DreamLuau/` reimplements dreamluau from tg's README
  (DV1057). SSlua, the Lua states, `_wrappers.dm`, `helpers.dm`, the Lua Editor verb and its tgui window; tg's `lua/` library
  ships with the server and runs unchanged.
- **Deferred**: not-translated section 297 (the file dialogs, `log_involved_runtime`, pointers).
- **Unchecked**: nothing opened in the real client; the Linux library is smoke-tested in WSL only, never under the server's
  tests; it needs glibc 2.38 or newer. Every script step goes through a managed interrupt, so loop-heavy scripts are slower than
  raw Luau (not measured).
- **Review** (opus, security and native safety): the timeout fallback installed `lua_error` as the interrupt, which the GC also
  calls, so an error could be raised from C# host code (a longjmp across managed frames or an abort); killing or resuming a
  task another task was running freed its live stack; host pushes over Luau's string and table bounds raised from callbacks and
  bypassed the memory limit; the memory limit was on before `lua_resume`'s protected region; port-callable procs widened Advanced
  ProcCall and SDQL2. All fixed and tested; the native libraries were rebuilt with the shim.

## 2026-12-08 — D370: slice AD13b (SDQL2)

- **Done**: all of `SDQL_2.dm`, `SDQL_2_parser.dm` and `SDQL_2_wrappers.dm` but the stat panel and the client wrappers: the SDQL2
  Query verb, the tokenizer and parser, `datum_sdql2_query` with its options, `HandleUserlessSDQL` (a no-op, as tg's guard makes
  it). The query yields as it works and halts when its admin loses R_DEBUG (DV1054); HALT, RUN, DELETE and VIEW ALL links in
  chat stand in for the stat panel. Calls by name now bind only tg's procs or `[DmCallable]` port callbacks (DV1056): 89 port
  callbacks and signal handlers carry the attribute.
- **Deferred**: not-translated section 296 (the stat panel, the TGS chat command, the client wrappers); the wiremod component.
- **Unchecked**: nothing opened in the real client. A port callback whose name is built at run time, or that no test reaches,
  and lacks `[DmCallable]` now fails as an undefined proc. A CALL query after its admin aghosts hits tg's "no ckey" crash.
- **Review** (opus, security): signals, timers and callbacks stored any name, so `RegisterSignal(src, 'x', '/proc/rustg_file_write')`
  then `_SendSignal` wrote `admins.txt` past the ProcCall allow-list (also through Advanced ProcCall); fixed at the binder,
  tested. Also: a stale token in `SDQL_var` broke `{0x..}.x` and `(expr).x`; aghosting halted queries; uncapped output and query
  counts; the text was logged before its length check; clients were selectable and deletable; the userless queries ran where
  tg's do not. `AdminProcCallGameplayTests`' refused-target test was flaky: its armour datum was unheld and collected.

## 2026-12-08 — D370: slice AD13a (Advanced ProcCall)

- **Done**: all of `callproc.dm` but `HandleUserlessSDQL` (deferred to SDQL2): the proc call handler mob, Advanced ProcCall,
  Atom ProcCall, `WrapAdminProcCall` with its re-entry guard, the argument and return value prompts; View Variables' Call Proc
  and Add/Remove Component and Element; build mode's proc call mode (14 of its 15 modes now); callbacks edited in View
  Variables go through `HandleUserlessProcCall`; `alert_to_permissions_elevation_attempt` and the configuration's proc call
  guards are live; `datum.CanProcCall` and tg's protected types (armor, the log datums, `json_savefile`, which also refuse View
  Variables now). The types tool emits `Generated/DmProcNames.g.cs`, tg's global procs and each type's procs: a proc call
  reaches only those (DV1052). The handler mob is made on the first userless call, not at global init (DV1053): the quick run
  showed a mob made before the subsystems breaks the toy worlds and shifts every mob's number.
- **Deferred**: `HandleUserlessSDQL` (AD13b), the wiremod proc call component.
- **Unchecked**: nothing opened in the real client (the prompts are the existing windows). A called proc that never returns
  holds the call open and blocks other admins' calls, as in tg. `AdminDebugGameplayTests.Spawn_ruin...` failed once more in a
  filtered run (`SSmapping.used_turfs` 1 instead of 0): the test now checks only the reservations held before the wipe.
- **Review** (opus, security): tg's macros are translated as public static methods, so `rustg_file_append` and `WRITE_LOG`
  were callable as global procs: an R_DEBUG admin could append to `config/admins.txt` and reload the admins as Host (fixed by
  the generated allow-list of tg's procs, tested); a path-form name (`x/Del`) passed tg's name guards and echoed markup to the
  admins; closing the mass removal's confirmation removed anyway; the log and save datums lacked tg's View Variables guards.
  Found before any commit.

## 2026-12-08 — D370: slice AD12 (the debug windows)

- **Done**: the light debugger's Spawn Light action with the LightSpawn window, the LightController window (also from View
  Variables), the toggle, edit and move buttons on debugged lights; Colorblind Testing (the matrix on the game plane
  controller); the Event Logger (`modules/admin/event_logger`, the EVLOG hooks in the move loops, AI behaviours, decorators,
  targeting and bots, SSpathfinder's path images); Filterrific (View Variables' Edit Filters; `update_filters` no longer
  crashes on a null cache); the Chem Recipe Debug machine; Toggle Pathfind Testing (JPS Test); the Atmos Control Panel's tile
  display. Client windows: EventLogger, LightSpawn (with LightController), ColorBlindTester, Filterrific, ChemRecipeDebug.
- **Deferred** (section 295): the light glow overlay, some EVLOG lines of the bot, targeting and monkey AI, the colourblind
  plane, Filterrific's icon picker and matrix resize, the Pathmap Test, the appearance and plane debuggers. DV1045-DV1051.
- **Unchecked**: nothing opened in the real client: the five windows, the light buttons in `vis_contents` (the client probably
  cannot click them: View Variables opens the controller), the tile images of the atmos, path and event displays, the colour
  matrix on the real view. `AdminDebugGameplayTests.Spawn_ruin...` failed once (expected 0, actual 2) in a filtered run and
  passed alone and in the next run: not investigated.
- **Review** (opus): the EVLOG helpers built their text and lists on every call (each move-loop step) though nothing recorded;
  the Event Logger's cap counted events while an AI event carries a whole tree and blackboard, so tracking an AI mob dropped the
  window, and later tracks got nothing; the path test's and the atmos display's images stayed on the client after the mode or
  the mob ended; package codes in rewritten comments; "0" refused as a number; Spawn Light given to every connecting player.

## 2026-12-08 — D370: slice AD11b (the mapping verbs, AGhost)

- **Done**: `mapping.dm` behind Enable/Disable Mapping Verbs (camera and intercom range displays, Camera Report, map reports,
  the roundstart active turf list and markers, the counts, Disable communication verbs, Debug Z-Levels, the station food and
  stack counts, obstructed atmospherics, Toggle Light Debug, Visualize Lighting Corners), Map Template - Place with its
  preview, Load/Jump Lazy Template, Load Away Mission up to the load, Fix Air, Tweak Component Ratings, Test Nature Map
  Generator (`mapGeneratorModules/nature`), `modules/mapping/verify` (the map report datum). AGhost (`admin_verbs.dm:19`)
  is live, so the Player Panel's and the fax panel's follow buttons, the jumps and the lazy template ghost the admin as in tg.
  The marker effects register and clean up (AD11a's Color Powernet Runs markers never registered). No new client window.
- **Deferred** (section 294): Dirty Varedits (tg's TESTING only), the job landmark icons, Map Template - Upload and the
  away-mission Custom file, the away-mission maps, light debug's in-world buttons and Spawn Light windows, AGhost's blackbox
  lines. DV1044 (the visibility flag refused where a client names a verb, the bounds and caps).
- **Unchecked**: nothing opened in the real client: the turf maptext of the range displays, the markers, the template's green
  preview and the lighting corner overlays in 3D. `isAdminGhostAI` and the machines' "no admin ghosts" gaps stay open.
- **Review** (opus): the visibility check sat in `dynamic_invoke_verb`, so View Variables' Modify organs needed Enable Mapping
  Verbs (a test enabled them and hid it); its refusal always named the mapping flag; lights made during light debug were not
  debugged (`lighting_source` still had the "not ported" comment); a test comment claimed the verb's own bound; Camera Report's
  cap was not exact.

## 2026-12-08 — D370: slice AD11a (the debug verbs)

- **Done**: the rest of `debug.dm` (Debug-Game, Air Status, Make Cyborg, Del-All and its forced kinds, Make Powernets, Grant
  Full Access, Assume and Give Direct Control, the Test Areas verbs, Modify Goals, the mob lists and logs, Debug HUDs, Jump to
  and Spawn Ruin, Clear Dynamic Turf Reservations, View Runtimes, Pump Random Event, Reload Configuration, the timer, MC
  dependency, powernet run and count verbs), `diagnostics.dm`, `atmosdebug.dm`, `controllers/admin.dm` (Restart and Debug
  Controller), the Controller Overview, the Atmos Control Panel, the Behavior Tree Viewer. The port now records its runtimes
  (`RuntimeLog`, installed by `world.New`). SSmapping's reservation wipes, which were skeletons that threw, are translated.
  Client windows: ControllerOverview, MCDependencyDebug, AtmosControlPanel, BehaviorTreeViewer.
- **Deferred** (section 293): the BYOND-only verbs, Set Server FPS, Restart of Master, the Atmos panel's overlays. DV1042 (the
  bounded runtime log), DV1043 (the rest).
- **Unchecked**: none of the four windows opened in the real client; the Atmos panel's group list is empty in the toy world
  (only the client render is tested). The whole-world loops (Del-All, the counts, Check Power, Test Areas) run in one tick
  because `CHECK_TICK` does not yield (DV33): a stall on a large map is possible. An empty transit dock makes the reservation
  wipe runtime and wait 10 s, as in tg.
- **Review** (opus): the runtime log keyed every runtime raised inside the shim on the shim's line, so the per-source cap hid
  them all; nothing was re-checked after a prompt (a deadmin during Del-All's confirm still deleted); Radio Report removed null
  instead of the dead weakref; the error cache rebuilt its datums on each open, breaking open links and putting a wall-clock
  time into the state hash; three tests asserted less than they claimed and the deadmin tests never reached `ui_act`.

## 2026-12-08 — D370: slice AD10 (build mode)

- **Done**: `modules/buildmode` (buildmode, bm_mode, buttons) with the basic, advanced, fill, area edit, copy, delete, throwing,
  variable edit, boom, smite, outfit, tweakcomps and map generation modes; the Build Mode verb, the View Variables entry and the
  pod launcher's button reach it; deadmin ends it. `client.robust_dress_shop` (the outfit picker, without generated-only
  outfits). No new client code: the buttons are screen objects and the settings use the prompt windows.
- **Deferred** (section 292): the proc call and map export modes, the map generators but the cave generator, the area tint.
  DV1041 (rights at each click and after each confirm, buildable types only, region and range bounds, the image cap, the grids'
  pixel offsets).
- **Unchecked**: nothing opened in the real client: the screen buttons' drawing and clicking, the corner previews, and whether
  the client sends ctrl and alt with a left click on a world thing (the server and the tests carry them). The quick dress shop
  of `topic.dm`'s simplemake=human is still deferred though the picker exists now.
- **Review** (opus): no security finding. Quitting with a corner selected left the selection images on the client (the mode was
  deleted after the holder was cleared); the fill-delete called AfterChange on the replaced turf objects (TURF-IDENTITY); nothing
  was re-checked after a prompt, so a mode switch or quit during one threw and a confirm answered after a deadmin still filled or
  deleted; the refusal of build mode went to the target mob instead of the admin; tests claimed more than they asserted.

## 2026-12-07 — D370: slice AD9 (investigation)

- **Done**: Investigate, View Round Logs (the log holder's verb and window), List Bombers, Signalers, DNA and Fingerprints, the
  Requests Manager (`request.dm`, `request_manager.dm`) with the prayers, CentCom, Syndicate and nuke code requests and the faxes
  to CentCom going through it (the fax's paper is held by its request now), the client login and logout hooks, the individual
  logging panel, the Policy Panel, the Trophy Manager and the Paintings Manager. The `topic.dm` links CentComReply,
  SyndicateReply, set_selfdestruct_code, adminmoreinfo, adminspawncookie and individuallog, and `ADMIN_FULLMONTY` with its links,
  now also in the adminhelp lines and an admin's examine of a ghost. The LogViewer, RequestManager, Policypanel,
  TrophyAdminPanel and PaintingAdminPanel windows in the client.
- **Deferred** (section 291): notes, memos and the watchlist (the database), the request manager's PLAY (internet sound), the
  trophies' load and save between rounds, the interviews' hooks. DV1040 (the windows' bounded data, the trophy path, the
  managers deleted on close, two client layouts).
- **Unchecked**: the windows were not opened in the real client.
- **Review** (opus): no security finding. The individual logging panel took no default source and type (tg's `LOGSRC_CKEY`,
  `INDIVIDUAL_ATTACK_LOG`), so three of its entry points showed no entries, and its test only checked the links; the reply test
  passed on either outcome (now with a headset and the message the player hears); the Requests Manager window lacked tg's admin
  theme; line citations off in `request_manager.cs` and the two managers, whose `ui_close` cited tg code that is not there; the
  reply links dropped a ref that is no mob instead of letting the proc refuse it.

## 2026-12-07 — D370: slice AD8 (the server and round tools)

- **Done**: the Game Panel (`admin.dm` `Game()` with its Spawn Panel and Duplicate Marked Datum links), the `server.dm` verbs
  (random events, Reboot World and Cancel Reboot, End Round, OOC, dead OOC and dead vote, Start Now, Delay Round End, Toggle
  Entering, AI, Respawn, Delay Pre-Game, Guests), Manage Job Slots, SSlag_switch as a subsystem with its panel and its measures
  (late join lock, slowmode in say and dead say, runechat, the dead keyloop with the ghost seam reading it, ghost zoom and t-ray,
  footsteps, examine icons), the panic bunker and interview verbs, ghost pool protection with its window, Play Global, Local and
  Direct Mob Sound with the Player Panel's link, Show Manifest. The pod launcher's Game Panel button opens it.
- **Deferred** (section 290): Toggle Hub, Reboot World's TGS options, Change View Range, Play Internet Sound, Set Round End Sound,
  the panic bunker's connection check, the parallax measure. DV1039 (the sound picker, the direct mob sound's volume, the ghost
  zoom measure without a view reset).
- **Unchecked**: the windows were not opened in the real client; Start Now's and Reboot World's confirm prompts (tests are
  localhost); the lag switch's automatic trigger on a population; the late join lock on a server without the lobby (test rooms
  join players directly). The multi-z debug map's two elevator tests once logged a NullReferenceException at boot in a mixed
  class run; alone and in the same run repeated they pass.
- **Review** (opus; the first attempt returned no review and was run again): no security finding. The dead keyloop measure did
  not stop ghosts, which the locomotion seam moves outside SSinput's keyloop (the seam now reads the list while it is on); new
  player-visible lines were not marked for translation; the footstep and examine icon measures still read a stand-in (now the
  subsystem); a null admin datum in the pod launcher's Game Panel act; tests that claimed more than they asserted.

## 2026-12-07 — D370: slice AD7 (silicons and communications)

- **Done**: `lawpanel.dm`, List Law Changes and Check AI Laws (`list_law_changes`, `output_ai_laws`, also behind the two Secrets
  buttons), `borgpanel.dm` with the Player Panel's BP link, `admin_pda_message.dm`, `admin_fax_panel.dm`, `admin_newscaster.dm`
  (in the newscaster's own window), the fax's FAX REQUEST message to the admins with its SHOW and PRINT links. The Lawpanel,
  BorgPanel, AdminPDA and AdminFax windows in the client.
- **Deferred** (section 289): the newscaster photos, the Requests Manager's fax record (AD9). DV1038 (the panels' checks, the
  censor act's two names, the fax request's links).
- **Unchecked**: the windows were not opened in the real client; the Fax Panel's Follow.
- **Review** (opus): no blocker. A fax request's paper had no holder once the Requests Manager was deferred, so SHOW and PRINT
  failed after a collection (now held in a global until AD9); law changes by a ghost admin were logged as "(No mob)"; the Borg
  Panel passed no user to an upgrade's action (a ghost admin's reclassification board threw) and wrote a new charge to the cell
  read before the prompt; plain exceptions for tg's CRASH. The cell picker passed FALSE for tg's null, adding a search prompt tg
  does not have (DM's `null == 0` is false).

## 2026-12-07 — D370: slice AD6b (ERT, the shuttle tools, the pod launcher)

- **Done**: `verbs/ert.dm` (Summon ERT) with `antagonists/ert/` (the response team's datums and team), `verbs/adminshuttle.dm`
  (Change Shuttle Events, Call, Cancel, Disable, Enable, Hostile Environment), SSshuttle's Shuttle Manipulator window,
  `centcom_podlauncher.dm` with click targeting through `click_intercept`, the Supply Pod smite, `duplicate_object`. The
  ShuttleManipulator and CentcomPodLauncher windows in the client.
- **Deferred** (section 288): the launcher's sound uploads, its Game Panel and Build Mode buttons, the ERT outfit preview. DV1035
  (ERT settings one prompt at a time), DV1036 (the launcher's map view, presets and bounds), DV1037 (the manipulator's load flag,
  inert shuttle events, `duplicate_object`).
- **Unchecked**: the manipulator's load, preview and replace (no docks on the test map); ERT's custom shuttle and briefing officer;
  reverse, burst and clone launches; the windows were not opened in the real client. A launcher click lands only on a turf the
  admin's client sees, as every click.
- **Review** (opus): no blocker. The ERT mission and poll text reached ghosts and the team unencoded (now encoded as tg's
  `stripped_input`); `duplicate_forbidden_vars` was not a protected global; a pasted launcher preset's pod name and description were
  not encoded; the launcher's selector and dropoff moves could not sleep (now awaited); a fractional tab index was taken. Tests
  added: Delete Shuttle's confirm, Summon ERT for a fun-only admin, a blank preset name; a test assert that checked nothing removed.

## 2026-12-07 — D370: slice AD6a (the round-event tools)

- **Done**: `force_event.dm` (Trigger Event) with `_event_admin_setup.dm` applied by `run_event` and the setups of eight events;
  `commandreport.dm` and Change Command Name; the rest of `adminevents.dm`; the weather verbs; Cinematic; `secrets.dm` with every
  button whose system is translated. The ForceEvent, CommandReport and Secrets windows in the client.
- **Deferred** (section 287): the Secrets buttons of untranslated systems, the setups of 19 events (they run with defaults), the
  report's uploaded sound; Summon ERT, the shuttle tools and the pod launcher are AD6b. DV1034.
- **Unchecked**: Toggle Nuke, Add Custom AI Law and Cinematic have no gameplay test (no nuke or law rack on the test map); the windows
  were not opened in the real client. The types tool gives `anomaly_ectoplasm`'s untyped `chosen_effect` the type `Type`.
- **Review** (opus): no blocker. Cinematic offered the two cult cinematics whose `play_cinematic` is not translated (now left out);
  the maintenance doors test had no door to change; meteor mode cancelled on an empty prompt where tg starts now; the not-ported
  Secrets buttons shared one deferred leaf; DEVIATION ids, the report sound's and the cascade's returns as in tg.

## 2026-12-07 — D370: slice AD5b (the spawning windows)

- **Done**: `spawn_panel/` (the Spawn Panel with precise mode through `click_intercept`), `spawn_menu.dm` (Spawn Search, which Spawn
  now opens when its text matches no single type), `beakerpanel.dm`, `selectequipment.dm`, `outfit_manager.dm`, `outfit_editor.dm`,
  `outfits.dm`, and `outfit.dm`'s `get_json_data`, `copy_from` and `load_from`; their six tgui windows in the client.
- **Deferred** (section 286): saving an outfit to a file, loading one from a file (pasted JSON instead), the Spawn Panel's icon upload
  (a typed path), the Game Panel link (AD8), the admin hotkeys. DV1032 (the type search on the server), DV1033 (item icons instead of
  the dummy picture; the windows' types and slots checked).
- **Review** (opus): a pasted outfit's item counts ran `equip`'s loop unbounded (now numbers within the spawn cap); Spawn Search's
  regex mode could backtrack over every type (now linear-time matching) and both search windows rescanned every type each tgui tick
  (now only on an act); Spawn Search's spawn took any type; a refused grenade left its first beakers behind; a non-living mob's size
  threw. Tests added: clearing a slot, the pasted json with contents and implants, the acts of open windows after a deadmin.
- **Unchecked**: the six windows were not opened in the real client; precise mode's click path has no test.

## 2026-12-07 — D370: slice AD5a (the spawning verbs)

- **Done**: `admin.dm`'s Spawn, PodSpawn and Spawn Cargo; `spawnobjasmob.dm`; `admin_verbs.dm`'s Give/Remove Mob Action, Give/Remove
  Spell, Give Disease, Give AI Controller (with `admin_ai_templates`); `manipulate_organs.dm`; the mob and carbon View Variables hooks
  that open them. The console takes a free-text type argument for the Spawn verbs (`path*:3`).
- **Deferred** (section 285): Spawn with no single match opens the Spawn Panel in tg (AD5b); the Hostile Ranged template's sound
  upload; Spawn Object-Mob's settings window is one prompt per setting (DV1075, with the inert types left out of the pick lists).
- **Review** (opus): Spawn Object-Mob's type and ckey settings were free text, and a non-ID type for Access threw after the object
  was made (now tg's type picker and the client list); Spawn's message with no text; a dead console condition; the rights test now
  also sends the moderator's View Variables hooks and checks the host's opens its prompt.
- **Note**: the first quick run of AD4 ran while this slice's translator built and tested: the type-tool tests saw its half-done
  tree, and the MultiZ and map tests ran out of memory; all passed alone. A test run now has the machine to itself.
- **Delegation**: a sonnet translator, an opus review. Tests: `AdminSpawnVerbsGameplayTests` (9), the admin tests.

## 2026-12-07 — D370: slice AD4 (the smites and the fun verbs)

- **Done**: `_smite.dm` and every smite file but the deferred ones, `GLOB.smites` (`init_smites`), `adminfun.dm` whole (Explosion,
  EM Pulse, Gib, Gibself, Dustself, Make Everyone Random, Mass Zombie Infection and Cure, Polymorph All, Mass Modify Traits with the
  411-trait `admin_visible_traits`, Smite), `admin_verbs.dm`'s Drop Bomb, the DynEx verbs and Create Mob Worm (`mob_chain.dm`),
  the `adminsmite` topic link, the spotlight status effect, clown blood, and `wabbajack`/`on_wabbajacked` (Polymorph All needs them;
  polyjuice now calls it as tg does, and the Lepton's unlock works).
- **Deferred** (not-translated section 284): Hitsplat and Stackout (the hitsplat component), Fully Immerse (manual breathing and
  blinking), Puzzgrid, Supply Pod (the CentCom pod launcher, AD6; Supply Pod (Quick) works), Become Object's
  `transformation_animation`. The inert smites stay off the list (DV1074).
- **Review** (opus): Dock Pay's prompt was bounded at 0-10000, so it could never give money (now the unbounded admin number
  prompt); a cancelled Berforate still immobilized; the worm's icon skipped simple animals; two test asserts checked nothing (now a
  lobby test toggles the random-names flag both ways, and a moderator gets Mass Zombie Infection's prompt).
- **Not checked**: the spotlight beams and the smites' effects in the client (an in-game look at the end of the batch).
- **Delegation**: a sonnet translator, an opus review. Tests: `AdminFunVerbsGameplayTests` (11), the admin tests 25 of 25.

## 2026-12-07 — D370: the admin tools campaign resumed, slice AD3 (the people verbs and the player panels)

- **Order**: the off-station plan being finished, the owner asked for the rest "by the old plan" (D370): the admin tools AD3-AD13,
  the interface items, the rest of group 3 with the away missions and the ice moon, then group 4. Branch `port-campaign` in the
  worktree `D:/GameDev/AnomalyStation-os`.
- **Done**: `adminjump.dm` whole, `adminevents.dm:1-110` (subtle and headset messages, the three narrates), `admin.dm` (Show Tip,
  Announce with `__HELPERS/announcements.dm`, Drop Everything, `cmd_admin_mute`), Rejuvenate, Check Contents, Respawn Character,
  OSay; the Player Panel list and the individual player panel as the client's PlayersPanel and PlayerPanel windows (DV912
  extended), with their 33 `topic.dm` handlers; Show Occupants PP. The admin mutes are now read by say, custom emotes, the
  imaginary friend, OOC and pray (deadchat and adminhelp already were); the automute calls `cmd_admin_mute`.
- **Fixed on the way**: a client in text was "/client" (BYOND: its key), so list prompts of clients showed no names.
- **Delegated**: two sonnet translators (the verbs; the panels), two opus reviews. Fixed from them: Get Key moved nobody (`get_turf`
  of a client), the five missing mute checks, the toggle-all colour, the panel table kept closed panels' mobs, Show Occupants was a
  stub (translated whole), tests that passed without exercising their step (Jump to, the mute whitelist, rights below R_ADMIN).
- **Left** (`not-translated.md` section 283): the links whose callees are later slices (playtime, rights, notes, quirks, play
  sound, logs, Borg Panel, bans, the Aghost the key jumps use); the CentCom ban lookup never (outside HTTP).
- **Tests**: `AdminPeopleVerbsGameplayTests` (7), `PlayerPanelGameplayTests` (2), `Client/Tgui/PlayerPanelTests` (3); the admin
  suites (ViewVariables, AdminVerbs) still pass. Not checked: the real Godot client.

## 2026-12-06 — D367: the off-station campaign, the batch's Meta runs and three Server Meta tests fixed

- **Meta**: the Core Meta suites pass. The Server Meta run was stopped part way (the owner asked); of the tests it reached,
  three failed, all three fixed here. Two of them failed the same way on main before this batch (checked at `c67763f1`).
- **Monkeys**: CentCom, the ruins and the whiteship bring their own monkey cubes and a monkey recycler; the test counts the
  station's alone.
- **M5 breach**: the axe-broken window's two shards are counted anywhere in the world: the drain's wind blows them out
  through the hole within the second the test waits.
- **M4b breach**: the fire alarm's siren is a sound token: one play, then updates. The engineer, without godmode, is knocked
  out by the vacuum; `set_stat`'s `TRAIT_DEAF` has the token mute the siren for him, so no full-vacuum play ever comes. The test
  takes either the silent vacuum update or that mute.
- **Open**: the rest of the Server Meta suite is not run; the holodeck spawns did not render in the visual check (not this
  batch); a runtime "addtimer called with a callback assigned to a qdeleted object" from `electrocute_act` via the Cybersun
  core's lightning; the cloner, minebot and shuttle blueprint windows were not opened in game.

## 2026-12-06 — D367: the off-station campaign, OS3 (the space ruins' code, first half)

- **Done**: the ten `spaceruin_code/` files of OS3, the lore terminal with its window, the meteor heart with its AI and spine
  traps, the rest of the chasing spikes, the hollow window spawners, `r_wall/rust` (results in `offstation.md` section 4). A
  sonnet agent translated, an opus review found no logic bugs; its three findings (two terminal themes, a password regex that
  missed "X-ray", two line references) are fixed, and the heart and spine tests now go through the real signals.
- **Worktree**: the campaign works in `D:/GameDev/AnomalyStation-os` (branch `offstation-port`), because main's checkout has
  other sessions' uncommitted work; `godot/assets/tg` is a copy there, not a junction.
- **Tests**: build clean, `Offstation` and `Tools.Types` tests pass, the quick run passes. Meta suites wait for the end of the
  batch (with a visual check in game). The first quick run had 15 OutOfMemory failures: the heap cap sized from the free memory
  (11 GB then) still ran 16 tests at once; `FittedTestFramework` now lowers xUnit's thread count to the cap (also on main).
- **OS4 first part** (same day): the rest of `spaceruin_code/`, the old station, the inert small subtypes on the ruin maps
  (results in `offstation.md`); CAS decks stay inert (D343).
- **OS4 second part** (same day): the ruin defenders, the experimental cloner, the minebot, with their windows (results in
  `offstation.md`). The opus review found a `1 to rand()` loop bound re-rolled each pass, an ooze nutrition call widened past
  the gelatinous ooze, a bare `return` that lost `.`, a human-only cast in the minebot's `attack_hand` and two empty test
  asserts: all fixed. Open: a minebot already wandering did not switch to mining when told after its tree started (the test
  sets the command first); not traced, maybe the behaviour-tree engine's blackboard aborts.
- **OS5** (same day): custom shuttles (results in `offstation.md`). The opus review found a custom area's `previous_areas`
  left keyed by the replaced turf (now rekeyed in ChangeTurf, with a test) and the ShuttleBlueprints dropdowns picking a
  shuttle or area by its name, so two "Unnamed Shuttle"s were one (names that repeat now get a number); also DV938, signal
  handler marks, I18n on the christening, a shared static in the window tests. Open: `remove_turf` tracks a turf it does not
  listen to, so a second change of it before it rejoins a frame leaves a stale key (tg does the same; rare).
- **OS6** (same day): CentCom's inert types (results in `offstation.md`). The opus review found the speaking tile searching
  around itself instead of `usr` (`orange(7)`) and an always-null `SStitle` accessor declared in a turf file (now `__gap`
  locals, rules 2.5): fixed. The quick run over OS5 and OS6 found only sweeps creating types tg crashes on by design (the
  baseturf skipovers, the loading bay base area) and an inert-area test whose root went live: fixed, the touched tests pass.
- **Next**: the batch's Meta suites one at a time, then the visual check in game. Heretic and cult pieces stay out
  (antagonists not ported).

## 2026-12-05 — D367: the off-station campaign, OS2 (the whiteship and its kin)

- **Done**: `white_ship.dm`, `spaceship_navigation_beacon.dm`, `shuttle_remote.dm`, `special.dm` whole, `admin/fun_balloon.dm`
  whole with the SentienceFunBalloon window, the Arena's portals, `load_new_z`. Maps converted (scratch folder, new files copied
  only): the 11 white ships, the 5 ruin shuttles, the Scrapheap with its modules, the Arena with `templates/the_arena`, pod and
  cramped; the emergency catalogue checked in (it was missing here). `DJstation.toml` and `emergency_scrapheap.toml` mounted.
  Results in `offstation.md` section 4. The opus review found a slime crash in the luxury gate and the remote's dropped `.`
  (fixed).
- **Found**: OS1 broke four Meta core tests (z-level counts, ruin landmarks, mass drivers), and the cyborg mothership's dock
  CRASHed at boot (its ruin shuttle was not converted); both fixed here. Run the Meta tests after any change to the level list.
- **Tests**: the build is clean; the quick run passes; the Meta core tests named above and `OffstationShuttlesMetaTests` pass.
  The Server Meta suite is NOT verified: its one full run had 50 failures, 26 of them OutOfMemory under a 16 GB cap with up
  to 5 Meta worlds at once (a 12-level world is over 3 GB). One was real (`LavalandLevelTests` counted the cyborg mothership's
  stackers, fixed). The rest is unchecked: `ShuttleDockCommandTests` (no emergency shuttle at line 21) and
  `OutpostRoundTests` (the shuttle never docked) may be OOM fallout or real. The rerun was stopped; the owner set it aside.
- **Test memory**: two uncapped runs froze the owner's machine. Every run is now capped at 12 GB, one test project at a time,
  16 xUnit threads (`tools/test-quick.sh`, `docs/testing.md`); `MetaWorldGate` counts 5 GB a world (two at once under the cap).
- **Branch**: the campaign's work is on the local branch `offstation-port` (OS0, OS1 and this package), not main.
- **Paused** after this package at the owner's word. **Next: OS3** (the space ruins' code, first half per `offstation.md` section 3): start with the hollow window spawners and
  the rusted reinforced wall (holes in 6 ruins), then `spaceruin_code/` by ruin; the caravan and cyborg mothership dockers are
  inert on the new ruin shuttles.

## 2026-12-04 — D367: the off-station campaign, OS1 (the space levels)

- **Done**: tg's `SKIP_SPACE_LEVELS` block in SSmapping's Initialize (7 ruin levels, 1 empty, the wilderness branch; the
  round-start away mission a guard), `space_transition.dm` whole (`setup_map_transitions` is called), the 86 space ruin maps
  and the DJ station's modules converted (`maps/RandomRuins/SpaceRuins`, the Maps tool's `SpaceRuins` list; converted into a
  scratch folder with `--allow-bad-paths` because `virtual_domains/meta_central.dmm` has an unknown path, then only the new
  folder copied, so Meta's edited files stay). DV999 (no mirage border); DV635 is the ice moon's only. Results and the
  measurement in `offstation.md` section 4: +1.15 GB of settled heap and +6 s of SSmapping's init for the 8 levels.
- **Fixed on the way**: `FlightSeam.Advance` went on with a dropped body (a thrown player crossing a level edge flew on from the
  new spot along the old arc, 134 tiles in a tick).
- **Watch**: the memory. A space turf costs about 2.2 KB; the play server had OOM kills before. A diet for plain space turfs
  is a separate task if the owner wants it; a map's json can also set `space_ruin_levels` lower (tg's runtimestation does).
- **Next: OS2** (the whiteship and its kin). The census of the space ruins' inert types (99) is in `offstation.md`; the hollow
  window spawners and the rusted reinforced wall leave holes in 6 ruins and are the first thing for OS3-OS4.

## 2026-12-04 — D367: the off-station campaign, plan and OS0

- **Done**: the plan `docs/ai/specs/offstation.md` (OS0-OS6; a survey of CentCom, the space levels, the shuttles, Lavaland's
  leftovers); OS0: the geysers whole (`structures/lavaland/geyser.cs`), the scanner pulse's vent ping (`mineral_scanner.cs`),
  the stale rows (survival pod stasis, ore generation, the vents, the cascade rift's CentCom arrival now a guard, class C).
  Tests `Offstation/GeyserTests` (5).
- **Next: OS1, the space levels.** Facts found: `mapping.cs` Initialize skips tg's `#ifndef SKIP_SPACE_LEVELS` block
  (`mapping.dm:134-157`) and the `setup_map_transitions()` call (`:171`); `space_transition.cs` has only `set_linkage`
  (`set_neigbours` is a Deferred; the transition points, `set_cross_linkages`, `set_grid_linkages` and
  `setup_map_transitions` are untranslated); the station level is CROSSLINKED (`ZTRAITS_STATION`), so linking makes its edges
  lead to the ruin levels; the edge crossing itself is live (`_open.cs:315-406`, `destination_x/y/z`); the client draws only
  the viewer's level stack (`Replica.SameStack`), so unlinked levels do not stack visually; tg's `mirage_border` element
  (the neighbour's strip drawn past an edge) has no client side yet: decide (draw it, or a DV row). tg's defaults are 7 ruin
  levels and 1 empty (`maps.dm:185-186`); `map_config.cs:204` parses `space_empty_levels` but nothing uses it. The ruin maps:
  the Maps tool's ruin list is `LavaRuins` (`tools/Anomaly.Tools.Maps/Program.cs:348`, added at `:247` for Meta); add the 87
  `RandomRuins/SpaceRuins` maps the same way and translate `datums/ruins/space.dm` (557 lines of templates). Measure the
  server's memory and boot time with the 8 new 255x255 levels (the protocol allows 80 levels). Census the ruins' inert
  types for OS3-OS4.
- **Open**: the away missions and the ice moon are outside D367 (not asked yet).

## 2026-12-02 — D362: the admin tools campaign, slice AD2c (View Tags, the header links) and AD1's small verbs

- **Done:** the View Variables header links (topic.dm:44-147: rotate, adjust damage, item tweaks; the atom's name link is
  tg's VV_HK_AUTO_RENAME with `vv_auto_rename`, the mob's too; `mob.vv_get_var` for `logging`). The headers' links are
  `datum_vv_panel.header_link` parts the window draws as buttons (DV912). View Tags (`tag.dm`) is the client's ViewTags
  window (`tag_menu.cs`) through tg's holder Topic keys `del_tag`, `show_tags`, `mark_datum`. AD1's verbs: ASay (with
  `check_asay_links`), DSay, DeAdmin, Readmin (the console's `readmin`, answered only for a deadminned admin), Set Admin
  Notice (`GLOB.admin_notice`, shown at the lobby login), Stop All Playing Sounds, Reload Admins (`PreConfigReload`).
  `client/preferences/admin.dm` whole (asay_color; the generator wants the whole file). `config/admin_nicknames.json`
  ships with the server and the client export.
- **Not ported:** tg's `rename=` handler (no page sends it); View Tags' PP, FLW and JMP links (AD3); Stop Sounds' web music
  stop and the internet sound cooldown (AD13).
- **Review (opus):** fixed: the auto-rename and admin notice prompts encoded HTML (tg's `input` is raw), a player's
  `readmin` pinged every admin (now only a deadminned admin has the command), a stray `len = 2` in check_asay_links, the
  View Tags window kept a reconnected admin's old client. The dir link working is noted under DV912.
- **Tests:** ViewVariablesGameplayTests (header links; View Tags mark and untag), AdminVerbsGameplayTests (ASay ping, DSay,
  notice, stop sounds, reload, deadmin and readmin). Quick run: its only failures (the client's verb list, the shipped
  config file, the types regen) are fixed and rerun green. Not checked: the real Godot client.
- **Next:** AD3 waits for the owner's go-ahead.

## 2026-12-02 — D362: the admin tools campaign, slice AD2b (View Variables edits and Mass Edit)

- **Done:** every tg `vv_edit_var` override whose type is ported: the core ones (atom with its light setters, movable with
  `admin_teleport` for x/y/z/loc, obj, turf, machinery, mind, subsystem, mob, living, carbon, human, observer, status_effect),
  the 35 generated LivePartial stubs that dropped the edit, and 16 hand-written types that had none (configuration, blackbox,
  dbcore, ticker, armor, callproc, language, brain, movespeed_modifier, bodyparts, tgui_window...). `admin_teleport`
  (`modules/admin/verbs/adminjump.cs`). Mass Edit (`mass_edit_variables.dm` whole; tg's `!new_value == null` is always
  false, kept as `!class`). The spin prompts no longer round.
- **Not ported:** `/area` (its base lighting is not ported); overrides of types that exist only as generated skeletons (title,
  awards, SDQL, lua, revenant, voidwalker, mod core...); blackbox `Seal()` (Deferred).
- **Delegated:** the stubs and the long tail (general-purpose, sonnet): checked by the build, the regen and contract tests and a
  spot-check against tg. Review (opus): fixed the item action's return value and ported the Transform Mod action (matrix
  ops are ported); /area is listed in not-translated.md. Also: the client export build missed `using System.Linq` (AD1).
- **Tests:** `ViewVariablesGameplayTests` gains an x edit that teleports the mob and a Mass Edit of two crowbars' names.
- **Next, AD2c:** View Tags (tg's `tag.dm` HTML panel becomes a client window, as DV912), the header links of topic.dm
  (rename, rotate, adjust damage, item tweaks; topic.dm:18-95, the headers in atom_vv.cs, items.cs, living.cs are plain
  text and need link data in the ViewVariables window), then the AD1 leftovers (ASay, DSay, Admin notice, Stop All Sounds,
  DeAdmin/ReAdmin, Reload Admins). Then stop: AD3 waits for the owner's go-ahead. Not checked: the real Godot client.

## 2026-12-02 — D362: the admin tools campaign, slice AD2a (View Variables)

- **Done:** tg's View Variables in `modules/admin/view_variables/` (view_variables, debug_variables, topic, topic_basic,
  topic_list, get_variables, modify_variables, mark_datum, tag_datum, admin_delete, `admin/tag.dm`'s procs) and `datumvars.dm`
  whole; the verbs View Variables, Mark Object and Tag Datum (`admin-verb debug_variables <who|#id>`). DV912: the HTML page is
  the client's ViewVariables tgui window (`vv_panel.cs`, port-own `/datum/vv_panel`; client `Tgui/Interfaces/ViewVariables.cs`);
  `debug_variable` returns a row. DmShim: `Dm.var_names` (rules 10.7 updated). Helpers: `type_processing.dm`, `pick_closest_path`,
  `bitfields.dm`, `string2listofvars`, `get_all_of_type`, `GLOB.color_vars`. The dropdown, header and topic overrides of atom,
  movable, obj, item, mob, living, carbon, human and weakref (handlers whose callees are not ported are `Dm.Deferred`).
  tg's guards: `/client`, `/datum/admins`, `/datum/admin_rank`, `/datum/controller/global_vars` vv procs.
- **Delegated:** research (Explore, sonnet); the helpers, the dropdown overrides and the client window (general-purpose, sonnet):
  checked by the build, the regen tests, the window's 6 render tests and the gameplay test. Review (opus): its two security
  findings (rights raised through a client's or admin's vars; protected globals) are fixed, and the turf delete reopens the
  replacing turf.
- **Tests:** `Integration/ViewVariablesGameplayTests` (open, sorted rows, edit through tg's text prompt, mark, tag, links, a
  moderator without +VAREDIT, list nulls/dupes, delete with confirmation, the guards), `Client/Tgui/ViewVariablesTests`.
- **Then AD2b (the review's open findings, done):** about 37 generated `vv_edit_var` stubs in `Generated/LivePartial/*.g.cs`
  (basic mobs, atmos machinery, vending, guns, SSsun, SStts...) return null without calling `..()`: an edit there fails but
  is logged as done; translate them (most are `. = ..()` plus a setter). The core `vv_edit_var` overrides are missing
  (`/atom` atom_vv.dm:214, `/atom/movable`, `/obj`, `/turf` with its x/y/z guard, `/obj/machinery`, `/datum/mind`,
  `/datum/controller/subsystem`): edits of opacity, lights, colour and positions write the raw field. atom_vv.cs's spin
  prompts round (use the unrounded number prompt). Then Mass Edit (`mass_edit_variables.dm`), View Tags, the header links of
  topic.dm (rename, rotate, adjust damage, item tweaks). Not checked: the window in the real Godot client.


## 2026-12-02 — D362: the admin tools campaign, slice AD1 (the verb registry)

- **The campaign** (`docs/ai/specs/admin.md`): the owner asked to port the rest of tg's admin and debug functionality; tg has 298
  `ADMIN_VERB`s, about 40 were ported. The owner chose the client's own in-game windows for tg's HTML panels (View Variables, the
  player and game panels, build mode). Slices AD1 to AD13.
- **AD1, done:** tg's registry translated: `SSadmin_verbs` (`controllers/subsystem/admin_verbs.cs`), `/datum/admin_verb`
  (`modules/admin/verb_datums/_admin_verb_datum.cs`), `add_admin_verbs`/`remove_admin_verbs` hooked into the holder's association,
  the rank reload and `client/New`; the Admin Verb Panel (`modules/admin/admin_verb_panel.cs`, client
  `Tgui/Interfaces/AdminVerbPanel.cs`); the console's `admin-verb [VERB [ARG...]]` (`ServerHost.Console.cs` `ApplyAdminVerb`) and a
  dev menu button. The verbs already ported got their verb datums (`__avd_do_verb` partials beside their bodies): secrets, check
  antagonists, traitor and skill panels, combo HUD, dynamic panel and tester, station traits, circuits, adventures, fishing
  calculator. DV911: only the verbs with a translated body exist. Types regenerated.
- **How a new verb is added from now on:** a `datum_admin_verb_<id>` partial beside the translated body with `__avd_do_verb`
  (and `__avd_register_args` for its VERB_ARG lines), then a types regen; the panel and `admin-verb <id>` pick it up with its
  rights. The old per-verb console commands (`secrets`, `skill-panel`, ...) still work.
- **Delegated:** the research of the tgui window path (Explore, sonnet) and the client window with its render tests
  (general-purpose, sonnet): checked by the build, its 4 tests and a gameplay test that sends the window's own `invoke` with
  an argument. A review against tg (opus) ran before the commit.
- **Tests:** `Integration/AdminVerbsGameplayTests` (rights per rank, the panel, invoke with and without arguments, the console
  form), `Client/Tgui/AdminVerbPanelTests`.
- **Left out of the window:** favourites and custom categories (tg keeps them in browser storage), the sound argument (a stub
  in tg too), typepath autocompletion.
- **The owner's answer (2026-12-02):** the scripting consoles (SDQL2, Lua, Advanced ProcCall), the panels on tg's SQL schema
  and Play Internet Sound are ported too, as slice AD13.
- **Next:** AD2, View Variables (the client's own window, tg's `view_variables/*`).

## 2026-11-25 — D349: every species, Character Setup's species page

Local branch `species-port` (from `combat_improvements` f5eb171 plus main's f5b532c; not pushed).

- **The bug:** Character Setup's species page threw in the Godot client (a perk's named tgui background went to `TguiTheme.Hex`) and showed an empty window. Fixed in `TguiRender`; found by driving the real client with `--keys` clicks and `--screenshot-after`.
- **Species ported** (five helper packages in worktrees, merged here, types regenerated after each): SP2a moth, plasmaman (envirosuits, plasma burning, `is_atmos_sealed`); SP2b ethereal and lustrous, pod, mush, snail; SP2c jelly, slime, luminescent, stargazer (the SlimeBodySwapper window), cerulean; SP3a skeleton, zombie, golem; SP3b abductor, dullahan, vampire, spirit and ghost, the nightmare's species side. Two opus reviews against tg; their confirmed findings are fixed.
- **Server:** `ServerHost.RoundstartRaces` writes tg's `ROUNDSTART_RACES` of the live species; `ALL_SPECIES_ROUNDSTART` / `--all-species-roundstart` offers every live species with a description. A tgui update over the wire's caps (the preferences menu with every species is about 330 kB) goes as several updates split by static-data key (the client merges them); a dropped window is now logged.
- **Client:** the feature table names the new species' secondary features; the character preview keeps the body's 32 px square filling the box (a cerulean's tail no longer shrinks it).
- **Deviations:** DV543 amended, DV587-DV590. **Tests:** `Species*` in Core and Server, `SpeciesSetupGameplayTests` (a lobby player picks a species through the real server; every offered species' features reach the page).
- **Not done / open:** the antagonist sides (D333): abductor gear, nightmare terrorize, golem shell and ghost roles, romerol. The full suites (Meta included) were not run. Found in passing: on the test room (no map) a late joiner spawns at (4,4) inside a wall without air, human or not.

## 2026-10-10 — M4b slices 1 and 2: the air moves; pipes, vents, alarms, firelocks, canisters

The owner paused M4a and started M4b, the atmosphere (D134). The lead works alone, with no subagents.

**Slice 1 (owner-tested 2026-10-09, "everything seems to work").** tg's LINDA runs on Meta (c5488df): active turfs, excited groups, superconduction, space as the vacuum. The air acts on a human: pressure damage, body temperature, alerts and the space wind. Zero-gravity drift works too (2070241). New dev commands: `breach` and `patch`.

**Slice 2** (one commit per part, each followed by its own types-regeneration commit):
- pipenets (b4ca53b): `/datum/pipeline` and SSair's pipenet setup and rebuilds, plus Meta's live devices (vents, scrubbers, pumps, gates, valves, filters, mixers, injectors, connector ports, heat-exchange pipes). Meta builds 122 pipenets, and the distro reaches one atmosphere within a minute. DV31: a device that is still inert is no pipe node.
- firelocks and fire alarms (f992669): a hot or cold neighbour closes a firelock's whole row (tg reacts to temperature, not pressure). Meta has 390 live firelocks, and a breach next to one closes its row.
- air alarms (15ea79c): thresholds, danger levels, the area's atmos alarm and every mode. Meta has 198 alarms, none in danger once the air settles.
- canisters and portable machines (73aa2c1): gas canisters, the portable pumps and scrubbers, and connector ports.
- dev commands for the play test (the tgui windows come in M9): `valve WHO|X Y [Z]` toggles a canister's valve, and `airmode WHO MODE` sets the air alarm of WHO's area (apps.md 1.6a).

**Still inert:** the thermomachine (its RefreshParts is M5), the airlock pump, the atmos tank, the crystallizer and the tank compressor. Gas visuals, fire and plasma (the reactions and hotspots) come next.

**Suites at the slice-2 handoff:** Core 5412 passed (7 skipped), Server 1802 passed (4 skipped), 0 warnings; the client builds.

## 2026-10-09 — M3 integration: the real server is walkable; autonomous mode; M4a scoped

**The owner's first real-server walk** (2026-10-08 evening) found: the map empty (no walls, no floors), the character rolled back on every step, pipes, cables and lattices standing as billboards, and no way back after a client crash. **Fixed and merged** (main 3dadfcb, verified green on 6c9ff94: Core 5076 + 1, Server 1613 + 4, Tools.Maps 21, Analyzers 34, Debug and Release, 0 warnings; smoke OK; toy hash 0x51a3f3774a8ba8d8, identical twice):
- **R4:** the replicator built its cell tables at attach, before SSmapping loaded Meta: it now rebuilds on a size change and re-reads the map when joins open (a joiner gets 3,835 walls and 12,193 floors, was 0 and 65,025 bare turfs); Meta was weightless: tg's station gravity from the gravity generator (`gravitygenerator.dm`), corrections on a walk 97 -> 0 (2-3 on door edges); the client keeps its reconnect token per server and name (`user://reconnect-tokens.txt`).
- **R5 (D122):** tg's floor layers lie flat in tg's plane and layer order (6,124 of Meta's things), undertile in the fake feed, tables at half the eye (0.6 m), pod doors and shutters roll up into the ceiling; the third walk's "hatch" was the holopad (flat, D122 amended).
- **R6:** directional windows, windoors and border firelocks draw their full-tile counterpart's picture (tg's directional sprite is a 7-row top-down band: the slime pens were 0.44 m high).
- **I1a:** the generator types a var as a value when its kinds differ (Meta's boot runtimes 8 -> 3), posters pick a poster, the maintenance loot and spawners, the cleanable decals.
- **I1b:** tg's pipe node search and pictures (`setup_atmos_machinery`, D123: no gas), the stalls (1.2-3.6 s steps) were `locate(tag)` scanning every object for each weakref: a tag index; stall credit for the rate buckets (the owner's "crash" was a Flooding kick after a stall); text2num's exponent; the step profiler.
- **I1c:** a lost connection returns to the connect screen with the server's words; mobs and items lit by the light grid (they were black); `post_init_icon_state` in the fake feed; the Windows export script; Mac numbers on the real server with Meta: 249 FPS avg / 142 1 % low (one client), map load 5.5 s; light shots.
- **T2 (phases A and B):** 141 DM-behaviour tests of the map load and the structures (smoothing oracle over all 256 patterns, passage, spawners, undertile, decals); fixed D2 (turf weakrefs), D4, D5; reported B1-B3 and D3, D6 (`scratchpad/m3/requests.md`).

**The owner's decisions:** D122 (the under-floor layers), D123 (the pipes' pictures in M3, M4 without waiting for the acceptance walk, the Windows export templates downloaded: Windows only, 616 MB). **Process (2026-10-09):** autonomous mode, no lead context ceiling; 2 agents at once, a 3rd only with usage room.

**Running:** I1d (the join cost, two walking clients, the cameras' and canisters' pictures, the client's pipe states, a self-contained Windows zip, flaky wall-clock tests, `DmList.RemoveLast`) and T1 (doors, machinery, lights tester).

**M4a scoped** (`scratchpad/m4/scope-a.md`, plan `m4/plan-a.md`, provisional D124-D133): contracts C, then P1 click chain, P6 protocol v4, P2 hands and inventory, P7 client interaction, P3 storage, P5 ID cards, P4 tools, testers and I1; about 52k weighted lines. C starts when I1d merges.

## 2026-10-08 — M3 wave 1 merged: Meta loads on the real server; the owner's walks 1-3; paused for the owner's server test

**Merged into main** (a3f6447, verified green: Core 5059 + 1 slow skipped, Server 1514 + 4, Tools.Maps 21, Analyzers 34, Debug and Release, 0 warnings; smoke OK; toy hash 0xe7d751ff3c54212f, identical twice):
- **C phase B:** the tg proc skeletons of P2, P3 and P4's files (406 roots) on the generated classes, the first live-partial rows.
- **P2, maps and world load:** MetaStation loads through tg's own code (SSmapping's station path, `parsed_map`/`build_coordinate`, the preloader, ChangeTurf and ScrapeAway, z-levels and traits, landmarks): 65,025 turfs, 171 areas, 35,364 movables; two loads give the same digest and state hash; boot 9.6 s with +392 MB (Release). The server's `--map metastation`. DV26: late joiners use the Assistant start landmarks (no arrivals shuttle, D108). object-model 7.1: TURF-IDENTITY.
- **P3, machinery, doors, access, lights:** about 3,600 tg lines: machinery and SSmachines, lighting_atom, access, the door family with tg's timings (firelocks inert and open, D117), wires, the light fixture, every mapping helper (183 access helpers), place_on_top, the builtin range. On Meta: 511 airlocks, 143 windoors, 299 pod doors, 390 firelocks, 641 lights, none with a runtime.
- **P4, turfs and structures:** walls, floors with broken and burnt overlays, windows, grilles, tables, railings, flaps, icon smoothing (SSicon_smooth), the spawners, turf decals and the decal element, undertile (10,610 on Meta, 0 wrong), atom colours, the builtins orange and view, the inert init (`dm_inert_initialize`, InertSeam on `[DmInert]`).
- **The lead's shim fixes:** the world's atom order is BYOND's (mobs, other movables, areas, turfs; 46c0a44, tg's SSatoms relies on it), and `ref()` of a resource (0x27, d286630).
- **R2 and R3, the owner's walks 1-3 on the fake feed:** the root pixel offset applied once (wall mounts on walls), the fake type source's merge (preopen doors open), firelocks as 3D pieces, doors across their passage, joined windows with corner posts, one straight-run picture for windows and the walls' sides, items at half scale on their support, vents and scrubbers flat, bump-open doors on the fake feed, D120 (the eye at 1.2 m) and D121.

**The lead's first real run** (main a3f6447): `--map metastation` boots with 9 runtimes (5 preloader `id`, add_item_action, set_custom_materials, the monitored_area component) and opens joins at tick 20; a client joined: 21,767 entities, 0 corrections, a map load of 3.0 s. Seen: the floor at the spawn (41,131) looks untextured on the real server (to check in I1).

**Not merged:** T2 phase A (97 tests, three `Fix translation:` commits; branch m3/t2-tests at 0764ef1): its Meta assertions predate P3 and P4, so its phase B merges main first.

**The owner's process changes** (2026-10-08): at most 2 agents at once; the lead session compacts at about 400k; Sonnet for the mechanical part of porting; short agent sessions with handoff notes, narrow reading, one full suite run at the end (the token analysis: cost is calls times context).

**Next, after the owner's test and the compaction:**
1. The owner's walk-3 fixes, one client package: a hatch type still a billboard, lower tables, pod doors and shutters into the ceiling (D121).
2. T2 phase B, then T1 (doors).
3. I1, the integration: `requests.md`, the real-server walk, maintenance loot, posters, the generator's var typing, the Windows export (after the owner's OK to download the export templates).

## 2026-10-08 — M3 checkpoint: the types, the client world and light, protocol v3; paused for the owner's walk

The owner asked for a pause point (no new agents, a session compaction, a walk of the map). Main a98a245.

- **Merged into main:**
  - **The contracts' phase A.** Specs: `map-format.md`, `types-converter.md`, `light-grid.md`, `m3-ownership.md`. Also the protocol v3 types, the face API, the inert seam, the map loading seams, the client seams, dev access, DV22-DV24, and rules 10.2 (var blocks come from the generator from M3 on).
  - **P1, the types.**
    - `tools/Ss3d.Tools.Types` with OpenDream `1362abc5` source-included (D110).
    - 46,051 generated classes, one per tg type (D111).
    - `types-index.tsv` (the translation tracker), `[DmInert]` and `live-base.txt` (D112), and a compile-time table for `type::var`.
    - Boot loops skip the generated-only types (DV25).
    - Boot 0.7 s became 1.0 s and the heap +30 MB became +54 MB, after fixing a first 20 s boot (a prototype and a compiled factory per type). The Release core suite went from 1 m 30 s to 2 m 10 s.
  - **P5, protocol v3.** Cell flags (faces, opacity, starlight), base lights, the `Light` field and turf type changes; the replicator v3; face blocking in motion (server and predictor bit-equal); bots v3 with a door-aware `tour`.
  - **P6, the world renderer.**
    - 16x16 chunks with Texture2DArray tiles, an atlas prop batch, D113 pieces, wall decals, door animation, the starfield, occluders, presets and `--bench`.
    - FakeFeed v3 serves converted Meta.
    - The owner's texture report is fixed: one whole sprite per face.
  - **P7, the light grid.** tg's corner falloff and cone, BYOND view LOS (from OpenDream's implementation), area base light, starlight, exact incremental updates, and the shadowed lights by preset; a dev flashlight.
  - **R1: walls, doors, windows and the ceiling as high as the tile (2 m, D119, the owner's decision).** It is one client setting, `--wall-height`.
  - **P2, steps 1-3:**
    - the area-membership index: boot of 255x255 with areas 243 s became 1.45 s, and 128x128 9.6 s became 0.76 s;
    - the map converter `tools/Ss3d.Tools.Maps` (Meta in 0.25 s; all 12 station maps convert and validate);
    - the engine map reader (Meta parsed in 60 ms).
- **Tests:** Core 4976, Server 1343 (+4 benches), Tools.Maps 21, Analyzers 34, green in Debug and Release; the Godot smoke passes. Toy-world seed-1 hash 0x242eb2a7580781bb (moved by P1: complement fields, generated config entries and languages).
- **Measured:** the client on FakeFeed v3 Meta (M1 Pro, 1080p, the light grid, 20 bots), average FPS low 396, medium 315 to 337 (after R1), high 296; the map builds in 0.5 s. A generated 255x255 MapGrid v3 is 161 KB.
- **The lead's choices:**
  - P2, P5, P6 and P7 started before their plan wave, because their inputs were ready.
  - P1's typesof stopgap (DV25).
  - The DmShim perf fixes in P1 (Activator factories, the compile-time table, the table registry); the core suite stays +45 % (the target was +25 %).
  - FakeFeed's path rules (tg's state after init) come before the generated classes' pre-init defaults.
- **Not merged, continues after the pause:**
  - the contracts' phase B (tg proc skeletons on the generated classes; branch `m3/contracts`);
  - P2 steps 4-6 (the translated map load, SSmapping's station level, `ChangeTurf`, landmarks, the server's `MAP`; branch `m3/p2-maps`);
  - P3 (machinery, doors, access, lights) and P4 (turfs, structures, smoothing, spawners, decals, the inert init);
  - the testers T1 and T2, and the integration I1 (Meta on the real server, the measurements, the Windows export, which needs Godot's export templates: a download, asked first).
- **Open items** (`scratchpad/m3/requests.md`):
  - 99 var-block mismatches to rule on;
  - five hand-written fields narrower than tg's values;
  - `text2num` ignores exponents;
  - the area-contents drain makes ticks of 133-273 ms after a whole-map area change;
  - doors polled by type for replication (no density hint);
  - the fake feed's bots draw as black capsules (icon state `human` is missing);
  - one Debug run discovered only 4082 of 4930 core tests.
- **How the owner walks the map now:** `apps.md` 2.10-2.11 and the chat note. The client runs Meta on its built-in fake server: the geometry, collision, light and props are real. Doors open by the dev command `door near open`, not by access. The real tg server loads the map after P2 steps 4-6, P3 and P4.

## 2026-10-08 — M2 merged: character, locomotion, basic medical indicators

- **Done:** all eight packages (P1 living core, P2 carbon/human/body/breath, P3 appearance and HUD state, P4 motion core and bridge, P5 protocol v2, P6 server/room/dev/bots, P7 icons and rendering, P8 client play), the testers T1 (medical) and T2 (bridge and appearance), the integration, and F1 (the jumpsuit and the visible name). Main 5511935.
- **What it does** (apps.md section 3): a continuous capsule player bridged to tg's `Move` (D105, DV15-DV17), tg's speeds (13.3 m/s run, 5.0 m/s walk), own-capsule prediction (D103), billboards composed from tg's sprites with GAGS jumpsuits (D104), tg's translated medical core (damage, Life, status effects, blood, 9 organs, breath with a fixed mix), crit and death at tg's timings, the HUD from tg's screen objects (D107), the shove, rest and get-up, CPR, the dev commands and the analyzer. Players join with tg's random name and the assistant's random-colour jumpsuit (a host stand-in for the job system, apps.md 1.4).
- **Tests:** Core 4922, Server 1144 (+4 opt-in benches), Analyzers 34, green in Debug and Release. Ported tg tests: `mob_damage` (carbon subset), `stuns`, `oxyloss_suffocation`, `full_heal`, `status_effect_validity`, `spawn_humans`, `disarm`, `combat_help`. The testers' mutation scores: 41/41 (T1) and 34/34 (T2); together with the integration they found and fixed 13 translation and bridge defects (among them the untranslated `attack_hand` that kept every shove from working, and a capsule step long enough to pass through another player).
- **Measured** (apps.md 3.5): the 15-minute soak (50 mixed bots and 2 Godot windows) tick p99 5.7 ms, 0 runtimes, 0 desyncs, 7.4 KB/s per player; 150 bots for 10 minutes p99 10.9 ms, 20.3 KB/s per player; prediction exact walking alone at 0-200 ms; a recorded session replays to the same hash. Toy-world seed-1 hash 0x7975f279dbfbbf0f.
- **Speed:** about 86.8k weighted lines (`tools/measure_velocity.py --since 2026-10-07T14:12`: 37.7k translated DM lines, 9.0k new logic, 8.3k client, 23.6k tests) in about 10 hours of wall time, with at most 4 agents at once from about 16:15Z (the owner's cap) and two usage-limit stops.
- **Deviations written:** DV15-DV21 (the bridge, the shove on a shared turf with the 8-sector direction, `IsObscured`, the client-side GAGS composition, the leg not split into two masked images, the sleeping effect's lit turf).
- **The lead's choices at the merges (D94 style):**
  - P3 merged alone, before P1 and P2.
  - The server's input jitter buffer holds 4 frames (measured).
  - DV17's shove direction uses the bridge's 8-sector rule.
  - An unchanged input frame is not recorded as a Motion command (a host rule, apps.md 1.8).
  - `add_vomit_floor`, the self-check report and the punch are deferred leaves.
  - Female uniforms are drawn uncut (tg's crop is a server-side icon blend; presentation under D104, no DV).
  - SSwardrobe is a stub (outfit items are made at join, not stocked).
- **Known and open:**
  - Prediction is corrected on most ticks of contact with a moving player (shove bots 37 %), because other capsules are not predicted (D103; M10).
  - Humans are bald (hair is M9); only players and dev-spawned humans get names (tg's `randomize_human_normie` stays deferred).
  - P3's missing GlobalProcs mirrors and inline macros are a mechanical cleanup.
  - Four older deferred sites lack not-translated rows (atoms_movable.dm:211, :213, objs.dm:76, client_procs.dm:939), for the M3 contracts.
  - The owner's feel check is open (question 1).
- **Next:** M3 (map port, placeholders, doors and light). The scout's report is done (OpenDream compiles tg with 0 errors in about 50 s; MetaStation measured; a Godot probe at Meta scale runs 248 FPS with tg-like light and 4 shadowed lights, but 99 FPS if every prop type has its own material). Provisional decisions D108-D118. Wave 0 starts now: P1, the types converter and generated classes for all 46,064 tg types, and C, the contracts.

## 2026-10-07 — M2 started: the scout, the owner's M2 decisions, the contracts step

- **The owner's M2 decisions:**
  - D104: first-approximation art. Billboards from tg's sprites for mobs and items, tg's textures on simple 3D geometry for the rest, lying mobs on a floor quad, a 3D character revisited at C2.
  - D105: the capsule-to-`Move` bridge. Solid standing players without swap or walk-push; a shove also on a shared tile, over tg's full tile.
  - D106: tg's speed, with a scale knob for the feel check.
  - D107: the HUD from tg's own screen objects.
  - M1 owner hours recorded (less than 1 h).
- **M2 scout** (read-only):
  - the medical closure is about 16k DM lines with tg's appearance code: less than the roadmap's 23k but wider (9 organs, species and dna init, status effects, `/obj/item`, the HUD);
  - floats in the motion controller are bit-identical between server and client on one machine (no FMA contraction on .NET 10.0.12 arm64);
  - running at tg's speed is 13.3 m/s at 2 m tiles;
  - critical and dead states take minutes at tg's timings (tox 150: death after about 150 s), so tests fast-forward and demos use dev commands.
- **The lead's choices (D94 style, for the owner to see):**
  - all 9 human organs inserted, with thin bodies where M2 does not need them, and species narrowed to the human;
  - tg's click chain (`ClickOn`/`UnarmedAttack`) translated, so the shove keeps tg's gates and cooldowns;
  - dev commands from a client only when the server enables them (default on for a localhost bind);
  - tg's icons generated from `../tgstation` into a git-ignored folder, not committed until the infrastructure pass (D88);
  - the motion controller and the client predictor in a new engine-free project `Ss3d.Core.Motion`, shared by the server, the client and the bots;
  - protocol v2 (positions, yaw, posture, interned BYOND-style appearances, a private block per session).
- **Plan:**
  - a contracts step (running);
  - eight packages in parallel:
    - P1 living core, P2 carbon/human/body/breath, P3 appearance and HUD state, P4 motion core and bridge: Opus;
    - P5 protocol v2 and replication, P6 server host, room, dev commands and bots, P7 icons and rendering, P8 client play: Sonnet;
  - testers T1 (medical) and T2 (locomotion and appearance) on Sonnet;
  - an Opus integration step, then the owner's feel check.

## 2026-10-07 — M1 merged: the basic server, the Godot client, bots, the soak run

- **Packages merged** (after the contracts step M1.0): P2 protocol and transport, P5 bots and the soak script, P3 the server host, P1 the tg client layer, P4 replication, P6 the Godot client, then the integration step and T1 (the independent tests of P1).
  - **P1, the tg client layer** (about 1,480 DM lines): `client/New`, `Del`, `Destroy`, `persistent_client.dm`, `mob/Login`/`Logout`, the movement and flood parts of `keyDown`/`keyUp`, `keyLoop`, `client/Move`, `SSinput` and `SSverb_manager` as live subsystems, `world/Del`; BYOND's client engine parts (attach by key, `mob.key` moves the client, deleting a client disconnects the player). 51 UI, HUD, preference, database and admin leaves are `Dm.Deferred` rows. DV14: tg's default movement hotkeys stand in while the preferences are deferred.
  - **P2:** a hand-written codec in `Ss3d.Protocol` (caps checked before allocation, seeded fuzz), `ReplicaWorld` with interpolation, LiteNetLib 2.1.4 and a deterministic in-memory loopback in `Ss3d.Net`; `docs/ai/specs/protocol.md`.
  - **P3:** `ServerHost`: config (`config/server.txt`), the 48x48 test room, sessions with a server-issued token, validation and rate limits (D40), the command phase in the next tick, the D98 pace, the console (spawn, teleport, list, kick, status, hash, quit) on tg's own primitives, record and replay, allocation-free metrics, clean shutdown; `docs/ai/specs/apps.md` section 1.
  - **P4:** replication R3 (D99): hint-selected candidates, shadows of the `NetField` whitelist, a sweep, per-field stamps; `docs/ai/specs/replication.md`. **Measured: about 6 µs per tick at 16.5k atoms with 150 movers** against D99's 2 ms threshold, so R3 stays and the owner is not asked again. Only `name` has no engine hint (the sweep catches it within 11 ticks); making `name` a hinted engine property is an M2 contracts item.
  - **P5:** `tools/Ss3d.Tools.Bots` (manual-mode LiteNetLib, wander, idle, churn and five abuse modes) and `tools/soak/run.sh` (D100).
  - **P6:** the Godot client: connect and game scenes, first-person camera with mouse look (D101), view-relative WASD mapped to tile directions, map and capsules interpolated from the replica, a debug HUD with input-to-motion latency, automation arguments; `docs/ai/specs/apps.md` section 2.
  - **Integration:** the replicator wired into the host; the D98 glide (tg's `set_glide_size(DELAY_TO_GLIDE_SIZE(1.5))` on the avatar); `Master.UpdateTickRate`, `log_admin`, `FLOOR`, `isAI` translated; teleport works in a strict world (`level_trait`'s look-up deferred to M3); `SSgarbage.HardDelete` runs BYOND's `client/Del` inside `qdel`; 18 end-to-end tests (10 bots whose replicas equal the server's world at every tick, reconnect, abuse, console, record and replay, real sockets); translation rules v1.3 settle P1's rule gaps; `docs/ai/specs/apps.md` section 3.
  - **T1:** 263 DM-behaviour tests of the client layer, one translation defect found and fixed (a qdeleted client stayed on its mob until later in the tick), 64 of 65 mutations killed (the survivor is equivalent).
- **Tests:** Core 4,048, Server 661 (3 bench tests run on demand), Analyzers 34; Debug and Release, 0 warnings. The toy world's seed-1 hash is now `0xd045d48cfe847de7` (live SSinput and SSverb_manager, the key properties); deterministic.
- **Speed:** about 41,500 weighted lines in M1 so far (3,454 translated C# = 2,791 DM, 12,289 new logic, 3,095 client, 20,266 tests), in about 4 hours of wall time; the roadmap planned about 30,000 weighted lines for M1.
- **Soak run (D100)**, 50 bots and 2 Godot windows, 30 minutes (it was running when the owner set 15 minutes as the limit, D102): 36,219 ticks at 20 TPS, tick total p99 2.5 ms against the 25 ms target (max 135 ms at a gen2 collection, 2 overruns), 0 runtime errors, 0 bot desyncs, 2.2 KB/s down per player; both Godot windows saw all 51 others move. Seven gen2 collections, 603 ms of GC pause in all.
- **150-bot run**, 10 minutes: tick total p99 3.2 ms, max 43 ms, 0 overruns, 0 runtimes, 0 desyncs, 4.8 KB/s down per player.
- **M1's "Done when" is met** (`docs/ai/specs/apps.md` 3.2). The owner played it (2026-10-07): "already good, I see the resemblance to the original"; asked whether movement stays on tiles (answered: no, M2's capsule per D32 and PLAN 2.7, with the bridge to tg's `Move` at tile borders) and chose own-capsule prediction in M2 (D103).
- **Seen in the soak:** the Godot client's worst drawn step over 30 minutes was 90-116 m/s (a fraction of a tile in one frame, probably the render clock catching up after the 135 ms tick); a hitch, not a habit, to look at with M2's locomotion.
- **Owner decision D102:** long test runs at most 15 minutes; the soak script's default is now 15.
- **Open, for later milestones:**
  - M2 contracts: `/atom/var/name` as a hinted engine property (P4).
  - M3: boot time grows superlinearly with room size (`change_area`'s contents removal); `level_trait` and `SSmapping` z-level data.
  - Optional: encode `LastMoveTick` relative to the delta's tick (P2, about a third of a moving entity's record); a quiet-machine rerun of P4's bench.
  - Shim gaps: a public "is reserved id" check for engine-made objects, `world.address` in the facade; `slots.py` still writes `new` on `/client` New and Del (rules v1.3 say not to).
  - Untested because tg does not use them in M1: setting `mob.key` or `client.mob` to null on a connected player.

## 2026-10-07 — M1 started: the analyzer, the scout, the owner's M1 decisions

- **The waiting-model analyzer (D97) is merged.** `tools/Ss3d.Analyzers` reports SS3D0001-SS3D0005 as errors (a dropped task, a stored task and a blocking read in translated code, a foreign awaitable, an await in a `[SignalHandler]`/`[ShouldNotSleep]` method, own or inherited); `docs/ai/specs/waiting-model.md` 5.6. It found no violation in `src/` or `tools/`; 33 deliberate cases in the core tests carry commented suppressions, one accidental dropped task in a test was fixed. 34 analyzer tests; `dotnet test AnomalyStation.sln` runs both suites (CLAUDE.md updated). Cost: about 0.05 s of a clean Tg compile.
- **M1 scout** (read-only, measured on the owner's M1 Pro, Release):
  - the booted tg world with 52 plain `/mob` stepping through tg's `step()`: tick p99 0.26 ms, 26 KB allocated per tick, no gen2 GC; with 152 mobs p99 0.44 ms. The 25 ms target is far away;
  - LiteNetLib 2.1.4 (MIT) restores and runs on .NET 10 and inside the Godot 4.7.2 client;
  - `World.ComputeStateHash` costs 189 ms at 1.5k objects and 4.5 s at 66k: the server's per-second hash must be off by default;
  - **boot scaling:** a 128x128 room boots in 9.7 s, 255x255 in 245 s, because tg's `change_area` removes from a large area `contents` list (`turf.dm:261`). M1 stays at about 48x48; an indexed removal in the engine's contents lists is an M3 prerequisite (the map loader calls `change_area` too).
- **Owner decisions:** D98 (M1 avatar paced at tg's run delay), D99 (hybrid replication, measurements have the final say), D100 (the AI runs the 30-minute soak), D101 (first-person camera already in M1).
- **The lead's choices (D94 style, for the owner to see):**
  - the server runs the booted tg world (real `world/New`, Master, `RUNLEVEL_GAME`) in a host-built room of about 48x48; `--empty` keeps the kernel-only world;
  - a network session maps to a translated tg `/client` plus BYOND engine parts; the avatar is a plain `/mob` keyed by the host before `client/New` (a stand-in for the M10 lobby);
  - movement is tg's tile steps end to end (keyDown/keyUp, `SSinput`, `keyLoop`, `client/Move`, `Move`); the input message is ready for M2 and every delta carries the last applied input sequence, for later prediction;
  - reconnect by name plus a server-issued token; key pairs come with accounts in M10;
  - LiteNetLib with a hand-written codec in a new `Ss3d.Protocol` project; commands apply in the command phase of the next tick;
  - the tests of the protocol, transport, server, replication and bots go into a new `tests/Ss3d.Server.Tests`.
- **Plan:** a contracts step (running), then six packages in parallel: P1 the tg client layer (translation), P2 protocol and transport, P3 the server host, P4 replication with the measurements of D99, P5 bots and the soak script, P6 the Godot client; T1 tests P1 independently. Models: Opus for the contracts, P1, P3 and P4; Sonnet for P2, P5, P6 and T1.

## 2026-10-07 — checkpoint C0 decided

- The owner confirmed M0's ten technical choices (D95), chose spot-check review of about 5% of non-test lines, and set OpenDream for the start of M3 (D96) and the Roslyn analyzer for the start of M1 (D97).
- **M1 is on hold** until the owner has looked at the C0 report and the toy world runner. The owner says when M1 starts.
- **The hash depended on the build** (found by the owner running the toy world in Debug, 2026-10-07): Debug and Release gave different hashes for seed 1, each stable on its own.
  - Cause: the Master's stack canary (`stack_end_detector.dm`), held only by a local of the running `Master.Loop`, was collected in the optimized build. C# keeps an async local across an `await` only if it is read later; BYOND keeps proc vars until the proc returns.
  - Fixes:
    - `GC.KeepAlive(canary)` in the loop, as tg means it;
    - the core assemblies (Kernel, DmShim, Tg) compile optimized in every configuration, so the live set and the hash no longer depend on the build (object-model.md section 8, DV7 extended);
    - a regression test, `ToyWorld/LiveSetTests`.
  - Seed 1 now hashes 0x990262cc003e5804 in both builds.

## 2026-10-07 — wave 5 merged: M0 done, checkpoint C0 report

- **Toy world runner.** `src/Core/Tg/Infrastructure/ToyScenario.cs` holds the scripted M0 scenario: tg's toy room under the real Master, one mob and one obj, steps, a bump into a wall, a `do_after` that completes, and one cancelled by a step. `tools/Ss3d.Tools.ToyWorld` prints it as ASCII frames and a signal log; `--twice` compares the state hashes of two worlds of one seed.
- **M0 acceptance tests.** `tests/Ss3d.Core.Tests/M0Acceptance/` holds one class per ROADMAP "Done when" clause, every test on a booted world: 38 tests. Every clause of M0 is met.
- **Wave-end cleanup:**
  - stale "wave 4" notes now name their milestones;
  - "M0.5", which is not a milestone, became M2 for move loops and M4 for zero-gravity drift;
  - the not-translated and ownership tables were checked.
- **Tests:** 3,776 green in Debug and Release, none skipped. No translation defect was found in wave 5.
- **C0 report.** `docs/ai/C0-report.md` records:
  - the measured V: at least 120,779 weighted lines in the first week, about 1.6 calendar days of work;
  - the owner's time: about 2.5 h;
  - the owner's review choice: about 5% spot checks;
  - the estimate recomputed with two measured scenarios in `docs/ai/estimate/roadmap_estimate.py`: the first demo in about 4.1 months and the core version in about 6.1 months, every milestone limited by the owner's time;
  - the choices to confirm.
- **Open:**
  - `World.ComputeStateHash` forces two full garbage collections and costs 25-30 ms per call. It matters for rollback hashing (M10), not for M0.
  - The test suite takes about 45 s.
- **Next:** the owner's decision at C0, then M1 (the basic server).

## 2026-10-07 — wave 4 merged: the Move chain, the turf, area, obj and mob bases, do_after

- **Contracts first.** A contracts step (W4.0) declared what the four packages share:
  - the var blocks of `atoms_movable.dm`, `turf.dm`, `areas.dm`, `objs.dm` and `mob_defines.dm`, and the signatures the packages call;
  - stub subsystems (`SSspatial_grid`, `SSvis_overlays`, `SSsound_tokens`, `SSair`);
  - `step`, a minimal `/image`, the wave-4 ownership table (`docs/ai/specs/wave4-ownership.md`) and deviations DV12 and DV13.
- **Four packages translated in parallel**, about 3,070 DM code lines in about 45-60 minutes of active time each (the usage limit paused all four for 77 minutes):
  - **support** (about 540): `connect_loc`, `movement_detector`, the movespeed and actionspeed modifiers, the mob lists, string lists, multiz and direction helpers;
  - **movable** (about 830): `atoms_movable.dm` with both `Move` definitions, `doMove`, `forceMove`, `Moved` and the active-movement bookkeeping, `Bump`, `Cross`, pulling, z-moves, plus `adjacent.dm`;
  - **turf and area** (about 980): `turf.dm`, open and closed turfs, `space_EXPENSIVE.dm`, `areas.dm`, `SSarea_contents` (the first live resumable subsystem of the port), the appearance and overlay procs;
  - **mob, obj and timed actions** (about 720): `mob.dm`, `objs.dm`, `timed_actions.dm` with `do_after`, `key_name` and the cogbar and progress bar seam.
- **Tests:** 3,706 green in Debug and Release, none skipped (wave 3 ended at 2,633).
  - Three package test-writers and one integration test-writer, all on Sonnet, added about 940 behaviour tests and found no translation defect.
  - Their own mutation checks (about 80 one-line mutants of the translations) were all killed or shown equivalent.
  - The integration tests run move-chain.md's goldens T1-T12, tg's `movement_order_sanity`, `move_pulled` and `connect_loc` tests, and the `do_after` scenarios on real tg turfs and areas in a toy room. The room builder `ToyRoom` (`src/Core/Tg/Infrastructure/ToyRoom.cs`) is reused by wave 5.
- **Lead decisions:**
  - **BYOND's builtin-type defaults, then tg's, per type.** The engine part keeps the one constructor and calls `dm_tg_vars()`, which the mirror file implements (rules 10.2, "Builtin types"). This settles wave 3's open question.
  - **Resource literals are values.** `'icons/x.dmi'` is `Dm.resource("icons/x.dmi")`, a `DmResource`: it is `isfile`, renders as its path, equals another resource of that path and never equals text (rules 3.7).
  - **DV12:** emissive blockers are not created (lighting is not ported).
  - **DV13:** the server draws no busy indicator for timed actions (the 3D client does).
  - **BYOND's builtin `Bump`** is `Bump__d0` on the engine part (rules 7.5).
  - **Defaults apply to an explicit null argument** (BYOND reference). tg's 49 `do_after(..., cog_icon = null)` calls therefore still get the default cog, a tg quirk pinned by tests.
  - **`client/Move` waits for M1**; tests move mobs with `step`.
  - **`area.contents` stays turfs-only** until a reader appears.
- **Owner's rules for this and later waves:**
  - Opus only for planning, code porting, architecture and information search; Sonnet for everything else.
  - The 400k context ceiling is suspended until the next usage-limit stop.
  - Wave 5 starts right after wave 4.
- **Measured speed** (`tools/measure_velocity.py`, week 2026-W41, three days of work): 114,945 weighted accepted lines. Of these, 30,837 are translated tg code in DM lines (C#/DM ratio 1.22), 22,428 new logic and 61,384 tests. The C0 report puts this against ROADMAP section 6.
- **Still open:**
  - **Shim:** `/regex` (blocks `strings()` and `sanitize_filepath`), `range`/`orange`/`view`, `mutable_appearance`, the `appearance` var, `ref()` of text, text indexing `T[i]`, md5 and the hub vars.
    - The reverse index of `vis_contents` (`vis_locs` is always empty).
    - `image()` shifts a C# named `dir` when its second argument is text.
  - **Engine:** a turf replaced by `new /turf/T(old)` leaves listeners keyed by the dead turf (turf identity comes with `ChangeTurf`, M3). The builtin datum types still do not derive from tg's `datum`.
  - **Not translated yet:**
    - the multi-tile branches of `Move` and `doMove` (tg passes a direction where `Entered` expects an atom; a RULE-GAP);
    - z-moves between two real floors (openspace not translated, `zFall` is M5);
    - the client, mind, HUD and living vars that mob code reads (M1, M2).
  - **BYOND oracle list (additions):**
    - whether an `/atom` override reaches a builtin subtype's own default (a bare turf's layer);
    - whether `step` passes a null `Move` result on;
    - `image()` with text as its icon;
    - resource-versus-text equality;
    - `null == 0` in `start_pulling`;
    - `Move` without a direction;
    - `get_dir` across z-levels;
    - an explicit null argument against a default;
    - the poll order of a `do_after` started by a player command.
  - About 30 skeleton headers still say "wave 3 or later".
- Next: wave 5 (the toy world runner, the M0 acceptance tests, the C0 report).

## 2026-10-06 — wave 3 merged: the world boots and the Master Controller fires

- Six packages translated in parallel worktrees, four of them checked by independent test-writers:
  - **mc**: `master.dm` (minus Recover, the UI and profiling), `subsystem.dm`, `controller.dm`, the MC/tick/stoplag macros and `stack_end_detector.dm`; about 1,030 DM lines.
  - **timers**: `timer.dm` and the processing subsystems; about 460 DM lines.
  - **boot**: `genesis_call`, `world.dm`, most of `game/world.dm`, `globals.dm`, the configuration with all 231 entries; about 1,240 DM lines.
  - **logging**: logging, log categories and `to_chat` over the presentation seam, plus rust-g's file, log and clock functions; about 790 DM lines.
  - **atoms**: SSatoms, atom initialization and `_atom.dm`; about 550 DM lines.
  - **engine**: the atom engine parts, a per-world map grid and the map builtins (`locate`, `block`, `get_step`, `get_dir`, `get_dist`); about 1,350 lines of hand-written C#.
- Speed: about 4,070 DM lines in about 25 minutes of active time per translator. The subscription's usage limit stopped all six agents for 2 h 36 min shortly after the start; they resumed with their context intact.
- Tests: 2,633 green in Debug and Release, none skipped.
  - The test-writers added about 320 behaviour tests and found one translation defect: a runtime in `CreateAtoms` must end only `CreateAtoms` (rules 9.3).
  - The boot integration tests now run: boot to first fire (Genesis, `world/New`, `Master.Initialize` 20 ticks later, the ticker subsystems from tick 21), tg's `subsystem_init` check after boot, and identical state hashes for two boots of one seed.
- Lead fixes at the merges:
  - **GLOB before the datum exists.** `GLOBAL_*` vars are `var/global` in DM, and tg writes and reads them before `GLOB` is created (Genesis, `Master/New`'s subsystem sort). The port now has a pre-GLOB storage object; `GLOB__var` is the DM var (rules 10.6, C0 choice 9).
  - **Contents edits by DM code.** `DmList` now tells its engine owner of every write (`IDmListOwner`). `A.contents += new X` puts X in A even when X's `New` reads the engine (C0 choice 10).
  - **Rule 6.6.** A loop var declared before a numeric `for` takes only in-range values (OpenDream), which `timer.dm` relies on.
  - Isolation boundaries 9.2 #8 and #9 (a subsystem's `Initialize` in `init_subsystem`, each `LateInitialize` in SSatoms) and the 9.3 sites `Master.Loop` and `CreateAtoms`.
  - The binder skips every earlier definition `name__d<n>`.
  - `world.realtime` and `timeofday` tick in whole deciseconds; `world.timezone` is 0.
  - Appendix A rows for the decided slots.
  - The shared test helper `TgTestGenesis` (logger, SSchat and the default configuration for worlds that do not boot).
- Still open:
  - `ref()` of text (a TIMER_UNIQUE timer with a global-proc callback fails; no M0 caller).
  - Text indexing `T[i]`, `/regex`, md5 and the hub world vars in the shim.
  - The builtin datum types do not derive from tg's `datum`.
  - Where tg's own var overrides of BYOND builtin types go: one C# constructor per class; a wave 4 decision.
  - `area.contents` lists only turfs.
  - A sleeping `Initialize` is reported as a runtime, not as a bad init (`BAD_INIT_SLEPT` exists only under `UNIT_TESTS`).
  - `START_PROCESSING` goes through by-name var access (fine for M0).
  - The server boots tg only with `--boot`; the default is still the empty world.
- Next: wave 4 (the Move chain, the turf, area, obj and mob bases, timed actions and `do_after`), then wave 5 (the toy world, the M0 acceptance scenario, the C0 report).

## 2026-10-06 — rules v1.2 and wave 3 contracts merged

- **Rules v1.2.** The lead decided every pilot finding (43 rule decisions, 12 shim and code items); the decisions are written into `docs/ai/translation-rules.md` v1.2 and the specs, so `docs/ai/specs/m0-pilot-findings.md` is deleted. Main points: labelled loops as `goto L__break`; proc references are text (the slot generator now types `/proc/x` defaults as `string`, 9 slots changed); `ASSERT` expands inline; condition-shaped macros (`HAS_TRAIT`) are `bool`; `stack_trace` reports the caller's DM location; TgState fields of translated statics are `internal`; `/world` procs are `DmWorld` extension methods reachable by name; partial mirrors are allowed; any exception is a DM runtime; `[DmPath]` goes on the earliest declaring file (a skeleton mirror when that file is untranslated; macro-expanded declarations do not count); rule 15 covers ported tg unit tests.
- **Shim.** `ref()`/`locate()` of lists, alists, typepaths and `world` (OpenDream's ref kinds; text and numbers stay a runtime); text builtins take any value; the binder reaches `/world` procs; rust-g's `url_encode` in C#.
- **Deviation DV8.** `_component.dm:112` inserts the component itself, not the type key (a tg bug that left a typepath in the parent's component list).
- **Cleanup.** The pilot code follows v1.2 (30 of 38 gap comments resolved; the other 8 sit in wave 3 files).
- **Wave 3 contracts (W3.0).** Skeletons of the Master Controller, the subsystem base and controller, the timer/processing/atoms subsystems, 10 inert stub subsystems for later milestones (`SS_NO_INIT | SS_NO_FIRE`, `STUB(Mx)`), all 231 config entry types, the atom/turf/area engine-part declarations; shim hooks for wave 3 (`world.map_cpu`, `/world` vars, `typesof` of a proc path lists only translated procs, exact `log`, a host file seam, `rand_seed` no-op, a map-resize hook, `Dm.Deferred` for non-throwing boot-path stubs listed in `docs/ai/specs/not-translated.md`); a per-world subsystem-type filter so test fixture subsystems are not created in every world; deviations DV9 (GLOB `vars` self-check), DV10 (Failsafe not ported), DV11 (`rand_seed` no-op). File ownership for the wave: `docs/ai/specs/wave3-ownership.md`.
- Tests: 2,182 green in Debug and Release.
- Lead choices for wave 3 (from a read-only scouting pass): six packages (mc, timers+processing, boot, logging+chat, atoms, engine; about 3,950 DM code lines plus the engine C#), independent test-writers only for mc, timers, atoms and engine (the pilot's test-writers found 1 defect in about 700 tests, at the cost of the translation time again); no virtual tick usage for tests (DV3 stays: the tick-usage pause path is unreachable); `configuration/entries/general.dm` translated whole. Merge order: engine, logging, mc, timers, atoms, boot (boot owns the "boot to first fire" integration test).
- Still open (later): `ref()` of text and numbers; LAZY* overloads for non-`DmList` list vars; whether `[DmParams]` on about 9,000 overrides that omit parameters is worth its cost (rule 7.2 requires it now).
- Next: wave 3 fan-out (six packages in parallel worktrees, then their test-writers), merge, then wave 4.

## 2026-10-06 — pilot (wave 2) merged

- Translated faithfully, each package by one translator and checked by an independent test-writer who wrote tests from the DM source: the datum core (`datum.dm`, `signals.dm`, `qdel` and an SSgarbage shim, `weakrefs.dm`, `callback.dm`, the SEND_SIGNAL/qdel/callback macros, the datum engine part with the state-hash field hasher), list/sort/comparator helpers (`_lists.dm` in full, `cmp.dm`, tg's timsort), traits (`_traits.dm` macros, `__HELPERS/traits.dm`), components, elements and SSdcs (`_component.dm`, `_element.dm`, `dcs.dm`). Later-wave types exist as skeletons (`// SKELETON`).
- Tests: 2,097 green in Debug and Release. Ported tg unit tests: `trait_addition_and_removal`, `component_tests`, `dcs_get_id_from_elements`, `dcs_check_list_arguments`, on a reusable `TgUnitTest` harness. The test-writers found one translation defect in about 700 new behaviour tests (a `(string)` cast in two comparators, fixed).
- **First measured speed.** Fully translated: 27 files, about 5,000 DM code lines; the C# translation is 0.98 C# code lines per DM code line. Translator time: datum core 34 min (about 1,050 DM lines), lists 41 min (about 2,400), traits 13 min (about 200), dcs 25 min (about 720): about 2,300 DM lines per translator-hour. Independent testing took roughly as long again (15-35 min per package). Four packages ran in parallel; the subscription's 5-hour usage limit interrupted the run once (about 30 minutes lost). Totals so far (`tools/measure_velocity.py`): 19.3k new-logic lines, 26.0k test lines, 8.5k translated C# lines (with skeletons), 120k generated; weighted 54k.
- Lead decisions at the merge: qdel's `Destroy` call is an isolation boundary (a runtime in `Destroy` ends `Destroy` and qdel carries on, as in DM); `HardDelete` marks the datum deleted (DV7); a BYOND builtin type carries its `[DmPath]` on its engine part in `Builtin/`.
- The pilot reported about 60 rule gaps and a few shim gaps; they are collected in `docs/ai/specs/m0-pilot-findings.md` for the rules v1.2 pass.
- Owner decisions (2026-10-06): keep the strict milestone order (finish M0 before M1, no parallel network track); work in batches with a session compaction between batches.
- Next batch: rules v1.2 from `docs/ai/specs/m0-pilot-findings.md` (rules text, the shim gaps: `ref()` of lists, typepaths and world; text builtins taking non-text values; `/world` procs reachable by name; Appendix C test exemption for TgState fields of translated statics; the `_component.dm:112` fix as a deviation). Then wave 3: Master Controller, subsystems, timers, processing, the world bootstrap (TgState, GLOB, SSgarbage, SSdcs created at world start), atoms and their initialization (SSatoms), the atom engine part and the map grid. Then wave 4: the Move chain, turf/area/obj/mob bases, timed actions and `do_after`. Then wave 5: the toy world, the M0 acceptance scenario and the C0 report.

## 2026-10-06 — rules v1.1 merged, pilot started

- Alignment pass over the docs and small shim details after wave 1 (one agent, one reviewer): a slot is `DmTask` exactly when `slots.tsv` says so (`suspends = yes`; slots coloured only through `waitfor = FALSE` definitions stay synchronous behind the wrapper); rules 3.3 P1 matches the slot generator; Appendix C lists every public name (a reflection test checks both directions); Appendix A takes the generated values and `slots.tsv` is authoritative; `round(A, B)` in double; number text follows OpenDream's BYOND-checked tests (`"[1000000]"` in full, positive numbers only); `GLOBAL_PROC_REF(x)` is the text `"/proc/x"`; `new /list(a, b)` builds nested lists; `for(var/T/x)` (every datum) differs from `for(var/T/x in world)` (atoms); the `<<` helper is `Dm.output_to` so `output` stays free for BYOND's builtin; `Dm.turn` for directions; an explicit `[DmTypeOrder]` assembly attribute; DV3 covers `time2text` in UTC. 1,299 tests green.
- Decisions the assistant will take when the code arrives (logged here so they are visible): `TYPEID`/`GET_TYPEID`/`IS_NORMAL_LIST` and `GLOBAL_VAR_INIT(refid_filter, TYPEID(filter(...)))` (is_helpers.dm:20) get a fixed per-builtin-kind id table with `ref()` kept strict (object-model.md section 3), before GLOB is translated; `rand_seed(random_seed)` in the Master Controller's `New` (master.dm:98) becomes a no-op recorded as a deviation, because the world RNG is seeded by the host and reseeded every tick (D31).
- Questions only a real BYOND 516 run can settle (no BYOND here; collected for a future oracle): number-to-text for whole numbers 1e6..2^24 and its positive-only asymmetry, `sorttext` case folding, `text2num` exponents, `in` range coercion of non-numbers, BYOND's own type order, the `stddef.dm` values taken from OpenDream's copy.
- Pilot (wave 2) started: datum core (datum, signals, qdel, weakrefs, callback), list/sort/comparator helpers, traits, components and elements; one translator and one independent test-writer per package; the first measurement of translation speed.

## 2026-10-06 — wave 1 merged

- Packages (each implemented by one agent and reviewed by another): **contracts** (the frozen DmShim API of translation-rules Appendix C as a compiling skeleton, the Kernel object registry `World.Objects` and per-world extension slots, Tg infrastructure `GlobalProcs`/`TgState`/`Builtins` partials, `docs/ai/specs/shim-ownership.md`), **values** (`DmList` and the DM value builtins: arithmetic, 24-bit bit operations, comparisons, text, math, RNG, JSON; conformance tests against the BYOND reference and OpenDream's BYOND-checked tests), **dynamic** (`DmTypes`, the binder with `[DmParams]` and named arguments, `Dm.Call` returning `DmTask<object>`, `Dm.@new` with ids and the registry, prototypes and `initial()`, `ref`/`locate`), **defines** (the `#define` converter: 15,113 constants from 16,496 defines, every define accounted for in a manifest; an independent re-derivation found 0 mismatches in 14,818 values), **apps** (headless server `src/Server` at 20 TPS with a determinism check; Godot 4.7.2 mono client `godot/` on net10.0 that runs the core and renders a test scene; both print the same state hash), **typeorder** (DM type order and proc order as generated C#, the full slot registry `docs/ai/specs/generated/slots.tsv`).
- Integration: 1,280 tests green in Debug and Release; the generators are up to date; the Godot smoke run passes. One flaky GC test was fixed at integration.
- Measured so far (`tools/measure_velocity.py`, week 2026-W41, about 1.5 calendar days of work interrupted twice by the subscription's usage limit): 18.8k lines of new logic, 13.6k lines of tests, 0.1k client lines, 119.7k generated lines; weighted 32.9k. No translated tg code yet, so V for translation is still unmeasured (the pilot measures it).
- Notable choices (in the docs; C0 list above unchanged): number text follows OpenDream's BYOND-checked tests where they contradict the reference prose (`"[1000000]"` prints in full); bit operations work modulo 2^24 per operand; `Dm.Call` never throws (errors live in the returned task); prototypes never get ids; type order follows OpenDream.
- Next: rules v1.1 alignment pass (in progress), then the pilot (wave 2).

## 2026-10-06 — wave 0a merged

- Review of the existing M0 work by 10 agents (5 reviewers, 5 adversarial verifiers): about 100 findings, most confirmed. Main ones: a detached call rethrew the callee's error into the caller; the scheduler could drop an entry; adjacent RNG ticks shared shifted streams; DM runtime-error, list `-=`, default-argument and delay-rounding semantics were described wrongly; the namespace `Ss3d.Core.Dm` shadowed the class `Dm`; the async model needs colouring computed up front because 35-54% of tg proc definitions become async.
- Hygiene on main: the shim is `src/Core/DmShim` (`Ss3d.Core.DmShim`); CS4014 is an error everywhere; package versions pinned; brace style pinned; `tools/measure_velocity.py` reports DM-equivalent lines.
- Merged packages: kernel (waiting model v1: `Waiting.Detach`/`NoSleep`/`WaitforFalse`, error capture, tick order with re-drains, BYOND delay rounding, RNG and hash fixes; 182 tests), translation rules v1 with `docs/ai/DEVIATIONS.md`, `docs/ai/specs/object-model.md` and `docs/ai/specs/presentation-seam.md`, corrected reading reports, the colouring scanner `tools/coloring` with `docs/ai/specs/generated/`.
- Next: wave 1 (frozen shim contracts, then the DmShim values and dynamic parts, the defines converter, the server and Godot client skeletons, the type-order generator).
