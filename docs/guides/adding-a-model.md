# Adding a 3D model to the game

This is the developer's half of a new model: connecting a `.glb` to the objects it draws. Artists hand in a folder with the `.blend`, the `.glb` and a filled-in note, as the [station modeling guide](station-modeling-guide.md) asks; this page takes it from there. No C# is needed as long as one of the catalog's existing rules fits the object.

## Where the files live

| Path | What is there | In Git? |
|---|---|---|
| `../tgstation/` | The tgstation checkout next to the repository: the code (`code/**.dm`) that defines every object and the original sprites (`icons/**.dmi`). Read-only. | No, a separate clone |
| `godot/assets/tg/` | The converted tg assets the client draws: `icons/` (one PNG sheet and one JSON state list per DMI, same folder layout as tg's `icons/`), `sound/`, `fonts/`, `gags/` (the colour configs of greyscale objects). A release build carries the same folder as `assets/tg/` next to the executable. | No, generated |
| [godot/assets/models/](../../godot/assets/models/) | Every 3D model, one folder per asset grouped by family (`furniture/metal_locker/`, `machines/pepper_refiller/`, `structures/`, `doors/` ...): the editable `.blend`, the exported `.glb` and a `README.md`. | Yes |
| [godot/assets/models/models.json](../../godot/assets/models/models.json) | The catalog: which tg icon and state each model replaces and how it is placed. An object no entry names stays a 2D sprite. | Yes |
| [tools/art/](../../tools/art/) | The Blender Python scripts that built and exported many existing models (`build_*.py`, `export_*.py`). | Yes |

To make `godot/assets/tg/` on a fresh setup, fetch the pinned tgstation revision and run the icon converter from the repository root (Git Bash on Windows); the [README](../../README.md) has the prerequisites, and `tools/convert-tg.sh` converts everything at once.

```bash
git init ../tgstation
git -C ../tgstation fetch --depth 1 https://github.com/tgstation/tgstation.git 1d99bd7f599fcd687fd563cbe01370d0b020e46f
git -C ../tgstation checkout FETCH_HEAD
dotnet run --project tools/Anomaly.Tools.Icons -c Debug -- --tg ../tgstation --out godot/assets/tg
```

## Find the object's type, icon and states

The hand-in note should name the type, the icon and the state; the client's **Port status** window shows all three for whatever is under the crosshair (**Settings → Developer**). Without the client, start from the display name and search tg's code:

```bash
grep -rniF 'pepper spray refiller' ../tgstation/code
grep -rnE '^/obj/structure/reagent_dispensers/wall/peppertank$' ../tgstation/code
```

In `code/modules/reagents/reagent_dispenser.dm`, `/obj/structure/reagent_dispensers/wall/peppertank` sets `icon_state = "pepper"` and inherits `icon = 'icons/obj/medical/chemical_tanks.dmi'` from `/obj/structure/reagent_dispensers` (follow the parents, each path minus its last part, until one sets `icon`). In `godot/assets/tg/icons/obj/medical/chemical_tanks.json`, the state named `pepper` lists one `[x, y, width, height]` rectangle per direction and frame (`dirs` × `frames`) in the PNG beside it; `delays` is the animation timing in deciseconds.

Then list every look the model has to cover:

- **States that change in play.** The type's `update_icon_state()` and `update_overlays()` (and its parents') choose the state for open, broken, powered-off or empty and add overlays such as lights, doors and screens. Compare them with the looks the note says the model covers.
- **Greyscale objects** (they set `greyscale_config` and `greyscale_colors`) are coloured at runtime from `godot/assets/tg/gags/`; their `icon` in the code is often only a preview, and the catalog matches them by a prefix of their GAGS key.
- **Mapping subtypes** such as `/directional/north` or `/broken` usually share the parent's sprite.

**Does a model exist already?** Search the catalog for the DMI path, then check whether the matching entry lists the state (an entry with an empty `states` list takes every state of that icon). The first matching entry wins, so update an existing entry rather than adding a second one for the same appearance.

```bash
grep -nF 'icons/obj/medical/chemical_tanks.dmi' godot/assets/models/models.json
```

## Add the files

Put the handed-in folder under [godot/assets/models/](../../godot/assets/models/), in the nearest existing family (`machines/pepper_refiller/`, `furniture/metal_locker/`). Keep the artist's note as its `README.md`. The folder is `.gdignore`d on purpose: Godot never imports the models, the client reads the files itself, and a release export copies the folder without the `.blend` files and the READMEs.

## Register the model in the catalog

Add an entry to the `models` array of [models.json](../../godot/assets/models/models.json). Start from an entry with the same placement and behaviour. Here is the refiller's: its `icons` value is the **upstream DMI path**, and `parts.model` is the **GLB relative to the models folder**.

