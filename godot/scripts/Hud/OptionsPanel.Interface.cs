using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

// The Settings window's Interface tab, in sections: Theme, HUD, Windows. A feature adds its rows by implementing a hook of its own in a file of its
// own (OptionsPanel.<Feature>.cs, as OptionsPanel.Theme.cs does), so features never edit the same lines; a hook left unimplemented compiles to
// nothing, and a heading with no rows under it hides itself.
public partial class OptionsPanel
{
    partial void AddThemeRows(VBoxContainer ui, PlayOptions options);
    partial void AddHudRows(VBoxContainer ui, PlayOptions options);

    private void BuildInterfaceTab(VBoxContainer ui, PlayOptions options)
    {
        Section(ui, "Theme", () => AddThemeRows(ui, options));
        Section(ui, "HUD", () => { AddHudRows(ui, options); AddBaseHudRows(ui, options); });
        Section(ui, "Windows", () => AddBaseWindowRows(ui, options));
        Section(ui, "Hints", () => AddHintRows(ui, options));
    }

    // a heading and the rows under it; the heading hides when there are none
    private void Section(VBoxContainer ui, string title, Action rows)
    {
        _describeGroup = title; // the guidebook's Settings page (OptionsPanel.Guidebook.cs)
        Label heading = Heading(title);
        ui.AddChild(heading);
        int before = ui.GetChildCount();
        rows();
        heading.Visible = ui.GetChildCount() > before;
    }

    // the HUD's own rows
    private void AddBaseHudRows(VBoxContainer ui, PlayOptions options)
    {
        ui.AddChild(Slider("Crosshair size", 50, 400, 10, options.CrosshairScalePercent, v => options.CrosshairScalePercent = (int)v, "%"));
        ui.AddChild(Check("Minimap (in cursor mode: drag the map to look around, its edge to move it, the wheel zooms)", options.Minimap, v => options.Minimap = v)); // D315
        ui.AddChild(Slider("Minimap size", 50, 300, 10, options.MinimapSizePercent, v => options.MinimapSizePercent = (int)v, "%"));
        ui.AddChild(Slider("Minimap text size", 50, 400, 10, options.MinimapTextPercent, v => options.MinimapTextPercent = (int)v, "%"));
        ui.AddChild(Slider("HUD scale", PlayOptions.MinUiScale, PlayOptions.MaxUiScale, 5, options.UiScalePercent, v => options.UiScalePercent = (int)v, "%"));
        // the HUD elements' own scales, times the HUD scale, in a framed group of their own
        var parts = new VBoxContainer();
        parts.AddThemeConstantOverride("separation", 6);
        parts.AddChild(new Label { Text = "HUD elements (times the HUD scale)" });
        (string Text, int Value, Action<int> Set)[] partScales =
        {
            ("Hands and hotbar (bottom)", options.BarScalePercent, v => options.BarScalePercent = v),
            ("Action buttons (top left)", options.ActionsScalePercent, v => options.ActionsScalePercent = v),
            ("Character status (bottom right)", options.VitalsScalePercent, v => options.VitalsScalePercent = v),
            ("Buttons (bottom right)", options.CornerScalePercent, v => options.CornerScalePercent = v),
            ("Status effects (right)", options.AlertsScalePercent, v => options.AlertsScalePercent = v),
            ("Tooltip beside the cursor", options.TipScalePercent, v => options.TipScalePercent = v),
            ("Ping and FPS (top right)", options.StatsScalePercent, v => options.StatsScalePercent = v),
        };
        foreach ((string text, int value, Action<int> set) in partScales)
            parts.AddChild(Slider(text, PlayOptions.MinPartScale, PlayOptions.MaxPartScale, 5, value, v => set((int)v), "%"));
        parts.AddChild(Slider("Chat over the view (chat window closed)", PlayOptions.MinChatLinesScale, PlayOptions.MaxChatLinesScale, 5, options.ChatLinesScalePercent,
            v => options.ChatLinesScalePercent = (int)v, "%"));
        var partsFrame = new PanelContainer();
        partsFrame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(1, 1, 1, 0.04f), BorderColor = new Color(1, 1, 1, 0.18f),
            BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
            ContentMarginLeft = 8, ContentMarginTop = 6, ContentMarginRight = 8, ContentMarginBottom = 8,
        });
        partsFrame.AddChild(parts);
        ui.AddChild(partsFrame);
        ui.AddChild(Slider("HUD text opacity (top right corner, camera mode)", 10, 100, 5, options.HudTextOpacityPercent, v => options.HudTextOpacityPercent = (int)v, "%"));
        ui.AddChild(Slider("Wheel opacity", 10, 100, 5, options.RadialOpacityPercent, v => options.RadialOpacityPercent = (int)v, "%"));
        // ui-overhaul.md 18: the wheels' and the "Things here" grid's own size, not the HUD's UI scale
        ui.AddChild(Slider("Wheel and Things here size", 50, 200, 5, options.RadialScalePercent, v => options.RadialScalePercent = (int)v, "%"));
    }

    // the windows' and the chat window's own rows
    private void AddBaseWindowRows(VBoxContainer ui, PlayOptions options)
    {
        ui.AddChild(Slider("Windows and tooltips scale (Ctrl+=, Ctrl+-)", PlayOptions.MinWindowScale, PlayOptions.MaxWindowScale, 5, options.WindowScalePercent, v => options.WindowScalePercent = (int)v, "%"));
        ui.AddChild(Slider("Chat window scale", PlayOptions.MinWindowScale, PlayOptions.MaxWindowScale, 5, options.ChatScalePercent, v => options.ChatScalePercent = (int)v, "%"));
        ui.AddChild(Slider("Windows opacity", 10, 100, 5, options.WindowOpacityPercent, v => options.WindowOpacityPercent = (int)v, "%"));
        ui.AddChild(Slider("Chat background opacity", 0, 100, 5, options.ChatOpacityPercent, v => options.ChatOpacityPercent = (int)v, "%")); // chat.md 7.1
    }
}
