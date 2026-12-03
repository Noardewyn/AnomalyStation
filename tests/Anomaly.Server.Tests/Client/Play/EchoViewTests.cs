using Anomaly.Client.Shared.Play;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// The echolocation's first-person view (DV900): tg's echo image times on every tile within the echo's range (fade in over 0.2 s, whole
/// at the next pulse, fading out 0.7 s after the last pulse that saw it over 0.3 s, forgotten half a second later), a pulse every
/// 0.2 s, the window the shader reads, the door and danger marks, the echo fullscreen it hides from the HUD and the particles' places.
/// </summary>
public class EchoViewTests
{
    [Fact]
    public void An_echo_fades_in_stays_while_pulses_see_it_and_fades_out_with_tgs_times()
    {
        Assert.Equal(0, EchoView.AlphaOf(10, 10, false, 10));
        Assert.Equal(0.5, EchoView.AlphaOf(10, 10, false, 10.1), 6); // halfway through the 0.2 s fade in
        Assert.Equal(1, EchoView.AlphaOf(10, 10, false, 10.5));
        Assert.Equal(1, EchoView.AlphaOf(10, 10.2, true, 10.25)); // seen again: whole at once (tg's animate time 0)
        Assert.Equal(1, EchoView.AlphaOf(10, 10, false, 10.7)); // the expiry: still whole
        Assert.Equal(0.5, EchoView.AlphaOf(10, 10, false, 10.85), 6); // halfway through the 0.3 s fade out
        Assert.Equal(0, EchoView.AlphaOf(10, 10, false, 11.0));
    }

    [Fact]
    public void Each_pulse_echoes_the_tiles_within_five_of_the_eye_on_its_level()
    {
        var view = new EchoView();
        view.Follow(true, 50, 60, 2, 100);
        Assert.True(view.Active);
        Assert.Equal(2, view.Level);
        Assert.Equal((50 - EchoView.Window / 2, 60 - EchoView.Window / 2), view.Origin);
        view.Follow(true, 50, 60, 2, 100.2); // the next pulse renews them all
        Assert.Equal(1, view.AlphaAt(50, 60, 100.2));
        Assert.Equal(1, view.AlphaAt(55, 55, 100.2)); // a corner of the range: tg's dview is a square
        Assert.Equal(0, view.AlphaAt(56, 60, 100.2)); // past the range
        // the eye walks two tiles east: the new tiles fade in, the ones left behind linger and fade with tg's times
        view.Follow(true, 52, 60, 2, 100.4);
        Assert.Equal(0, view.AlphaAt(57, 60, 100.4));
        Assert.Equal(1, view.AlphaAt(45, 60, 100.4)); // seen last at 100.2
        view.Follow(true, 52, 60, 2, 100.5);
        Assert.Equal(0.5, view.AlphaAt(57, 60, 100.5), 6);
        Assert.Equal(1, view.AlphaAt(45, 60, 100.85)); // its 0.7 s expiry is not up
        Assert.Equal(0.5, view.AlphaAt(45, 60, 101.05), 6);
        Assert.Equal(0, view.AlphaAt(45, 60, 101.2));
    }

    [Fact]
    public void A_pulse_comes_every_fifth_of_a_second_and_a_forgotten_echo_fades_in_again()
    {
        var view = new EchoView();
        view.Follow(true, 10, 10, 1, 0);
        view.Follow(true, 20, 10, 1, 0.1); // no pulse yet: the new place is not echoed
        Assert.Equal(0, view.AlphaAt(20, 10, 0.1));
        view.Follow(true, 20, 10, 1, 0.2);
        Assert.Equal(0, view.AlphaAt(20, 10, 0.2)); // the pulse made it: it starts its fade in
        Assert.Equal(0.5, view.AlphaAt(20, 10, 0.3), 6);
        // back home after tg's cleanup (1.5 s after the last pulse that saw it): a new image, faded in again
        view.Follow(true, 20, 10, 1, 1.4);
        view.Follow(true, 10, 10, 1, 1.6);
        Assert.Equal(0, view.AlphaAt(10, 10, 1.6));
        Assert.Equal(0.5, view.AlphaAt(10, 10, 1.7), 6);
    }

    [Fact]
    public void The_window_carries_each_tiles_echo_and_its_mark_and_a_level_change_hides_the_old_level()
    {
        var view = new EchoView();
        view.Follow(true, 40, 40, 1, 5);
        view.Follow(true, 40, 40, 1, 5.2);
        view.SetMark(42, 40, 1, EchoMark.Door);
        view.SetMark(40, 43, 1, EchoMark.Danger);
        var rgba = new byte[EchoView.Window * EchoView.Window * 4];
        view.Fill(rgba, 5.2);
        int Texel(int x, int y) => ((y - view.Origin.Y) * EchoView.Window + x - view.Origin.X) * 4;
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, rgba[Texel(40, 40)..(Texel(40, 40) + 4)]);
        Assert.Equal(new byte[] { 255, 0, 255, 255 }, rgba[Texel(42, 40)..(Texel(42, 40) + 4)]);
        Assert.Equal(new byte[] { 255, 255, 0, 255 }, rgba[Texel(40, 43)..(Texel(40, 43) + 4)]);
        Assert.Equal(0, rgba[Texel(46, 40)]);
        Assert.Equal(EchoMark.Door, view.MarkAt(42, 40));
        // up a level: the window shows that level's echoes only
        view.Follow(true, 40, 40, 2, 5.4);
        view.Fill(rgba, 5.4);
        Assert.Equal(0, rgba[Texel(40, 40) + 2]);
        Assert.Equal(EchoMark.None, view.MarkAt(42, 40));
    }

    [Fact]
    public void Off_the_view_forgets_its_echoes()
    {
        var view = new EchoView();
        view.Follow(true, 3, 3, 1, 0);
        view.Follow(false, 3, 3, 1, 0.1);
        Assert.False(view.Active);
        var rgba = new byte[EchoView.Window * EchoView.Window * 4];
        view.Fill(rgba, 0.1);
        Assert.All(rgba, b => Assert.Equal(0, b));
        view.Follow(true, 3, 3, 1, 0.2);
        Assert.Equal(0, view.AlphaAt(3, 3, 0.2)); // a new pulse: faded in from nothing
        Assert.Empty(view.Particles);
    }

    [Fact]
    public void The_echo_fullscreen_is_the_backdrop_and_its_particles_fill_the_view()
    {
        Assert.True(EchoView.IsBackdrop("icons/hud/screen_full.dmi", "echo"));
        Assert.True(EchoView.IsBackdrop("icons/hud/screen_full.dmi", "echopsyker"));
        Assert.False(EchoView.IsBackdrop("icons/hud/screen_full.dmi", "scope1"));
        Assert.False(EchoView.IsBackdrop("icons/effects/echolocate.dmi", "echo"));
        Assert.False(EchoView.IsBackdrop(null, "echo"));
        // tg spawns them in a box of the fullscreen's side round its middle: its corners are the view's
        var middle = new ParticleSim.Particle();
        Assert.Equal((0.5, 0.5), EchoView.ScreenPlace(middle));
        var corner = new ParticleSim.Particle { X = 240 * ParticleSet.PixelMetres, Y = 240 * ParticleSet.PixelMetres };
        (double u, double v) = EchoView.ScreenPlace(corner);
        Assert.Equal(1, u, 6);
        Assert.Equal(0, v, 6); // BYOND's y grows up the screen
    }
}
