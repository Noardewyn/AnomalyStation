using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// tg's minimap display, a client window, frees the pointer but leaves the keys to the game: the player walks with it open (and walks out of
/// a reconnaissance platform's range, which closes it); the menus and the console still take both.
/// </summary>
public class PanelGateTests
{
    [Fact]
    public void TheMinimapWindowLeavesTheKeysToTheGame()
    {
        Assert.False(PanelGate.HoldsKeys(OpenPanels.MinimapWindow));
        Assert.True(PanelGate.HoldsPointer(OpenPanels.MinimapWindow));
    }

    [Fact]
    public void TheMenusTakeTheKeysAndThePointer()
    {
        foreach (OpenPanels panel in new[] { OpenPanels.EscMenu, OpenPanels.Options, OpenPanels.Console, OpenPanels.Guidebook })
        {
            Assert.True(PanelGate.HoldsKeys(panel), panel.ToString());
            Assert.True(PanelGate.HoldsKeys(panel | OpenPanels.MinimapWindow), panel + " over the minimap");
            Assert.True(PanelGate.HoldsPointer(panel), panel.ToString());
        }
        Assert.False(PanelGate.HoldsKeys(OpenPanels.None));
        Assert.False(PanelGate.HoldsPointer(OpenPanels.None));
    }
}
