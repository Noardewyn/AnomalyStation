using System.Linq;
using Anomaly.Core.Motion;

namespace Anomaly.Protocol;

// Version 110 (MessagesV110.cs): a growth MapGrid. The world grew in the round (tg's add_new_zlevel, increase_max_x/y); the replica lays the
// cells it holds out for the new size, untouched, and takes the new cells from the message, as a join's MapGrid gives them. Nothing else it
// holds is reset: not the entities, the windows, the menus, the sounds, the guesses of the predicted movement. MapGrown is raised with the
// next Delta's events (before its spawns), once that Delta has added the appearances the new cells name.

public sealed partial class ReplicaWorld
{
    private MapGrowth? _grownPending;

    /// <summary>
    /// Raised once after the map grew (a growth MapGrid, version 110), with the events of the Delta that follows it and before its
    /// spawns: the renderers grow their own tables and build the new cells. <see cref="Map"/> already has the new size.
    /// </summary>
    public event Action<MapGrowth> MapGrown;

    private void Grow(MapGrid grid)
    {
        MapGrid old = _map ?? throw Bad("a map growth before the map");
        if (grid.GrownFromWidth != old.Width || grid.GrownFromHeight != old.Height || grid.GrownFromLevels != old.Levels)
            throw Bad("a map growth from " + grid.GrownFromWidth + "x" + grid.GrownFromHeight + "x" + grid.GrownFromLevels
                + ", the replica holds " + old.Width + "x" + old.Height + "x" + old.Levels);
        if (_hasSnapshot && grid.Tick <= _tick)
            throw Bad("a map growth of tick " + grid.Tick + " arrives after tick " + _tick);
        int sent = grid.SentCellCount;

        // The message first, whole, so a bad one leaves the replica as it was.
        if (grid.TurfTypes.Count < _turfTypes.Count || grid.TurfTypes.Count > Limits.MaxTurfTypeEntries)
            throw Bad("a map growth's turf type table does not extend the replica's");
        for (int i = 0; i < _turfTypes.Count; i++)
            if (grid.TurfTypes[i] != _turfTypes[i])
                throw Bad("a map growth's turf type table does not extend the replica's");
        if (grid.BaseLights.Count < _baseLights.Count || grid.BaseLights.Count > Limits.MaxBaseLightEntries)
            throw Bad("a map growth's base-light table does not extend the replica's");
        if (grid.GasKinds.Count < _gasKinds.Count || grid.GasKinds.Count > Limits.MaxGasKinds)
            throw Bad("a map growth's gas kinds table does not extend the replica's");
        byte[] solid = grid.SolidBits ?? Array.Empty<byte>();
        if (solid.Length != 0 && solid.Length != (sent + 7) / 8)
            throw Bad("a map growth's solidity bits are " + solid.Length + " bytes, its cells need " + (sent + 7) / 8);
        ushort[] types, bases;
        byte[] flags;
        try
        {
            types = grid.ExpandCells();
            flags = grid.FlagRuns.Count == 0 ? new byte[sent] : grid.ExpandFlags();
            bases = grid.BaseLightRuns.Count == 0 ? new ushort[sent] : grid.ExpandBaseLights();
        }
        catch (InvalidOperationException e)
        {
            throw Bad(e.Message);
        }
        foreach (byte f in flags)
            if ((f & ~CellFlags.All) != 0)
                throw Bad("a map cell flags byte sets bits that are not defined");
        foreach (ushort index in bases)
            if (index > grid.BaseLights.Count)
                throw Bad("a map base-light index outside the table");
        uint[] looks = null;
        uint maxLook = 0;
        if (grid.AppearanceRuns.Count > 0)
        {
            looks = new uint[sent];
            long next = 0;
            foreach (TurfRun run in grid.AppearanceRuns)
            {
                if (run.Count < 1 || run.Count > sent - next || run.TypeIndex < 0 || run.TypeIndex > Limits.MaxAppearanceTableEntries)
                    throw Bad("a map appearance run does not fit the map");
                Array.Fill(looks, (uint)run.TypeIndex, (int)next, run.Count);
                next += run.Count;
                maxLook = Math.Max(maxLook, (uint)run.TypeIndex);
            }
            if (next != sent)
                throw Bad("the map appearance runs cover " + next + " of " + sent + " cells");
        }
        foreach (CellGasChange c in grid.GasCells) CheckNewCell(grid, c.X, c.Y, c.Z);
        foreach (TurfLightChange c in grid.TurfLights) CheckNewCell(grid, c.X, c.Y, c.Z);
        foreach (CeilingChange c in grid.Ceilings) CheckNewCell(grid, c.X, c.Y, c.Z);

        // Then the cells: the held ones laid out for the new size, the new ones from the message in cell order.
        var growth = new MapGrowth(old.Width, old.Height, old.Levels, grid.Width, grid.Height, grid.Levels);
        int[] fresh = growth.NewCells().ToArray();
        int cells = grid.CellCount;
        _solid = growth.RelayBits(_solid) ?? new byte[(cells + 7) / 8];
        for (int k = 0; k < solid.Length * 8 && k < sent; k++)
            if ((solid[k >> 3] & (1 << (k & 7))) != 0)
                _solid[fresh[k] >> 3] |= (byte)(1 << (fresh[k] & 7));
        if (_turfAppearance != null || looks != null)
        {
            _turfAppearance = growth.Relay(_turfAppearance) ?? new uint[cells];
            if (looks != null)
                for (int k = 0; k < sent; k++) _turfAppearance[fresh[k]] = looks[k];
            _maxTurfAppearance = Math.Max(_maxTurfAppearance, maxLook);
        }
        _flags = growth.Relay(_flags) ?? new byte[cells];
        _baseLightCells = growth.Relay(_baseLightCells) ?? new ushort[cells];
        _turfTypeCells = growth.Relay(_turfTypeCells) ?? new int[cells];
        for (int k = 0; k < sent; k++)
        {
            _flags[fresh[k]] = flags[k];
            _baseLightCells[fresh[k]] = bases[k];
            _turfTypeCells[fresh[k]] = types[k];
        }
        _turfTypes.Clear();
        _turfTypes.AddRange(grid.TurfTypes);
        _baseLights.Clear();
        _baseLights.AddRange(grid.BaseLights);
        _gasKinds.Clear();
        _gasKinds.AddRange(grid.GasKinds);
        growth.Rekey(_gasCells);
        growth.Rekey(_airflow);
        growth.Rekey(_airflowVents);
        growth.Rekey(_passableGuess);
        growth.Rekey(_solidGuess);

        // The map the replica holds now: the new size, the levels' traits as the message has them, the old look and wall height.
        _map = new MapGrid
        {
            Tick = grid.Tick, Width = grid.Width, Height = grid.Height, Levels = grid.Levels,
            Look = old.Look, WallHeightMillimetres = old.WallHeightMillimetres,
        };
        _map.NoParallaxLevels.AddRange(grid.NoParallaxLevels);
        _map.LinkedBelowLevels.AddRange(grid.LinkedBelowLevels);
        foreach (CellGasChange c in grid.GasCells) SetGas(c);
        foreach (TurfLightChange c in grid.TurfLights) SetTurfLight(c);
        foreach (CeilingChange c in grid.Ceilings)
        {
            if (!c.State.Exists) continue;
            _ceilings[(c.X, c.Y, c.Z)] = c.State;
            _ceilingLooks[(c.X, c.Y, c.Z)] = c.Look;
        }
        FillHeldMap(_map);

        _grownPending = _grownPending is MapGrowth earlier
            ? growth with { OldWidth = earlier.OldWidth, OldHeight = earlier.OldHeight, OldLevels = earlier.OldLevels }
            : growth;
    }

