using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// DV760: the prompt beside the crosshair in each hint mode, for the server's answers about representative things (each built as
/// ServerHost's ScreentipRouter sends it), with an empty hand and with a tool in hand, on the default keys.
/// </summary>
public class HintModesTests
{
    private static readonly KeyBindings Keys = KeyBindings.Defaults();

    private static ContextHintsMessage Thing(string name, params ContextHint[] hints)
    {
        var message = new ContextHintsMessage { TargetKind = TargetKind.Entity, Target = 7, Name = name };
        message.Hints.AddRange(hints);
        return message;
    }

    private static ContextHint Click(ClickButton button, ClickModifiers modifiers, string label) => new(button, modifiers, label);

    private static ContextHint Wheel(string label, ContextHintAction action = ContextHintAction.Extra) => new(ClickButton.Left, ClickModifiers.None, label, action);

    private static string[] Lines(ContextHintsMessage hints, HintMode mode) => KeyChips.Prompts(hints, Keys, mode).Select(l => $"{l.Key} {l.Text}").ToArray();

    // a chair: tg's simple_rotation (Alt-LMB, Alt-RMB) and the radial's Buckle (a drag of oneself onto it); anchored, so no Pull
    private static ContextHintsMessage Chair() => Thing("chair",
        Click(ClickButton.Left, ClickModifiers.Alt, "Rotate left"), Click(ClickButton.Right, ClickModifiers.Alt, "Rotate right"),
        Wheel("Buckle", ContextHintAction.DropSelf));

    [Fact]
    public void A_chair_shows_its_sit_in_basic_and_every_action_in_all()
    {
        Assert.Equal(new[] { "Alt+E Rotate left" }, Lines(Chair(), HintMode.Classic)); // upstream's rule, unchanged
        Assert.Equal(new[] { "Hold RMB Buckle" }, Lines(Chair(), HintMode.Basic));
        Assert.Equal(new[] { "Alt+E Rotate left", "Shift+LMB Examine", "Alt+RMB Rotate right", "Hold RMB Buckle" }, Lines(Chair(), HintMode.All));
        Assert.Empty(Lines(Chair(), HintMode.Off));
    }

