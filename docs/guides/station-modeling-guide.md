# Modeling station props for Anomaly Station

This guide is for 3D artists. You don't need to know programming: you make the model in Blender, fill in a short note about it, and hand both to the developers, who connect it to the game.

**Make the original tgstation sprite recognizable in 3D.** Match its silhouette, proportions, colours and distinctive markings, then carry that design around the sides and back. Compare the model with the sprite at a small size. A player should be able to pick out the same object from across a room. The locker and table below are renders of the project's exported game assets.

Prefer **low-poly geometry**. Use as few polygons as will preserve the silhouette, moving parts and visible openings. A boxy, voxel-style interpretation is also acceptable when it captures the character of the sprite. A run of pixels along a straight edge can usually be represented by one face.

## What you need

- **Blender.** The example files in this guide were made in Blender 5.2.
- **The game**, downloaded and unpacked. Its folder holds every original sprite you will texture with (see below), and you will use the game to look at the objects you model.
- **A place to talk to us:** the `#contribution` channel on our [Discord](https://discord.com/invite/3QYKDaWVX3). Say which object you want to model before you start, so two people don't make the same one, and ask there whenever something in this guide is unclear.

## Get into the game

The easiest way to walk around the station on your own, with no server to set up, is the map editor that comes with the game. It starts a game on any map with one button, and in that game every tool in this guide works.

1. **Start the editor.** In the game's folder, open the `editor` folder and run `AnomalyEditor.exe` (on Linux `AnomalyEditor.x86_64`, on a Mac `Anomaly Editor.app`).
2. **Open a station.** Choose **File → Open...** and, in the game's folder, open `maps/map_files/MetaStation/MetaStation.as3dmap`. The station takes up to a minute to appear.

   ![The map editor's File menu, with File marked 1 and Open... marked 2](images/editor/editor-open.png)

3. **Choose where to start.** Click a floor tile of the station, for example a corridor: you will start the game standing there.
4. **Press Play** (or F5). The list beside the button says where you start: **On the tile** you clicked, or **As an arrival**, on the arrivals shuttle. The round takes a minute or two to start; the button counts the seconds.

   ![MetaStation open in the editor: the clicked floor tile marked 1, the Play button marked 2 and the start choice marked 3](images/editor/editor-play.png)

5. **Play.** You walk the station as an admin. Press **F8**, or choose **Back to the editor** in the Esc menu, to stop and return to the editor. Nothing you do in the game changes the map.

![The map editor opening MetaStation, a floor tile being clicked, Play starting the round, the loading screen, and the player standing on the station's bridge](images/editor/editor-play.gif)

To see many objects side by side, open `maps/map_files/Showroom/Showroom.as3dmap` instead: a map with every object of MetaStation set out in rows ([showroom.md](showroom.md)). The [mapping guide](mapping-guide.md) tells the rest of what the editor can do.

## Find the object's sprite

Every object in the station is drawn from a **sprite sheet**: a PNG picture holding many small pixel images side by side. Your model uses that same PNG as its texture. To find it:

1. **Start the game** as [Get into the game](#get-into-the-game) shows, and walk up to the object you want to model.
2. **Open Settings → Developer** and tick **Port status: what you aim at (type, sprite)**. A small **Port status** window appears in the top left corner.
3. **Aim the crosshair at the object.** The window's first two lines tell you everything you need. For example, aiming at a bible shows:

   ```text
   bible  /obj/item/book/bible
   icon icons/obj/storage/book.dmi  state "bible"
   ```

   The first line is the object's name and its *type*, the name the developers use for it. The second line is the sprite: the **icon** is the sheet, and the **state** is the name of the picture on it. Write all three down; you will need them for the hand-in note. (The coloured balls over objects and the long list under these lines are for programmers; ignore them.)
4. **Open the sheet.** In the game's folder (next to `AnomalyStation.exe`), go to `assets/tg/`, then follow the icon's path, with `.png` in place of `.dmi`. For the bible that is `assets/tg/icons/obj/storage/book.png`. This PNG is your texture.
5. **Find the picture on the sheet.** Next to the PNG is a `.json` file with the same name. Open it in any text editor (Notepad will do) and search for the state's name in quotes, for example `"name":"bible"`. A little after it, `"rects"` gives the picture's position on the sheet as `[x, y, width, height]` in pixels, counted from the top left corner. Some states have several rectangles: one for each direction the object can face, or one for each frame of an animation.

**The object changes as it is used.** Open it, close it, break it, switch it off, put something in it, and look at the Port status window each time. Often the state changes with it: a crate's `crate` becomes `crateopen`. Other changes are drawn on top of the object and keep the state name, like a locker's door or its lock light; you find their pictures on the same sheet, usually named after the object (`sec_door`, `locked`). Each look needs a matching look on your model: a door that swings, a lamp that changes colour, a screen that goes dark. List them in your hand-in note; if you are unsure what an object can show, ask on Discord.

**Is there a model already?** If the object already stands in the game as a 3D model, ask on Discord before you start: improving the existing model is usually better than making a second one.

### Block out the asset

1. List what a player can change on the object, such as opening a door, removing a vessel or switching on a light. These states tell you which parts need their own mesh or material.
2. Identify the **top, front and sides** in the sprite. Many station sprites show the front and top together from an elevated orthographic view, roughly 45°. For a stove, the burner pixels belong on a horizontal surface and the controls below them belong on the front. Check other directions when available. Some sprites, such as the security barrier, show a plan view.
3. Block out the shape at game scale. One station tile measures **2 × 2 m**. Use the object's footprint, mounting surface and nearby furniture to judge its size. Compare the blockout to the sprite through an orthographic camera, then orbit to check depth. For a modular asset, match the dimensions and origin of the kit it joins.

## Example 1 — A locker that opens

![The same metal locker closed and open, showing the door lining, upper shelf and lower tray](images/station-modeling/locker.png)

The wardrobe locker measures **0.90 m wide, 0.60 m deep and 1.80 m high**. Its 116 triangles give the shell depth, the shelf an underside and the door a visible edge. The handle, vent slots and hanging hooks read clearly in the original pixel art. Use geometry where a feature changes the outline, reveals space behind it or moves independently.

The existing locker is a good reference. A simpler, square-cornered shell would also fit the style. If you remove a bevel, compare the closed silhouette with the sprite and open the door to check its thickness and the shelf profile. If both views still read well, keep the simpler mesh.

Place the root at floor level in the centre of the footprint. Give the door its own mesh and put its origin on the left hinge. Swing it slowly from closed to fully open. Watch the hinge edge for clipping and inspect the door lining once it faces the camera.

**Assign artwork by surface.** The blue wardrobe variant uses `generic` for its body, `blue_door` for the outer door and `generic_back` for the inner door. The last state becomes visible as the door swings past 90°. The cabinet's exterior back needs its own UV treatment. Wardrobes with different door colours can share both meshes.

### Why use the original atlas?

Use the original sprite sheet wherever practical. It gives the model the same palette, markings and pixel scale that players recognize in 2D. The project may move to separate textures in the future. For now, map directly to the original artwork by default.

**When the sprite is difficult or impossible to map cleanly**, unwrap the model and make a dedicated pixel texture. For example, a narrow strip of visible side pixels in an angled sprite may be too small to cover a deep side panel. Draw that panel at the same pixel density as the front, sampling the source palette and matching its edge highlights and shading. Keep the original sheet intact and preserve any colour variants or animated overlays the object uses.

![Original locker sprites side by side. The blue wardrobe and red security locker use different door artwork. The closed security locker shows a red locked light, a green unlocked light, or an animated electrical fault.](images/station-modeling/locker-atlas-states.gif)

The illustration layers the original 32 × 48 sprite cells at their source offsets. Compare the first two doors. Both variants use the wardrobe mesh. The blue wardrobe selects `blue_door`. The red security locker selects `sec`, `sec_door` and `sec_back` for its body, door front and door lining. Keeping these UV regions independently selectable lets the same shelf, hinges and door serve both colour schemes.

Now compare the two intact security lockers. **Both doors are shut.** Locking selects the red `locked` overlay and unlocking selects the green `unlocked` overlay. Opening the door rotates it around its hinge and hides the lock light. Keep the lamp separate from the base colour so it can switch and glow in the dark.

Watch the rightmost locker. A broken lock uses the original four-frame `sparking` overlay, with **100 ms per frame**. On a model, map those frames to the same patch on the door and advance the atlas region with the source timing. The cabinet stays still while the fault animates. This GIF demonstrates the source artwork and timing; the locker GLB supplies the geometry and hinge.

![3D security locker cycling from a red locked lamp to green unlocked, swinging open and shut, then sparking at the reader](images/station-modeling/security-locker-3d.gif)

Follow the reader on the right edge of the red door. Unlocking changes just its pixels. Opening turns the whole door on its hinge and brings the lining into view. Once the door closes, the damaged reader plays the four spark frames on that same surface. This Blender demonstration uses the wardrobe mesh with the security atlas regions. The pauses give you time to compare the poses.

[Open the locker Blender library](../../godot/assets/models/furniture/metal_locker/metal_locker_atlas_library.blend) · [Locker dimensions and atlas states](../../godot/assets/models/furniture/metal_locker/README.md)

## Example 2 — A table that joins cleanly

![Three wooden tabletop modules spaced apart: a two-legged left end, a plain centre insert and a rotated two-legged right end](images/station-modeling/table-pieces.png)

Start with a straight row. Place a supported end, a plain insert and a second copy of the end rotated 180°. The gaps in the illustration expose the joining edges. In the actual assembly the centres sit **0.90 m apart** and every top is **0.75 m above the floor**. These measurements belong to this furniture kit. Keep all origins centred at floor level so a quarter turn preserves alignment.

![Three wooden modules assembled into an L, showing the continuous tabletop and supports at the outer ends and inner turn](images/station-modeling/table-corner.png)

For an L, use a two-legged corner with one supported end on each arm. The corner supplies the leg at the inside turn. Look down to check that the grain or colour continues across each join and that the dark rim follows the exposed perimeter. Then look underneath for gaps, doubled legs or a support that stops short of the top. Test both layouts before making texture variants.

### Build a 3 × 2 rectangle

![A rectangular wooden table assembled from six modules, with a continuous top and a finished rim around its perimeter](images/station-modeling/table-3x2.png)

Use **four one-legged corners and two T-junction tops**. Make two rows of three modules, each arranged corner–T–corner. Rotate every corner so its two connecting edges face its neighbours. Each T connects left, right and across to the other row, leaving its finished edge on the outside. The six pieces give you four legs, one at each outer corner, and a continuous **2.70 × 1.80 m** top at this kit's 0.90 m pitch.

[Open the table Blender library](../../godot/assets/models/furniture/table_kits/table_families_kit.blend) · [Module dimensions and connection directions](../../godot/assets/models/furniture/table_kits/README.md)

## Texture the whole object

A sprite shows one chosen angle. In the station, a player can walk behind a locker, look down on a tabletop or stand beside an open door. Opening the locker exposes three surfaces at once: the inner door, the compartment walls and the underside of the shelf. Give each visible surface an intentional UV region.

### Counterexample — two unfinished-looking backs

![Rear three-quarter views from the same camera: the blue vending machine on the left and the metal wardrobe locker on the right](images/station-modeling/locker-vendor-rear.png)

These older backs are a step above a flat colour fill. The locker has a readable rim, but the broad grey panel below it gives little sense of how the cabinet is assembled. The vending machine has more colour variation, but its oversized patches are hard to read as physical parts. A panel seam or mounting rail, drawn at the same pixel scale as the front, would tell the player more about either cabinet.

### Reference — the local tram controller

![Local tram controller sprite with a purple display, dark controls, grey bands and a green indicator](images/station-modeling/tram-controller-sprite.png)

Start with the sprite. The purple display and controls identify the working face. The grey bands, dark trim and small green accents give you a palette for the rest of the housing.

![Local tram controller with its cover closed, seen from the front, rear, left, right and top](images/station-modeling/tram-controller-closed.png)

Look at the **second view** for the rear fixing rails and the horizontal bands between them. The dark edge and narrow light strip remain legible in the side and top views. Each detail has a place on the housing, and the purple screen appears only where an operator would use it.

| Surface | What to check in Blender |
|---|---|
| Both sides and back | Inspect each face straight on. Use the original directional art where it exists. Otherwise choose a matching material region and place seams where panels would meet. A repeated front handle or half a glowing display usually means the UV island samples the wrong part of the sheet. |
| Top, underside and thin edges | Look down, then tilt the view under the object. Follow one band of trim around a corner. Its width and pixel scale should stay consistent. Check that the shelf edge samples solid metal across its full thickness. |
| Interior and moving parts | Open the door past 90° and look into the cabinet from both sides. Check the door lining, hinge edge and recess for misplaced artwork or transparent texels. |
| Modular joins | Inspect the table first on its own and then assembled. Decorative borders belong along exposed edges. Wood tone, grain direction and pixel scale should continue across a joined tabletop. |

## Required check: prevent z-fighting

When two visible faces cover the same area at the same or nearly the same depth, the renderer can alternate between them as the camera moves. Look for flickering speckles, stripes or patches that change when you orbit. A still front view can hide the problem.

- **Static joints.** At a table seam, end both top surfaces at the same edge. An edge shared by adjacent faces is fine; two surfaces extending over each other can flicker. Remove duplicate faces and internal contact faces when joining fixed parts. Inspect the result in wireframe to make sure the joint is still closed.
- **Decals and lamps.** Composite a lock light onto the door material when possible, as in the GIF. If a separate decal plane is needed, give it a small, deliberate offset along the surface normal. Check it from the side for visible floating and from a distance for flicker.
- **Moving parts and states.** Keep the door and body separate. Give the door enough clearance throughout its swing and in the closed pose. If two light or damage meshes occupy the same spot, show only the active one.
- **Final pass.** Reopen the exported model in Blender. Orbit close up, pull back and skim along seams at a shallow angle. Open and close moving parts, switch overlays and assemble neighbouring modules. If a patch flickers, hide one suspect face or object to identify the pair, correct that joint and repeat the same camera move.

## Export checklist

- **Atlas and UVs.** Keep the original sprite sheet unchanged. Set the Image Texture node to **Closest** and verify nearest sampling in the export. Zoom in on a narrow edge and a broad face. A square source pixel should read at a consistent scale on both. If a bolt becomes a stripe, adjust the UV island.
- **Geometry.** Orbit above and below the prop. Check outward normals, caps, contact points and the inside walls of openings. If a join flickers as the camera moves, inspect it for overlapping coplanar faces. Remove redundant faces or build a continuous surface. Give intentional decals a small, consistent offset.
- **States and handoff.** Check each pose and the clearance throughout its movement. Keep mutually exclusive state meshes from appearing together. Save the editable `.blend` and export the game `.glb`. Reopen the export in Blender and check scale, origin, nearest-filtered textures and moving-part pivots against the source scene.

## Hand in your model

### 1. Export from Blender

- **Units and placement.** Work in metres; one floor tile is 2 × 2 m. The object's front faces you in Blender's **Front** view (numpad 1), that is, it looks along **-Y**. Put the origin at floor level in the centre of the footprint for a standing object, or in the centre of the back for something that hangs on a wall.
- **Export.** Save the `.blend`, then select the object and all its parts. Choose **File → Export → glTF 2.0**, set **Format** to **glTF Binary (.glb)** and tick **Selected Objects**. Include UVs, materials and any animation the object uses. Leave preview cameras, lights and comparison copies out of the selection.
- **Check the export.** Open a new, empty Blender scene, import the `.glb` and check that the textures show, the size is right and moving parts still turn around their hinges.

### 2. Put the files in one folder

Name the folder after the object, in lower case with underscores, for example `pepper_refiller`. Put in it:

- the `.blend` file (the editable source),
- the `.glb` file (what the game loads),
- any texture you drew yourself (the original sprite sheet does not need to be included),
- a `README.md` text file: the note below, filled in.

### 3. Fill in the note

Copy this into `README.md` and replace the examples with your object's details. It tells the developers how to connect the model to the game, so they don't have to guess.

```markdown
# Pepper spray refiller

- Name in game: pepper spray refiller
- Type: /obj/structure/reagent_dispensers/wall/peppertank
- Sprite: icons/obj/medical/chemical_tanks.dmi, state "pepper"
- Other looks the model covers: none (for a crate: open "crateopen", lock lights "securecrater" / "securecrateg")
- Moving parts: none (for a crate: the Lid object turns 90° around its back edge)
- Size: 0.68 m wide, 0.17 m deep, 0.65 m high
- Stands on: the wall (or: the floor, a table, the ceiling)
- Origin: centre of the back, on the wall
- My own additions: the sides, back and depth are my interpretation; the sprite shows only the front
- Made by: your name or nickname
```

### 4. Send it

Zip the folder and post it in `#contribution` on [Discord](https://discord.com/invite/3QYKDaWVX3). If you know GitHub, you can instead open a pull request that adds the folder under [godot/assets/models/](../../godot/assets/models/), next to the models of the same kind. A developer connects the model to the game and shows you how it looks in the station; expect a round or two of small fixes.

By sending a model you agree that it is published under the [CC BY-SA 3.0](../../LICENSE-ASSETS) licence, like the rest of the project's art. If you used anything made by someone else (a texture, a part of another model), say where it is from in the note.

Developers connect handed-in models as [adding-a-model.md](adding-a-model.md) describes.

## Check and adjust your model in the game

Once your model is connected, you can check it and fine-tune its size and position yourself, in the game, without editing any files. Do it in a game started from the map editor, as [Get into the game](#get-into-the-game) shows. On a public server the tools that change the world (spawn, delete, rotate, mount) are refused; changing a model's size and position works everywhere, because it only changes what your own game shows.

### Change a model's size and position

![The dev menu's Tools tab with the Altar of the Gods picked: the dev menu's title, the Tools tab, the crosshair on the altar, the Pick under crosshair button and the Scale and Offset sliders are marked 1 to 5](images/dev-tools/dev-menu-tools.png)

1. Press the `\` key (backslash) to open the dev menu; press it again to close it. **Tab** switches the mouse between the menu and the game, so you can look around while the menu stays open.
2. Open the **Tools** tab and scroll down to **Map models**.
3. Aim the crosshair at the model.
4. Click **Pick under crosshair**. The model's name appears under the button (here `altar_of_gods`).
5. Move the sliders. **Scale** makes the model bigger or smaller: 1.0 is the size it was connected with. **Offset x / y / z** moves it, in metres: x sideways, y up, z toward its front. Ctrl+click a slider to type an exact number.

The change shows at once, on every object that uses the model:

![The Altar of the Gods growing and shrinking as the Scale slider moves, then shifting sideways and up as the Offset sliders move](images/dev-tools/model-tuning.gif)

**Revert** brings back the values the model had when you picked it. **Save** writes your values into the game's model list (`assets/models/models.json` in the game's folder), so they stay after a restart. Your saved file stays on your computer, so put the values you settled on in your hand-in note (for example `Scale 1.15, offset y 0.1`) and the developers will copy them.

Above **Map models**, the **World things** section does the same for objects drawn as flat 2D pictures (items, blood, creatures): whether they stand up or lie flat, their size and their position.

### Spawn, turn and move objects

To see your model next to other objects, place it anywhere on the map:

![The dev menu's Spawn tab with a type selected: the Tool row, the type search, the selected type, the Amount, Dir and Stick settings and the placing buttons are marked 1 to 5](images/dev-tools/dev-menu-spawn.png)

1. **Tool** picks what a click on the map does. **spawn** places the selected object where you click. **delete** removes the object you click. **rotate** turns the object you click a quarter turn clockwise (Shift+click: the other way). **mount** moves something that hangs on a wall: click it, then click a wall face.
2. Search for an object by its name or type and pick it from the list. With a tool armed, Ctrl+click an object in the world to pick its type instead.
3. The selected object, with its picture and type.
4. **Amount** is how many to place, **Dir** the way it faces. **Stick** places it against the face you click: on top of a wall or window, beside it, or under a ceiling.
5. **Place with the mouse** arms the spawn tool: click the map to place the object. **At my feet** places it where you stand. Double-clicking a row in the list does the same.

Whatever you spawn, delete, turn or move this way lasts until the round ends. Lasting changes to a map are made in the map editor ([mapping guide](mapping-guide.md)).
