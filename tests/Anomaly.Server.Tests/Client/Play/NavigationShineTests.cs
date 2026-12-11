using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// The Navigate path line's shine as the client plays tg's animation (navigation.dm:115, :123-129): the half-second fade in to alpha 150, then
/// per image, 0.1 s apart along the path, a loop of 1 s up to alpha 200 and #bbffff (back easing, a little past it) and 2 s back to 150 and cyan.
/// </summary>
public class NavigationShineTests
{
    private static void Near((float Alpha, float Red) expected, (float Alpha, float Red) actual)
    {
        Assert.Equal(expected.Alpha, actual.Alpha, 2);
        Assert.Equal(expected.Red, actual.Red, 2);
    }

    [Fact]
    public void The_line_fades_in_over_half_a_second()
    {
        Assert.Equal((0f, 0f), NavigationShine.At(0, 0));
        Assert.Equal(75f, NavigationShine.At(0.25, 3).Alpha, 3);
        Near((150f, 0f), NavigationShine.At(0.5, 0));
    }

    [Fact]
    public void Each_image_starts_its_shine_a_tenth_of_a_second_after_the_one_before()
    {
        // the fifth image waits at rest until 0.9 s while the first is already shining
        Assert.Equal((150f, 0f), NavigationShine.At(0.85, 4));
        Assert.True(NavigationShine.At(0.85, 0).Alpha > 150f);
        Near(NavigationShine.At(1.0, 0), NavigationShine.At(1.4, 4));
    }

    [Fact]
    public void The_shine_peaks_past_the_top_then_falls_back_to_cyan_and_loops()
    {
        (float alpha, float red) top = NavigationShine.At(0.5 + 1.0, 0);
        Assert.Equal(200f, top.alpha, 3);
        Assert.Equal(0xbb, top.red, 3);
        // back easing overshoots before it settles on the top
        Assert.Contains(Enumerable.Range(1, 99), i => NavigationShine.At(0.5 + i / 100.0, 0).Alpha > 200f);
        (float alpha, float red) rest = NavigationShine.At(0.5 + 3.0 - 1e-9, 0);
        Assert.Equal(150f, rest.alpha, 2);
        Assert.Equal(0f, rest.red, 2);
        Near(NavigationShine.At(0.5 + 0.7, 2), NavigationShine.At(0.5 + 0.7 + 3.0, 2));
    }

    [Fact]
    public void Only_the_navigation_icon_is_the_line()
    {
        Assert.True(NavigationShine.IsLine("icons/effects/navigation.dmi"));
        Assert.True(NavigationShine.IsLine("res://assets/tg/icons/effects/navigation.dmi"));
        Assert.False(NavigationShine.IsLine("icons/effects/effects.dmi"));
        Assert.False(NavigationShine.IsLine(null));
    }
}
