# Admin guide

This guide is for server owners and admins. It covers how someone becomes an admin, where the admin commands are, how
to do the common jobs, and the debug tools. The last section lists every admin verb the game has.

The admin tools are tg's own: the same verbs, panels and links as on a tg server, ported to this game. Most of them work
as they do in tg. Where one does not work yet, this guide says so.

For setting up the server itself (the machine, `config/server.txt`, logs, backups) see [hosting.md](hosting.md). For
the console and dev commands every developer uses, see [running.md](running.md#commands).

## Becoming an admin

### The two files

Admins are listed in two files in the server's `config/` folder, as in tg:

- `config/admins.txt` gives a player a rank: one line per admin, `Name = Rank`.
- `config/admin_ranks.txt` says what each rank may do: a `Name =` line, then `Include =`, `Exclude =` and `Edit =` lines
  with the rights. The comment at the top of the file explains every keyword.

The server reads both files when it starts. After editing them, run the **Reload Admins** verb: it reads both files
from disk again, so no restart is needed. If a file is missing or cannot be read, the server keeps the text it read
last, so a bad edit does not lock the admins out.

A name in `admins.txt` must first be claimed. The first connection with a name claims it in the server's database
(`DATABASE` in `config/server.txt`), so join once under each admin name before you list it. Until a name is claimed,
anyone could connect with it. [hosting.md](hosting.md) has the step-by-step setup.

The server's own console is always an admin and needs no entry.

### Rights

| Right | What it unlocks |
|---|---|
| `ADMIN` | General admin tools: player panels, jumping, narrating, tickets, notes |
| `BAN` | Bans, sticky bans, the VPN whitelist |
| `FUN` | Events and the fun tabs of the Secrets panel |
| `SERVER` | Restarting the server, starting and ending the round |
| `DEBUG` | Debug tools: ProcCall, SDQL2, the Lua editor, controllers |
| `VAREDIT` | Editing variables in View Variables (viewing needs no right) |
| `SPAWN` | Spawning things, mob transformations |
| `BUILD` | Build mode |
| `SOUND` | Playing sounds |
| `POLL` | Server polls |
| `POSSESS` | Possessing objects |
| `STEALTH` | Stealth mode (not available yet) |
| `PERMISSIONS` | Changing other admins' ranks (not available yet) |
| `AUTOADMIN` | The rank gets its powers on connect. Without it, the admin types `readmin` first |
| `EVERYTHING` | All of the above |

A verb that names two rights (for example `ADMIN or DEBUG`) is open to an admin with either one.

The shipped `admin_ranks.txt` has tg's ranks: Admin Observer (no rights), Moderator, Admin Candidate, Trial Admin,
Badmin, Game Admin, Game Master, Lazy Master, Host and Coder. `Host` and `Game Master` have everything. `Lazy Master`,
`Coder` and `Admin Observer` have no `AUTOADMIN`.

### Playing on your own machine

When the server runs the lobby (`LOBBY` on, the default), or when the map editor starts a game with Play, a player who
connects from the same machine (127.0.0.1) gets the `!localhost!` rank with every right. This is tg's localhost rank.
Players from other machines need an entry in `admins.txt`.

### Deadmin and readmin

- **DeAdmin** (`admin-verb deadmin`) turns your powers off: "You are now a normal player."
- `readmin`, typed in the dev console, turns them back on. Ranks without `AUTOADMIN` use it to get their powers in the
  first place.

### What not to turn on

`CLIENT_CONSOLE` (or `--client-console`) and `DEV_COMMANDS` (or `--dev-commands`) give every player the console or dev
commands, and with either one on the admin rights checks are skipped. Leave both off on a public server. Admins can
already type the console commands they have the rights for (see below).

## Where the commands are

There is no BYOND verb bar. Admin commands are reached in four ways: the Admin Verb Panel, the `admin-verb` command, the
console commands, and links in chat and in admin windows.

### The Admin Verb Panel

The main way in. Open it with `admin-verb` (no arguments) in the dev console, or with the **Admin Verb Panel** button on
the Commands tab of the dev menu.

- The left column lists the categories (Admin, Admin.Events, Admin.Fun, Admin.Game, Debug, Server and so on). Verbs you
  have no right for are not shown.
- The search box matches verb names and descriptions.
- Pick a verb to see its description and its arguments. Fill them in and press **Invoke**.
- For an argument that is a thing in the world, a **Target** table lists the candidates, with a Filter box. Mobs show
  their name, job and key.
- Verbs that tg reaches only from a right-click menu are listed under **Unsorted**.
- Arguments the panel does not ask for are asked in pop-up windows after Invoke.

Not available yet in the panel: favourite verbs, custom categories, and picking a sound file as an argument (use the
console form, or the verb's own prompt).

### The dev console: `admin-verb`

Open the dev console with the backtick key and type:

```
admin-verb ID [ARGS]
```

`ID` is the verb's console id, listed in the [reference table](#every-admin-verb). Examples:

```
admin-verb cmd_admin_say Anyone around for a ticket?
admin-verb jump_to_mob Alice
admin-verb jump_to_coord 120 85 2
admin-verb debug_variables #4512
admin-verb spawn_atom crowbar:3
```

- A thing in the world is given as a player's key, a world id (`#4512`) or `me`. Where a verb wants a turf or an area,
  the thing's own turf or area is used.
- Numbers are numbers. Type paths are checked against the kind of thing the verb wants.
- The last text argument takes the rest of the line, spaces and all.
- Arguments you leave out are asked for in windows. Sound and icon arguments are always picked in a window.
- `admin-verbs` is the same command.

`admin-verb` runs only from a player's dev console. On the server console it just says it is an in-game command.

To find world ids: `list` (a console command) shows every player's key, world id and position. The **Player** tab of the
dev menu (backslash) shows online players with their `#id`, and nearby mobs with the `#id` in a tooltip.

### Console commands

Admins can type the server console commands in their dev console, without `--client-console`, if they have the rights
for them:

| Command | Right |
|---|---|
| `spawn` | `SPAWN` |
| `teleport` | `ADMIN` |
| `list`, `kick` | `ADMIN` |
| `quit` | `SERVER` |
| `status`, `hash` | `DEBUG` |
| `ban`, `ban-ip`, `unban`, `bans` | `BAN` |
| `note`, `watch`, `notes`, `note-delete`, `tickets` | `ADMIN` |
| `pm` | any admin |
| `check-antagonists`, `traitor-panel`, `combo-hud`, `check-teams`, `skill-panel`, `dynamic-panel`, `circuits` | `ADMIN` |
| `dynamic-tester`, `adventures`, `fishing-calculator` | `DEBUG` |
| `secrets` | any admin |
| `station-traits` | `FUN` |
| `load-circuit` | `VAREDIT` |
| `admin-verb` | the verb's own right |

The dev commands (`give`, `god`, `heal`, and the rest in [running.md](running.md#dev-commands)) are open to admins with
`DEBUG`. The dev command `shuttle` needs `ADMIN`, and `reboot` and `changemap` need `SERVER`.

Type `help` in the dev console for the full list with syntax.

### Links in chat

Admin messages carry tg's links. Click one to act on the player or thing it names:

| Link | What it does |
|---|---|
| `?` | More info on the player |
| `PP` | The player panel |
| `VV` | View Variables |
| `SM` | Subtle message |
| `FLW` | Follow (as a ghost) |
| `TP` | The traitor panel |
| `LOGS` | The player's logs |
| `SMITE` | Smite |
| `RPLY` | Reply to a CentCom or Syndicate message |
| `SC` | Spawn a cookie for a praying player |
| `PLAY`, `SHOW`, `PRINT` | Play an internet sound request; show or print a fax |
| `TAG` | Tag the datum |
| `VIEW CODE` | Open a Lua state in the Lua editor |

The server accepts a link only if it showed it to you. It keeps your newest 128 chat links, so a link far up the chat
stops working. The `JMP` link (jump to coordinates) works and needs `ADMIN`.

A link, View Variables action or SDQL wrapper whose code is not in the game yet tells you "<name> is not available yet."
instead of doing nothing.

Some tools open a **Browser** window: an HTML page as tg draws it (the Game Panel, notes, polls, tickets, SDQL results).
Its links work the same way.

### The chat tabs

The chat has admin-only tabs: **Admin Chat** (ASay), **Mod Chat**, **Prayers**, **Admin Log**, **Attack Log** and
**Debug Log**. **Admin PMs** shows tickets and private messages.

## Common jobs

### Answer a ticket

Players open a ticket from the Esc menu (**Create Admin Ticket**). Under the SS14 and Classic TG control presets, F1
also opens it. The default preset uses F1 for the camera.

1. The ticket arrives in chat with the player's links (`? PP VV SM FLW TP LOGS SMITE`) and the ticket actions.
2. Click the player's name to reply. The player answers through the link in your message.
3. Close it with one of the ticket actions: `REJT` (reject), `IC` (an in-character issue), `CLOSE` or `RSLVE`
   (resolved). The ticket window also has Re-Title, Refresh, Reopen and NOTES.

`tickets` (or `tickets active|closed|resolved`) in the dev console lists the tickets in a Browser window. To message a
player without a ticket, use `pm KEY MESSAGE`. **Player Ticket History** shows a player's past tickets.

When no admin is online, a ticket can be relayed to Discord: set `ADMINHELP_WEBHOOK_URL` in `config/server.txt`
([hosting.md](hosting.md)).

### Talk to other admins

- **ASay** (`admin-verb cmd_admin_say MESSAGE`): a message to the admins. It shows on the Admin Chat tab.
- **DSay** (`admin-verb dsay MESSAGE`): speak in dead chat.

There is no key bound to ASay. Use the console line or the panel.

### Look at a player

- **Player Panel** (`admin-verb cmd_player_panel`) lists everyone with a key. Each row has `PP` (player panel), `N`
  (notes), `VV`, `SP` (skills), `TP` (traitor panel), `BP` for a cyborg, `PM`, `SM`, `FLW` and `LOGS`. The top has
  Check antagonists and buttons to kick everyone, or only the AFK, from the lobby.
- **Show Player Panel** (`admin-verb show_player_panel KEY`) opens one player's panel: rank, playtime, first seen, related
  accounts by IP and computer id, old names, and buttons for kicking, notes, mutes, jumping, getting, sending,
  narrating, sounds and transformations.

**Make Human** works: pick an outfit and the player gets a new human body wearing it.

Not available yet on the player panel: the **Ban** button (it says the ban panel is not available yet and bans no one:
use the console `ban`), the rank editor, the CentCom ban search and **Apply Client Quirks**.

### Move around and move people

| Verb | Console |
|---|---|
| AGhost: leave your body as a ghost, or go back to it | `admin-verb admin_ghost` |
| Jump To Mob / Turf / Area / Key / Ghost | `admin-verb jump_to_mob KEY` and so on |
| Jump To Coordinate | `admin-verb jump_to_coord X Y Z` |
| Get Mob: bring a mob to you | `admin-verb get_mob KEY` |
| Send Mob: send a mob to an area | `admin-verb send_mob KEY` |

`teleport KEY X Y` on the console moves a player too.

### Narrate and announce

- **Subtle Message**: a voice in one player's head. **Direct Narrate**: plain text to one mob. **Local Narrate**: text
  to everyone who can see a thing. **Global Narrate**: text to everyone.
- **Headset Message**: a CentCom or Syndicate message on a mob's headset.
- **Announce**: a message to the whole server. **Create Command Report**: a station announcement from Central Command.
- **Requests Manager** (`admin-verb requests`): prayers, CentCom and Syndicate messages, nuke code requests, faxes and
  internet sound requests, with a type filter. It keeps the newest requests only. Each row has the player's links,
  `RPLY` (reply), `SETCODE` for nuke code requests, `SHOW` and `PRINT` for faxes, and `PLAY` for sound requests. The
  Auto-print Faxes toggle prints every fax that arrives.

### Heal, smite, dress

- **Rejuvenate** (`admin-verb cmd_admin_rejuvenate KEY`): heal fully and revive.
- **Smite** (`admin-verb admin_smite KEY`): pick one of tg's smites. All of tg's smites are there except Hitsplat,
  Immerse and Puzzgrid.
- **Select Equipment** (`admin-verb select_equipment KEY`): dress a mob in an outfit. **Outfit Manager** makes and
  edits custom outfits.
- **Show Traitor Panel** and **Show Skill Panel**: a player's antagonist roles and skills.

### Spawn things

- **Spawn** (`admin-verb spawn_atom TEXT`): `TEXT` is part of a type path, with an optional `:count` (up to 100). If
  it matches exactly one type, that thing spawns at your feet. Otherwise the spawn menu opens with the text as its
  search.
- **Spawn Panel** (`admin-verb spawn_panel`): the spawn menu with a search.
- **PodSpawn** and **Spawn Cargo**: the same, delivered by drop pod or as a cargo crate.
- **Spawn Reagent Container**: a beaker or grenade with the reagents you pick.
- **Config/Launch Supplypod**: tg's supply pod launcher. **Spawn Object-Mob** spawns an object as if it were a mob.
- The console command `spawn TYPE [X Y [Z]]` and the dev command `give WHO TYPE` work too.

### Run the round

- **Game Panel** (`admin-verb game_panel`): a Browser page with links to the Dynamic Panel and the Spawn Panel, and
  Duplicate Marked Datum when you have marked a thing.
- **Dynamic Panel**: the round's threat and its antagonists. **Check Antagonists**: every antagonist and team.
- **Secrets** (`admin-verb secrets`): tg's one-click buttons, on four tabs. **Debugging** needs `DEBUG`. **Fun** and
  **Only Fun For You** need `FUN`. The list buttons (List Bombers, List Signalers, Show Manifest, Show DNA, Show
  Fingerprints) open their lists. These buttons say they are not available yet: the Capture the Flag buttons, Reset Thunderdome, Anonymous Names, Triple AI,
  There Can Be Only One, Summon Guns, Summon Magic, Summon Events, Tower of Babel, Custom Portal Storm, Everyone is the
  antag, Chinese Cartoons, Make N.E.R.D. and Fully Immerse.
- Shuttle: **Call Shuttle**, **Cancel Shuttle**, **Disable Shuttle**, **Enable Shuttle**, **Hostile Environment**, and
  the **Shuttle Manipulator** window.
- Server: **Start Now**, **End Round**, **Reboot World**, **Cancel Reboot**, **Toggle Respawn**. They need `SERVER`.

### Play sounds

- **Play Global Sound**, **Play Local Sound** and **Play Direct Mob Sound** play one of the game's own sound files,
  picked by path. Uploading a sound is not available.
- **Stop All Playing Sounds** stops them, for any admin.
- **Play Internet Sound** plays a track from a link. It needs `YT_DLP` set up ([hosting.md](hosting.md)). Players can
  ask for a track with **Request Internet Sound**, on the OOC tab of the Commands window (YouTube, SoundCloud or
  Bandcamp links only, and also only with `YT_DLP`). The request shows in the Requests Manager with a `PLAY` link.
- **Jukebox Upload Music** and **Jukebox Browse Music** (`SERVER`) manage the jukebox tracks in
  `config/jukebox_music/sounds/`. Files must be Ogg Vorbis, named `Title+beat.ogg`.

### Bans

Bans are console commands. The Banning and Unbanning panels are not available yet.

| Command | What it does |
|---|---|
| `ban KEY DURATION REASON` | Bans a key and its last IP. `DURATION` is `perm`, or minutes (`30`), or `30m`, `2h`, `7d`, `1w` |
| `ban-ip IP DURATION REASON` | Bans an IP address |
| `unban ID` | Lifts a ban by its number |
| `bans [KEY\|IP]` | Lists bans |

A ban adds a note to the player, disconnects them and anyone else on the same IP, and shows them the appeal address from
tg's `banappeals` setting. Admins are not stopped by ordinary bans.

- **Sticky Ban Panel**: tg's sticky bans, which follow a player to new keys. They need the database. A sticky ban that
  catches too many keys is suspended for the round.
- **Known Alts Panel**: record that two keys belong to one person.
- **Whitelist Player VPN** and **Revoke Player VPN Whitelist** keep a VPN whitelist, but the VPN check itself is off until the host sets
  `IPINTEL_EMAIL`.

### Notes and the watchlist

| Command | What it does |
|---|---|
| `note KEY [secret] TEXT` | Adds a note to a player. `secret` hides it from the player |
| `watch KEY TEXT` | Adds a player to the watchlist |
| `notes KEY` | Lists a player's notes |
| `note-delete ID` | Deletes a note |

The `N` link on the Player Panel, or Notes on a player panel, opens tg's notes page. It can add notes, messages,
watchlist entries and memos, edit them, set expiry, severity and secrecy, and search. A player's first connection shows
the admins the notes made before they came.

### Polls

**Server Poll Management** (`POLL`) creates and edits polls on Browser pages: option, text, rating, multiple choice and
ranked choice (IRV) polls. Players vote with the poll button in the lobby. A poll is offered only once it is saved.

### Things that are always off

- **Player Playtime** and the playtime links say tracking is disabled until the host sets `USE_EXP_TRACKING` in
  `config/server.txt` (see below).
- The VPN check is off until the host sets `IPINTEL_EMAIL` (see below).

### Playtime tracking and the VPN check

Both are off by default, as in tg. A host turns them on in `config/server.txt`: `USE_EXP_TRACKING` starts keeping each
key's living and job minutes (they show in the player panel, **Player Playtime** and the playtime-gated jobs), and
`IPINTEL_EMAIL` with a real contact address starts the VPN check, with the `IPINTEL_*` keys tuning it. Both need the
database. [hosting.md](hosting.md) lists the keys.

### The panic bunker

**Toggle Panic Bunker** and **Toggle PB Interviews** work on the host's database and change the bunker's switches (a host can
also start the server with them, [hosting.md](hosting.md)). With the interviews on, a new player with fewer living minutes than the
bunker asks for gets tg's interview questionnaire instead of the lobby (an admin too: as in tg, the check comes before his
admin rights attach). When he submits it the admins hear a sound and get a link
to it; the stat panel's **Tickets** tab lists the queued interviews and opens the **Interview Manager**. In the interview an admin
reads the answers and can Admin PM the player, **Approve** (he is reconnected into the lobby five seconds later and is not
interviewed again this round) or **Deny** (he may submit a new questionnaire after a short cooldown). With the interviews off the
bunker refuses no one at login yet.

## Debug tools

Most of these need `DEBUG`. They act on the live round: try them on a test server first.

### View Variables

**View Variables** (`admin-verb debug_variables THING`) opens the ViewVariables window on any thing: `me`, a key, a
world id, or (in the panel) a target near you. Every `VV` link opens it too. Anyone with admin rights can look.
**Any click inside the window needs `VAREDIT`**, as in tg: links, Refresh, the Actions menu and edits.

The window shows:

- The thing's type, its reference (like `[0x1a]`), its icon and state, and flags: Marked Object, Tagged Datum, Var
  Edited, Deleted.
- A **Refresh** button, an **Actions** menu and a **Search** box for variable names.
- One row per variable. A thing's rows have **E** (edit), **C** (change the value's kind) and **M** (mass edit: every
  thing of that type, with a choice to include subtypes). A list's rows have E and C.
- Values that are other things are links: click to open them. A weak reference has (Resolve).
- An atom's header has rotate links, damage links and tweaks for atmos.

The **Actions** menu has tg's entries for the thing's kind:

| Kind | Entries |
|---|---|
| Any datum | Call Proc, Mark Object, Tag Datum, Delete, Show VV To Player, Add or Remove Component/Element, Mass Remove Component/Element |
| Atom | Modify Transform, SpinAnimation, Stop All Animations, Add Reagent, Edit Filters, Add AI controller, Modify greyscale colors, Light Controller |
| Movable | Observe Follow, Get Movable, Get Factions, Add/Remove Faction, Start/Stop Deadchat Plays, Add Fantasy Affix, Modify TTS Voice |
| Object | Object Say |
| Carbon | Modify bodypart, Modify organs, Give Martial Arts, Give Brain Trauma, Cure Brain Traumas |
| Human | Add/Remove Mutation, Add/Remove Quirks, Set Species, Toggle Purrbation, Turn into MMI |
| Living | Impede Speech, Add/Remove Mood Event, Give Hallucination, Give Delusion Hallucination, Give Guardian Spirit, Force Change Name |
| Mob | Give AI Controller, Give Random AI Speech, Give/Remove Spell, Give/Remove Mob Ability, Give Disease, Regenerate Icons, Show player panel, Toggle Buildmode, Give Access |
| Weak reference | Go to reference |

Explosion, EM Pulse, Gib, Drop Everything, Assume Direct Control and Give Direct Control work from the Actions menu, and
Delete all of type is tg's mass delete with its three confirmations. These menu entries are not available yet and say
so: Show Hiddenprint log, Modify Armor, Edit Color as Matrix, Test Matrices, Download Sprite, Modify Traits, Debug
Appearance, Toggle Godmode, Offer Control to Ghosts, View/Edit Planes, Navigate To Marked Object, Copy Outfit, Apply DNA
Infusion and Edit Particles.

When you edit a variable, the value kinds are tg's (text, number, type, reference, marked object, list, null and so on).
Picking a file or an icon as the value is not available.

### Marking and tagging

- **Mark Object** (`admin-verb mark_datum THING`, or the Actions menu): remembers one thing. ProcCall, SDQL2 and
  variable edits can then use "marked object" as a value. **Duplicate Marked Datum** on the Game Panel copies it.
- **Tag Datum** (`admin-verb tag_datum THING`): adds a thing to your tag list. **View Tags** shows the list.

### ProcCall

Call one of tg's procs by hand.

**Advanced ProcCall** (`admin-verb advanced_proc_call`):

1. "Proc owned by something?": No for a global proc, Yes to pick the thing that owns it.
2. The proc's path, for example `/proc/fake_blood`.
3. The number of arguments (up to 50). For each one: a name (leave it blank for a positional argument), then its value,
   picked like a variable edit.
4. The return value is printed in chat. A list shows up to 250 entries.

**Atom ProcCall** (`admin-verb call_proc_datum #ID`) does the same on one thing: give the proc's name, like
`fake_blood`. In the panel its target list shows mobs, objects, turfs and areas; the console with the world id and Call
Proc in View Variables work too.

Only procs translated from tg can be called. Every call is logged and announced to the admins.

### SDQL2

**SDQL2 Query** (`admin-verb sdql2_query QUERY`) runs tg's query language over everything in the world. The query can
be up to 16384 characters, and several queries can be joined with `;`.

```
SELECT /mob WHERE z == 4
SELECT /obj/machinery/power/smes MAP [charge / capacity * 100, src]
CALL gib() ON /mob/living/basic/spider WHERE global.get_area(src) == marked
DELETE /obj/item/cigbutt
```

As tg advises, run a query as a `SELECT` first to see what it will touch. Defines such as `DEAD` cannot be used: write
the number.

The language is tg's:

- `SELECT`, `UPDATE ... SET var = value`, `CALL proc() ON` and `DELETE`, with `IN` or `FROM` to narrow where to look,
  `*` for everything, and `WHERE` and `MAP` chains.
- `src`, `usr`, `marked` and `global` as values, `{0x...}` references, lists like `[a, b]`, and `@[...]` selector arrays.
- `USING` options: `PROCCALL=BLOCKING`, `SELECT=FORCE_NULLS`, `PRIORITY=HIGH`, `AUTOGC=KEEP_ALIVE`, `SEQUENTIAL=TRUE`.
- `world` variables are not allowed (use `global`), and calling `Del()` is not allowed.

A running query shows in chat with `HALT`, `RUN`, `DELETE` and `VIEW ALL` links. When it ends, chat says how many things
it touched and how long it took. A `SELECT` opens a Browser window with one line per thing, a `VV` link and its
coordinates. A query stops if you disconnect or lose `DEBUG`.

### The Lua editor

**Open Lua Editor** (`admin-verb lua_editor`) opens tg's LuaEditor window. Lua scripts run inside the round and can
read and change the world.

- **New State** makes a script state (up to 32, each with up to 64 MB of memory). **States** switches between them.
- Write the script, then **Run**, or **Upload and Run** to load a file.
- **Log** shows each state's output, with Delete All Logs. **Tasks** lists sleeping and yielding tasks, with Kill.
- **Show Global Table** lists the state's globals (it can lag on a big state). Click a value to open it in View
  Variables.
- **Call Function/Task** calls a Lua function with arguments.
- **Supress Runtime Logging** stops the state's errors from going to the log.

Scripts use tg's Lua API: `dm.world`, `dm.global_vars`, `dm.global_procs`, `dm.new`, `dm.usr`, the `list` functions,
and tg's SS13 library (`require("SS13")`: `SS13.new`, `SS13.await`, `SS13.wait`, `SS13.register_signal`,
`SS13.set_timeout`, `SS13.start_loop` and the rest). Scripts can read and write only what View Variables allows, and
call only procs translated from tg. Pointers are not supported.

The Lua library ships for Windows x64 and Linux x64. On other platforms the editor says "The Lua library is not
available on this server's platform."

### Build mode

**Toggle Build Mode Self** (`admin-verb build_mode_self`, `BUILD`) turns build mode on. It is also in the View Variables
Actions menu of a mob. Four buttons appear at the top left: the mode, the direction, help and quit. Press Tab to free the
cursor and click them. A left click on the mode button switches modes; a right click changes the mode's settings.

| Mode | Left click | Right click | Other |
|---|---|---|---|
| Basic | Build or upgrade | Deconstruct, delete or downgrade | Ctrl+click: a reinforced window. Alt+click: an airlock |
| Advanced | Place the chosen type | Delete | Right click the mode button to choose the type. Alt+click copies a thing's type |
| Fill | Pick a corner | | Right click the mode button to choose the type. Alt+click a corner to delete the region |
| Copy | Spawn a copy | Pick what to copy | |
| Delete | Delete one | Delete every thing of that type | |
| Area edit | Pick a corner | Pick the area to paint | Alt+click a corner to paint. Right click the mode button for a new area |
| Throwing | Pick a thing | Throw it | |
| Variable edit | Set the variable | Reset it | Right click the mode button to choose the variable and value |
| Boom | Explode the clicked thing | | Right click the mode button for the explosion's size |
| Outfit | Dress a human | Strip them | Right click the mode button to choose the outfit |
| Smite | Smite a mob | | Right click the mode button to choose the smite |
| Proccall | Call the proc on a machine | | Right click the mode button to choose the proc and arguments |
| Tweak components | Set a machine's parts | | Right click the mode button to choose the rating |
| Map generator | Pick a corner | | Right click the mode button to choose the generator |

Alt+click is Alt with a left click, or Alt+E. The Map Export mode is not available yet. Build mode ends if you lose
`BUILD`.

### Controllers and timing

- **Debug Controller**: pick a subsystem or the Master controller and open it in View Variables.
- **Controller Overview** (`SERVER or DEBUG`): tg's window of every subsystem and its cost.
- **Restart Controller**: restarts the Failsafe. The Master controller cannot be restarted.
- **Check Timer Sources**: a Browser page of the timers waiting to run.

### Atmos, power, lights

- **Atmos Control Panel** (`SERVER or DEBUG`): the air subsystem's excited groups, with a jump to each.
- **Fix Air** (`ADMIN`, on a turf, with a range): resets the air around a turf.
- Mapping verbs (run **Enable Mapping Verbs** first): **Air Status In Location**, **Check Plumbing**, **Check Power**,
  **Check For Obstructed Atmospherics**, **Toggle Light Debug** and **Visualize Lighting Corners**.
- The light controller opens from the View Variables Actions menu (Light Controller), because the 3D client cannot click
  the buttons tg puts on the map.

### AI, events, logs

- **View Behavior Tree**: the AI decision tree of a mob.
- **Open Event Logger**: tg's event logger. It records game events by track, and the events you pick are highlighted
  on the map for you.
- **View Round Logs** (`ADMIN`): the round's logs by category, newest first.
- **Toggle Pathfind Testing**: gives you tg's pathfinding test action. Left click sets the start, right click the end.
- **Colorblind Testing**: shows the screen as a colour-blind player sees it.

### Deleting in bulk

**Del-All**, **Force-Del-All** and **Hard-Del-All** (`DEBUG or SPAWN`) delete every thing of a type. **Delete**
removes one thing. There is no undo.

### Maps and templates

- **Map Template - Place**: place one of the game's map templates, with a green preview. **Map Template - Upload** is
  not available: the server loads only the maps it ships with.
- **Spawn Ruin** (a mapping verb), **Jump to Ruin** and **Load/Jump Lazy Template**: ruins and lazy templates.
- **Enable Mapping Verbs** shows the mapping verbs: camera and intercom ranges, area tests, map reports, z-level and
  object counts, food and stack counts, and the other verbs the table marks "after Enable Mapping Verbs". **Disable
  Mapping Verbs** hides them again. Until you enable them, those verbs answer that they are hidden. **Load Away
  Mission** loads only the away missions the game ships with.

### Not available yet

These tg admin verbs are not in the game yet: Stealth Mode, Invisimin, Toggle Admin ESP, Banning Panel, Unbanning Panel,
Permissions Panel, Admin PM, Admin PM Mob, UnPrison, Change View Range, Change Map, Revert Map Vote, Set Round End
Sound, Possess Obj, Release Object, Make pAI, Load Circuit, Create Or Modify Area, Map Export, Get Server Logs, Get
Current Logs, Whitelist CKey, Toggle Hub, Library Management, Manage Religious Sect, Show Hallucination Weights, Spawn
Debug Full Crew, Debug Stat Panel, Populate World, Reset Tram and a few others.

For some there is another way:

| Missing verb | Use instead |
|---|---|
| Invisimin | the dev command `invisimin` |
| Toggle Admin ESP | the dev command `esp` |
| Change Map | the dev command `changemap` |
| Possess Obj | the dev command `possess` (takes over a mob) |
| Make pAI | the dev command `paiize` |
| Load Circuit | the console command `load-circuit` |
| Admin PM | the console command `pm KEY MESSAGE` |
| Banning Panel | the console commands `ban`, `ban-ip`, `unban`, `bans` |

Some verbs exist but only say they are not available: Display Overlay Log, Edit/Debug Planes, Run Empty Query, Toggle
Medal Disable, the line profiling verbs, Re-establish Connection To TTS, Allow Browser Inspect, Export Save as Dev
Preferences, Toggle CDN, Set Server FPS, Generate job landmarks icons and Map Template - Upload.

## Every admin verb

This table lists every admin verb the code declares, grouped by the category the Admin Verb Panel shows. tg verbs that
are not in the game are left out (see [Not available yet](#not-available-yet)).

- **Console id**: type `admin-verb ID` in the dev console.
- **Right**: what the verb needs. "any admin" means any rank.
- **How it is reached**: "panel" is the Admin Verb Panel. "tg context verb on X" means tg shows it when you right-click
  an X; here it is in the panel and on the console. "after Enable Mapping Verbs" means the verb is hidden until you run
  that verb.

### Admin

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Achievements Admin Panel | `achievements_cleanup` | ADMIN | View achievements management panel. | panel |
| Announce | `announce` | ADMIN | Announce your desires to the world. | panel |
| ASay | `cmd_admin_say` | any admin | Send a message to other admins. | panel |
| DeAdmin | `deadmin` | any admin | Shed your admin powers. | panel |
| Known Alts Panel | `known_alts_panel` | ADMIN | View a panel of known alts. | panel |
| Paintings Manager | `painting_manager` | ADMIN | View and redact paintings. | panel |
| Player Playtime | `cmd_admin_check_player_exp` | ADMIN | View player playtime. | panel; needs USE_EXP_TRACKING |
| Player Ticket History | `player_ticket_history` | ADMIN | Allows you to view the ticket history of a player. | panel |
| Policy Panel | `policy_panel` | ADMIN | View all policy the server has set. | panel |
| Reload Admins | `reload_admins` | any admin | Reloads all admins from the admin files. | panel |
| Server Poll Management | `poll_panel` | POLL | View and manage polls. | panel |
| Show Tip | `show_tip` | ADMIN | Sends a tip to all players. | panel |
| Sticky Ban Panel | `panel_sticky_ban` | BAN | List and manage sticky bans. | panel |
| Trophy Manager | `trophy_manager` | ADMIN | View all trophies. | panel |
| View Round Logs | `log_viewer_new` | ADMIN | View the rounds logs. | panel |

### Admin.Events

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Access Newscaster Network | `access_news_network` | ADMIN | Allows you to view, add, and edit news feeds. | panel |
| Add Custom AI Law | `cmd_admin_add_freeform_ai_law` | ADMIN | Add a custom law to the Silicons. | panel |
| Admin Verb Panel | `admin_verb_panel` | any admin | Browse and invoke admin verbs. | panel |
| Change Command Name | `change_command_name` | ADMIN | Change the name of Central Command. | panel |
| Command Report Content | `command_report_content` | FUN | Sets the main content of the roundstart command report. | panel |
| Command Report Footnote | `command_report_footnote` | ADMIN | Adds a footnote to the roundstart command report. | panel |
| Config/Launch Supplypod | `centcom_podlauncher` | ADMIN | Configure and launch a CentCom supplypod full of whatever your heart desires! | panel |
| Create Command Report | `create_command_report` | ADMIN | Create a command report to be sent to the station. | panel |
| Delay Command Report | `delay_command_report` | FUN | Prevents the roundstart command report from being sent; or forces it to send it delayed. | panel |
| Fax Panel | `fax_panel` | ADMIN | View and respond to faxes sent to CC. | panel |
| Ghost Pool Protection | `ghost_pool_protection` | ADMIN | Choose which ways people can get into the round, or just clear it out completely for admin events. | panel |
| Global Narrate | `cmd_admin_world_narrate` | ADMIN | Send a direct narration to all connected players. | panel |
| Law Panel | `law_panel` | ADMIN | View the AI laws. | panel |
| Load Away Mission | `load_away_mission` | FUN | Load a specific away mission for the station. | panel |
| Load/Jump Lazy Template | `load_lazy_template` | ADMIN | Loads a lazy template and/or jumps to it. | panel |
| Modify Station Traits | `station_traits_panel` | FUN | Modify the station traits for the next round. | panel |
| PDA Message | `message_pda` | ADMIN | Send a message to a user's PDA. | panel |
| Run Weather | `run_weather` | ADMIN or FUN | Triggers specific weather on the z-level you choose. | panel |
| Set Security Level | `change_sec_level` | ADMIN | Changes the security level. Announcement effects only. | panel |
| Spawn Reagent Container | `beaker_panel` | SPAWN | Spawn a reagent container. | panel |
| Stop All Active Weather | `stop_weather` | ADMIN or DEBUG | Stop all currently active weather. | panel |
| Toggle Build Mode Self | `build_mode_self` | BUILD | Toggle build mode for yourself. | panel |
| Toggle Nuke | `toggle_nuke` | ADMIN or DEBUG | Arm or disarm a nuke. | panel |
| Trigger Event | `force_event` | FUN | Forces an event to occur. | panel |

### Admin.Fun

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Cinematic | `cinematic` | FUN | Show a cinematic to all players. | panel |
| Create Mob Worm | `create_mob_worm` | FUN | Attach a linked list of mobs to your marked mob. | panel |
| Drop Bomb | `drop_bomb` | FUN | Cause an explosion of varying strength at your location. | panel |
| Drop DynEx Bomb | `drop_bomb_dynex` | FUN | Cause an explosion of varying strength at your location. | panel |
| Dustself | `dust_self` | ADMIN | Give yourself the same treatment you give others. | panel |
| Gibself | `gib_self` | ADMIN | Give yourself the same treatment you give others. | panel |
| Make Everyone Random | `everyone_random` | SERVER | Make everyone have a random appearance. | panel |
| Mass Modify Traits | `mass_modify_traits` | FUN | Adds or removes a trait from every mob. | panel |
| Mass Zombie Cure | `mass_zombie_cure` | ADMIN | Removes the zombie infection from all humans, returning them to normal. | panel |
| Mass Zombie Infection | `mass_zombie_infection` | ADMIN | Infects all humans with a latent organ that will zombify them on death. | panel |
| Play Direct Mob Sound | `play_direct_mob_sound` | SOUND | Play a sound directly to a mob. | panel |
| Play Global Sound | `play_sound` | SOUND | Play a sound to all connected players. | panel |
| Play Internet Sound | `play_web_sound` | SOUND | Play a given internet sound to all players. | panel; only with YT_DLP |
| Play Local Sound | `play_local_sound` | SOUND | Plays a sound only you can hear. | panel |
| Polymorph All | `polymorph_all` | ADMIN | Applies the effects of the bolt of change to every single mob. | panel |
| Smite | `admin_smite` | ADMIN or FUN | Smite a player with divine power. | panel; tg context verb on /mob/living |
| Summon ERT | `summon_ert` | FUN | Summons an emergency response team. | panel |

### Admin.Game

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| AGhost | `admin_ghost` | ADMIN | Become a ghost without DNR. | panel |
| Check AI Laws | `check_ai_laws` | ADMIN | View the current AI laws. | panel |
| Check Antagonists | `check_antagonists` | ADMIN | See all antagonists for the round. | panel |
| DSay | `dsay` | any admin | Speak to the dead. | panel |
| Dynamic Panel | `dynamic_panel` | ADMIN | Mess with dynamic. | panel |
| Fix Air | `fix_air` | ADMIN | Fixes air in a specified radius. | panel; tg context verb on /turf/open |
| Game Panel | `game_panel` | ADMIN | Look at the state of the game. | panel |
| Get Key | `get_key` | ADMIN | Teleport the player with the provided key to you. | panel |
| Get Mob | `get_mob` | ADMIN | Teleport a mob to your location. | panel; tg context verb on /mob |
| Give Direct Control | `cmd_give_direct_control` | ADMIN | Give direct control of a mob to another player. | panel |
| Investigate | `investigate_show` | any admin | Browse various detailed logs. | panel |
| Jump To Area | `jump_to_area` | ADMIN | Jumps to the specified area. | panel |
| Jump To Coordinate | `jump_to_coord` | ADMIN | Jump to a specific coordinate in the game world. | panel |
| Jump To Ghost | `jump_to_ghost` | ADMIN | Jump your body to your Aghost. | panel |
| Jump To Key | `jump_to_key` | ADMIN | Jump to a specific player. | panel |
| List Bombers | `list_bombers` | ADMIN | Look at all bombs and their likely culprit. | panel |
| List Signalers | `list_signalers` | ADMIN | View all signalers. | panel |
| Manage Job Slots | `manage_job_slots` | ADMIN | Manage the number of available job slots. | panel |
| Player Panel | `cmd_player_panel` | ADMIN | See all players and their Player Panel. | panel |
| Requests Manager | `requests` | any admin | Open the request manager panel to view all requests during this round. | panel |
| Respawn Character | `respawn_character` | ADMIN | Respawn a player that has been round removed in some manner. They must be a ghost. | panel |
| Secrets | `secrets` | any admin | Abuse harder than you ever have before with this handy dandy semi-misc stuff menu. | panel |
| Send Mob | `send_mob` | ADMIN | Teleport the specified mob to an area of your choosing. | panel; tg context verb on /mob |
| Show Lag Switches | `lag_switch_panel` | ADMIN | Display the controls for drastic lag mitigation. | panel |
| Show Skill Panel | `show_skill_panel` | ADMIN | Edit mobs's experience and skill levels. | panel |
| Show Traitor Panel | `show_traitor_panel` | ADMIN | Edit mobs's memory and role. | panel |
| Spawn Panel | `spawn_panel` | SPAWN | Spawn Panel (TGUI). | panel |
| Toggle Combo HUD | `combo_hud` | ADMIN | Toggles the Admin Combo HUD. | panel |
| View All Circuits | `view_all_circuits` | ADMIN | List all circuits in the game. | panel |
| View Tags | `display_tags` | ADMIN | Display all of the tagged datums. | panel |

### Admin.IPIntel

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Revoke Player VPN Whitelist | `ipintel_revoke` | BAN | Revoke a player's VPN whitelist. | panel; the VPN check needs IPINTEL_EMAIL |
| Whitelist Player VPN | `ipintel_allow` | BAN | Allow a player to connect even if they are using a VPN. | panel; the VPN check needs IPINTEL_EMAIL |

### Admin.Shuttle

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Call Shuttle | `call_shuttle` | ADMIN | Force a shuttle call with additional modifiers. | panel |
| Cancel Shuttle | `cancel_shuttle` | ADMIN | Recall the shuttle, regardless of circumstances. | panel |
| Change Shuttle Events | `change_shuttle_events` | ADMIN or FUN | Change the events on a shuttle. | panel |
| Disable Shuttle | `disable_shuttle` | ADMIN | Stop the emergency shuttle from being called. | panel |
| Enable Shuttle | `enable_shuttle` | ADMIN | Let the emergency shuttle be called again. | panel |
| Hostile Environment | `hostile_environment` | ADMIN | Disable the shuttle, naturally. | panel |
| Shuttle Manipulator | `shuttle_panel` | ADMIN | Opens the shuttle manipulator UI. | panel |

### Debug

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Advanced ProcCall | `advanced_proc_call` | DEBUG | Call a proc on any datum in the server. | panel |
| Adventure Manager | `adventure_manager` | DEBUG | View and edit adventures. | panel |
| Air Status In Location | `air_status` | DEBUG | Gets the air status for your current turf. | after Enable Mapping Verbs |
| Allow Browser Inspect | `allow_browser_inspect` | DEBUG | Allow browser debugging via inspect. | panel; says it is not available |
| Assume Direct Control | `cmd_assume_direct_control` | ADMIN | Assume direct control of a mob. | panel |
| Atmos Control Panel | `atmos_control` | SERVER or DEBUG | Open the atmospherics control panel. | panel |
| Check Timer Sources | `check_timer_sources` | DEBUG | Checks the sources of running timers. | panel |
| Clear Dynamic Turf Reservations | `clear_turf_reservations` | DEBUG | Deallocates all reserved space, restoring it to round start conditions. | panel |
| Color Powernet Runs | `show_powernets` | DEBUG | Colors every node and cable of every powernet in a different color. | panel |
| Colorblind Testing | `debug_color_test` | DEBUG | Change your view to a budget version of colorblindness to test for usability. | panel |
| Controller Overview | `cmd_controller_view_ui` | SERVER or DEBUG | View the current states of the Subsystem Controllers. | panel |
| Count Atoms/Datums | `count_instances` | DEBUG | Count the instances of each type; the most common show in a Browser window. | panel |
| Debug Controller | `debug_controller` | DEBUG | Debug the various periodic loop controllers for the game (be careful!) | panel |
| Debug HUDs | `debug_huds` | DEBUG | Debug the data or antag HUDs. | panel |
| Debug MC Dependencies | `debug_mc_dependencies` | DEBUG | Debug MC dependencies. | panel |
| Debug Mob Lists | `debug_mob_lists` | DEBUG | For when you just gotta know. | panel |
| Debug-Game | `toggle_game_debug` | DEBUG | Toggles game debugging. | panel |
| Del-All | `cmd_del_all` | DEBUG or SPAWN | Delete all datums with the specified type. | panel |
| Display del() Log | `del_log` | DEBUG | Display del's log of everything that's passed through it. | panel |
| Display Initialize() Log | `init_log` | DEBUG | Displays a list of things that didn't handle Initialize() properly. | panel |
| Display Overlay Log | `display_overlay_log` | DEBUG | Display SSoverlays log of everything that's passed through it. | panel; says it is not available |
| Dynamic Tester | `dynamic_tester` | DEBUG | See dynamic probabilities. | panel |
| Edit/Debug Planes | `debug_plane_masters` | DEBUG | Edit and visualize plane masters and their connections (relays). | panel; says it is not available |
| Fishing Calculator | `fishing_calculator` | DEBUG | A calculator... for fishes? | panel |
| Fix Next Move | `fix_next_move` | DEBUG | Unfreezes all frozen mobs. | after Enable Mapping Verbs |
| Force-Del-All | `cmd_del_all_force` | DEBUG or SPAWN | Forcibly delete all datums with the specified type. | panel |
| Get DynEx Power | `get_dynex_power` | FUN | Get the estimated required power of a bomb to reach the given range. | panel |
| Get DynEx Range | `get_dynex_range` | FUN | Get the estimated range of a bomb using explosive power. | panel |
| Grant Full Access | `cmd_admin_grantfullaccess` | DEBUG | Grant full access to a mob. | after Enable Mapping Verbs |
| Hard-Del-All | `cmd_del_all_hard` | DEBUG or SPAWN | Hard delete all datums with the specified type. | panel |
| Jump to Ruin | `jump_to_ruin` | DEBUG | Displays a list of all placed ruins to teleport to. | panel |
| List DNA | `list_dna` | ADMIN | View DNA. | panel |
| List Fingerprints | `list_fingerprints` | ADMIN | View fingerprints. | panel |
| List Law Changes | `list_law_changes` | ADMIN | View all AI law changes. | panel |
| Make Powernets | `cmd_debug_make_powernets` | SERVER or DEBUG | Regenerates all powernets for all cables. | panel |
| Manipulate Organs | `manipulate_organs` | DEBUG | Manipulate the organs of a living carbon. | after Enable Mapping Verbs |
| Map Template - Place | `map_template_load` | DEBUG | Place a map template at your current location. | panel |
| Map Template - Upload | `map_template_upload` | DEBUG | Upload a map template to the server. | panel; says it is not available |
| Modify Goals | `modify_goals` | ADMIN | Modify the station goals for the shift. | panel |
| Open Event Logger | `open_event_logger` | DEBUG | Open the event logger interface. | panel |
| Open Lua Editor | `lua_editor` | DEBUG | Its codin' time. | panel |
| Outfit Manager | `outfit_manager` | ADMIN or DEBUG | View and edit outfits. | panel |
| PodSpawn | `spawn_atom_pod` | SPAWN | Spawn an atom via supply drop. | panel |
| Pump Random Event | `pump_random_event` | DEBUG | Schedules the event subsystem to fire a new random event immediately. Some events may fire without notification. | panel |
| Radio Report | `radio_report` | DEBUG | Shows a report of all radio devices and their filters. | after Enable Mapping Verbs |
| Re-establish Connection To TTS | `reestablish_tts_connection` | DEBUG | Re-establishes connection to the TTS server if possible. | panel; says it is not available |
| Reload Configuration | `reload_configuration` | DEBUG | Reloads the configuration from the default path on the disk, wiping any in-round modifications. | panel |
| Restart Controller | `restart_controller` | DEBUG | Restart one of the various periodic loop controllers for the game (be careful!) | panel; restarts the Failsafe only |
| Run Empty Query | `run_empty_query` | DEBUG | Runs a specified number of empty queries. | panel; says it is not available |
| SDQL2 Query | `sdql2_query` | DEBUG | Run a SDQL2 query. | panel |
| Set DynEx Scale | `set_dynex_scale` | FUN | Set the scale multiplier on dynex explosions. Default 0.5. | panel |
| Set Server FPS | `set_server_fps` | DEBUG | Sets game speed in frames-per-second. Can potentially break the game. | after Enable Mapping Verbs; says it is not available |
| Show Manifest | `show_manifest` | ADMIN | View the shift's Manifest. | panel |
| Spawn | `spawn_atom` | SPAWN | Spawn an atom. | panel |
| Spawn Cargo | `spawn_cargo` | SPAWN | Spawn a cargo crate. | panel |
| Spawn Object-Mob | `spawn_obj_as_mob` | SPAWN | Spawn an object as if it were a mob. | panel |
| Stop All Playing Sounds | `stop_sounds` | any admin | Stops all playing sounds for EVERYONE. | panel |
| Test Nature Map Generator | `debug_nature_map_generator` | DEBUG | Test the nature map generator. | panel |
| Toggle Medal Disable | `toggle_medal_disable` | DEBUG | Toggles the safety lock on trying to contact the medal hub. | panel; says it is not available |
| Toggle Pathfind Testing | `test_pathfinding` | DEBUG | Enables/Disables pathfinding testing action buttons. | panel |
| Unload CTF | `unload_ctf` | DEBUG | Despawns the majority of CTF. | panel; CTF is not in the game |
| View Behavior Tree | `view_behavior_tree` | DEBUG | Inspect the AI behavior tree of a mob. | panel |
| View Runtimes | `view_runtimes` | DEBUG | Opens the runtime viewer. | panel |

### Mapping

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Camera Range Display | `camera_view` | DEBUG | Shows the range of cameras on the station. | after Enable Mapping Verbs |
| Camera Report | `sec_camera_report` | DEBUG | Get a printout of all camera issues. | after Enable Mapping Verbs |
| Check For Obstructed Atmospherics | `check_for_obstructed_atmospherics` | DEBUG | Checks for obstructions on atmospherics machines. | after Enable Mapping Verbs |
| Check Plumbing | `atmos_debug` | DEBUG | Verifies the integrity of the plumbing network. | after Enable Mapping Verbs |
| Check Power | `power_debug` | DEBUG | Verifies the integrity of the power network. | after Enable Mapping Verbs |
| Count Objects All | `count_objects_all` | DEBUG | Counts the number of objects of a certain type in the game world. | after Enable Mapping Verbs |
| Count Objects On Z-Level | `count_objects_on_z_level` | DEBUG | Counts the number of objects of a certain type on a specific z-level. | after Enable Mapping Verbs |
| Count Station Food | `station_food_debug` | DEBUG | Counts the number of food items on the station. | after Enable Mapping Verbs |
| Count Station Stacks | `station_stack_debug` | DEBUG | Count the stacks of materials on station. | after Enable Mapping Verbs |
| Debug Z-Levels | `debug_z_levels` | DEBUG | Displays a list of all z-levels and their linkages. | after Enable Mapping Verbs |
| Disable all communication verbs | `disable_communication` | DEBUG | Disables all communication verbs. | after Enable Mapping Verbs |
| Disable Mapping Verbs | `disable_mapping_verbs` | DEBUG | Disable all mapping verbs. | after Enable Mapping Verbs |
| Enable Mapping Verbs | `enable_mapping_verbs` | DEBUG | Enable all mapping verbs. | panel |
| Generate job landmarks icons | `create_mapping_job_icons` | DEBUG | Generates job starting location landmarks. | after Enable Mapping Verbs; says it is not available |
| Intercom Range Display | `intercom_view` | DEBUG | Shows the range of intercoms on the station. | after Enable Mapping Verbs |
| Show Map Reports | `show_map_reports` | DEBUG | Displays a list of map reports. | after Enable Mapping Verbs |
| Show roundstart AT list | `cmd_show_at_list` | DEBUG | Displays a list of active turfs coordinates at roundstart. | after Enable Mapping Verbs |
| Show roundstart AT markers | `cmd_show_at_markers` | DEBUG | Places a marker on all active-at-roundstart turfs. | after Enable Mapping Verbs |
| Spawn Ruin | `place_ruin` | DEBUG | Attempt to randomly place a specific ruin. | after Enable Mapping Verbs |
| Test Areas | `cmd_admin_areatest` | DEBUG | Tests the areas for various machinery. | after Enable Mapping Verbs |
| Test Areas (ALL) | `cmd_admin_areatest_all` | DEBUG | Tests the areas for various machinery on all z-levels. | after Enable Mapping Verbs |
| Test Areas (STATION - NO MAINT) | `cmd_admin_areatest_station_no_maintenance` | DEBUG | Tests the areas for various machinery on station z-levels, excluding maintenance areas. | after Enable Mapping Verbs |
| Test Areas (STATION ONLY) | `cmd_admin_areatest_station` | DEBUG | Tests the areas for various machinery on station z-levels. | after Enable Mapping Verbs |
| Toggle Light Debug | `modify_lights` | DEBUG | Toggles light debug mode. | after Enable Mapping Verbs |
| Visualize Lighting Corners | `visualize_lights` | DEBUG | Visualizes the corners of all lights on the station. | after Enable Mapping Verbs |

### Profile

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Show Line Profiling | `show_line_profiling` | DEBUG | Shows tracked profiling info from code lines that support it. | after Enable Mapping Verbs; says it is not available |
| Start Line Profiling | `start_line_profiling` | DEBUG | Starts tracking line by line profiling for code lines that support it. | after Enable Mapping Verbs; says it is not available |
| Stop Line Profiling | `stop_line_profiling` | DEBUG | Stops tracking line by line profiling for code lines that support it. | after Enable Mapping Verbs; says it is not available |

### Server

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Cancel Reboot | `cancel_reboot` | SERVER | Cancels a pending world reboot. | panel |
| Delay Pre-Game | `delay` | SERVER | Delay the game start. | panel |
| Delay Round End | `delay_round_end` | SERVER | Prevent the server from restarting. | panel |
| End Round | `end_round` | SERVER | Forcibly ends the round and allows the server to restart normally. | panel |
| Export Save as Dev Preferences | `export_save_to_dev_preference` | DEBUG | Exports your savefile to be used by any guests that connect to your localost. | panel; host machine only; says it is not available |
| Jukebox Browse Music | `browse_jukebox_music` | SERVER | Browse music files for moderation. | panel |
| Jukebox Upload Music | `upload_jukebox_music` | SERVER | Upload a valid .ogg file to be accessed via the jukebox. | panel |
| Reboot World | `restart` | SERVER | Restarts the world immediately. | panel |
| Set Admin Notice | `set_admin_notice` | SERVER | Set an announcement that appears to everyone who joins the server. Only lasts this round. | panel |
| Start Now | `start_now` | SERVER | Start the round RIGHT NOW. | panel |
| Toggle AI | `toggle_ai` | SERVER | Toggle the ability to choose AI jobs. | panel |
| Toggle CDN | `toggle_cdn` | SERVER or DEBUG | Toggles the CDN for the server. | panel; says it is not available |
| Toggle Dead OOC | `toggle_ooc_dead` | ADMIN | Toggle the OOC channel for dead players on or off. | panel |
| Toggle Dead Vote | `toggle_vote_dead` | ADMIN | Toggle the vote for dead players on or off. | panel |
| Toggle Entering | `toggle_enter` | SERVER | Toggle the ability to enter the game. | panel |
| Toggle Guests | `toggle_guests` | SERVER | Toggle the ability for guests to enter the game. | panel |
| Toggle OOC | `toggle_ooc` | ADMIN | Toggle the OOC channel on or off. | panel |
| Toggle Panic Bunker | `panic_bunker` | SERVER | Toggles the panic bunker for the server. | panel; with the interviews off it refuses no one at login yet |
| Toggle PB Interviews | `toggle_interviews` | SERVER | Toggle whether new players will be interviewed or blocked from connecting. | panel |
| Toggle Random Events | `toggle_random_events` | SERVER | Toggles random events on or off. | panel |
| Toggle Respawn | `toggle_respawn` | SERVER | Toggle the ability to respawn. | panel |

### Unsorted (tg's hidden verbs)

| Name | Console id | Right | What it does | How it is reached |
|---|---|---|---|---|
| Atom ProcCall | `call_proc_datum` | DEBUG | Call a proc on a thing. | panel, Unsorted; tg context verb on /datum |
| Check Contents | `cmd_check_contents` | ADMIN | List what a mob carries. | panel, Unsorted; tg context verb on /mob/living |
| Debug Air Status | `debug_air_status` | DEBUG | The air of a turf. | after Enable Mapping Verbs |
| Delete | `cmd_admin_delete` | DEBUG or SPAWN | Delete a thing. | panel, Unsorted; tg context verb on /atom |
| Direct Narrate | `cmd_admin_direct_narrate` | ADMIN | Narrate to one mob. | panel, Unsorted; tg context verb on /mob |
| Drop Everything | `drop_everything` | ADMIN | Make a mob drop everything it wears and holds. | panel, Unsorted |
| EM Pulse | `admin_emp` | ADMIN or FUN | An EM pulse at a thing, with the ranges you type. | panel, Unsorted |
| Explosion | `admin_explosion` | ADMIN or FUN | An explosion at a thing, with the ranges you type. | panel, Unsorted |
| Gib | `gib_them` | ADMIN | Gib a mob. | panel, Unsorted |
| Give AI Controller | `give_ai_controller` | FUN | Give a mob an AI controller. | panel, Unsorted |
| Give Disease | `give_disease` | FUN | Give a mob a disease. | panel, Unsorted |
| Give Mob Action | `give_mob_action` | FUN | Give a mob an action. | panel, Unsorted |
| Give Spell | `give_spell` | FUN | Give a mob a spell. | panel, Unsorted |
| Headset Message | `cmd_admin_headset_message` | ADMIN | Send a message to a mob's headset, as CentCom or the Syndicate. | panel, Unsorted; tg context verb on /mob |
| Jump To Mob | `jump_to_mob` | ADMIN | Jump to a mob. | panel, Unsorted; tg context verb on /mob |
| Jump To Turf | `jump_to_turf` | ADMIN | Jump to a turf. | panel, Unsorted; tg context verb on /turf |
| Local Narrate | `cmd_admin_local_narrate` | ADMIN | Narrate to everyone in view of a thing. | panel, Unsorted; tg context verb on /atom |
| Make Cyborg | `cmd_admin_robotize` | FUN | Turn a mob into a cyborg. | panel, Unsorted |
| Mark Object | `mark_datum` | any admin | Mark a thing (the marked object of View Variables, ProcCall and SDQL2). | panel, Unsorted; tg context verb on /datum |
| OSay | `object_say` | FUN | Make an object say something. | panel, Unsorted; tg context verb on /obj |
| Rejuvenate | `cmd_admin_rejuvenate` | ADMIN | Heal a mob fully and bring it back to life. | panel, Unsorted; tg context verb on /mob/living |
| Remove Mob Action | `remove_mob_action` | FUN | Remove an action from a mob. | panel, Unsorted |
| Remove Spell | `remove_spell` | FUN | Remove a spell from a mob. | panel, Unsorted |
| Select Equipment | `select_equipment` | FUN | Dress a mob in an outfit. | panel, Unsorted; tg context verb on /mob |
| Show Borg Panel | `borg_panel` | ADMIN | A cyborg's panel: model, upgrades, laws, radio. | panel, Unsorted |
| Show Occupants PP | `show_occupants_player_panel` | ADMIN | The player panel of a mob inside an object. | panel, Unsorted; tg context verb on /obj |
| Show Player Panel | `show_player_panel` | ADMIN | A mob's player panel. | panel, Unsorted; tg context verb on /mob |
| Subtle Message | `cmd_admin_subtle_message` | ADMIN | A message only that mob sees, as a voice in its head. | panel, Unsorted; tg context verb on /mob |
| Tag Datum | `tag_datum` | any admin | Tag a thing (View Tags lists the tags). | panel, Unsorted; tg context verb on /datum |
| Tweak Component Ratings | `machine_upgrade` | DEBUG | Set the rating of a machine's parts. | panel, Unsorted; tg context verb on /obj/machinery |
| View Variables | `debug_variables` | any admin | View (and edit) a thing's variables. | panel, Unsorted; tg context verb on /datum |
