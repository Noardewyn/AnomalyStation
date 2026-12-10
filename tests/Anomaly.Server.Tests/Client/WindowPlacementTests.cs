using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client;

/// <summary>
/// The client window's place when the game starts (App.PlaceStartWindow): centred in the screen's usable rectangle, the title bar counted, maximised
/// when it does not fit. The rectangles are the usable areas a taskbar leaves on a 1920 x 1080 screen (top, bottom, left) and a screen smaller than
/// the window.
/// </summary>
public class WindowPlacementTests
{
    [Fact]
    public void A_window_with_no_taskbar_is_centred_on_the_screen()
    {
        WindowFrame frame = WindowPlacement.Place(0, 0, 1920, 1080, 1280, 720, 0);
        Assert.Equal(new WindowFrame(false, 320, 180), frame);
    }

    [Fact]
    public void A_taskbar_at_the_top_moves_the_window_below_it()
    {
        // a 40 px bar at the top: the usable area starts at y = 40
        WindowFrame frame = WindowPlacement.Place(0, 40, 1920, 1040, 1280, 720, 0);
        Assert.False(frame.Maximized);
        Assert.Equal(320, frame.X);
        Assert.Equal(40 + (1040 - 720) / 2, frame.Y);
        Assert.True(frame.Y >= 40, "the window's top is inside the usable area, under the bar");
    }

    [Fact]
    public void With_a_taskbar_at_the_top_the_title_bar_stays_below_the_bar()
    {
        // the title bar (31 px) sits above the client area: the frame's top is the room's top when the frame fills the room's height
        WindowFrame frame = WindowPlacement.Place(0, 40, 1920, 1040, 1280, 700, 31);
        Assert.False(frame.Maximized);
        int frameTop = frame.Y - 31;
        Assert.True(frameTop >= 40, "the title bar is not under the taskbar");
        Assert.True(frameTop + 31 + 700 <= 40 + 1040, "the frame is not under the bottom edge of the room");
    }

    [Fact]
    public void A_taskbar_at_the_bottom_leaves_the_window_above_it()
    {
        WindowFrame frame = WindowPlacement.Place(0, 0, 1920, 1040, 1280, 720, 0);
        Assert.Equal(new WindowFrame(false, 320, 160), frame);
        Assert.True(frame.Y + 720 <= 1040, "the window ends above the taskbar");
    }

    [Fact]
    public void A_taskbar_at_the_left_moves_the_window_right_of_it()
    {
        WindowFrame frame = WindowPlacement.Place(60, 0, 1860, 1080, 1280, 720, 0);
        Assert.Equal(new WindowFrame(false, 60 + (1860 - 1280) / 2, 180), frame);
        Assert.True(frame.X >= 60, "the window starts right of the taskbar");
    }

    [Fact]
    public void A_window_wider_than_the_room_is_maximised()
    {
        WindowFrame frame = WindowPlacement.Place(0, 0, 1366, 768, 1920, 600, 0);
        Assert.True(frame.Maximized);
        Assert.Equal(new WindowFrame(true, 0, 0), frame);
    }

    [Fact]
    public void A_window_taller_than_the_room_is_maximised_at_the_room_origin()
    {
        // 1080 does not fit in 1040 (a bottom taskbar on a 1920 x 1080 screen): the engine fills the room
        WindowFrame frame = WindowPlacement.Place(0, 0, 1920, 1040, 1920, 1080, 0);
        Assert.Equal(new WindowFrame(true, 0, 0), frame);
    }

    [Fact]
    public void A_title_bar_that_makes_the_frame_too_tall_maximises_the_window()
    {
        WindowFrame frame = WindowPlacement.Place(0, 40, 1920, 1040, 1920, 1009, 31);
        Assert.True(frame.Maximized, "31 + 1009 does not fit in 1040 with the window's height");
    }

    [Fact]
    public void A_screen_smaller_than_the_window_and_a_room_exactly_its_size_are_maximised()
    {
        Assert.True(WindowPlacement.Place(0, 0, 800, 600, 1920, 1080, 0).Maximized);
        Assert.True(WindowPlacement.Place(0, 40, 1280, 720, 1280, 720, 0).Maximized, "a window that fills the room has no room left for itself");
    }
}
