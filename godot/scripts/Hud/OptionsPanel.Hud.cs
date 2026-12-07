using Godot;
using Anomaly.Client.Shared;
using I18n = Anomaly.Core.DmShim.I18n;

namespace Anomaly.Client.Hud;

// The HUD's own options (HudOptions) under Interface, HUD: short labels, the explanation as hover text.
public partial class OptionsPanel
{
    private Action _refreshHandSettings;
    internal void RefreshHandSettings() => _refreshHandSettings?.Invoke();

    private event Action RefreshDockControls;
    private Label _dockFallback;

    /// <summary>DV787: the height (percent of the bar) the player typed for the map: the layout shares it with a sized chat.</summary>
    public event Action<int> DockMapHeightChanged;

    /// <summary>DV790: the bar's heights or lock changed outside this window (a dragged divider): the rows follow.</summary>
    public void RefreshDockOptions() => RefreshDockControls?.Invoke();

    /// <summary>DV787: the Docked arrangement did not fit this screen and the Upstream one is drawn: say so under the layout choice.</summary>
    public void SetDockFallback(bool visible)
    {
        if (_dockFallback != null)
            _dockFallback.Visible = visible;
    }

    partial void AddHudRows(VBoxContainer ui, PlayOptions options)
    {
        HudOptions hud = options.Hud;
        bool Docked() => hud.Layout == HudLayoutKind.Docked;
        var upstream = new VBoxContainer { Visible = !Docked() };
        var dock = new VBoxContainer { Visible = Docked() };
        ui.AddChild(Tip(Choice(I18n.T("HUD layout"), new[] { (I18n.T("Upstream"), (int)HudLayoutKind.Upstream), (I18n.T("Docked"), (int)HudLayoutKind.Docked) },
            (int)hud.Layout, value =>
            {
                hud.Layout = (HudLayoutKind)value;
                (upstream.Visible, dock.Visible) = (!Docked(), Docked());
                if (!Docked())
                    SetDockFallback(false);
                _refreshHandSettings?.Invoke();
            }),
            I18n.T("Docked puts the map, Info, Status and chat in one bar at a side of the screen. In cursor mode, drag pane headers to move them and their dividers to resize them.")));
        ui.AddChild(_dockFallback = new Label
        {
            Visible = false, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = I18n.T("Docked needs more room at this HUD scale. Using the Upstream arrangement until it fits."),
        });

        var placement = Tip(Choice(I18n.T("Hand placement"), new[]
        {
            (I18n.T("Split"), (int)HandsArrangement.Split), (I18n.T("Together"), (int)HandsArrangement.Together)
        }, (int)hud.Hands, value => hud.SetBeltHandPlacement((HandsArrangement)value)),
            I18n.T("Split puts one hand on each side of the belt hotbar. Together puts both hands in the middle, with belt cells on each side."));
        var size = Tip(Choice(I18n.T("Hand box size"), new[]
        {
            (I18n.T("Active larger"), (int)HandsArrangement.Split), (I18n.T("Nearly even"), (int)HandsArrangement.Together)
        }, (int)hud.HandBoxSize(false), value => hud.SlotHandSize = (HandsArrangement)value),
            I18n.T("In slot-key mode the hands stay side by side in the middle. Active larger makes the active hand clearly bigger. Nearly even makes their sizes closer and moves the swap key label to the inactive hand's corner."));
        // DV782: the docked bar's own hands and storage choices (the belt hotbar's placement, or the slot keys' sizing, by the server's mode)
        var dockPlacement = Tip(Choice(I18n.T("Hand placement"), new[]
        {
            (I18n.T("Split"), (int)HandsArrangement.Split), (I18n.T("Together"), (int)HandsArrangement.Together)
        }, (int)hud.DockHands, value => hud.DockHands = (HandsArrangement)value),
            I18n.T("Split puts one hand on each side of the belt cells. Together puts both hands in the middle. Needs the belt cells shown."));
        var dockSize = Tip(Choice(I18n.T("Hand box size"), new[]
        {
            (I18n.T("Active larger"), (int)HandsArrangement.Split), (I18n.T("Nearly even"), (int)HandsArrangement.Together)
        }, (int)hud.DockHands, value => hud.DockHands = (HandsArrangement)value),
            I18n.T("In slot-key mode the hands stay side by side in the middle. Active larger makes the active hand clearly bigger. Nearly even makes their sizes closer."));
        var dockStorage = Tip(Check(I18n.T("Backpack, belt and suit storage slots beside the hands"), hud.DockStorageSlots, v => hud.DockStorageSlots = v),
            I18n.T("With the belt hotbar: your worn backpack and belt at the left end of the bottom row and your suit storage at its right end, used as in the inventory. "
                + "The slot keys' bar always shows them."));
        void RefreshHands()
        {
            bool slotKeys = options.Bindings.SlotKeysLive;
            placement.Visible = !slotKeys;
            size.Visible = slotKeys;
            dockPlacement.Visible = !slotKeys;
            dockSize.Visible = slotKeys;
            dockStorage.Visible = !slotKeys;
            // splitting the hands needs the belt cells shown: with them hidden the hands stay together whatever is picked
            foreach (Control row in new[] { dockPlacement, dockSize })
                foreach (Node child in row.GetChildren())
                    if (child is OptionButton pick)
                        pick.Disabled = !hud.BeltCellsShown;
        }
        _refreshHandSettings = RefreshHands;
        RefreshHands();
        upstream.AddChild(placement);
        upstream.AddChild(size);
        // DV780, the belt hotbar's mode: tg's worn storage slots at the row's ends (the slot keys' bar always has them)
        upstream.AddChild(Tip(Check(I18n.T("Backpack, belt and suit storage slots beside the hands"), hud.StorageSlots, v => hud.StorageSlots = v),
            I18n.T("With the belt hotbar: your worn backpack and belt at the left end of the bottom row and your suit storage at its right end, used as in the inventory. "
                + "The row is drawn a little smaller to make room, so nothing around it moves. The slot keys' bar always shows them.")));
        // DV789: tg's inventory button at the bottom left, opening the worn clothing slots above it
        upstream.AddChild(Tip(Check(I18n.T("Worn slots tab"), hud.WornTab, v => hud.WornTab = v),
            I18n.T("tg's inventory button at the bottom left of the screen: click it in cursor mode to open your worn clothing slots above it, and again to close them. "
                + "While open, the slots stand over the lower left of the chat lines.")));
        // DV809: an opened container in the inventory or in a compact panel over the hands
        upstream.AddChild(Tip(Choice(I18n.T("Open containers"), new[] { (I18n.T("In the inventory"), (int)ContainerView.Inventory), (I18n.T("Compact panel"), (int)ContainerView.Compact) },
            (int)hud.Containers, v => hud.Containers = (ContainerView)v),
            I18n.T("Where a bag, box or kit you open shows its contents. In the inventory: the full inventory screen opens on it. "
                + "Compact panel: just its slots, above your hands, with the world still in view; Esc closes it. The inventory key still opens the full inventory, "
                + "and a screen with no room for the panel (a small window with a large HUD) uses the inventory instead.")));
        ui.AddChild(upstream);

        ui.AddChild(dock);
        VBoxContainer docked = Group(dock, "interface.docked", I18n.T("Docked HUD"), true);
        AddDockedRows(docked, hud, dockPlacement, dockSize, dockStorage, RefreshHands);

        // DV795: the top-left action row with its empty slots too
        ui.AddChild(_keyTipRows.ActionRow = Tip(Check(I18n.T("Show all nine action slots"), hud.ActionRow, v => hud.ActionRow = v), ActionRowTip(options.Bindings)));
    }

