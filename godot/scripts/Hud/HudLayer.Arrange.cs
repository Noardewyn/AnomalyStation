using I18n = Anomaly.Core.DmShim.I18n;
using System.Linq;
using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

// DEVIATION(DV787): arranging the docked HUD's modules in cursor mode (HudArrangement). A docked section's header has a pop-out button at its right
// end (not Chat's) and drags up or down the bar to reorder, or out past its inner edge to float; a floating piece, and the Status pane while the map's
// pane stands over it (it has no header then), has a name tab over its top left with a Float or Dock button, and drags by the tab; dropped on the bar it
// docks where a line shows. A dock that would leave the chat under half the bar is refused (ArrangeRefused). DV790: the map's tab (PlaceTabs): its
// Float button and a drag of it off the bar float the map. Out of cursor mode nothing shows and nothing moves.
public partial class HudLayer
{
    /// <summary>DV787: a dock was refused; the line says why (the scene shows it to the player).</summary>
    public event Action<string> ArrangeRefused;

    private readonly Dictionary<HudModule, (Control Strip, Label Name, Button Button)> _handles = new();
    private (HudModule Module, Vector2 Grab, bool Docked, Vector2 From)? _drag;
    private bool _dragMoved;

    // the modules' handles for this frame's layout: shown in cursor mode only, over a docked section's header or as a floating piece's tab
    private void PlaceHandles(in HudMetrics metrics)
    {
        float u = UiTokens.Unit(metrics);
        int size = Math.Max(8, (int)MathF.Round(HudFrame.SectionHeading * 0.75f * u));
        foreach (HudModule module in Enum.GetValues<HudModule>())
        {
            if (module is HudModule.Chat or HudModule.Pane or HudModule.Info)
                continue;
            (Control strip, Label name, Button button) = Handle(module);
            DockModule place = Dock?.Of(module) ?? default;
            // the Status pane has no header while the map's pane stands over it: a name tab over its top left, as a floating piece's
            bool headless = module == HudModule.Status && place.Docked && place.Heading.Width <= 0f, tab = !place.Docked || headless;
            HudRect heading = module == HudModule.Container && !place.Docked && place.Body.Width <= 0f ? ContainerTab(metrics)
                : headless ? new HudRect(place.Body.Left, place.Body.Top - MathF.Round(HudFrame.SectionHeading * u), place.Body.Width, MathF.Round(HudFrame.SectionHeading * u))
                : place.Heading;
            strip.Visible = CursorMode && !Locked && heading.Width > 0f && (place.Docked || place.Body.Height > 0f || module == HudModule.Container);
            if (!strip.Visible)
                continue;
            // docked: the whole header (its title is the section's own), the pop-out button at its right end; floating: a tab with the name and Dock
            name.Text = tab ? I18n.T(HudFrame.Title(module)) : string.Empty; // docked: empty, still filling the row so the button stands at its right end
            name.AddThemeFontSizeOverride("font_size", size);
            // a header that is the strip of the Settings, lock and Commands buttons (Status's, with the map floating) leaves its right end to them; drag it out to float
            button.Visible = HudArrangement.Floats(module) && !(module == HudModule.Status && place.Docked && !headless);
            button.Text = place.Docked ? I18n.T("Float") : I18n.T("Dock");
            button.AddThemeFontSizeOverride("font_size", size);
            button.CustomMinimumSize = new Vector2(0f, heading.Height);
            (strip.Position, strip.Size) = (new Vector2(heading.Left, heading.Top), new Vector2(tab ? strip.GetCombinedMinimumSize().X : heading.Width, heading.Height));
            strip.SelfModulate = tab ? Colors.White : Colors.Transparent;
        }
        _view.DropLine = PointerAvailable && _drag is { } d && _dragMoved && Dock != null && OverBar(GetViewport().GetMousePosition())
            ? HudFrame.DropLine(Dock, HudFrame.DropIndex(Dock, GetViewport().GetMousePosition().Y), Math.Max(2f, MathF.Round(2f * u)), MathF.Round(UiTokens.StoragePanelGap * u))
            : null;
    }

