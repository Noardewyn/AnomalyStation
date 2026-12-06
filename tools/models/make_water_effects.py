"""Writes godot/assets/models/station_props/bathroom/water_effects.glb: the water surfaces the bathroom models do not carry, drawn by the
client's water shader (models.json, "shader": "water"), in the frames of the models they go with (metres, looking south, +Z, back on the wall).

- "Shower floor splash": a disc on the floor under the wall shower's spray (wall_shower.glb, shower_water.glb), where its drops land: tg's
  running shower ("water" overlay, shower.dm update_overlays) shows splash rings there.
- "Basin water": the water a running tap leaves in the washbasin (washbasin.glb), an ellipse at the drain. Its node's origin is the drain,
  hidden under the drain flange at rest; the catalog grows it (openScale) and lifts it (move) while the sink runs, and lets it drain after.

Plain colours, no texture: the shader draws the drops. Run: python tools/models/make_water_effects.py
"""
import json, math, struct, os

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
SEGMENTS = 24


def disc(cx, y, cz, rx, rz):
    """A flat ellipse facing up, both sides (centre, then the rim), as positions, normals and indices."""
    pos = [(cx, y, cz)] + [(cx + rx * math.cos(2 * math.pi * i / SEGMENTS), y, cz + rz * math.sin(2 * math.pi * i / SEGMENTS)) for i in range(SEGMENTS)]
    idx = []
    for i in range(SEGMENTS):
        a, b = 1 + i, 1 + (i + 1) % SEGMENTS
        idx += [0, b, a]  # counter-clockwise seen from above (glTF's front)
    return pos, [(0.0, 1.0, 0.0)] * len(pos), idx


# name, node translation (the pivot), mesh in the node's frame, material
SURFACES = [
    ("Shower floor splash", (0.0, 0.0, 0.0), disc(0.0, 0.004, 0.30, 0.34, 0.34), ("Floor splash", [0.6, 0.8, 0.95, 0.4])),
    ("Basin water", (0.0, 0.745, 0.03), disc(0.0, 0.0, 0.0, 0.018, 0.0135), ("Basin water", [0.18, 0.65, 0.79, 0.6])),
]

bin_ = bytearray()
views, accessors, nodes, meshes, materials = [], [], [], [], []


def add(data, kind, count, target, extra=None):
    views.append({"buffer": 0, "byteOffset": len(bin_), "byteLength": len(data), "target": target})
    bin_.extend(data)
    bin_.extend(b"\0" * (-len(bin_) % 4))
    accessors.append({"bufferView": len(views) - 1, "componentType": 5126 if kind != "SCALAR" else 5123, "count": count, "type": kind, **(extra or {})})
    return len(accessors) - 1


for name, origin, (pos, nrm, idx), (mat, colour) in SURFACES:
    lo = [min(p[k] for p in pos) for k in range(3)]
    hi = [max(p[k] for p in pos) for k in range(3)]
    p = add(b"".join(struct.pack("<3f", *v) for v in pos), "VEC3", len(pos), 34962, {"min": lo, "max": hi})
    n = add(b"".join(struct.pack("<3f", *v) for v in nrm), "VEC3", len(nrm), 34962)
    i = add(b"".join(struct.pack("<H", v) for v in idx), "SCALAR", len(idx), 34963)
    materials.append({"name": mat, "alphaMode": "BLEND", "doubleSided": True,
                      "pbrMetallicRoughness": {"baseColorFactor": colour, "metallicFactor": 0.0, "roughnessFactor": 0.2}})
    meshes.append({"name": name, "primitives": [{"attributes": {"POSITION": p, "NORMAL": n}, "indices": i, "material": len(materials) - 1}]})
    nodes.append({"name": name, "mesh": len(meshes) - 1, **({"translation": list(origin)} if origin != (0.0, 0.0, 0.0) else {})})

gltf = {
    "asset": {"version": "2.0", "generator": "Anomaly Station tools/models/make_water_effects.py"},
    "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}],
    "nodes": nodes, "meshes": meshes, "materials": materials,
    "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(bin_)}],
}
js = json.dumps(gltf, separators=(",", ":")).encode()
js += b" " * (-len(js) % 4)
out = os.path.join(ROOT, "godot", "assets", "models", "station_props", "bathroom", "water_effects.glb")
with open(out, "wb") as f:
    f.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(js) + 8 + len(bin_)))
    f.write(struct.pack("<I4s", len(js), b"JSON"))
    f.write(js)
    f.write(struct.pack("<I4s", len(bin_), b"BIN\0"))
    f.write(bin_)
print("wrote", out)
