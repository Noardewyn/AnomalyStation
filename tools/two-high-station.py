#!/usr/bin/env python3
"""Make a one-level station map two levels high: build a level 2 over level 1 by rules.

    cp maps/map_files/MetaStation/MetaStation.as3dmap maps/map_files/MetaStation_Tall/MetaStation_Tall.as3dmap
    python -I tools/two-high-station.py maps/map_files/MetaStation_Tall/MetaStation_Tall.as3dmap [--tg ../tgstation]

This is how MetaStation Tall (maps/map_jsons/metastation_tall.json) was made. The map file must have one level; it is rewritten in
place with the new level's chunks appended. The rules, cell by cell
(level 1 is read, level 2 is written):

- space, space areas, the solars and exterior areas: nothing (the file's default, basic space, which keeps its own roof below);
- a wall or other closed turf: the same turf;
- maintenance, the gravity generator, the supermatter engine and its room, an airlock or firelock, and any room whose air is not the default (cold rooms, the
  telecomms servers, the gas chambers: tg's initial_gas_mix, found by flood fill from level 1's special floors): a wall
  like the walls around it (reinforced where most of them are), so those rooms stay one level high;
- a full-tile window outside those low areas: its blast door or shutters, then the same window (no grille), over open
  space, so the glass runs from floor to roof (the door listed first draws its open leaves over the glass, as on level 1);
- a blast door or shutters (with no airlock or firelock in its cell): the same over open space, tied to the same button by its id;
- the rest: open space whose roof is level 1's floor tile (the turf's `ceiling` var), with the wall-mounted status
  and AI displays moved up from level 1;
- an airlock's chamber (one or two cells between two doors on a line) stays low too, as a doorway does, so
  it cycles and vents as fast as before;
- open space left touching space on level 2 becomes a wall, so no room vents through it;
- the holodeck stays low, and its level 2 belongs to the area around it: tg's holodeck works on every turf of its area;
- over open space, level 1's thin (directional) windows again, and over a windoor a thin window on its edge like the thin windows beside
  it on that edge (reinforced when there are none), so the glass walls and the air between rooms run up to the roof.
"""
import argparse
import os
import re
import sys
from collections import Counter, deque

CHUNK = 32
LOW_AREAS = ("/maintenance", "/area/station/engineering/gravity_generator", "/area/station/engineering/supermatter")
OUTSIDE_AREAS = ("/area/space", "/area/station/solars", "/area/shuttle")
# Areas whose code works on all their turfs: level 2 over them is a wall of the area beside them.
OWN_LEVEL_AREAS = ("/area/station/holodeck",)
DEFAULT_GAS = "OPENTURF_DEFAULT_ATMOS"
MOVED_UP = ("/obj/machinery/status_display/ai", "/obj/machinery/status_display/evac", "/obj/machinery/status_display/supply")
# Machines that stand in a doorway and get a wall over them (windoors are thin and stay open above).
DOORS = ("/obj/machinery/door/airlock", "/obj/machinery/door/firedoor", "/obj/machinery/door/poddoor", "/obj/machinery/door/morgue")
# Blast doors and shutters close the whole height: the same one again on level 2 (its id ties it to the same button).
POD_DOORS = ("/obj/machinery/door/poddoor",)
# A thin window and a windoor: a border object on the edge its dir names.
THIN_WINDOW = re.compile(r"/obj/structure/window[\w/]*/spawner/directional/(north|south|east|west)$")
WINDOOR = re.compile(r"/obj/machinery/door/window[\w/]*/directional/(north|south|east|west)$")
# How far along its edge a windoor looks for a thin window to copy (a pair of windoors stands between the windows).
WINDOOR_REACH = 3
# Doors with a wall over them: a blast door in the same cell as one of these stays under that wall, or the air would pass round them up there.
HARD_DOORS = ("/obj/machinery/door/airlock", "/obj/machinery/door/firedoor", "/obj/machinery/door/morgue")


