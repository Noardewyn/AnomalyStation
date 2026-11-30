using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

public partial class OptionsPanel
{
    // DV760: the hints beside the crosshair and over the hands, under the Interface tab's Hints heading
    private void AddHintRows(VBoxContainer ui, PlayOptions options)
    {
        var hintMode = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hintMode.AddItem("Off: the name only", (int)HintMode.Off);
        hintMode.AddItem("Classic: tg's keyed actions", (int)HintMode.Classic);
        hintMode.AddItem("Basic: the main actions", (int)HintMode.Basic);
        hintMode.AddItem("All: every action", (int)HintMode.All);
        hintMode.Selected = hintMode.GetItemIndex((int)options.Hints);
        hintMode.ItemSelected += index => Apply(() => options.Hints = (HintMode)hintMode.GetItemId((int)index));
        ui.AddChild(Row("Actions listed beside the crosshair", hintMode));
        ui.AddChild(Check("Hints beside the crosshair", options.CrosshairHints, v => options.CrosshairHints = v));
        ui.AddChild(Check("Held item's hint strip over the hands", options.HeldStrip, v => options.HeldStrip = v));
        ui.AddChild(Check("Show the keys", options.HintKeys, v => options.HintKeys = v));
        ui.AddChild(Check("Text only (no chips, boxes or backgrounds)", options.HintTextOnly, v => options.HintTextOnly = v));
        ui.AddChild(Slider("Hint opacity", 10, 100, 5, options.HintOpacityPercent, v => options.HintOpacityPercent = (int)v, "%"));
    }
}