    // a floating compact view at its own place: its tab over the column's top left
    private HudRect ContainerTab(in HudMetrics metrics)
    {
        float head = MathF.Round(HudFrame.SectionHeading * UiTokens.Unit(metrics));
        return _column.Column.Width > 0f && CompactShown ? new HudRect(_column.Column.Left, _column.Column.Top - head, _column.Column.Width, head) : default;
    }

    // DV787: where the compact view stands: docked, its Container section's body; floating, its own place over the hands, or that place moved to
    // the saved top left (kept on the screen and off the bar)
    private HudRect CompactBounds(in HudMetrics metrics)
    {
        HudRect own = CompactContainer.Bounds(metrics, _hands, CrosshairReach, Dock == null ? _chips : Array.Empty<HudRect>());
        DockModule place = Dock?.Of(HudModule.Container) ?? default;
        if (place.Docked)
            return place.Body;
        if (Dock != null && _options.Hud.Arrangement.IsDocked(HudModule.Container))
            return Dock.Chat with { Height = MathF.Round(HudFrame.ContainerBody * UiTokens.Unit(metrics)) }; // measure its room before the first opening
        if (Dock == null || !_options.Hud.Arrangement.Floating.TryGetValue(HudModule.Container, out (int X, int Y) saved))
            return own;
        (float x, float y) = HudArrangement.FromReference(saved, own.Width, metrics, _options.Hud.BarSide);
        return HudFrame.Clear(own with { Left = x, Top = y }, metrics, Dock.Bar);
    }

    private bool OverBar(Vector2 at) => Dock != null && at.X >= Dock.Bar.Left && at.X < Dock.Bar.Right;

