using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Play;

/// <summary>One particle set a picture carries: the set's JSON and the colour of the appearance that holds it (BYOND tints a particle holder's
/// particles by the holder's colour: the gaseous guardian's gas cloud).</summary>
public readonly record struct ParticleSource(string Json, uint Tint);

/// <summary>
/// DV687: the particle sets of a picture: its own and those of the particle holders among its overlays and underlays (tg keeps a holder in
/// its parent's vis_contents, which the server flattens into the parent's overlays: a cigarette's smoke, a coffee maker's steam, the acid
/// on a floor), each set once. An appearance never changes (a new look is a new one), so the sets of one are found once.
/// </summary>
public sealed class ParticleSources
{
    /// <summary>The most sets one picture draws.</summary>
    public const int MaxPerPicture = 4;

    private const int MaxDepth = 5;

    private readonly Dictionary<TableRef, ParticleSource[]> _found = new();

    /// <summary>The sets of <paramref name="appearance"/> (an empty list for none).</summary>
    public IReadOnlyList<ParticleSource> Find(IAppearanceSource tables, TableRef appearance)
    {
        if (appearance.IsNone || tables == null)
            return Array.Empty<ParticleSource>();
        if (_found.TryGetValue(appearance, out ParticleSource[] known))
            return known;
        var sets = new List<ParticleSource>();
        Collect(tables, appearance, 0, sets);
        ParticleSource[] made = sets.Count == 0 ? Array.Empty<ParticleSource>() : sets.ToArray();
        if (_found.Count > 50000)
            _found.Clear();
        _found[appearance] = made;
        return made;
    }

    /// <summary>Forgets what was found (a new table: a new round's replica).</summary>
    public void Clear() => _found.Clear();

    private static void Collect(IAppearanceSource tables, TableRef reference, int depth, List<ParticleSource> into)
    {
        if (depth > MaxDepth || into.Count >= MaxPerPicture || !tables.TryGetAppearance(reference, out AppearanceEntry entry))
            return;
        if (!entry.Particles.IsNone && tables.ResolveString(entry.Particles) is string json && json.Length > 0)
        {
            var source = new ParticleSource(json, entry.Rgba);
            if (!into.Contains(source))
                into.Add(source);
        }
        for (int i = 0; i < entry.OverlayCount; i++)
            Collect(tables, entry.Overlays[i], depth + 1, into);
        for (int i = 0; i < entry.UnderlayCount; i++)
            Collect(tables, entry.Underlays[i], depth + 1, into);
    }
}
