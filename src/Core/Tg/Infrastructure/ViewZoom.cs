using Anomaly.Core.DmShim;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// D361, DV98, DV875: a zoomed first-person view. tg's 2D client sees further in two ways: the scope component (scopes, binoculars) pans
// the view toward the cursor by its range_modifier, and client.view_size.setTo (farsight) shows more tiles in the same window. The
// first-person client zooms in for both (a narrower field of view, godot/scripts/Shared/Play/ScopeZoom.cs) and, while zoomed, draws its
// distance fog and far plane back by the zoom, up to MaxReach; the server's interest radius grows by as much (Replicator.Interest.cs).
// The zoom rides in the hundredths of a fullscreen's layer above FULLSCREEN_LAYER: the scope's own tracker ("scope0"/"scope1"), and an
// invisible marker fullscreen (state "farsight", alpha 0) for a view size change, so the protocol carries it as it is. The marker keeps
// the fullscreens' icon: an appearance with no icon is not sent at all.

/// <summary>The zoom of a first-person view and how much further it sees.</summary>
public static class ViewZoom
{
    /// <summary>
    /// The most a zoom pushes the visible distance back: 2.5 times. The highest render preset's 300 m far plane becomes 750 m, about what the
    /// free camera already draws (700 m); the server's 64-tile room radius becomes 160 tiles, most of a 255-tile station level; and the
    /// farthest distance fog (40 tiles) reaches 100. The binoculars' 4x zoom and a sniper scope's still narrow the view by their full zoom.
    /// </summary>
    public const float MaxReach = 2.5f;

    /// <summary>The icon state of the marker fullscreen a view size change puts on the screen (fully transparent: nothing is drawn).</summary>
    public const string ViewSizeState = "farsight";

    /// <summary>The category of that marker in <c>mob.screens</c>.</summary>
    public const string ViewSizeCategory = "view_size";

    /// <summary>How many times further a view zoomed by <paramref name="zoom"/> sees: the zoom itself, from 1 to <see cref="MaxReach"/>.</summary>
    public static float Reach(float zoom) => zoom <= 1f ? 1f : Math.Min(zoom, MaxReach);

    /// <summary>
    /// The zoom of tg's <c>view_size.setTo(to_set)</c> (<c>datums/view.dm:83</c>): tg adds <c>getviewsize(to_set)</c> tiles to the default
    /// view (19x15 wide, 15x15 square: both 15 tall) in the same window, so the farthest tile seen grows by (15 + added) / 15; farsight's
    /// setTo(1) makes 19x15 into 22x18, a zoom of 1.2, and the strong mutation's setTo(3) into 26x22, 1.47.
    /// </summary>
    public static float OfViewSize(object toSet)
    {
        float height = Dm.num(getviewsize(SQUARE_VIEWPORT_SIZE)[2]);
        float added = Dm.num(getviewsize(toSet)[2]);
        return height <= 0f || added <= 0f ? 1f : (height + added) / height;
    }

    /// <summary>The zoom a layer carries in its hundredths above FULLSCREEN_LAYER (1 for none).</summary>
    public static float FromLayer(float layer)
    {
        float hundredths = (layer - FULLSCREEN_LAYER) * 100f;
        return hundredths < 1f ? 1f : Math.Min(hundredths, 10f);
    }

    /// <summary>True for a fullscreen state that carries a zoom: the scope's ("scope0", "scope1") and the view size marker's.</summary>
    public static bool IsZoomState(string iconState)
        => iconState != null && (iconState.StartsWith("scope", StringComparison.Ordinal) || iconState == ViewSizeState);

    /// <summary>The largest zoom the mob's fullscreens carry (1 without one): what its first-person client zooms by.</summary>
    public static float Of(mob viewer)
    {
        DmList screens = viewer?.screens;
        if (screens == null || screens.Count == 0)
            return 1f;
        float zoom = 1f;
        for (int i = 1; i <= screens.Count; i++)
            if (screens[screens[i]] is atom_movable_screen_fullscreen screen && screen.gc_destroyed == null && IsZoomState(screen.icon_state as string))
                zoom = Math.Max(zoom, FromLayer(Dm.num(screen.layer)));
        return zoom;
    }

    /// <summary>
    /// tg's <c>client.view_size.setTo(to_set)</c> for a first-person client: the marker fullscreen carrying <see cref="OfViewSize"/>.
    /// Nothing for a mob without a client, as tg's <c>client?.view_size</c>.
    /// </summary>
    public static void SetViewSize(mob viewer, object toSet)
    {
        if (viewer?.client == null)
            return;
        float zoom = OfViewSize(toSet);
        if (zoom <= 1f)
        {
            ResetViewSize(viewer);
            return;
        }
        if (viewer.overlay_fullscreen(ViewSizeCategory, typeof(atom_movable_screen_fullscreen)) is not atom_movable_screen_fullscreen marker)
            return;
        marker.icon_state = ViewSizeState;
        marker.alpha = 0;
        marker.layer = FULLSCREEN_LAYER + zoom / 100f;
    }

    /// <summary>tg's <c>client.view_size.resetToDefault()</c>: the marker goes at once (tg's view snaps back, no fade).</summary>
    public static void ResetViewSize(mob viewer)
    {
        if (viewer?.client == null)
            return;
        viewer.clear_fullscreen(ViewSizeCategory, 0);
    }
}
