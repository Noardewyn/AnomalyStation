using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too). Package 6b (docs/ai/specs/ui-overhaul.md section 21):
// the zone painter's edits of one frame's map. A painted pixel is one the picture draws (its alpha at least BillboardMath.PickAlpha, the
// "opaque" grid below); a clear pixel cannot be painted. Grids are top-down, row-major, like AuthoredZoneMap's cells.

/// <summary>The zone painter's edits on one frame.</summary>
public static class ZonePainting
{
    /// <summary>The zone a mirrored frame takes for <paramref name="zone"/>: the left and right limbs swap (tg's arms 3 and 4, legs 5 and 6).</summary>
    public static byte Mirrored(byte zone) => zone switch
    {
        3 => 4,
        4 => 3,
        5 => 6,
        6 => 5,
        _ => zone,
    };

    /// <summary>The opaque pixels of a picture: alpha at least <see cref="BillboardMath.PickAlpha"/>, top-down row-major.</summary>
    public static bool[] OpaqueOf(Raster image)
    {
        var opaque = new bool[image.Width * image.Height];
        for (int i = 0; i < opaque.Length; i++)
            opaque[i] = image.Pixels[i * 4 + 3] >= BillboardMath.PickAlpha;
        return opaque;
    }

    /// <summary>Paints one pixel with <paramref name="zone"/> when it is opaque; false when it was not changed (clear, outside, or already that zone).</summary>
    public static bool Paint(AuthoredZoneMap map, bool[] opaque, int col, int row, byte zone)
    {
        if (!Inside(map, col, row) || !opaque[row * map.Width + col] || map.TopDown(col, row) == zone)
            return false;
        map.SetTopDown(col, row, zone);
        return true;
    }

    /// <summary>
    /// Fill: the connected pixels (4-neighbours) that are opaque and hold the same zone as (<paramref name="col"/>, <paramref name="row"/>) take
    /// <paramref name="zone"/>. Returns how many changed (0 for a clear pixel or the same zone).
    /// </summary>
    public static int Fill(AuthoredZoneMap map, bool[] opaque, int col, int row, byte zone)
    {
        if (!Inside(map, col, row) || !opaque[row * map.Width + col])
            return 0;
        byte from = map.TopDown(col, row);
        if (from == zone)
            return 0;
        var queue = new Queue<(int Col, int Row)>();
        var seen = new bool[map.Width * map.Height];
        queue.Enqueue((col, row));
        seen[row * map.Width + col] = true;
        int changed = 0;
        while (queue.Count > 0)
        {
            (int x, int y) = queue.Dequeue();
            map.SetTopDown(x, y, zone);
            changed++;
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, ny = y + dy;
                if (!Inside(map, nx, ny) || seen[ny * map.Width + nx] || !opaque[ny * map.Width + nx] || map.TopDown(nx, ny) != from)
                    continue;
                seen[ny * map.Width + nx] = true;
                queue.Enqueue((nx, ny));
            }
        }
        return changed;
    }

    /// <summary>
    /// Copy from east, mirrored (the west frame only): each opaque pixel of <paramref name="west"/> takes the east frame's pixel at the mirrored column,
    /// its zone swapped left for right (<see cref="Mirrored"/>); the other pixels are cleared. The frames must be the same size.
    /// </summary>
    public static void MirrorFromEast(AuthoredZoneMap west, bool[] westOpaque, AuthoredZoneMap east)
    {
        if (west.Width != east.Width || west.Height != east.Height)
            throw new ArgumentException("the east frame is the west frame's size");
        for (int row = 0; row < west.Height; row++)
            for (int col = 0; col < west.Width; col++)
                west.SetTopDown(col, row, westOpaque[row * west.Width + col] ? Mirrored(east.TopDown(west.Width - 1 - col, row)) : (byte)0);
    }

    /// <summary>Clears every pixel of the frame.</summary>
    public static void Clear(AuthoredZoneMap map)
    {
        for (int row = 0; row < map.Height; row++)
            for (int col = 0; col < map.Width; col++)
                map.SetTopDown(col, row, 0);
    }

    /// <summary>The painted opaque pixels and the opaque pixels of a frame (the painter's count line).</summary>
    public static (int Painted, int Opaque) Counts(AuthoredZoneMap map, bool[] opaque)
    {
        int painted = 0, total = 0;
        for (int row = 0; row < map.Height; row++)
            for (int col = 0; col < map.Width; col++)
            {
                if (!opaque[row * map.Width + col])
                    continue;
                total++;
                if (map.TopDown(col, row) != 0)
                    painted++;
            }
        return (painted, total);
    }

    private static bool Inside(AuthoredZoneMap map, int col, int row) => col >= 0 && col < map.Width && row >= 0 && row < map.Height;
}

/// <summary>The zone painter's undo steps of one frame: a few dozen snapshots of its zones, the newest last.</summary>
public sealed class ZoneHistory
{
    /// <summary>How many steps are kept.</summary>
    public const int Limit = 40;

    private readonly List<byte[]> _steps = new();

    /// <summary>How many steps can be undone.</summary>
    public int Count => _steps.Count;

    /// <summary>Records the zones as they were before a change (the oldest step goes when the limit is reached).</summary>
    public void Record(byte[] before)
    {
        _steps.Add(before);
        if (_steps.Count > Limit)
            _steps.RemoveAt(0);
    }

    /// <summary>The zones before the newest step, which is taken off; null when there is none.</summary>
    public byte[] Undo()
    {
        if (_steps.Count == 0)
            return null;
        byte[] before = _steps[^1];
        _steps.RemoveAt(_steps.Count - 1);
        return before;
    }
}
