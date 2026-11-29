using System;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// Slice 4E (DV697): one press of the move-pulled key (Ctrl+right click) carries the pulled thing to the tile picked at the crosshair. tg's
/// empty-hand click on a turf (<c>turf/attack_hand</c>, <c>Move_Pulled</c>) moves it only one step toward that turf, so the client sends that same
/// click again, one step at a time, and tg checks each one. The next step goes once the last one has shown in the replica and tg's click delay
/// (<c>next_click</c>, 1 ds) is over. The carry stops when the thing stands on the tile, a step did not move it (blocked), the pull or the pulled
/// thing changed, the active hand holds something, the player left the tile it stood on, another click or press stopped it, or
/// <see cref="Timeout"/> passed.
/// </summary>
public sealed class MovePulledCarry
{
    /// <summary>The longest a carry goes on, seconds.</summary>
    public const double Timeout = 2.0;

    /// <summary>A step not shown in the replica by then did not move the pulled thing (blocked), seconds.</summary>
    public const double StepWait = 0.75;

    /// <summary>tg's click delay: <c>ClickOn</c> refuses a click while <c>world.time &lt;= next_click</c>, set 1 ds ahead; at 0.5 ds a tick the next accepted click is 1.5 ds on.</summary>
    public const double ClickDelay = 0.15;

    private long _pulled;
    private (int X, int Y, int Z) _target, _player, _shown;
    private double _started, _sentAt;
    private bool _waiting; // the last step sent has not shown yet

    /// <summary>Whether a carry is going on.</summary>
    public bool Active { get; private set; }

    /// <summary>The tile the carry takes the pulled thing to.</summary>
    public (int X, int Y, int Z) Target => _target;

    /// <summary>
    /// The tile a click at <paramref name="cursor"/> carries the pulled thing to: tg keeps a pulled thing next to its puller, so the tile of the
    /// 3 x 3 around <paramref name="player"/> nearest the cursor's tile (each axis clamped to one tile); the player's own tile when the cursor is on
    /// it (tg's click there moves a thing that is not dense onto it). Null when the cursor's tile is on another level.
    /// </summary>
    public static (int X, int Y, int Z)? TargetOf((int X, int Y, int Z) player, (int X, int Y, int Z) cursor)
        => cursor.Z != player.Z ? null : (player.X + Math.Clamp(cursor.X - player.X, -1, 1), player.Y + Math.Clamp(cursor.Y - player.Y, -1, 1), player.Z);

    /// <summary>
    /// Starts a carry of <paramref name="pulled"/> (standing on <paramref name="pulledTile"/>) to <paramref name="target"/> at <paramref name="now"/>:
    /// true when the first step is to be sent now. False, and no carry, when nothing is pulled or it already stands there.
    /// </summary>
    public bool Start(double now, long pulled, (int X, int Y, int Z) pulledTile, (int X, int Y, int Z) player, (int X, int Y, int Z) target)
    {
        Active = false;
        if (pulled == 0 || pulledTile == target)
            return false;
        (_pulled, _target, _player, _shown) = (pulled, target, player, pulledTile);
        (_started, _sentAt, _waiting, Active) = (now, now, true, true);
        return true;
    }

    /// <summary>Stops the carry (another click, the key again).</summary>
    public void Stop() => Active = false;

    /// <summary>
    /// Once a frame: true when the next step is to be sent now. <paramref name="pulled"/> is what the player pulls now (0: nothing),
    /// <paramref name="pulledTile"/> where the replica has it (null: not in the replica), <paramref name="player"/> the player's tile and
    /// <paramref name="handEmpty"/> whether the active hand is empty.
    /// </summary>
    public bool Update(double now, long pulled, (int X, int Y, int Z)? pulledTile, (int X, int Y, int Z) player, bool handEmpty)
    {
        if (!Active)
            return false;
        if (pulled != _pulled || pulledTile is not { } tile || tile == _target || player != _player || !handEmpty || now - _started >= Timeout)
        {
            Active = false;
            return false;
        }
        if (tile != _shown)
            (_shown, _waiting) = (tile, false); // the last step has shown
        if (_waiting)
        {
            if (now - _sentAt >= StepWait)
                Active = false; // blocked: the step did not move it
            return false;
        }
        if (now - _sentAt < ClickDelay)
            return false;
        (_sentAt, _waiting) = (now, true);
        return true;
    }
}