    // DV782 to DV794: the one Docked HUD group
    private void AddDockedRows(VBoxContainer ui, HudOptions hud, Control placement, Control size, Control storage, Action refreshHands)
    {
        ui.AddChild(Tip(Check(I18n.T("Worn slots tab"), hud.DockWornTab, v => hud.DockWornTab = v),
            I18n.T("tg's inventory button at the bottom left of the view: click it in cursor mode to open your worn clothing slots above it, and again to close them.")));
        // DV809: the Docked layout's own choice, the compact panel by default
        ui.AddChild(Tip(Choice(I18n.T("Open containers"), new[] { (I18n.T("In the inventory"), (int)ContainerView.Inventory), (I18n.T("Compact panel"), (int)ContainerView.Compact) },
            (int)hud.DockContainers, v => hud.DockContainers = (ContainerView)v),
            I18n.T("Where a bag, box or kit you open shows its contents. In the inventory: the full inventory screen opens on it. "
                + "Compact panel: just its slots, in the side bar's Container section, with the world still in view; Esc closes it. The inventory key still opens the full inventory, "
                + "and a screen with no room for the panel (a small window with a large HUD) uses the inventory instead.")));
        ui.AddChild(storage);
        ui.AddChild(Tip(Check(I18n.T("Show belt cells"), hud.BeltCellsShown, v =>
            {
                hud.BeltCells = v;
                refreshHands();
            }),
            I18n.T("Belt hotbar: the belt's cells beside the hands. Slot keys: the six bar slots beside the hands. Hiding them leaves the hands and their storage; the keys still work. "
                + "Splitting the hands needs the cells shown.")));
        ui.AddChild(placement);
        ui.AddChild(size);
        ui.AddChild(Choice(I18n.T("Bar side"), new[] { (I18n.T("Right"), (int)DockSide.Right), (I18n.T("Left"), (int)DockSide.Left) },
            (int)hud.BarSide, v => hud.BarSide = (DockSide)v));
        ui.AddChild(Tip(Choice(I18n.T("Centre the view in"), new[] { (I18n.T("Free space"), (int)ViewCentring.Free), (I18n.T("Screen middle"), (int)ViewCentring.Screen) },
            (int)hud.ViewCentre, v => hud.ViewCentre = (ViewCentring)v),
            I18n.T("Free space centres the view, the crosshair and the wheels in what the bar leaves. Screen middle keeps them on the screen's middle, and the bar covers the view's edge.")));
        ui.AddChild(Tip(Slider(I18n.T("Chat text size"), HudOptions.MinChatText, HudOptions.MaxChatText, 1, hud.ChatText, v => hud.ChatText = (int)v, " px"),
            I18n.T("Reference size at 1080 lines and a 125% HUD scale.")));
        ui.AddChild(Choice(I18n.T("Status icon size"), new[]
        {
            (I18n.T("Compact"), (int)VitalsSize.Compact), (I18n.T("Normal"), (int)VitalsSize.Normal), (I18n.T("Large"), (int)VitalsSize.Large)
        }, (int)hud.VitalsSize, v => hud.VitalsSize = (VitalsSize)v));
        ui.AddChild(Tip(Choice(I18n.T("Equipment inspection (strip menu)"), new[]
        {
            (I18n.T("Layout default"), 0), (I18n.T("In the inventory"), 1), (I18n.T("Separate window"), 2)
        }, hud.StripMenu switch { null => 0, StripMenuView.Inventory => 1, _ => 2 },
            v => hud.StripMenu = v switch { 1 => StripMenuView.Inventory, 2 => StripMenuView.Tg, _ => null }),
            I18n.T("Where another character's worn equipment opens. The layout default is a separate window in Docked and the inventory in Upstream.")));

        var ticks = new HFlowContainer { Visible = hud.KeyButtons };
        ui.AddChild(Check(I18n.T("Show status shortcuts"), hud.KeyButtons, v => { hud.KeyButtons = v; ticks.Visible = v; }));
        (TgKeyButton Key, string Text)[] shortcuts =
        {
            (TgKeyButton.Run, I18n.T("Run / walk")), (TgKeyButton.Pull, I18n.T("Pull")), (TgKeyButton.Throw, I18n.T("Throw")),
            (TgKeyButton.Rest, I18n.T("Rest")), (TgKeyButton.Resist, I18n.T("Resist")), (TgKeyButton.Drop, I18n.T("Drop")),
            (TgKeyButton.Swap, I18n.T("Swap hands")),
        };
        foreach ((TgKeyButton key, string text) in shortcuts)
            ticks.AddChild(ShortcutTick(hud, key, text));
        ui.AddChild(ticks);
        ui.AddChild(Tip(ShortcutTick(hud, TgKeyButton.FloorChanger, I18n.T("Floor changer")),
            I18n.T("tg's up and down button over the view, above the body-targeting display, where the server offers it. It does not need the status shortcuts.")));

        ui.AddChild(Check(I18n.T("Lock resize grips"), hud.PanesLocked, v => hud.PanesLocked = v));
        AddHeight(ui, I18n.T("Map pane height"), () => hud.MapHeightPercent, value =>
        {
            if (DockMapHeightChanged is { } resize)
                resize(value);
            else
                hud.MapHeightPercent = value;
        });
        AddHeight(ui, I18n.T("Status pane height"), () => hud.StatusHeightPercent, v => hud.StatusHeightPercent = v);
        AddHeight(ui, I18n.T("Chat pane height"), () => hud.ChatHeightPercent, v => hud.ChatHeightPercent = v);
        var reset = new Button { Text = I18n.T("Reset pane positions and order") };
        reset.Pressed += () => Apply(() => hud.Arrangement.Reset());
        ui.AddChild(reset);
    }

    private CheckButton ShortcutTick(HudOptions hud, TgKeyButton key, string text)
        => Check(text, !hud.KeyButtonsHidden.Contains(key), on =>
        {
            if (on)
                hud.KeyButtonsHidden.Remove(key);
            else
                hud.KeyButtonsHidden.Add(key);
        });

    // a pane's share of the bar, percent (0 is automatic), and a button for automatic; a divider dragged elsewhere moves the slider (RefreshDockOptions)
    private void AddHeight(VBoxContainer ui, string label, Func<int> read, Action<int> set)
    {
        Control row = Slider(label, 0, 100, 1, read(), value => { set((int)value); RefreshDockOptions(); }, "%");
        HSlider slider = row.GetChild<HSlider>(1);
        var automatic = new Button { Text = I18n.T("Automatic"), TooltipText = I18n.T("Fit this pane automatically.") };
        automatic.Pressed += () => Apply(() => { set(0); RefreshDockOptions(); });
        row.AddChild(automatic);
        row.TooltipText = I18n.T("Manual height requests a share of the bar. Available room can limit the result.");
        RefreshDockControls += () =>
        {
            bool was = _building;
            _building = true;
            slider.Value = read();
            _building = was;
        };
        ui.AddChild(row);
    }
}
