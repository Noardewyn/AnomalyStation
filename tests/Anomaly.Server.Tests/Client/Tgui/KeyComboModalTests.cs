using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The client's KeyComboModal (tg's key-combo window): a key pressed turns into tg's form with its modifiers, the window waits for one key,
/// shows it, Esc puts the old key back, Enter submits it; and a vending window starts in the layout the server sends.
/// </summary>
public class KeyComboModalTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Render(string json = "{\"init_value\":\"F\",\"message\":\"Please bind a key for this action.\",\"title\":\"Key Input\"}")
    {
        var c = new TguiContext(1, "KeyComboModal", "Key Input", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);
        KeyComboModal.Render(c);
        return c;
    }

    [Fact]
    public void AKeyIsTgsNameWithItsModifiers()
    {
        Assert.Equal("ShiftF", KeyComboModal.Format("F", false, false, true));
        Assert.Equal("AltCtrlShift1", KeyComboModal.Format("Key1", true, true, true));
        Assert.Equal("CtrlNumpad1", KeyComboModal.Format("Kp1", false, true, false));
        Assert.Equal("North", KeyComboModal.Format("Up", false, false, false));
        Assert.Equal("Southeast", KeyComboModal.Format("Pagedown", false, false, false));
        Assert.Equal("F12", KeyComboModal.Format("F12", false, false, false));
        Assert.Equal("`", KeyComboModal.Format("Quoteleft", false, false, false));
        Assert.Null(KeyComboModal.Format("Shift", false, false, true)); // a modifier alone waits on
        Assert.Null(KeyComboModal.Format("Escape", false, false, false));
        Assert.Null(KeyComboModal.Format("Menu", false, false, false)); // a key tg has no name for
    }

    [Fact]
    public void TheWindowTakesOneKeyAndEnterSubmitsIt()
    {
        TguiContext c = Render();
        Assert.NotNull(c.OnKeyCombo); // waiting for a key
        Assert.Null(c.OnEnter);
        c.OnKeyCombo("CtrlK");
        c = Render();
        Assert.Null(c.OnKeyCombo);
        c.OnEnter();
        Assert.Equal(("submit", "{\"entry\":\"CtrlK\"}"), _acts.Single());
    }

    [Fact]
    public void EscWhileWaitingPutsTheOldKeyBack()
    {
        TguiContext c = Render();
        c.OnKeyCombo("Escape");
        c = Render();
        c.OnEnter();
        Assert.Equal(("submit", "{\"entry\":\"F\"}"), _acts.Single());
    }

    [Fact]
    public void AVendingWindowStartsInTheLayoutTheServerSends()
    {
        var c = new TguiContext(1, "SmartVend", "w", 2, UiValue.FromJson("{\"contents\":{},\"name\":\"fridge\"}"), (_, _) => { }, new TguiLocalState()) { Layout = "list" };
        UiNode tree = SmartVend.Render(c);
        Assert.Equal("border-all", tree.Walk().First(n => n.Key == "layout").Icon); // the toggle offers the grid back
    }
}
