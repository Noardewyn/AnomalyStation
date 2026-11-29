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
        // DV780: the hand boxes split or together, and tg's worn storage slots at the row's ends
        ui.AddChild(Tip(Choice(I18n.T("Hands"), new[] { (I18n.T("Split"), (int)HandsArrangement.Split), (I18n.T("Together"), (int)HandsArrangement.Together) },
            (int)hud.Hands, v => hud.Hands = (HandsArrangement)v),
            I18n.T("Split: a hand either side of the belt bar. Together: both hands side by side in the middle of the bottom row, the belt bar either side of them.")));
        ui.AddChild(Tip(Check(I18n.T("Backpack, belt and suit storage slots beside the hands"), hud.StorageSlots, v => hud.StorageSlots = v),
            I18n.T("Your worn backpack and belt at the left end of the bottom row and your suit storage at its right end, used as in the inventory. "
                + "The row is drawn a little smaller to make room, so nothing around it moves.")));
        // DV789: tg's inventory button at the bottom left, opening the worn clothing slots above it
        ui.AddChild(Tip(Check(I18n.T("Worn slots tab"), hud.WornTab, v => hud.WornTab = v),
            I18n.T("tg's inventory button at the bottom left of the screen: click it in cursor mode to open your worn clothing slots above it, and again to close them. "
                + "While open, the slots stand over the lower left of the chat lines.")));
    }
}
