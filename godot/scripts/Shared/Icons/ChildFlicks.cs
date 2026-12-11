using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Icons;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// Protocol version 111: what an item held in a hand or worn in a slot (a screen entry's <c>vis_contents</c> child, <see cref="ScreenChild"/>)
/// shows at a tick: its last <c>flick(state, item)</c> while that plays once from the tick it started in (tg's analyzer's <c>health-scan</c>,
/// health_analyzer.dm:73), else its own picture. A flick's length (its flicked states played once) is found once per flick, as the HUD's own
/// entries find theirs; while an icon is missing or loading it is looked for again.
/// </summary>
public sealed class ChildFlicks
{
    private const int MaxRemembered = 64;
    private readonly Dictionary<(TableRef Look, long Tick), double> _lengths = new();

    /// <summary>
    /// The look to draw for a child whose own look is <paramref name="own"/> and whose last flick is <paramref name="flick"/> (none for none) from
    /// server tick <paramref name="flickTick"/>, at <paramref name="renderTick"/>; <paramref name="seconds"/> is the time to draw it at: the seconds
    /// into the flick while it plays, else <paramref name="now"/>.
    /// </summary>
    public TableRef Shown(AppearanceCompositor compositor, IAppearanceSource tables, TableRef own, TableRef flick, long flickTick, double renderTick,
        int ticksPerSecond, double now, out double seconds)
    {
        seconds = now;
        if (flick.IsNone || compositor == null || tables == null)
            return own;
        if (!_lengths.TryGetValue((flick, flickTick), out double length) || length <= 0)
        {
            length = compositor.TryCompose(tables, flick, ByondDir.South, 0, out _)
                ? FlickPlayback.LengthOf(compositor.AnimatedStates(tables, flick, ByondDir.South))
                : 0;
            if (_lengths.Count >= MaxRemembered)
                _lengths.Clear();
            _lengths[(flick, flickTick)] = length;
        }
        if (!FlickPlayback.TryAge(flickTick, renderTick, ticksPerSecond, length, out double age))
            return own;
        seconds = age;
        return flick;
    }
}