```json
{
  "id": "pepper_spray_refiller",
  "icons": ["icons/obj/medical/chemical_tanks.dmi"],
  "states": ["pepper"],
  "rule": "wall",
  "texture": "model",
  "source": { "width": 0.9, "height": 0.9 },
  "fit": { "width": "uniform", "height": 1.2 },
  "offset": [0, 0, -1.0],
  "parts": { "model": "machines/pepper_refiller/pepper_spray_refiller.glb" }
}
```

Give the entry a unique ID, use the exact state spelling, take the source dimensions in metres from the note and choose the in-game fit. The offset above places this particular wall fitting. For a hinged locker, follow a `closet` entry; for a connecting table, a `smooth4` entry and its module roles. Every referenced GLB path and named node must exist in the export. The catalog reference, `docs/ai/specs/models.md`, covers the rules, placement, matching and animated parts.

## See it in the game

The client and the server read `models.json` once at startup, so restart both after every change to the catalog or a GLB. If the catalog is not valid JSON, the client draws **no** models at all and prints a `ModelLibrary: ... is not read` warning; a missing comma is the usual cause.

1. **Run a server and join it** ([running.md](../running.md) has the details). To check one object, start the server with the console open to your client and spawn it at your feet:

   ```bash
   dotnet run -c Release --project src/Server -- --realtime --map metastation --no-lobby --client-console
   ```

   ```bash
   godot-mono --path godot -- --connect=127.0.0.1:7777 --name=Modeler
   ```

   In the client, open the dev console with the backtick key and type `spawn /obj/structure/reagent_dispensers/wall/peppertank` (the object's type path).
2. **Or walk the showroom.** `--map showroom --no-interest --no-lobby` instead of `--map metastation` loads a map with every MetaStation object in rows, so the model can be compared with its neighbours ([showroom.md](showroom.md)).
3. **Check every state in place.** Walk around it, open and close it, break it, cut its power, put things on it: each state from `update_icon_state()` and `update_overlays()` should look right. Check it lit and in the dark. A wall fixture should sit flat on the wall it was mapped on, a table should join its neighbours. Send the artist screenshots of anything that needs fixing.
4. **Run the catalog test.** It loads every part of every catalog entry from the repository's files and fails on a missing GLB, a missing node or a broken entry:

   ```bash
   dotnet test tests/Anomaly.Server.Tests --filter Client.Models
   ```

## Tune it with the dev menu

The client's dev menu (`\`) fits a model in place, without restarting. Its use is shown step by step, with screenshots, in the artist guide's [Check and adjust your model in the game](station-modeling-guide.md#check-and-adjust-your-model-in-the-game); what each tool changes:

- **Tools → Map models**: Pick under crosshair, then **Scale** and **Offset x / y / z** (metres: x across, y up, z toward the model's front) refit every thing the entry draws, live. **Save** writes the entry's `scale` and `offset` into `models.json` (`ModelCatalogText.SetPlacement` keeps the rest of the file as it is); review that diff like any other.
- **Tools → Map models → Output**: for a machine that makes or drops items. An item left on the tile of a solid thing flies out to the free tile its output faces (else its user's feet, else a free tile at random), several one at a time; **Own output point** sets where it leaves the model (**At x / y / z**, metres from the tile's floor middle in the thing's frame: x to its right, y up, z toward its front), the way (**Turn** and **Climb**, degrees) and the sound (the default pop, none, or a file picked from the sound index, with **Play**). The point and its way are drawn on the picked thing: red, green and blue axes (right, up, front) and a yellow arrow. **Save** writes the entry's `output` into `models.json` and has the server read it again (`modelsreload`), so the next item flies from there.
- **Tools → World things**: the same for things drawn as 2D pictures (standing or flat, size, move), by type and inherited by subtypes; **Save** writes `godot/assets/world_looks.json`.
- **Tools → Held things**: the first-person pose of held items; **Save** writes `godot/assets/held_items.json`.
- **Spawn** tab and the **spawn**, **delete**, **rotate** and **mount** tools: dev commands sent to the server (`spawn`, `rotate #ID`, `mount #ID X Y`), so they need a server that allows dev commands (a loopback bind, `--dev-commands`, or the map editor's Play). They last for the round; a turn or a mount a map should keep is made in the map editor.

## Before merging

- The folder holds the `.blend`, the `.glb` and the `README.md`; `models.json` has the new or updated entry.
- The original tg sheet is used unchanged. Any texture the artist drew sits in the asset folder.
- Art is licensed under CC BY-SA 3.0 ([CONTRIBUTING.md](../../CONTRIBUTING.md#licensing-of-contributions)). Anything adapted from another project is named in [CREDITS.md](../../CREDITS.md), and the artist is credited as they asked in the note.
- One line under `## [Unreleased]` in [CHANGELOG.md](../../CHANGELOG.md), such as "The pepper spray refiller is now a 3D model."
