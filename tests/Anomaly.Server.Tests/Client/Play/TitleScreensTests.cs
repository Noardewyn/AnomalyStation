using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>The round's title screen on the client (SStitle): which picture draws it and how it covers the screen.</summary>
public class TitleScreensTests
{
    [Fact]
    public void The_ports_own_picture_stands_in_for_tgs_default_title_only()
    {
        Assert.True(TitleScreens.UsesOwnPicture(TitleScreens.DefaultTitle));
        Assert.True(TitleScreens.UsesOwnPicture(null));
        Assert.False(TitleScreens.UsesOwnPicture("rsc/0123456789abcdef0123456789abcdef.png")); // a server's config title
    }

    [Fact]
    public void A_splash_of_a_title_is_told_from_a_cinematic()
    {
        Assert.True(TitleScreens.IsTitle(TitleScreens.DefaultTitle));
        Assert.True(TitleScreens.IsTitle(TitleScreens.BlankTitle));
        Assert.True(TitleScreens.IsTitle("rsc/0123456789abcdef0123456789abcdef.png"));
        Assert.False(TitleScreens.IsTitle("icons/effects/station_explosion.dmi"));
        Assert.False(TitleScreens.IsTitle(null));
    }

    private static void Near(float expected, float actual) => Assert.True(Math.Abs(expected - actual) < 0.01f, $"{actual} is not {expected}");

    [Fact]
    public void A_title_covers_the_screen_keeping_its_aspect()
    {
        // tg's 608 x 480 title on a 1920 x 1080 screen: as wide as the screen, its middle on the screen's
        HudRect r = TitleScreens.Cover(1920, 1080, 608, 480);
        Near(1920f, r.Width);
        Near(1920f * 480 / 608, r.Height);
        Near(0f, r.Left);
        Near((1080 - r.Height) / 2f, r.Top);
        // a tall screen: as high as the screen
        r = TitleScreens.Cover(800, 1200, 608, 480);
        Near(1200f, r.Height);
        Near((800 - r.Width) / 2f, r.Left);
    }
}
