using System.Linq;
using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

public partial class OptionsPanel
{
    // DV740: the interface theme, under Theme; Classic is the game's own look
    partial void AddThemeRows(VBoxContainer ui, PlayOptions options)
    {
        (string, int)[] themes = Enum.GetValues<UiTheme>().Select(t => (InterfaceColors.TitleOf(t), (int)t)).ToArray();
        ui.AddChild(Tip(Choice("Interface theme", themes, (int)options.Theme, v => options.Theme = (UiTheme)v),
            "The colours of the HUD's panels: the storage panels, the character and strip panels, the alert chips and the minimap's frame. "
            + "Classic is the game's own look; Midnight to Detective are tg's HUD styles, in tg's own colours."));
    }
}