    private (Control Strip, Label Name, Button Button) Handle(HudModule module)
    {
        if (_handles.TryGetValue(module, out var handle))
            return handle;
        var strip = new PanelContainer { Name = "Arrange" + module, MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.Move,
            TooltipText = HudArrangement.Floats(module) ? I18n.T("Drag to move; on the bar it docks") : I18n.T("Drag up or down the bar to reorder; onto the tabs to make it a tab"), Visible = false };
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var name = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var button = new Button { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        row.AddChild(name);
        row.AddChild(button);
        strip.AddChild(row);
        button.Pressed += () =>
        {
            if (Dock?.Of(module).Docked == true)
                PopOut(module, null);
            else
                TryDock(module, null);
        };
        strip.GuiInput += e => DragInput(module, e);
        _root.AddChild(strip);
        return _handles[module] = (strip, name, button);
    }

    private void DragInput(HudModule module, InputEvent e)
    {
        if (Locked)
        {
            _drag = null;
            return;
        }
        Vector2 at = GetViewport().GetMousePosition();
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } press)
        {
            DockModule place = Dock?.Of(module) ?? default;
            if (press.Pressed && Dock != null)
            {
                HudRect body = module == HudModule.Container && !place.Docked && place.Body.Width <= 0f ? _column.Column : place.Body;
                (_drag, _dragMoved) = ((module, at - new Vector2(body.Left, body.Top), place.Docked, at), false);
                return;
            }
            if (!press.Pressed && _drag is { } drag && drag.Module == module)
            {
                _drag = null;
                if (!_dragMoved || Dock == null)
                    return;
                if (OverBar(at))
                    TryDock(module, HudFrame.DropIndex(Dock, at.Y));
                else if (drag.Docked)
                    PopOut(module, at - drag.Grab);
                else
                    Changed();
            }
            return;
        }
        if (e is InputEventMouseMotion && _drag is { } moving && moving.Module == module)
        {
            _dragMoved |= at.DistanceTo(moving.From) > 4f;
            if (_dragMoved && !moving.Docked && HudArrangement.Floats(module)) // a floating piece follows the pointer
                _options.Hud.Arrangement.Move(module, Reference(module, at - moving.Grab, Dock));
        }
    }

    private static bool Inside(HudRect r, Vector2 at) => at.X >= r.Left && at.X < r.Right && at.Y >= r.Top && at.Y < r.Bottom;

    private readonly Dictionary<HudModule, (Control Tab, Button PopOut)> _tabs = new();
    private (HudModule Tab, Vector2 From)? _tabDrag;

    // DV790: the tabbed pane's tabs as press targets over the strip LiveHudView draws: a press shows the tab; the Map tab's Float button (cursor mode)
    private void PlaceTabs(in HudMetrics metrics)
    {
        int size = HudFrame.StripFont(UiTokens.Unit(metrics));
        float pad = MathF.Round(HudFrame.SectionPad * UiTokens.Unit(metrics));
        foreach (HudModule module in new[] { HudModule.Map })
        {
            (Control tab, Button popOut) = TabControl(module);
            HudRect rect = Dock?.PaneTabs.FirstOrDefault(p => p.Tab == module).Rect ?? default;
            tab.Visible = rect.Width > 0f;
            if (!tab.Visible)
                continue;
            (tab.Position, tab.Size) = (new Vector2(rect.Left, rect.Top), new Vector2(rect.Width, rect.Height));
            popOut.Visible = module == HudModule.Map && CursorMode && !Locked;
            popOut.AddThemeFontSizeOverride("font_size", size);
            (popOut.Position, popOut.Size) = (new Vector2(rect.Width + pad, 0f), new Vector2(popOut.GetCombinedMinimumSize().X, rect.Height)); // beside the tab, its title clear
        }
    }

    /// <summary>DV790: the docked strip's Settings button was pressed (the scene opens the Settings window, as F10 does).</summary>
    public event Action SettingsPressed;

    private Button _settings;
    private Button _paneLock;

    /// <summary>DV790: whether the panes are locked now: the saved choice, ignored while there is no strip to show the lock on (<see cref="HudFrame.PanesLocked"/>).</summary>
    private bool Locked => HudFrame.PanesLocked(_options.Hud.PanesLocked, Dock);

    /// <summary>DV790: the text size of the strip's buttons, for the Commands button to match Settings (<see cref="HudFrame.StripFont"/>).</summary>
    public int StripFontSize { get; private set; }

    // DV790: "Settings" at the right end of the map pane's strip (or Status's header while the map floats), "Stat Panel" left of it (StatPanelWindow, InfoHeading); both
    // flat, one text size, one height and baseline (HudFrame.StripButton)
    private void PlaceSettings(in HudMetrics metrics)
    {
        if (_settings == null)
        {
            _settings = new Button { Name = "DockSettings", Text = I18n.T("Settings"), Flat = true, FocusMode = Control.FocusModeEnum.None, Visible = false };
            _settings.Pressed += () => SettingsPressed?.Invoke();
            _root.AddChild(_settings);
            _paneLock = new Button { Name = "DockPaneLock", Flat = true, FocusMode = Control.FocusModeEnum.None, Visible = false };
            _paneLock.Pressed += () =>
            {
                _options.Hud.PanesLocked = !_options.Hud.PanesLocked;
                _drag = null;
                Changed();
            };
            _root.AddChild(_paneLock);
        }
        HudRect strip = HudFrame.Strip(Dock);
        _settings.Visible = _paneLock.Visible = strip.Width > 0f;
        if (!_settings.Visible)
            return;
        float u = UiTokens.Unit(metrics);
        StripFontSize = HudFrame.StripFont(u);
        _settings.AddThemeFontSizeOverride("font_size", StripFontSize);
        HudRect at = HudFrame.StripButton(strip, u, strip.Right, _settings.GetCombinedMinimumSize().X);
        (_settings.Position, _settings.Size) = (new Vector2(at.Left, at.Top), new Vector2(at.Width, at.Height));
        _paneLock.Text = _options.Hud.PanesLocked ? "🔒" : "🔓";
        _paneLock.TooltipText = _options.Hud.PanesLocked ? I18n.T("Unlock HUD panes") : I18n.T("Lock HUD panes");
        _paneLock.AddThemeFontSizeOverride("font_size", StripFontSize);
        HudRect lockAt = HudFrame.StripButton(strip, u, at.Left, _paneLock.GetCombinedMinimumSize().X);
        (_paneLock.Position, _paneLock.Size) = (new Vector2(lockAt.Left, lockAt.Top), new Vector2(lockAt.Width, lockAt.Height));
    }

    private (Control Tab, Button PopOut) TabControl(HudModule module)
    {
        if (_tabs.TryGetValue(module, out var made))
            return made;
        var tab = new Control { Name = "PaneTab" + module, MouseFilter = Control.MouseFilterEnum.Stop, Visible = false,
            TooltipText = I18n.T("The map; in cursor mode drag it off the bar to float it") };
        var popOut = new Button { Text = I18n.T("Float"), FocusMode = Control.FocusModeEnum.None, Visible = false };
        popOut.Pressed += () => PopOut(HudModule.Map, null);
        tab.AddChild(popOut);
        tab.GuiInput += e => TabInput(module, e);
        _root.AddChild(tab);
        return _tabs[module] = (tab, popOut);
    }

    // a drag of the map's tab off the bar floats the map there
    private void TabInput(HudModule module, InputEvent e)
    {
        Vector2 at = GetViewport().GetMousePosition();
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } press || Dock == null)
            return;
        if (press.Pressed)
        {
            _tabDrag = (module, at);
            return;
        }
        if (_tabDrag is not { } drag || drag.Tab != module)
            return;
        _tabDrag = null;
        bool moved = at.DistanceTo(drag.From) > 4f && CursorMode && !Locked;
        if (moved && !OverBar(at))
            PopOut(HudModule.Map, at);
    }

    // a floating piece's top left on the screen as its saved reference place (its width, as `layout` floats it, mirrors it with the bar on the left)
    private (int X, int Y) Reference(HudModule module, Vector2 topLeft, DockedLayout layout)
        => HudArrangement.ToReference(topLeft.X, topLeft.Y, module == HudModule.Container ? _column.Column.Width : layout?.Of(module).Body.Width ?? 0f,
            _dockMetrics, _options.Hud.BarSide);

    // floats a docked module at its default place, or with its top left at `at` (the drop point less where its header was grabbed)
    private void PopOut(HudModule module, Vector2? at)
    {
        HudArrangement arrangement = _options.Hud.Arrangement;
        if (!arrangement.PopOut(module))
            return;
        if (at is Vector2 topLeft)
            arrangement.Move(module, Reference(module, topLeft, DockFor(_dockMetrics, arrangement)));
        Changed();
    }

    private void TryDock(HudModule module, int? index)
    {
        HudArrangement arrangement = _options.Hud.Arrangement, candidate = arrangement.WithDocked(module, index);
        string refusal = arrangement.IsDocked(module) ? null : HudFrame.DockRefusal(DockFor(_dockMetrics, candidate), module, DockFor(_dockMetrics, new HudArrangement())?.MapCut ?? 0f);
        if (refusal != null)
        {
            ArrangeRefused?.Invoke(I18n.T(refusal));
            return;
        }
        arrangement.Take(candidate);
        Changed();
    }

    /// <summary>DV787: every module back to its default for the current centring mode (Settings' "Reset HUD arrangement").</summary>
    public void ResetArrangement()
    {
        _options.Hud.Arrangement.Reset();
        Changed();
    }

    private void Changed() => DockResized?.Invoke();
}
