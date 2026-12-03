using Anomaly.Client.Shared;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>M7x slice D, DV98: the first-person scope's zoom (ScopeZoom.cs), engine-free.</summary>
public class ScopeZoomTests
{
    [Fact]
    public void The_scopes_fullscreen_is_the_one_in_the_fullscreens_file_with_a_scope_state()
    {
        Assert.True(ScopeZoom.IsScope("icons/hud/screen_full.dmi", "scope1"));
        Assert.True(ScopeZoom.IsScope("icons/hud/screen_full.dmi", "scope0"));
        Assert.False(ScopeZoom.IsScope("icons/hud/screen_full.dmi", "brutedamageoverlay3"));
        Assert.False(ScopeZoom.IsScope("icons/hud/screen_gen.dmi", "scope1"));
        Assert.False(ScopeZoom.IsScope(null, "scope1"));
        Assert.False(ScopeZoom.IsScope("icons/hud/screen_full.dmi", null));
    }

    [Theory]
    [InlineData(2.02f, 2f)] // the battle rifle
    [InlineData(2.015f, 1.5f)] // a hunting rifle
    [InlineData(2.04f, 4f)] // a sniper rifle, binoculars
    [InlineData(2.012f, 1.2f)] // a moth's cap
    [InlineData(2f, 1f)] // a fullscreen that carries no zoom
    [InlineData(2.0001f, 1f)]
    public void The_range_modifier_rides_in_the_hundredths_of_the_layer_above_the_fullscreen_layer(float layer, float expected)
        => Assert.Equal(expected, ScopeZoom.RangeModifier(layer), 2);

    [Theory]
    [InlineData(75f, 1f, 75f)]
    [InlineData(75f, 2f, 41.98f)] // 2 atan(tan(37.5 deg) / 2)
    [InlineData(90f, 4f, 28.07f)]
    public void The_field_of_view_narrows_so_that_the_tangent_of_its_half_falls_by_the_zoom(float fov, float zoom, float expected)
        => Assert.Equal(expected, ScopeZoom.FovDegrees(fov, zoom), 1);

    [Fact]
    public void The_zoom_settles_on_its_target_without_a_cut_and_without_overshoot()
    {
        float zoom = 1f;
        float previous = zoom;
        for (int frame = 0; frame < 6; frame++) // 60 frames a second
        {
            zoom = ScopeZoom.Approach(zoom, 2f, 1f / 60f);
            Assert.InRange(zoom, previous, 2f);
            previous = zoom;
        }
        Assert.InRange(zoom, 1.2f, 2f); // on its way, not yet there after a tenth of a second
        for (int frame = 0; frame < 120; frame++)
            zoom = ScopeZoom.Approach(zoom, 2f, 1f / 60f);
        Assert.Equal(2f, zoom);
        for (int frame = 0; frame < 120; frame++)
            zoom = ScopeZoom.Approach(zoom, 1f, 1f / 60f);
        Assert.Equal(1f, zoom);
    }

    [Fact]
    public void The_view_size_marker_carries_a_zoom()
    {
        Assert.True(ScopeZoom.IsScope("icons/hud/screen_full.dmi", ViewZoom.ViewSizeState));
        Assert.True(ScopeZoom.IsScope(null, "farsight"));
        Assert.Equal(1.2f, ScopeZoom.RangeModifier(2f + 1.2f / 100f), 2);
    }

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(1.2f, 1.2f)] // farsight
    [InlineData(2f, 2f)] // the battle rifle: twice as far
    [InlineData(4f, 2.5f)] // binoculars and sniper scopes: the reach is capped
    [InlineData(10f, 2.5f)]
    [InlineData(0.5f, 1f)]
    public void A_zoomed_view_sees_as_many_times_further_as_its_zoom_up_to_the_cap(float zoom, float reach)
        => Assert.Equal(reach, ScopeZoom.Reach(zoom), 3);

    [Theory]
    [InlineData(40, 1f, 16f, 40f)] // the far fog, unzoomed: 16 to 40 tiles
    [InlineData(40, 2f, 32f, 80f)] // a 2x scope doubles both
    [InlineData(24, 1.2f, 10.8f, 28.8f)] // the medium fog (9 to 24 tiles) under farsight
    [InlineData(16, 4f, 15f, 40f)] // the near fog through binoculars: 2.5 times (the cap)
    [InlineData(0, 2f, 0f, 0f)] // the fog off stays off
    public void The_dark_distance_fog_draws_back_by_the_reach(int fogTiles, float zoom, float start, float end)
    {
        (float s, float e) = ScopeZoom.FogTiles(fogTiles, zoom);
        Assert.Equal(start, s, 2);
        Assert.Equal(end, e, 2);
    }

    [Fact]
    public void The_far_plane_draws_back_with_the_fog_and_both_ease_with_the_zoom()
    {
        Assert.Equal(100f, ScopeZoom.FarPlane(100f, 1f), 2);
        Assert.Equal(200f, ScopeZoom.FarPlane(100f, 2f), 2);
        Assert.Equal(750f, ScopeZoom.FarPlane(300f, 4f), 2);
        // the reach follows the eased zoom: no cut in the fog either, and never past the target's
        float zoom = 1f, previous = 1f;
        for (int frame = 0; frame < 30; frame++)
        {
            zoom = ScopeZoom.Approach(zoom, 4f, 1f / 60f);
            float end = ScopeZoom.FogTiles(40, zoom).End;
            Assert.InRange(end, previous, 100f);
            previous = end;
        }
        Assert.Equal(100f, previous, 1);
    }

    [Theory]
    [InlineData(1, 1.2f)] // tg's farsight: setTo(1) makes 19x15 into 22x18
    [InlineData(3, 1.4667f)] // the strong mutation's setTo(3): 26x22
    [InlineData(0, 1f)] // resetToDefault
    public void A_view_size_change_zooms_by_the_growth_of_the_views_height(int toSet, float zoom)
        => Assert.Equal(zoom, ViewZoom.OfViewSize((float)toSet), 3);
}
