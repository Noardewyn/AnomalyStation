using System.Linq;
using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

public partial class OptionsPanel
{
    private Control _titleBar;

    // DV740: the interface theme, under Theme; Classic is the game's own look
    partial void AddThemeRows(VBoxContainer ui, PlayOptions options)
    {
        (string, int)[] themes = Enum.GetValues<UiTheme>().Select(t => (InterfaceColors.TitleOf(t), (int)t)).ToArray();
        ui.AddChild(Tip(Choice("Interface theme", themes, (int)options.Theme, v => options.Theme = (UiTheme)v),
            "The colours of the interface: Settings, the Esc menu, the chat window, machine and console windows (a vending machine, a dispenser) and "
            + "the HUD's panels (the storage, character and strip panels, the alert chips, the minimap's frame). "
            + "Classic is the game's own look; Midnight to Detective are tg's HUD styles, in tg's own colours, and draw the hands, slots and buttons in that style's art."));
    }

    // DV740: Settings' own panel, title bar, tabs, buttons and switches in the theme, at once when it changes
    private void ApplyInterfaceTheme()
    {
        if (_titleBar == null)
            return;
        AddThemeStyleboxOverride("panel", PanelStyle.Dark(1f, InterfaceThemes.Current));
        MenuStyle.Restyle(_titleBar, InterfaceThemes.Current);
        Theme = MenuStyle.ThemeFor(InterfaceThemes.Current);
    }

    public override void _EnterTree()
    {
        InterfaceThemes.Changed += ApplyInterfaceTheme;
        ApplyInterfaceTheme();
    }

    public override void _ExitTree() => InterfaceThemes.Changed -= ApplyInterfaceTheme;
}
