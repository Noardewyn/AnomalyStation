using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/VaultController.tsx: the derelict vault's
// controller (mapfluff/ruins/spaceruin_code/TheDerelict.dm ui_data): the lock button, usable once the siphoned charge is full.
// Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class VaultController
{
    // tg: VaultController.tsx:56
    private static readonly (string, double, double)[] ChargeRanges =
    {
        ("good", 1, double.PositiveInfinity),
        ("average", 0.3, 1),
        ("bad", double.NegativeInfinity, 0.3),
    };

    // tg: VaultController.tsx:19
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        bool locked = data.Truthy("doorstatus");
        double stored = data.Num("stored");
        double max = data.Num("max");
        return c.Window(300, 120, null, new UiNode(UiKind.Section)
        {
            Key = "lock",
            Title = "Lock Status: ",
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "togglelock",
                Text = locked ? "Locked" : "Unlocked",
                Icon = locked ? "lock" : "unlock",
                Disabled = stored < max,
                OnClick = () => c.Act("togglelock"),
            },
        }.With(new UiNode(UiKind.LabeledList).With(
            // tg: VaultController.tsx:48  VaultList
            new UiNode(UiKind.LabeledItem) { Label = "Charge" }.With(new UiNode(UiKind.ProgressBar)
            {
                Key = "charge",
                Value = max != 0 ? stored / max : 0,
                Ranges = ChargeRanges,
                Text = TguiFormat.ToFixed(stored / 1000) + " / " + TguiFormat.ToFixed(max / 1000) + " kW",
            }))));
    }
}