    [Fact]
    public void A_closet_shows_open_and_climbing_in()
    {
        // closets.dm's add_context with an empty hand, the radial's Climb in (DV640's step in) and Pull
        ContextHintsMessage closet = Thing("closet", Click(ClickButton.Left, ClickModifiers.None, "Open"), Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"), Wheel("Climb in"));
        Assert.Equal(new[] { "LMB Open", "Ctrl+LMB Pull" }, Lines(closet, HintMode.Classic));
        Assert.Equal(new[] { "LMB Open", "Hold RMB Climb in" }, Lines(closet, HintMode.Basic));
        Assert.Equal(new[] { "LMB Open", "Ctrl+LMB Pull", "Shift+LMB Examine", "Hold RMB Climb in" }, Lines(closet, HintMode.All));
    }

    [Fact]
    public void An_item_on_the_floor_shows_pick_up_with_an_empty_hand_only()
    {
        ContextHintsMessage empty = Thing("wrench", Click(ClickButton.Left, ClickModifiers.None, "Pick up"), Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"));
        Assert.Equal(new[] { "LMB Pick up", "Ctrl+LMB Pull" }, Lines(empty, HintMode.Basic));
        Assert.Equal(new[] { "LMB Pick up", "Ctrl+LMB Pull", "Shift+LMB Examine" }, Lines(empty, HintMode.All));
        // a tool in hand: the server sends no pickup (the hand is not empty) and no empty-hand line (tg names none)
        ContextHintsMessage holding = Thing("wrench", Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"));
        Assert.Equal(new[] { "Ctrl+LMB Pull" }, Lines(holding, HintMode.Basic));
        Assert.Equal(new[] { "Ctrl+LMB Pull", "Shift+LMB Examine" }, Lines(holding, HintMode.All));
    }

    [Fact]
    public void A_door_names_the_tool_in_hand_and_the_interact_keys_open()
    {
        ContextHintsMessage empty = Thing("airlock", Click(ClickButton.Left, ClickModifiers.None, "Open"));
        Assert.Equal(new[] { "LMB Open" }, Lines(empty, HintMode.Basic));
        // a crowbar: tg's airlock context names the pry and the weld, and the interact key opens it by hand
        ContextHintsMessage crowbar = Thing("airlock", Click(ClickButton.Left, ClickModifiers.None, "Pry open"));
        crowbar.EmptyHand = "Open";
        Assert.Equal(new[] { "LMB Pry open", "E Open" }, Lines(crowbar, HintMode.Basic));
        ContextHintsMessage welder = Thing("airlock", Click(ClickButton.Right, ClickModifiers.None, "Weld shut"));
        welder.EmptyHand = "Open";
        Assert.Equal(new[] { "E Open", "RMB Weld shut" }, Lines(welder, HintMode.Basic));
        Assert.Equal(new[] { "E Open", "RMB Weld shut", "Shift+LMB Examine" }, Lines(welder, HintMode.All));
    }

    [Fact]
    public void A_machine_lists_its_alt_and_ctrl_clicks()
    {
        // pump.dm's add_context: Ctrl turns it on or off, Alt maximizes the pressure
        ContextHintsMessage pump = Thing("gas pump", Click(ClickButton.Left, ClickModifiers.Ctrl, "Turn on"), Click(ClickButton.Left, ClickModifiers.Alt, "Maximize target pressure"));
        Assert.Equal(new[] { "Alt+E Maximize target pressure" }, Lines(pump, HintMode.Basic));
        Assert.Equal(new[] { "Alt+E Maximize target pressure", "Ctrl+LMB Turn on", "Shift+LMB Examine" }, Lines(pump, HintMode.All));
    }

    [Fact]
    public void A_person_shows_the_hand_and_shove_in_basic_and_the_wheel_in_all()
    {
        ContextHintsMessage person = Thing("Jane Doe", Click(ClickButton.Left, ClickModifiers.None, "Hug"), Click(ClickButton.Right, ClickModifiers.None, "Shove"),
            Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"), Wheel("Turn around"), Wheel("Strip", ContextHintAction.DropOntoSelf));
        Assert.Equal(new[] { "LMB Hug", "RMB Shove" }, Lines(person, HintMode.Basic));
        Assert.Equal(new[] { "LMB Hug", "RMB Shove", "Ctrl+LMB Pull", "Shift+LMB Examine", "Hold RMB Strip", "Hold RMB Turn around" }, Lines(person, HintMode.All));
        // a tool in hand: carbon_context's attack label, the interact key's hug
        ContextHintsMessage armed = Thing("Jane Doe", Click(ClickButton.Left, ClickModifiers.None, "Attack"), Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"));
        armed.EmptyHand = "Hug";
        Assert.Equal(new[] { "LMB Attack", "E Hug", "Ctrl+LMB Pull" }, Lines(armed, HintMode.Basic));
    }

    [Fact]
    public void An_empty_tile_shows_only_its_examine_in_all()
    {
        var floor = new ContextHintsMessage { TargetKind = TargetKind.Turf, TurfX = 3, TurfY = 4, TurfZ = 1 }; // tg's "no screentip": a null name
        Assert.Empty(Lines(floor, HintMode.Classic));
        Assert.Empty(Lines(floor, HintMode.Basic));
        Assert.Equal(new[] { "Shift+LMB Examine" }, Lines(floor, HintMode.All));
        // out of reach (DV691: a zero-length name, nothing else): nothing in any mode
        var far = new ContextHintsMessage { TargetKind = TargetKind.Turf, TurfX = 3, TurfY = 4, TurfZ = 1, Name = "" };
        foreach (HintMode mode in Enum.GetValues<HintMode>())
            Assert.Empty(Lines(far, mode));
    }

    [Fact]
    public void Stop_pulling_comes_last_in_all_and_first_after_the_hand_in_basic()
    {
        ContextHintsMessage pulled = Thing("crate", Click(ClickButton.Left, ClickModifiers.None, "Open"), new ContextHint(ClickButton.Left, ClickModifiers.None, "Stop pulling", ContextHintAction.StopPulling), Wheel("Climb"));
        Assert.Equal(new[] { "LMB Open", "H Stop pulling" }, Lines(pulled, HintMode.Basic));
        Assert.Equal(new[] { "LMB Open", "Shift+LMB Examine", "Hold RMB Climb", "H Stop pulling" }, Lines(pulled, HintMode.All));
    }

    [Fact]
    public void All_keeps_at_most_its_line_limit_and_the_stop_pulling_line()
    {
        ContextHintsMessage busy = Thing("thing", Enumerable.Range(0, 20).Select(i => Wheel("Verb " + i)).Append(new ContextHint(ClickButton.Left, ClickModifiers.None, "Stop pulling", ContextHintAction.StopPulling)).ToArray());
        string[] lines = Lines(busy, HintMode.All);
        Assert.Equal(KeyChips.MaxAllLines, lines.Length);
        Assert.Equal("H Stop pulling", lines[^1]);
    }

    [Fact]
    public void A_wheel_entry_without_a_right_button_is_left_out()
    {
        KeyBindings noRight = KeyBindings.Defaults();
        noRight.Set(PlayAction.SecondaryClick);
        Assert.Equal(new[] { "Alt+E Rotate left", "Shift+LMB Examine" }, KeyChips.Prompts(Chair(), noRight, HintMode.All).Select(l => $"{l.Key} {l.Text}"));
    }

    [Fact]
    public void Keys_off_leaves_each_line_its_text()
    {
        List<PromptLine> lines = KeyChips.WithKeys(KeyChips.Prompts(Chair(), Keys, HintMode.All), keys: false);
        Assert.All(lines, l => Assert.Null(l.Key));
        Assert.Equal("Rotate left", lines[0].Text);
    }

    [Fact]
    public void The_hud_tooltip_keeps_its_hints_when_the_items_description_arrives()
    {
        // DV763: a chair in hand: its name and hints first, then tg's tooltip (title, description) with the same hints under it
        ContextHintsMessage packet = Thing("chair", Click(ClickButton.Left, ClickModifiers.Alt, "Rotate left"));
        List<PromptLine> lines = KeyChips.Prompts(packet, Keys, HintMode.Basic);
        Assert.Equal("<p>chair</p><p>[Alt+E] Rotate left</p>", KeyChips.TooltipText(null, packet.Name, lines));
        const string tg = "<h1>chair</h1>You sit in this.<br>";
        Assert.Equal(tg + "<p>[Alt+E] Rotate left</p>", KeyChips.TooltipText(tg, packet.Name, lines));
        Assert.Equal(tg, KeyChips.TooltipText(tg, packet.Name, KeyChips.Prompts(packet, Keys, HintMode.Off)));
        Assert.Equal("<p>Rotate left</p>", KeyChips.TooltipText(tg, null, KeyChips.WithKeys(lines, keys: false))[tg.Length..]);
        Assert.Null(KeyChips.TooltipText(null, "", lines));
    }

    // DV763: over a HUD entry Classic keeps upstream's screentip in tg's default theme, replaced by the server's tooltip; Basic and All draw one box
    // in the server tooltip's theme, before the first tooltip the HUD style's
    [Fact]
    public void The_hud_tooltip_takes_the_hud_styles_theme_outside_classic()
    {
        foreach (HintMode mode in new[] { HintMode.Basic, HintMode.All })
        {
            Assert.Equal("glass", KeyChips.TipTheme(mode, null, null, "glass")); // the first hover since the client started
            Assert.Equal("midnight", KeyChips.TipTheme(mode, null, "midnight", "glass"));
            Assert.Equal("retro", KeyChips.TipTheme(mode, "retro", "midnight", "glass"));
            Assert.Equal("default", KeyChips.TipTheme(mode, null, null, null));
        }
        Assert.Equal("default", KeyChips.TipTheme(HintMode.Classic, null, null, "glass")); // upstream's screentip
        Assert.Equal("default", KeyChips.TipTheme(HintMode.Classic, "retro", "midnight", "glass"));
        Assert.Equal("trasen-knox", KeyChips.HudStyleTheme(new[] { null, "icons/hud/screen_gen.dmi", "icons/obj/tools.dmi", "icons/hud/screen_trasenknox.dmi" }));
        Assert.Equal("midnight", KeyChips.HudStyleTheme(new[] { "icons/hud/screen_midnight.dmi" }));
        Assert.Null(KeyChips.HudStyleTheme(new[] { "icons/hud/screen_alien.dmi", "icons/hud/screen_ghost.dmi" })); // no player HUD style
    }

    [Fact]
    public void A_click_labelled_by_its_own_name_is_hidden_in_basic_and_used_on_its_own_key_in_all()
    {
        // DV760: the Russian revolver on the floor with a tool in hand: DV694's wheel entries for the clicks its class handles
        ContextHintsMessage revolver = Thing("Russian revolver", Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"),
            Wheel("Left click"), Wheel("Alt-click"), Wheel("Alt+right click"), Wheel("Ctrl+Shift-click"));
        Assert.Equal(new[] { "Ctrl+LMB Pull" }, Lines(revolver, HintMode.Basic));
        Assert.Equal(new[] { "LMB Use", "Alt+E Use", "Ctrl+LMB Pull", "Shift+LMB Examine", "Alt+RMB Use" }, Lines(revolver, HintMode.All));
        Assert.Equal(new[] { "Ctrl+LMB Pull" }, Lines(revolver, HintMode.Classic)); // upstream's rule: the wheel's entries are no click
        // a vending machine: its one entry is the empty hand's click
        ContextHintsMessage vendor = Thing("ShadyCigs Deluxe", Wheel("Left click"));
        Assert.Empty(Lines(vendor, HintMode.Basic));
        Assert.Equal(new[] { "LMB Use", "Shift+LMB Examine" }, Lines(vendor, HintMode.All));
        // a pistol held, on the HUD: the inventory's entries come as their click
        ContextHintsMessage pistol = Thing("pistol", Click(ClickButton.Left, ClickModifiers.None, "Left click"), Click(ClickButton.Left, ClickModifiers.Alt, "Alt-click"));
        pistol.TargetKind = TargetKind.Screen;
        Assert.Empty(Lines(pistol, HintMode.Basic));
        Assert.Equal(new[] { "LMB Use", "Alt+E Use" }, Lines(pistol, HintMode.All)); // no Examine line on a HUD entry
        Assert.Equal(new[] { "LMB Left click", "Alt+E Alt-click" }, Lines(pistol, HintMode.Classic)); // upstream's
    }

    // DV760, DV761, DV762: Classic gets the answer upstream's server sends, except the surgery step and the strip's in-hand use, which stay
    [Fact]
    public void Classic_drops_pick_up_and_keeps_the_surgery_step_and_the_strips_use()
    {
        // an item on the floor: no Pick up; the wheel's entries as they came
        ContextHintsMessage wrench = Thing("wrench", Click(ClickButton.Left, ClickModifiers.None, "Pick up"), Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"), Wheel("Left click"));
        KeyChips.ToUpstream(wrench);
        Assert.Equal(new[] { Click(ClickButton.Left, ClickModifiers.Ctrl, "Pull"), Wheel("Left click") }, wrench.Hints);
        // the mirror in Basic and All: the click's own label goes where a named line has that click; Classic keeps it and drops Pick up
        foreach (HintMode mode in new[] { HintMode.Basic, HintMode.All, HintMode.Classic })
        {
            ContextHintsMessage floor = Thing("revolver", Click(ClickButton.Left, ClickModifiers.None, "Pick up"), Wheel("Left click"), Wheel("Alt-click"));
            KeyChips.Arrived(floor, mode);
            Assert.Equal(mode == HintMode.Classic ? new[] { Wheel("Left click"), Wheel("Alt-click") } : new[] { Click(ClickButton.Left, ClickModifiers.None, "Pick up"), Wheel("Alt-click") },
                floor.Hints);
        }
        // a tg line is kept, whatever its click
        ContextHintsMessage door = Thing("airlock", Click(ClickButton.Left, ClickModifiers.None, "Open"));
        KeyChips.ToUpstream(door);
        Assert.Equal(new[] { "LMB Open" }, Lines(door, HintMode.Classic));
        // a scalpel on a prepared patient: the operation stays, and so does a medkit's strip with no in-hand use
        ContextHintsMessage patient = Thing("patient", Click(ClickButton.Left, ClickModifiers.None, "Make incision"));
        KeyChips.ToUpstream(patient);
        Assert.Equal(new[] { "LMB Make incision" }, Lines(patient, HintMode.Classic));
        Assert.Null(patient.HeldUse);
    }
    // DV760: a new player starts in Classic, upstream's hints; only All's limit grows the room the HUD keeps for the prompt
    [Fact]
    public void A_new_player_starts_in_classic()
    {
        var fresh = new PlayOptions();
        Assert.Equal(HintMode.Classic, fresh.Hints);
        Assert.Equal(HintMode.Classic, PlayOptions.Parse("").Hints);
        Assert.Equal(KeyChips.MaxPromptLines, fresh.HudMetricsAt(1920, 1080).PromptLines);
        Assert.Equal(KeyChips.MaxAllLines, new PlayOptions { Hints = HintMode.All }.HudMetricsAt(1920, 1080).PromptLines);
    }

    [Fact]
    public void The_hint_options_are_saved_and_read_back()
    {
        var options = new PlayOptions();
        Assert.Equal(PlayOptions.DefaultHintMode, options.Hints);
        Assert.True(options.CrosshairHints && options.HeldStrip && options.HintKeys && !options.HintTextOnly);
        Assert.Equal(100, options.HintOpacityPercent); // upstream's look
        options.Hints = HintMode.All;
        options.CrosshairHints = false;
        options.HeldStrip = false;
        options.HintKeys = false;
        options.HintTextOnly = true;
        options.HintOpacityPercent = 40;
        PlayOptions read = PlayOptions.Parse(options.ToText());
        Assert.Equal((HintMode.All, false, false, false, true, 40),
            (read.Hints, read.CrosshairHints, read.HeldStrip, read.HintKeys, read.HintTextOnly, read.HintOpacityPercent));
        Assert.Equal(PlayOptions.DefaultHintMode, PlayOptions.Parse("hints=2\nhint_opacity=5\n").Hints); // a number or a value out of range is refused
        Assert.Equal(100, PlayOptions.Parse("hint_opacity=5\n").HintOpacityPercent);
        var errors = new List<string>();
        PlayOptions.Parse("hint_scale=150\n", errors); // an earlier build's own hint size: the tooltip's scale sizes the prompt now
        Assert.Empty(errors);
        Assert.DoesNotContain("hint_scale", options.ToText());
    }
}
