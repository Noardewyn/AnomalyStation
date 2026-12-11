using System.Linq;

namespace Anomaly.Protocol;

// Protocol version 110 (docs/ai/specs/protocol.md section 114; the codec: the MapGrid header in Codec.cs).
// - A MapGrid may grow the map a client already holds. The world grows in a round when tg adds a level (SSmapping.add_new_zlevel: an
//   admin's Load Away Mission, mapping.dm) or loads a map wider or longer than the world (world.increase_max_x, increase_max_y). The
//   server then sends every joined client a growth MapGrid before the Delta of that tick: its GrownFrom size is the map the client holds,
//   its runs, solidity bits and cell lists cover only the cells outside that box (in the map's cell order, x fastest, then y, then z),
//   and its tables (turf types, base lights, gas kinds) and level lists are whole. The cells the client holds are not sent again and
//   keep their state. A join's MapGrid is whole: its GrownFrom size is zero.

public sealed partial class MapGrid
{
    /// <summary>Version 110: the width of the map a growth MapGrid grows (0 for a whole map).</summary>
    public int GrownFromWidth { get; set; }

    /// <summary>Version 110: the height of the map a growth MapGrid grows (0 for a whole map).</summary>
    public int GrownFromHeight { get; set; }

    /// <summary>Version 110: the level count of the map a growth MapGrid grows (0 for a whole map).</summary>
    public int GrownFromLevels { get; set; }

    /// <summary>Version 110: true for a MapGrid that grows the map a client holds rather than replacing it.</summary>
    public bool IsGrowth => GrownFromLevels > 0;

    /// <summary>
    /// The cells this message's runs, bits and cell lists cover: every cell (<see cref="CellCount"/>) for a whole map, the cells outside
    /// the <see cref="GrownFromWidth"/> by <see cref="GrownFromHeight"/> by <see cref="GrownFromLevels"/> box for a growth.
    /// </summary>
    public int SentCellCount => CellCount - GrownFromWidth * GrownFromHeight * GrownFromLevels;

    /// <summary>Whether a growth MapGrid leaves the cell (x, y, z) out: the client holds it already. False for every cell of a whole map.</summary>
    public bool WasHeld(int x, int y, int z) => x <= GrownFromWidth && y <= GrownFromHeight && z <= GrownFromLevels;
}

/// <summary>
/// Version 110: the map a replica holds grew (<see cref="ReplicaWorld.MapGrown"/>): its old size and its new one. The cells of the old
/// box kept their state; the others are new.
/// </summary>
public readonly record struct MapGrowth(int OldWidth, int OldHeight, int OldLevels, int Width, int Height, int Levels)
{
    /// <summary>Whether the cell (x, y, z) is new: outside the old box and inside the new map.</summary>
    public bool IsNew(int x, int y, int z) => x >= 1 && y >= 1 && z >= 1 && x <= Width && y <= Height && z <= Levels
        && (x > OldWidth || y > OldHeight || z > OldLevels);

    /// <summary>Whether the width or the height changed, so every cell index (x fastest, then y, then z) moved; only levels added keep them.</summary>
    public bool Relaid => Width != OldWidth || Height != OldHeight;

    /// <summary>The index in the new map of the old map's cell index <paramref name="oldIndex"/>.</summary>
    public int Relocate(int oldIndex)
    {
        if (!Relaid) return oldIndex;
        int x = oldIndex % OldWidth, rest = oldIndex / OldWidth, y = rest % OldHeight, z = rest / OldHeight;
        return x + y * Width + z * Width * Height;
    }

    /// <summary>
    /// A per-cell array of the old map laid out for the new one: every old cell at its new index, the new cells
    /// <paramref name="fill"/>. Null stays null.
    /// </summary>
    public T[] Relay<T>(T[] old, T fill = default)
    {
        if (old == null) return null;
        var cells = new T[Width * Height * Levels];
        if (!EqualityComparer<T>.Default.Equals(fill, default)) Array.Fill(cells, fill);
        if (!Relaid)
        {
            Array.Copy(old, cells, Math.Min(old.Length, cells.Length));
            return cells;
        }
        for (int z = 0; z < OldLevels; z++)
            for (int y = 0; y < OldHeight; y++)
                Array.Copy(old, (z * OldHeight + y) * OldWidth, cells, (z * Height + y) * Width, OldWidth);
        return cells;
    }

    /// <summary>A bit per cell (bit <c>i % 8</c> of byte <c>i / 8</c>) of the old map laid out for the new one, the new cells clear.</summary>
    public byte[] RelayBits(byte[] old)
    {
        if (old == null) return null;
        int oldCells = OldWidth * OldHeight * OldLevels;
        var bits = new byte[(Width * Height * Levels + 7) / 8];
        for (int i = 0; i < oldCells && i / 8 < old.Length; i++)
        {
            if ((old[i >> 3] & (1 << (i & 7))) == 0) continue;
            int j = Relocate(i);
            bits[j >> 3] |= (byte)(1 << (j & 7));
        }
        return bits;
    }

    /// <summary>A map from cell index to a value, its keys moved to the new map's indexes (nothing to do when only levels were added).</summary>
    public void Rekey<T>(Dictionary<int, T> cells)
    {
        if (!Relaid || cells.Count == 0) return;
        KeyValuePair<int, T>[] entries = cells.ToArray();
        cells.Clear();
        foreach (KeyValuePair<int, T> entry in entries)
            cells[Relocate(entry.Key)] = entry.Value;
    }

    /// <summary>The new cells' indexes in the new map, in cell order: the order of a growth MapGrid's runs and bits.</summary>
    public IEnumerable<int> NewCells()
    {
        int i = 0;
        for (int z = 1; z <= Levels; z++)
            for (int y = 1; y <= Height; y++)
                for (int x = 1; x <= Width; x++, i++)
                    if (z > OldLevels || y > OldHeight || x > OldWidth)
                        yield return i;
    }
}