def split_members(text):
    """Split a tile's members on ' | ' outside strings, braces and parentheses (map-format.md 4.3)."""
    out, depth, quote, start, i = [], 0, None, 0, 0
    while i < len(text):
        c = text[i]
        if quote:
            if c == "\\":
                i += 1
            elif c == quote:
                quote = None
        elif c in "\"'":
            quote = c
        elif c in "{(":
            depth += 1
        elif c in "})":
            depth -= 1
        elif depth == 0 and text.startswith(" | ", i):
            out.append(text[start:i])
            start = i + 3
            i += 2
        i += 1
    out.append(text[start:])
    return out


def path_of(member):
    return member.split("{", 1)[0]


def is_a(path, prefix):
    return path == prefix or path.startswith(prefix + "/")


def gas_table(tg):
    """tg's initial_gas_mix of every turf type that sets one (a type block at column 0, the var indented under it)."""
    table, block = {}, None
    for root, _, files in os.walk(os.path.join(tg, "code")):
        for name in files:
            if not name.endswith(".dm"):
                continue
            with open(os.path.join(root, name), encoding="utf-8", errors="replace") as f:
                for line in f:
                    if line.startswith("/turf/"):
                        block = re.match(r"(/turf[\w/]*)", line).group(1).rstrip("/")
                    elif line[:1] not in ("\t", " ", "\n", "\r", "/", ""):
                        block = None
                    elif block:
                        m = re.match(r"\s+initial_gas_mix\s*=\s*(\S+)", line)
                        if m:
                            table[block] = m.group(1)
    return table


