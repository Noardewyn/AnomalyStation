using System;

namespace Anomaly.Client.Shared;

/// <summary>
/// DV703 (protocol version 101): Turn around's ask to turn the own view. Each new ask number in the own motion parameters turns the camera
/// to the asked compass yaw, quickly with an easing (about a quarter second); the number found on joining is taken as seen, not turned to.
/// Yaws here are Godot's (radians, counter-clockwise, 0 north), as <c>CameraRig.Yaw</c>.
/// </summary>
public sealed class ViewTurn
{
    /// <summary>How fast the easing closes the gap (per second): 95% of the turn in about 0.2 s.</summary>
    public const double Rate = 15.0;

    private const double Done = 0.005;

    private bool _primed;
    private byte _seen;
    private double? _target;

    /// <summary>The yaw the camera takes this frame from <paramref name="yaw"/>, given the parameters' ask (<paramref name="seq"/>, <paramref name="compassYaw"/>).</summary>
    public double Step(byte seq, ushort compassYaw, double yaw, double dt)
    {
        if (!_primed || seq == 0)
        {
            (_primed, _seen) = (true, seq);
            return yaw;
        }
        if (seq != _seen)
        {
            _seen = seq;
            _target = -compassYaw / 65536.0 * 2 * Math.PI;
        }
        if (_target is not double target)
            return yaw;
        double gap = Math.IEEERemainder(target - yaw, 2 * Math.PI); // the short way round
        if (Math.Abs(gap) < Done)
        {
            _target = null;
            return Math.IEEERemainder(target, 2 * Math.PI);
        }
        return Math.IEEERemainder(yaw + gap * (1 - Math.Exp(-Rate * Math.Max(0, dt))), 2 * Math.PI);
    }

    /// <summary>Whether a turn is under way.</summary>
    public bool Turning => _target != null;
}
