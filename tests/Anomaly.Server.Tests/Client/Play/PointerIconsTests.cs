using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>The crosshair's pointer icon (protocol version 111): BYOND's pointer states, the hotspot and the size.</summary>
public class PointerIconsTests
{
    private static Func<string, bool> Has(params string[] states) => s => states.Contains(s);

    [Fact]
    public void All_stands_for_every_case_and_the_plain_state_for_a_missing_one()
    {
        // throw_target.dmi: "all" first; mecha_mouse.dmi has "all", "" and "over"
        Assert.Equal("all", PointerIcons.StateFor(Has("all", "", "over"), over: true, dragging: true));
        // examine_pointer.dmi: only the plain state
        Assert.Equal("", PointerIcons.StateFor(Has(""), over: true, dragging: false));
        Assert.Equal("over", PointerIcons.StateFor(Has("", "over", "drag"), over: true, dragging: false));
        Assert.Equal("drag", PointerIcons.StateFor(Has("", "over", "drag"), over: true, dragging: true));
        Assert.Equal("", PointerIcons.StateFor(Has("", "over", "drag"), over: false, dragging: false));
        Assert.Null(PointerIcons.StateFor(Has("glow"), over: false, dragging: false));
    }

    [Fact]
    public void The_hotspot_is_the_dmis_or_the_middle()
    {
        Assert.Equal((15f, 15f), PointerIcons.Hotspot("15,15,1", 32, 32)); // cult_target.dmi
        Assert.Equal((0f, 0f), PointerIcons.Hotspot("0,0,1", 32, 32)); // examine_pointer.dmi: the arrow's tip
        Assert.Equal((32f, 32f), PointerIcons.Hotspot(null, 64, 64)); // weapon_pointer.dmi has none: its crosshair's middle
        Assert.Equal((16f, 16f), PointerIcons.Hotspot("bad", 32, 32));
        Assert.Equal((32f, 0f), PointerIcons.Hotspot("40,-3,1", 32, 32));
    }

    [Fact]
    public void The_icon_is_drawn_at_a_whole_multiple_of_the_screens_height()
    {
        Assert.Equal(2f, PointerIcons.PixelScale(1080f, 1f));
        Assert.Equal(1f, PointerIcons.PixelScale(400f, 1f));
        Assert.Equal(4f, PointerIcons.PixelScale(2160f, 1f));
        Assert.Equal(3f, PointerIcons.PixelScale(1080f, 1.5f));
    }
}
