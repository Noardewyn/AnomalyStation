namespace Anomaly.Client.Shared.Play;

/// <summary>
/// DV1358 (protocol version 114): the reconnaissance platform's light pulse (minimap_table.dm's <c>light_pulsate</c>), two loops tg animates
/// on its middleman's light with <c>SINE_EASING</c>: the alpha from 255 to 150 and back, 2 s each way, and the scale from 1 to 1.25, then
/// between 0.75 and 1.25, 3 s each way. The client multiplies the light's energy by alpha / 255 and its range by the scale. Engine-free, so it
/// is tested without Godot.
/// </summary>
public static class LightPulse
{
    /// <summary>The light's brightness (1 to 150 / 255) <paramref name="seconds"/> after the pulse started.</summary>
    public static double Brightness(double seconds)
    {
        if (seconds <= 0)
            return 1;
        // each 2 s leg eased in and out by a half cosine: the whole loop is one cosine of period 4 s
        const double low = 150.0 / 255.0;
        return low + (1 - low) * (1 + Math.Cos(Math.PI * seconds / 2)) / 2;
    }

    /// <summary>The light's scale <paramref name="seconds"/> after the pulse started: 1, then up to 1.25, then between 0.75 and 1.25.</summary>
    public static double Scale(double seconds)
    {
        if (seconds <= 0)
            return 1;
        if (seconds < 3)
            return 1 + 0.25 * (1 - Math.Cos(Math.PI * seconds / 3)) / 2; // the first leg starts from the centred light's scale 1
        return 1 + 0.25 * Math.Cos(Math.PI * (seconds - 3) / 3);
    }
}