def gas_of(path, table):
    while path.count("/") > 1:
        if path in table:
            return table[path]
        path = path.rsplit("/", 1)[0]
    return DEFAULT_GAS


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("map")
    ap.add_argument("--tg", default=os.environ.get("ANOMALY_TG", "../tgstation"))
    args = ap.parse_args()

    with open(args.map, encoding="utf-8", newline="\n") as f:
        text = f.read()
    head, _, body = text.partition("\n\n")
    size = re.search(r"^size (\d+) (\d+) (\d+)$", head, re.M)
    w, h, levels = map(int, size.groups())
    if levels != 1:
        sys.exit(f"{args.map}: has {levels} levels; this makes a one-level map two levels high")
    default = re.search(r"^default (.*)$", head, re.M).group(1)

    tiles = {}
    for line in body.split("\n"):
        m = re.match(r"(\d+),(\d+): (.*)$", line)
        if m:
            tiles[(int(m.group(1)), int(m.group(2)))] = split_members(m.group(3))
    default_members = split_members(default)
    gases = gas_table(args.tg)

    def members(x, y):
        return tiles.get((x, y), default_members)

    def turf(x, y):
        return path_of(next(p for p in members(x, y) if p.startswith("/turf/")))

    def area(x, y):
        return path_of(members(x, y)[-1])

    def has(x, y, prefixes):
        return any(is_a(path_of(m), p) for m in members(x, y) for p in prefixes)

    def full_window(x, y):
        return any(is_a(p, "/obj/effect/spawner/structure/window") or (is_a(p, "/obj/structure/window") and "fulltile" in p)
                   for p in map(path_of, members(x, y)))

    def outside(x, y):
        return is_a(turf(x, y), "/turf/open/space") or any(is_a(area(x, y), a) for a in OUTSIDE_AREAS) or "exterior" in area(x, y)

    def blocks_air(x, y):
        return turf(x, y).startswith("/turf/closed") or full_window(x, y) or outside(x, y) \
            or has(x, y, ("/obj/machinery/door/airlock",)) \
            or any(is_a(p, "/obj/machinery/door/poddoor") and "preopen" not in p for p in map(path_of, members(x, y)))

    # Rooms of level 1 whose air is not the default: the cells joined by air to special floors, when those floors are
    # most of the room (a few decorative telecomms tiles in a lab leave it tall).
    special, seen = set(), set()
    for (x, y) in list(tiles):
        if (x, y) in seen or blocks_air(x, y) or gas_of(turf(x, y), gases) == DEFAULT_GAS:
            continue
        room, todo = [(x, y)], deque([(x, y)])
        seen.add((x, y))
        while todo:
            cx, cy = todo.popleft()
            for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                if 1 <= nx <= w and 1 <= ny <= h and (nx, ny) not in seen and not blocks_air(nx, ny):
                    seen.add((nx, ny))
                    room.append((nx, ny))
                    todo.append((nx, ny))
        if 2 * sum(gas_of(turf(cx, cy), gases) != DEFAULT_GAS for cx, cy in room) >= len(room):
            special.update(room)

    def door(x, y):
        return has(x, y, DOORS)

    def vestibule(x, y):
        """An airlock's chamber or a doorway's depth: on one axis a door within two cells each way, through open cells."""
        for dx, dy in ((1, 0), (0, 1)):
            cells, ends = 1, 0
            for sign in (1, -1):
                cx, cy = x, y
                for _ in range(2):
                    cx, cy = cx + sign * dx, cy + sign * dy
                    if door(cx, cy):
                        ends += 1
                        break
                    if turf(cx, cy).startswith("/turf/closed") or full_window(cx, cy):
                        break
                    cells += 1
            if ends == 2 and cells <= 2:
                return True
        return False

    def upper_glass(ms):
        """The cell's full-tile glass without its grille: a spawner's window (/obj/structure/window<kind>/fulltile, structure.dm), so no bars lie
        between the panes of the two levels."""
        out = []
        for m in ms:
            p = path_of(m)
            if is_a(p, "/obj/effect/spawner/structure/window"):
                out.append("/obj/structure/window" + p[len("/obj/effect/spawner/structure/window"):] + "/fulltile")
            elif is_a(p, "/obj/structure/window") and "fulltile" in p:
                out.append(m)
        return out

    def pod_doors(ms):
        return [m for m in ms if any(is_a(path_of(m), d) for d in POD_DOORS)]

    def thin_windows(x, y):
        """The cell's thin windows by the edge they stand on."""
        out = {}
        for m in members(x, y):
            found = THIN_WINDOW.match(path_of(m))
            if found:
                out[found.group(1)] = m
        return out

    def upper_thin(x, y):
        """Level 2's thin windows over the cell: its own, and one on each windoor's edge like the nearest thin window along that edge."""
        found = thin_windows(x, y)
        out = list(found.values())
        for m in members(x, y):
            door_edge = WINDOOR.match(path_of(m))
            if not door_edge or door_edge.group(1) in found:
                continue
            edge = door_edge.group(1)
            dx, dy = (1, 0) if edge in ("north", "south") else (0, 1)
            like = next((path_of(thin_windows(x + k * sign * dx, y + k * sign * dy)[edge]) for k in range(1, WINDOOR_REACH + 1) for sign in (1, -1)
                         if edge in thin_windows(x + k * sign * dx, y + k * sign * dy)), "/obj/structure/window/reinforced/spawner/directional/" + edge)
            found[edge] = like
            out.append(like)
        return out

    def wall_like_neighbours(x, y):
        found = Counter(turf(nx, ny) for nx in range(x - 1, x + 2) for ny in range(y - 1, y + 2)
                        if 1 <= nx <= w and 1 <= ny <= h and is_a(turf(nx, ny), "/turf/closed/wall"))
        return found.most_common(1)[0][0] if found else "/turf/closed/wall"

    beside = {}
    for (x, y), ms in tiles.items():
        a = path_of(ms[-1])
        if any(is_a(a, o) for o in OWN_LEVEL_AREAS):
            beside.setdefault(a, Counter()).update(
                path_of(members(nx, ny)[-1]) for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))
                if path_of(members(nx, ny)[-1]) != a)

    upper, kind, moved = {}, {}, Counter()
    for (x, y), ms in tiles.items():
        a, t = ms[-1], turf(x, y)
        if outside(x, y):
            continue
        if path_of(a) in beside:
            upper[(x, y)], kind[(x, y)] = [wall_like_neighbours(x, y), beside[path_of(a)].most_common(1)[0][0]], "wall"
        elif t.startswith("/turf/closed"):
            upper[(x, y)], kind[(x, y)] = [m for m in ms if m.startswith("/turf/")] + [a], "wall"
        elif full_window(x, y) and not any(s in path_of(a) for s in LOW_AREAS):
            space = "/turf/open/openspace" + ("/airless" if gas_of(t, gases) == "AIRLESS_ATMOS" else "")
            upper[(x, y)], kind[(x, y)] = pod_doors(ms) + upper_glass(ms) + [space, a], "glass"
        elif pod_doors(ms) and not has(x, y, HARD_DOORS) and not any(s in path_of(a) for s in LOW_AREAS) and (x, y) not in special:
            roof = f'/turf/open/openspace{{ceiling = "{t}"}}' if is_a(t, "/turf/open/floor") else "/turf/open/openspace"
            upper[(x, y)], kind[(x, y)] = pod_doors(ms) + [roof, a], "door"
        elif any(s in path_of(a) for s in LOW_AREAS) or door(x, y) or (x, y) in special or vestibule(x, y):
            upper[(x, y)], kind[(x, y)] = [wall_like_neighbours(x, y), a], "wall"
        else:
            roof = f'/turf/open/openspace{{ceiling = "{t}"}}' if is_a(t, "/turf/open/floor") else "/turf/open/openspace"
            up = [m for m in ms if any(is_a(path_of(m), p) for p in MOVED_UP)]
            upper[(x, y)], kind[(x, y)] = up + [roof, a], "open"

    # Seal level 2: open space beside space (or the map's edge) would vent the room below into it.
    sealed = 0
    for (x, y) in [c for c, k in kind.items() if k == "open"]:
        if any((nx, ny) not in upper for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))):
            upper[(x, y)], kind[(x, y)] = [wall_like_neighbours(x, y), tiles[(x, y)][-1]], "wall"
            sealed += 1
    for (x, y) in [c for c, k in kind.items() if k == "open"]:
        up = upper[(x, y)][:-2]
        if up:
            tiles[(x, y)] = [m for m in tiles[(x, y)] if m not in up]
            moved.update(path_of(m).split("/directional")[0] for m in up)

    thin = Counter()
    for (x, y) in [c for c, k in kind.items() if k in ("open", "door")]:
        up = upper_thin(x, y)
        if up:
            upper[(x, y)] = up + upper[(x, y)]
            thin.update(path_of(m).split("/spawner")[0] for m in up)

    def chunks(cells, z):
        out = []
        for cy in range(1, h + 1, CHUNK):
            for cx in range(1, w + 1, CHUNK):
                lines = [f"{x},{y}: {' | '.join(cells[(x, y)])}"
                         for y in range(min(cy + CHUNK - 1, h), cy - 1, -1) for x in range(cx, min(cx + CHUNK - 1, w) + 1)
                         if (x, y) in cells and cells[(x, y)] != default_members]
                if lines:
                    out.append(f"[chunk {cx} {cy} {z}]\n" + "\n".join(lines))
        return out

    head = head.replace(size.group(0), f"size {w} {h} 2")
    with open(args.map, "w", encoding="utf-8", newline="\n") as f:
        f.write(head + "\n\n" + "\n\n".join(chunks(tiles, 1) + chunks(upper, 2)) + "\n")

    print(f"level 2: {dict(Counter(kind.values()))}, sealed beside space {sealed}, special-air cells kept low {len(special)}, moved up {dict(moved)}, thin windows {sum(thin.values())}")


if __name__ == "__main__":
    main()