    // A cell a growth sends must be new: inside the new map, outside the box the replica holds.
    private static void CheckNewCell(MapGrid grid, int x, int y, int z)
    {
        if (x < 1 || y < 1 || z < 1 || x > grid.Width || y > grid.Height || z > grid.Levels || grid.WasHeld(x, y, z))
            throw Bad("a map growth sends the cell " + x + "," + y + "," + z + ", which is not a new one");
    }

    // The MapGrid the replica's Map gives after a growth: every cell as the replica holds it now, in a join's form.
    private void FillHeldMap(MapGrid map)
    {
        map.TurfTypes.AddRange(_turfTypes);
        AddRuns(map.Runs, _turfTypeCells.Length, i => _turfTypeCells[i]);
        if (_turfAppearance != null) AddRuns(map.AppearanceRuns, _turfAppearance.Length, i => (int)_turfAppearance[i]);
        map.SolidBits = (byte[])_solid.Clone();
        AddRuns(map.FlagRuns, _flags.Length, i => _flags[i]);
        map.BaseLights.AddRange(_baseLights);
        AddRuns(map.BaseLightRuns, _baseLightCells.Length, i => _baseLightCells[i]);
        map.Starlight = _starlight;
        map.GasKinds.AddRange(_gasKinds);
        map.GasCells.AddRange(GasCells.OrderBy(c => c.Z).ThenBy(c => c.Y).ThenBy(c => c.X).Select(c => new CellGasChange(c.X, c.Y, c.Z, c.Gases)));
        foreach (var c in _ceilings.OrderBy(e => e.Key.Item3).ThenBy(e => e.Key.Item2).ThenBy(e => e.Key.Item1))
            map.Ceilings.Add(new CeilingChange(c.Key.Item1, c.Key.Item2, c.Key.Item3, c.Value, _ceilingLooks.GetValueOrDefault(c.Key)));
        map.TurfLights.AddRange(TurfLights.OrderBy(c => c.Z).ThenBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Ceiling));
    }

    private static void AddRuns(List<TurfRun> runs, int count, Func<int, int> valueAt)
    {
        int start = 0;
        for (int i = 1; i <= count; i++)
        {
            if (i < count && valueAt(i) == valueAt(start)) continue;
            runs.Add(new TurfRun(i - start, valueAt(start)));
            start = i;
        }
    }

    private void RaiseMapGrown()
    {
        if (_grownPending is not MapGrowth growth) return;
        _grownPending = null;
        MapGrown?.Invoke(growth);
    }
}
