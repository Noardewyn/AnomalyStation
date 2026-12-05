using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>D282: Tab owns cursor mode; a window opened frees the pointer and its closing takes it back, unless Tab was pressed.</summary>
public class MouseOwnerTests
{
    [Fact]
    public void AWindowFreesThePointerAndItsClosingTakesItBack()
    {
        var mouse = new MouseOwner();
        Assert.False(mouse.Free(overlay: false));
        Assert.True(mouse.Windows(true));
        Assert.True(mouse.CursorMode);
        Assert.False(mouse.Windows(true)); // still open: nothing changes
        Assert.True(mouse.Windows(false));
        Assert.False(mouse.CursorMode);
    }

    [Fact]
    public void TabWinsOverTheWindows()
    {
        var mouse = new MouseOwner();
        mouse.Windows(true);
        mouse.Set(false); // Tab while the window is open: back to the view, the window stays
        Assert.False(mouse.Windows(false));
        Assert.False(mouse.CursorMode);

        mouse.Set(true); // cursor mode by Tab, then a window opens and closes: cursor mode stays
        mouse.Windows(true);
        mouse.Windows(false);
        Assert.True(mouse.CursorMode);
    }

    [Fact]
    public void AnOverlayFreesThePointerWithoutCursorMode()
    {
        var mouse = new MouseOwner();
        Assert.True(mouse.Free(overlay: true));
        Assert.False(mouse.CursorMode);
    }

    // DV721: letting go of the held cursor key never takes the mouse from an interface that still needs it (in combat mode a captured click
    // would be an attack on the world; the rule is the same whatever the mode, which the scene does not read here)
    [Theory]
    [InlineData(true, false, false, true)]  // nothing open: the view takes the mouse back
    [InlineData(true, true, false, false)]  // the inventory, its strip column or a container, a window, the actions menu
    [InlineData(true, false, true, false)]  // a press begun on the HUD, still held (a drag of an item to a slot)
    [InlineData(true, true, true, false)]
    [InlineData(false, false, false, false)] // the cursor already captured: nothing to give back
    public void LettingGoOfTheHeldKeyKeepsTheMouseForAnOpenInterface(bool cursorMode, bool interfaceOpen, bool pressHeld, bool captures)
    {
        Assert.Equal(captures, MouseOwner.HoldReleaseCaptures(cursorMode, interfaceOpen, pressHeld));
    }

    [Fact]
    public void ClosingTheInterfaceGivesTheMouseBackAsWithoutTheHoldOption()
    {
        var mouse = new MouseOwner();
        mouse.Windows(true); // a window opens: cursor mode on, by the window
        Assert.True(mouse.CursorMode);
        Assert.False(MouseOwner.HoldReleaseCaptures(mouse.CursorMode, interfaceOpen: true, pressHeld: false)); // the held key let go meanwhile
        mouse.Windows(false); // it closes
        Assert.False(mouse.CursorMode);
    }

    [Fact]
    public void ACompactPanelOnlyReturnsTheCursorItFreed()
    {
        var mouse = new MouseOwner();
        Assert.True(mouse.Windows(true, reopened: true));
        Assert.True(MouseOwner.HoldReleaseCaptures(mouse.CursorMode, interfaceOpen: false, pressHeld: false));
        mouse.Set(false);
        Assert.False(mouse.Windows(true)); // The panel stays open while the player looks around.
        Assert.False(mouse.CursorMode);
        Assert.True(mouse.Windows(true, reopened: true));
        Assert.False(mouse.Windows(true)); // The panel closes while another window still needs the pointer.
        Assert.True(mouse.CursorMode);
        Assert.True(mouse.Windows(false));
        Assert.False(mouse.CursorMode);

        mouse.Set(true); // The player had already freed the cursor before opening the panel.
        Assert.False(mouse.Windows(true, reopened: true));
        Assert.False(mouse.Windows(false));
        Assert.True(mouse.CursorMode);
    }

    // DV721: Tab held frees the pointer, a machine's window opens, Tab is let go (kept free for the window), the window closes: the view has the
    // mouse again with no key held
    [Fact]
    public void AWindowOpenedWhileTheKeyIsHeldGivesTheMouseBackWhenItCloses()
    {
        var mouse = new MouseOwner();
        mouse.Set(true); // the held key frees the pointer
        Assert.False(mouse.Windows(true)); // a window opens: the pointer was free already
        Assert.False(MouseOwner.HoldReleaseCaptures(mouse.CursorMode, interfaceOpen: true, pressHeld: false)); // the key let go
        mouse.KeptForWindows();
        Assert.True(mouse.CursorMode);
        Assert.True(mouse.Windows(false)); // the last window closes
        Assert.False(mouse.CursorMode);
        // with no window open, the release is the key's own and keeps nothing for windows
        mouse.Set(true);
        mouse.KeptForWindows();
        mouse.Windows(true);
        mouse.Windows(false);
        Assert.True(mouse.CursorMode);
    }

    // DV721 with DV694: for hold and toggle, the inventory opened by I or reached by Tab, then every sequence of up to six key events a player
    // can make (Tab down, Tab up, I): the inventory is never shown with the mouse captured. The scene's own step is reproduced here: Tab and I
    // go through TabInventory's rules, the held key's release through HoldReleaseCaptures, and the view taking the mouse closes the inventory.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheInventoryIsNeverShownWithTheMouseCaptured(bool hold)
    {
        char[] events = { 'd', 'u', 'i' };
        int sequences = 0;
        foreach (string start in new[] { "i", "d" })
        {
            for (int length = 0; length <= 6; length++)
            {
                for (int n = 0; n < Pow(events.Length, length); n++)
                {
                    string seq = start + Sequence(events, n, length);
                    (bool cursor, bool inventory) = (false, false);
                    foreach (char e in seq)
                    {
                        (cursor, inventory) = e switch
                        {
                            'i' => TabInventory.InventoryPressed(cursor, inventory, humanHud: true),
                            'd' when hold && cursor => (cursor, inventory), // held: a press with the mouse already free does nothing
                            'd' => TabInventory.TabPressed(cursor, inventory),
                            'u' when hold && MouseOwner.HoldReleaseCaptures(cursor, inventory, pressHeld: false) => TabInventory.TabPressed(cursor, inventory),
                            _ => (cursor, inventory),
                        };
                        if (!cursor)
                            inventory = false; // CursorModeChanged: the overlay is never shown with the view captured
                        Assert.False(inventory && !cursor, $"{(hold ? "hold" : "toggle")} {seq}: the inventory shown with the mouse captured");
                    }
                    sequences++;
                }
            }
        }
        Assert.True(sequences > 2000);
    }

    private static int Pow(int b, int e) => e == 0 ? 1 : b * Pow(b, e - 1);

    private static string Sequence(char[] events, int n, int length)
    {
        var chars = new char[length];
        for (int k = 0; k < length; k++, n /= events.Length)
            chars[k] = events[n % events.Length];
        return new string(chars);
    }

    // DV721: with hold, letting go of Tab while the inventory is open keeps it open, so the next click lands on a slot of the inventory and never on
    // whatever stands behind it in the world
    [Fact]
    public void WithHoldLettingGoOfTabKeepsTheInventoryOpen()
    {
        (bool cursor, bool inventory) = TabInventory.InventoryPressed(false, false, humanHud: true);
        Assert.True(cursor && inventory);
        Assert.False(MouseOwner.HoldReleaseCaptures(cursor, inventory, pressHeld: false));
    }
}
