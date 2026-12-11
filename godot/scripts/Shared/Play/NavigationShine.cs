namespace Anomaly.Client.Shared;

// DEVIATION(DV1345): tg animates the Navigate verb's path line (mob/living/navigation.dm:115, :123-129): each image fades in over half a
// second, then, one image every 0.1 s along the path, shines in a loop (1 s to alpha 200 and #bbffff with back easing, 2 s back to alpha
// 150 and cyan). The server does not replicate an image's animation, only the values it ends on (alpha 150, cyan), so the client plays
// tg's timeline on the images of navigation.dmi. Engine-free (compiled into the tests too).

/// <summary>The Navigate path line's shine over time.</summary>
public static class NavigationShine
{
    /// <summary>The icon of the path line's images (navigation.dm:96): how the client tells them from other private images.</summary>
    public const string Icon = "icons/effects/navigation.dmi";

    public const double FadeIn = 0.5, Stagger = 0.1, Rise = 1.0, Fall = 2.0;

    /// <summary>tg's alphas: the line's at rest and at the top of the shine.</summary>
    public const float RestAlpha = 150, ShineAlpha = 200;

    /// <summary>The red of the shine's top colour (#bbffff); at rest the line is cyan (#00ffff), red 0.</summary>
    public const float ShineRed = 0xbb;

    /// <summary>Whether a private image's icon is the path line's.</summary>
    public static bool IsLine(string icon) => icon != null && icon.EndsWith(Icon, StringComparison.Ordinal);

    /// <summary>
    /// The image's alpha (0-255) and red (0-255; green and blue stay full) <paramref name="seconds"/> after it was first shown, for the
    /// image <paramref name="index"/> places along the path (0 for the first).
    /// </summary>
    public static (float Alpha, float Red) At(double seconds, int index)
    {
        if (seconds < FadeIn)
            return ((float)(RestAlpha * Math.Max(0.0, seconds) / FadeIn), 0f);
        double start = FadeIn + Stagger * Math.Max(0, index);
        if (seconds < start)
            return (RestAlpha, 0f);
        double t = (seconds - start) % (Rise + Fall);
        double k = t < Rise ? BackOut(t / Rise) : 1.0 - CubicOut((t - Rise) / Fall);
        float alpha = (float)Math.Clamp(RestAlpha + (ShineAlpha - RestAlpha) * k, 0.0, 255.0);
        float red = (float)Math.Clamp(ShineRed * k, 0.0, 255.0);
        return (alpha, red);
    }

    // BYOND's BACK_EASING | EASE_OUT: past the end a little, then back to it
    private static double BackOut(double t)
    {
        const double c1 = 1.70158, c3 = c1 + 1;
        double u = t - 1;
        return 1 + c3 * u * u * u + c1 * u * u;
    }

    // BYOND's CUBIC_EASING | EASE_OUT
    private static double CubicOut(double t)
    {
        double u = 1 - t;
        return 1 - u * u * u;
    }
}
