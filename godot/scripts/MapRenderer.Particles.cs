using System.Linq;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Play;
using Anomaly.Client.Shared.World;
using Anomaly.Protocol;

namespace Anomaly.Client;

// DV687 (protocol versions 99 and 102): the BYOND particles of the things the map renderer draws (a coffee maker's and a stove's steam, a
// pollinating tray's pollen, the gravity field's motes, the stink lines of food left out) and of the turfs (the acid eating a floor, a
// burning wall, a bile splash, a micromissile's impact): tg's particle holders sit in their parent's vis_contents, which the server
// flattens into its picture, so a picture carrying a set gets an emitter at its middle. The entity layer draws the sets of the things it
// draws (EntityLayer.UpdateParticles). Read once a server tick.
public partial class MapRenderer
{
    /// <summary>A turf's particles spawn this far over its floor (metres): a holder on a floor bubbles up from it.</summary>
    private const float TurfParticleLift = 0.5f;

    private readonly ParticleSources _particleSources = new();
    private readonly Dictionary<long, ParticleGroup> _propParticles = new();
    private readonly Dictionary<(int X, int Y, int Z), ParticleGroup> _turfParticles = new();
    private readonly HashSet<(int X, int Y, int Z)> _particleCells = new();
    private readonly List<long> _particleGone = new();
    private Node3D _particleRoot;
    private bool _particleCellsFound;
    private int _particleLevel, _particleHideAbove; // SetSight's: 0 shows every level

    // D325 (SetSight): a level outside the own stack is another world, and the levels over the third-person view's own are not drawn; their
    // particles neither (a space ruin's steam on the level stacked over the station rose over its roof).
    private bool ParticlesShown(int z)
        => _particleLevel == 0 || _replica.SameStack(z, _particleLevel) && (_particleHideAbove == 0 || z <= _particleHideAbove);

    /// <summary>The particle emitters the map renderer keeps now, the things' and the turfs' (a test's count).</summary>
    public int ParticleGroupCount => _propParticles.Count + _turfParticles.Count;

    // Each new server tick: the sets of every static thing and of the turfs known to carry one.
    private void ScanParticles()
    {
        if (_tables == null || _replica == null)
            return;
        _particleRoot ??= AddParticleRoot();
        if (!_particleCellsFound)
            FindParticleCells();
        foreach (StaticRecord record in _records.Values)
        {
            if (!ParticlesShown(record.Cell.Item3))
            {
                if (_propParticles.TryGetValue(record.Entity.Id, out ParticleGroup hidden))
                    hidden.RetireAll();
                continue;
            }
            IReadOnlyList<ParticleSource> sources = _particleSources.Find(_tables, record.Entity.State.Appearance);
            if (sources.Count == 0 && !_propParticles.ContainsKey(record.Entity.Id))
                continue;
            if (!_propParticles.TryGetValue(record.Entity.Id, out ParticleGroup group))
                _propParticles[record.Entity.Id] = group = new ParticleGroup();
            group.Sync(_particleRoot, sources, PropMiddle(record), _textures, record.Entity.Id, CeilingOver);
        }
        _particleGone.Clear();
        foreach ((long id, ParticleGroup group) in _propParticles)
        {
            if (!_records.ContainsKey(id))
            {
                group.RetireAll(); // its particles end their lives where they are
                _particleGone.Add(id);
            }
            else if (!group.Live)
                _particleGone.Add(id);
        }
        foreach (long id in _particleGone)
            _propParticles.Remove(id);

        foreach ((int x, int y, int z) cell in _particleCells)
        {
            if (!ParticlesShown(cell.z))
            {
                if (_turfParticles.TryGetValue(cell, out ParticleGroup hidden))
                    hidden.RetireAll();
                continue;
            }
            IReadOnlyList<ParticleSource> sources = _particleSources.Find(_tables, _replica.TurfAppearance(cell.x, cell.y, cell.z));
            if (!_turfParticles.TryGetValue(cell, out ParticleGroup group))
                _turfParticles[cell] = group = new ParticleGroup();
            var floor = new Vector3(TileSpace.WorldX(cell.x), TileSpace.WorldY(cell.z) + TurfParticleLift, TileSpace.WorldZ(cell.y));
            group.Sync(_particleRoot, sources, floor, _textures, -(((long)cell.z << 40) | ((long)cell.y << 20) | (long)cell.x), CeilingOver);
        }
        foreach (var cell in _turfParticles.Keys.Where(c => !_particleCells.Contains(c) && !_turfParticles[c].Live).ToList())
            _turfParticles.Remove(cell);
    }

    /// <summary>
    /// The height particles rising from a world point stop at: the first sealed ceiling or floor of a linked level above (a room open
    /// through several levels lets them climb), or infinity where nothing covers the point.
    /// </summary>
    public float CeilingOver(Vector3 at)
    {
        int x = Mathf.FloorToInt(at.X / TileSpace.TileSize) + 1, y = Mathf.FloorToInt(-at.Z / TileSpace.TileSize) + 1;
        for (int z = 1 + Mathf.FloorToInt(at.Y / TileSpace.LevelHeight); _replica != null && InMap(x, y, z); z++)
        {
            if (_replica.CeilingAt(x, y, z).Sealed || Roofed(x, y, z))
                return TileSpace.WorldY(z) + WorldScale.WallHeight;
            if (z >= _levels || !_replica.IsLinkedBelow(z + 1))
                break; // nothing above: open to the sky
        }
        return float.PositiveInfinity;
    }

    private Node3D AddParticleRoot()
    {
        var root = new Node3D { Name = "Particles" };
        AddChild(root);
        root.GlobalTransform = Transform3D.Identity;
        return root;
    }

    // The turfs whose picture carries a set: every cell once, then the cells a Delta changes (NoteParticleCell).
    private void FindParticleCells()
    {
        _particleCellsFound = true;
        for (int z = 1; z <= _levels; z++)
            for (int y = 1; y <= _height; y++)
                for (int x = 1; x <= _width; x++)
                    NoteParticleCell(x, y, z);
    }

    private void NoteParticleCell(int x, int y, int z)
    {
        if (_tables == null || !InMap(x, y, z))
            return;
        if (_particleSources.Find(_tables, _replica.TurfAppearance(x, y, z)).Count > 0)
            _particleCells.Add((x, y, z));
        else if (_particleCells.Remove((x, y, z)) && _turfParticles.TryGetValue((x, y, z), out ParticleGroup group))
            group.RetireAll();
    }

    // The middle of a static thing's picture in the world: a standing picture's half height over what it stands on, a wall decal's centre.
    private Vector3 PropMiddle(StaticRecord record)
    {
        Placed p = record.Placed;
        float lift = TryLieOn(p.X, p.Y, p.Z, out float top) && p.Kind is PlacedKind.Item or PlacedKind.Resting ? top : p.Height;
        float middle = p.Kind switch
        {
            PlacedKind.WallDecal => 0f,
            PlacedKind.FloorDecal => 0.1f,
            PlacedKind.Item => (float)(16 * ParticleSet.PixelMetres * WorldScale.ItemScale),
            _ => (float)(16 * ParticleSet.PixelMetres),
        };
        return new Vector3(TileSpace.WorldX(p.X) + p.OffsetX, TileSpace.WorldY(p.Z) + lift + middle, TileSpace.WorldZ(p.Y) - p.OffsetY);
    }
}
