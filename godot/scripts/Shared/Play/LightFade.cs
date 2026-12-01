namespace Anomaly.Client.Shared.Play;

/// <summary>
/// DV688 (protocol version 102): tg's spark light fade (effects_sparks.dm:58, <c>decay_in</c>), which animates its middleman's light: when
/// the decay lasts at least 0.7 s, the alpha falls to 220 over 0.4 s and then to 0 over the rest with <c>CIRCULAR_EASING | EASE_IN</c>;
/// a shorter decay falls straight to 0. The client multiplies the light's energy by alpha / 255. Engine-free, so it is tested without Godot.
/// </summary>
public static class LightFade
{
    /// <summary>The light's brightness (1 to 0) <paramref name="seconds"/> after the fade started, for a decay of <paramref name="decaySeconds"/>.</summary>
    public static double At(double seconds, double decaySeconds)
    {
        if (seconds <= 0)
            return 1;
        if (decaySeconds <= 0 || seconds >= decaySeconds)
            return 0;
        if (decaySeconds < 0.7)
            return 1 - seconds / decaySeconds;
        const double held = 220.0 / 255.0;
        if (seconds < 0.4)
            return 1 + (held - 1) * (seconds / 0.4);
        double u = Math.Clamp((seconds - 0.4) / (decaySeconds - 0.4), 0, 1);
        double eased = 1 - Math.Sqrt(1 - u * u); // BYOND's circular ease in
        return held * (1 - eased);
    }
}
