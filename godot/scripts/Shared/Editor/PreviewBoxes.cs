using System.Linq;

namespace Anomaly.Client.Shared.Editor;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// A box of the view's world (metres: x east, y up, z south) whose surfaces are drawn in the preview's blue (docs/ai/specs/map-editor.md 5.9):
/// a turf's (the floors' and the walls' materials take it) or a thing's (every other material).
/// </summary>
public readonly record struct PreviewBox(float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ, bool Turf)
{
    /// <summary>The least box that holds this one and <paramref name="other"/>.</summary>
    public PreviewBox With(PreviewBox other) => new(Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY), Math.Min(MinZ, other.MinZ),
        Math.Max(MaxX, other.MaxX), Math.Max(MaxY, other.MaxY), Math.Max(MaxZ, other.MaxZ), Turf);
}

/// <summary>
/// The boxes of what the map editor previews, from what the view already knows of each thing: the shapes a click is tested against. The shaders ask
/// with the point a surface is lit at (light_grid.gdshaderinc, anomaly_previewed): its own place for a solid, and the place it stands at for a picture
/// turned to the eye, whose box is therefore a small one around that place.
/// </summary>
public static class PreviewBoxes
{
    /// <summary>The most boxes the view takes (the shaders' list); a preview is at most 48 tiles (GameScene.Editor).</summary>
    public const int Most = 128;

    private const float Skin = 0.02f; // metres a solid's box is grown by: a face on the box's own side is inside
    private const float Stand = 0.02f; // half the box around the place a picture stands at
    private const float Layer = 0.01f; // half the height of a lying picture's box: its own layer of the floor's stack, not the things that stand on the tile
    private const float Edge = 0.001f; // metres a turf's box reaches past its tile: its own faces, and next to nothing of the tiles beside it
    private const float OverTop = 0.03f; // a wall's top with nothing over it stands 2 cm over the wall's height (turf_kit.gdshader)

    /// <summary>The box of one shape of a thing.</summary>
    public static PreviewBox Of(PickShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        float floor = TileSpace.WorldY(shape.TileZ);
        float east = (float)shape.East, north = (float)shape.North, up = floor + (float)shape.Up;
        return shape.Kind switch
        {
            PickShapeKind.Standing => new PreviewBox(east - Stand, up - Stand, -north - Stand, east + Stand, up + Stand, -north + Stand, false),
            PickShapeKind.Flat => new PreviewBox(east + (float)shape.Rect.Left, up - Layer, -(north + (float)shape.Rect.Top), east + (float)shape.Rect.Right, up + Layer, -(north + (float)shape.Rect.Bottom), false),
            _ => new PreviewBox((float)shape.MinEast - Skin, floor + (float)shape.MinUp - Skin, -(float)shape.MaxNorth - Skin,
                (float)shape.MaxEast + Skin, floor + (float)shape.MaxUp + Skin, -(float)shape.MinNorth + Skin, false),
        };
    }

    /// <summary>
    /// Adds one box per previewed thing: the box that holds every shape of it (a door's panels, a model's pieces) among <paramref name="shapes"/>.
    /// Stops at <see cref="Most"/> boxes in <paramref name="into"/>.
    /// </summary>
    public static void AddThings(IReadOnlyList<PickShape> shapes, Func<long, bool> previewed, List<PreviewBox> into)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(previewed);
        ArgumentNullException.ThrowIfNull(into);
        var places = new Dictionary<long, int>();
        foreach (PickShape shape in shapes)
        {
            if (!previewed(shape.EntityId))
                continue;
            PreviewBox box = Of(shape);
            if (places.TryGetValue(shape.EntityId, out int at))
                into[at] = into[at].With(box);
            else if (into.Count < Most)
            {
                places[shape.EntityId] = into.Count;
                into.Add(box);
            }
        }
    }

    /// <summary>
    /// The boxes of whole tiles, floor to the level's top, that hold these tiles and no other (a shuttle shown at its dock, drawn see-through):
    /// each row's runs of tiles side by side, a run joined with the same run of the rows next to it. Stops at <see cref="Most"/> boxes.
    /// </summary>
    public static List<PreviewBox> OfTiles(IEnumerable<(int X, int Y, int Z)> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        var runs = new List<(int Z, int Y, int X0, int X1)>();
        foreach (var row in tiles.Distinct().GroupBy(t => (t.Z, t.Y)).OrderBy(g => g.Key.Z).ThenBy(g => g.Key.Y))
        {
            int[] xs = row.Select(t => t.X).OrderBy(x => x).ToArray();
            for (int i = 0, start = 0; i < xs.Length; i++)
            {
                if (i + 1 == xs.Length || xs[i + 1] != xs[i] + 1)
                {
                    runs.Add((row.Key.Z, row.Key.Y, xs[start], xs[i]));
                    start = i + 1;
                }
            }
        }
        var boxes = new List<PreviewBox>();
        var open = new Dictionary<(int Z, int X0, int X1), (int Y0, int Y1)>(); // a run of the row before, grown north as the rows repeat it
        void Close((int Z, int X0, int X1) key, (int Y0, int Y1) ys)
        {
            if (boxes.Count >= Most)
                return;
            float floor = TileSpace.WorldY(key.Z), west = (key.X0 - 1) * TileSpace.TileSize, east = key.X1 * TileSpace.TileSize;
            boxes.Add(new PreviewBox(west - Edge, floor - Skin, -(ys.Y1 * TileSpace.TileSize) - Edge, east + Edge, floor + TileSpace.LevelHeight + OverTop + Skin,
                -((ys.Y0 - 1) * TileSpace.TileSize) + Edge, true));
        }
        foreach ((int z, int y, int x0, int x1) in runs)
        {
            if (open.TryGetValue((z, x0, x1), out var ys) && ys.Y1 == y - 1)
            {
                open[(z, x0, x1)] = (ys.Y0, y);
                continue;
            }
            if (open.Remove((z, x0, x1), out ys))
                Close((z, x0, x1), ys);
            open[(z, x0, x1)] = (y, y);
        }
        foreach (var run in open)
            Close(run.Key, run.Value);
        return boxes;
    }

    /// <summary>The box of a previewed turf of tile (x, y) of level z: the tile's whole block for a wall (<paramref name="closed"/>), the floor's plane for a floor.</summary>
    public static PreviewBox OfTurf(int x, int y, int z, bool closed)
    {
        float floor = TileSpace.WorldY(z), west = (x - 1) * TileSpace.TileSize, south = -(y - 1) * TileSpace.TileSize;
        return new PreviewBox(west - Edge, floor - (closed ? Edge : Layer), south - TileSpace.TileSize - Edge,
            west + TileSpace.TileSize + Edge, floor + (closed ? TileSpace.LevelHeight + OverTop : Layer), south + Edge, true);
    }
}
