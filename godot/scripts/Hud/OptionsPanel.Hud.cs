using Godot;
using Anomaly.Client.Shared;
using I18n = Anomaly.Core.DmShim.I18n;

namespace Anomaly.Client.Hud;

// The HUD's own options (HudOptions) under Interface, HUD: short labels, the explanation as hover text.
public partial class OptionsPanel
{
    partial void AddHudRows(VBoxContainer ui, PlayOptions options)
    {
        HudOptions hud = options.Hud;
        // DV780: how much smaller the other hand's box is (the boxes stand together between the bottom slots either way, as tg lays them out)
        ui.AddChild(Tip(Choice(I18n.T("Hands"), new[] { (I18n.T("Active larger"), (int)HandsArrangement.Split), (I18n.T("Nearly even"), (int)HandsArrangement.Together) },
            (int)hud.Hands, v => hud.Hands = (HandsArrangement)v),
            I18n.T("Active larger: the other hand's box is clearly smaller. Nearly even: it is only a little smaller, and the swap key's cap sits at its bottom corner.")));
        // DV789: tg's inventory button at the bottom left, opening the worn clothing slots above it
        ui.AddChild(Tip(Check(I18n.T("Worn slots tab"), hud.WornTab, v => hud.WornTab = v),
            I18n.T("tg's inventory button at the bottom left of the screen: click it in cursor mode to open your worn clothing slots above it, and again to close them. "
                + "While open, the slots stand over the lower left of the chat lines.")));
        // DV795: the top-left action row with its empty slots too
        ui.AddChild(Tip(Check(I18n.T("Show all nine action slots"), hud.ActionRow, v => hud.ActionRow = v),
            I18n.T("The row of action slots at the top left (Shift+1 to Shift+9) shows its empty slots too, not only the ones holding an action. "
                + "Drag an action from the actions menu onto any slot.")));
    }
}
