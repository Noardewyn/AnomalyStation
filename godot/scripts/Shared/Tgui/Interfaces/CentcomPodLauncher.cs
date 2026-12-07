using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/CentcomPodLauncher/ (index.tsx, constants.ts, PodStatusPage.tsx,
// PodLaunch.tsx, PodBays.tsx, Timing.tsx, DelayHelper.tsx, PodSounds.tsx, StylePage.tsx, ReverseMenu.tsx, ViewTabHolder.tsx, Tabs.tsx,
// PresetsPage.tsx), the admin's Config/Launch Supplypod window. The window's theme is tgui's admin theme (the kit's default here).
// Differences: the presets are kept while the window is open (tg keeps them in the browser's storage, which the client has not), the pod
// styles are drawn from the pod icon file by the icon state the server sends, and the map view is drawn from the atom the server names
// in mapFrom.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class CentcomPodLauncher
{
    // tg: constants.ts:11
    private const int TabPod = 0, TabBay = 1, TabDropoff = 2;

    private const string Grey = "grey";

    // tg: constants.ts  PodEffect: an effect button of the status page. Selected is the data field and the value it has to equal (null: it is a plain toggle).
    private readonly record struct Effect(string Act, string Icon, string Title, string Selected = null, double Choice = 1, bool Details = false);

    private static readonly Effect Divider = new(null, null, null);

    // tg: constants.ts:107
    private static readonly Effect[] EffectsLoad =
    {
        new("launchAll", "globe", "Launch All Turfs", "launchChoice", 0),
        new("launchOrdered", "sort-amount-down-alt", "Launch Turf Ordered", "launchChoice", 1),
        new("launchRandomTurf", "dice", "Pick Random Turf", "launchChoice", 2),
        Divider,
        new("launchWholeTurf", "expand", "Launch Whole Turf", "launchRandomItem", 0),
        new("launchRandomItem", "dice", "Pick Random Item", "launchRandomItem", 1),
        Divider,
        new("launchClone", "clone", "Clone", "launchClone"),
    };

    // tg: constants.ts:155
    private static readonly Effect[] EffectsNormal =
    {
        new("effectTarget", "user-check", "Specific Target", "effectTarget"),
        new("effectBluespace", "hand-paper", "Pod Stays", "effectBluespace", 0),
        new("effectStealth", "user-ninja", "Stealth", "effectStealth"),
        new("effectQuiet", "volume-mute", "Quiet", "effectQuiet"),
        new("effectMissile", "rocket", "Missile Mode", "effectMissile"),
        new("effectBurst", "certificate", "Burst Launch", "effectBurst"),
        new("effectCircle", "ruler-combined", "Any Descent Angle", "effectCircle"),
        new("effectAnnounce", "ghost", "No Ghost Alert\n(If you dont want to\nentertain bored ghosts)", "effectAnnounce", 0),
    };

    // tg: constants.ts:204
    private static readonly Effect[] EffectsHarm =
    {
        new("create_sparks", "certificate", "Create sparks; May cause fires if there is plasma in the air", "create_sparks", 1),
        Divider,
        new("explosionCustom", "bomb", "Explosion Custom", "explosionChoice", 1),
        new("explosionBus", "bomb", "Adminbus Explosion\nWhat are they gonna do, ban you?", "explosionChoice", 2),
        Divider,
        new("damageCustom", "skull", "Custom Damage", "damageChoice", 1),
        new("damageGib", "skull-crossbones", "Gib", "damageChoice", 2),
        Divider,
        new("effectShrapnel", "cloud-meatball", "Projectile Cloud", "effectShrapnel", Details: true),
        new("effectStun", "sun", "Stun", "effectStun"),
        new("effectLimb", "socks", "Delimb", "effectLimb"),
        new("effectOrgans", "book-dead", "Yeet Organs", "effectOrgans"),
    };

    // tg: constants.ts:44  REVERSE_OPTIONS: title, key (when it differs), icon
    private static readonly (string Title, string Key, string Icon)[] ReverseOptions =
    {
        ("Mobs", null, "user"),
        ("Unanchored\nObjects", "Unanchored", "cube"),
        ("Anchored\nObjects", "Anchored", "anchor"),
        ("Under-Floor", "Underfloor", "eye-slash"),
        ("Wall-Mounted", "Wallmounted", "link"),
        ("Floors", null, "border-all"),
        ("Walls", null, "square"),
        ("Mechs", "Mecha", "truck"),
    };

    private static readonly string[] Delays = { "Pre", "Fall", "Open", "Exit" };

    private static readonly (string Title, string Act, string Tooltip)[] Sounds =
    {
        ("Fall", "fallingSound", "Plays during fall, ends on land"),
        ("Land", "landingSound", "Plays after pod lands"),
        ("Open", "openingSound", "Plays when pod opens"),
        ("Exit", "leavingSound", "Plays when pod leaves"),
    };

    // a preset the admin saved in this window: the pod's whole data, as tg's saves it
    public sealed record Preset(string Id, string Title, int Hue, UiValue Data);

    // tg: index.tsx:14
    public static UiNode Render(TguiContext c)
    {
        bool compact = c.UseState("compact", false);
        UiValue d = c.Data;

        return c.Window(compact ? 460 : 730, compact ? 360 : 440, "Supply Pod Menu (Use against Helen Weinstein)",
            new UiNode(UiKind.Stack) { Key = "root", Fill = true, Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "status" }.With(StatusPage(c, compact)),
                new UiNode(UiKind.StackItem) { Key = "main", Grow = 1 }.With(
                    new UiNode(UiKind.Stack) { Fill = true }.With(
                        new UiNode(UiKind.StackItem) { Key = "left", Grow = 1, Width = "14.1em" }.With(
                            new UiNode(UiKind.Stack) { Fill = true, Vertical = true }.With(
                                new UiNode(UiKind.StackItem) { Key = "presets", Grow = 1 }.With(Presets(c)),
                                new UiNode(UiKind.StackItem) { Key = "reverse" }.With(Reverse(c)),
                                new UiNode(UiKind.StackItem) { Key = "launch" }.With(new UiNode(UiKind.Section).With(Launch(c, compact))))),
                        compact ? null : new UiNode(UiKind.StackItem) { Key = "view", Grow = 3 }.With(View(c)),
                        new UiNode(UiKind.StackItem) { Key = "middle", Width = "8em" }.With(
                            new UiNode(UiKind.Stack) { Fill = true, Vertical = true }.With(
                                new UiNode(UiKind.StackItem) { Key = "bays" }.With(Bays(c)),
                                new UiNode(UiKind.StackItem) { Key = "timing", Grow = 1 }.With(Timing(c)),
                                compact ? null : new UiNode(UiKind.StackItem) { Key = "sounds" }.With(SoundsSection(c)))),
                        new UiNode(UiKind.StackItem) { Key = "style", Width = "11em" }.With(Style(c))))));
    }

    // tg: PodLaunch.tsx:7
    private static UiNode Launch(TguiContext c, bool compact) => new UiNode(UiKind.Button)
    {
        Key = "giveLauncher", Fluid = true, Selected = c.Data.Truthy("giveLauncher"), TextAlign = "center",
        Tooltip = "You should know what the\nCodex Astartes says about this",
        OnClick = () => c.Act("giveLauncher"),
    }.With(new UiNode(UiKind.Box) { Bold = true, FontSize = "1.4em", Text = "LAUNCH" });

    // tg: PodStatusPage.tsx:9
    private static UiNode StatusPage(TguiContext c, bool compact)
    {
        var groups = new (string Label, Effect[] List)[] { ("Load From", EffectsLoad), ("Normal Effects", EffectsNormal), ("Harmful Effects", EffectsHarm) };
        var row = new UiNode(UiKind.Stack) { Key = "effects" };
        foreach ((string label, Effect[] list) in groups)
        {
            row.Children.Add(new UiNode(UiKind.StackItem) { Key = "group:" + label }.With(
                new UiNode(UiKind.Box) { Bold = true, Color = "label", Text = compact ? "" : (label == "Load From" ? "Load" : label) + ":" },
                new UiNode(UiKind.Box).With(list.Select((effect, i) => EffectButton(c, effect, i, list.Length > 1)))));
            row.Children.Add(new UiNode(UiKind.Divider) { Key = "divider:" + label });
        }
        row.Children.Add(new UiNode(UiKind.StackItem) { Key = "extras" }.With(
            new UiNode(UiKind.Box) { Bold = true, Color = "label", Text = "Extras:" },
            new UiNode(UiKind.Box).With(
                new UiNode(UiKind.Button) { Key = "gamePanel", Color = "transparent", Icon = "list-alt", Tooltip = "Game Panel", OnClick = () => c.Act("gamePanel") },
                new UiNode(UiKind.Button) { Key = "buildMode", Color = "transparent", Icon = "hammer", Tooltip = "Build Mode", OnClick = () => c.Act("buildMode") },
                new UiNode(UiKind.Button)
                {
                    Key = "compact", Color = "transparent", Icon = compact ? "expand" : "compress", Tooltip = compact ? "Expand mode" : "Compact mode",
                    OnClick = () =>
                    {
                        c.SetState("compact", !compact);
                        if (compact)
                            c.Act("refreshView");
                    },
                })));
        return new UiNode(UiKind.Section) { Key = "status-page", Fill = true }.With(row);
    }

    // tg: PodStatusPage.tsx:49
    private static UiNode EffectButton(TguiContext c, Effect effect, int index, bool hasMargin)
    {
        if (effect.Act == null)
            return new UiNode(UiKind.Box) { Key = "div:" + index, Color = Grey, Bold = true, Text = "|" };

        // a choice button is selected when its field holds its number; a plain toggle, when its field is set
        bool selected = effect.Selected != null && (effect.Choice == 1 && IsToggle(effect) ? c.Data.Truthy(effect.Selected) : c.Data.Num(effect.Selected, -1) == effect.Choice);
        string tooltip = effect.Details && c.Data.Truthy("effectShrapnel")
            ? effect.Title + "\n" + c.Data.Str("shrapnelType") + "\nMagnitude:" + c.Data.Str("shrapnelMagnitude")
            : effect.Title;
        return new UiNode(UiKind.Button) { Key = effect.Act, Icon = effect.Icon, Selected = selected, Tooltip = tooltip, OnClick = () => c.Act(effect.Act) };
    }

    // tg's soloSelected effects (the ones with no choice number): the field is a plain flag
    private static bool IsToggle(Effect effect) => effect.Act is "launchClone" or "effectTarget" or "effectStealth" or "effectQuiet" or "effectMissile" or "effectBurst"
        or "effectCircle" or "effectShrapnel" or "effectStun" or "effectLimb" or "effectOrgans";

    // tg: PodBays.tsx:8
    private static UiNode Bays(TguiContext c)
    {
        string bayNumber = c.Data.Str("bayNumber");
        var buttons = new[] { "1", "2", "3", "4", "ERT" }.Select((title, i) => new UiNode(UiKind.Button)
        {
            Key = "bay:" + title, Text = title, Selected = bayNumber == (i + 1).ToString(CultureInfo.InvariantCulture),
            OnClick = () => c.Act("switchBay", ("bayNumber", UiValue.Of((i + 1).ToString(CultureInfo.InvariantCulture)))),
        });
        return new UiNode(UiKind.Section)
        {
            Key = "bays", Fill = true, Title = "Bay",
            Buttons = new UiNode(UiKind.Fragment).With(
                new UiNode(UiKind.Button) { Key = "clearBay", Color = "transparent", Icon = "trash", Tooltip = "Clears everything\nfrom the selected bay", OnClick = () => c.Act("clearBay") },
                new UiNode(UiKind.Button)
                {
                    Key = "bay-help", Color = "transparent", Icon = "question",
                    Tooltip = "Each option corresponds\nto an area on centcom.\nLaunched pods will\nbe filled with items\nin these areas according\nto the \"Load from Bay\"\noptions at the top left.",
                }),
        }.With(buttons);
    }

    // tg: Timing.tsx:8
    private static UiNode Timing(TguiContext c)
    {
        bool customReverse = c.Data.Truthy("custom_rev_delay");
        bool reversing = c.Data.Truthy("effectReverse");
        return new UiNode(UiKind.Section)
        {
            Key = "timing", Fill = true, Title = "Time",
            Buttons = new UiNode(UiKind.Fragment).With(
                new UiNode(UiKind.Button) { Key = "resetTiming", Color = "transparent", Icon = "undo", Tooltip = "Reset all pod\ntimings/delays", OnClick = () => c.Act("resetTiming") },
                new UiNode(UiKind.Button)
                {
                    Key = "toggleRevDelays", Color = "transparent", Disabled = !reversing, Icon = customReverse ? "toggle-on" : "toggle-off", Selected = customReverse,
                    Tooltip = "Toggle Reverse Delays\nNote: Top set is\nnormal delays, bottom set\nis reversing pod's delays",
                    OnClick = () => c.Act("toggleRevDelays"),
                }),
        }.With(
            DelayHelper(c, false),
            customReverse ? new UiNode(UiKind.Divider) { Key = "timing-divider", Rule = true } : null,
            customReverse ? DelayHelper(c, true) : null);
    }

    // tg: DelayHelper.tsx:11
    private static UiNode DelayHelper(TguiContext c, bool reverse)
    {
        bool customReverse = c.Data.Truthy("custom_rev_delay");
        UiValue delays = c.Data.Get(reverse ? "rev_delays" : "delays");
        return new UiNode(UiKind.LabeledControls) { Key = reverse ? "rev-delays" : "delays", Wrap = true }.With(Delays.Select((title, i) =>
        {
            string timer = (i + 1).ToString(CultureInfo.InvariantCulture);
            double seconds = delays.Num(timer) / 10;
            return new UiNode(UiKind.LabeledControl) { Key = "delay:" + timer, Label = customReverse ? "" : title }.With(new UiNode(UiKind.Knob)
            {
                Key = "knob:" + timer,
                Color = seconds > 10 ? "orange" : null,
                Size = customReverse ? 0.75 : 1,
                MinValue = 0,
                MaxValue = 10,
                Step = 0.02,
                Unit = "s",
                Value = Math.Min(seconds, 10),
                Format = value => value.ToString("0.00", CultureInfo.InvariantCulture),
                OnChange = value => c.Act("editTiming", ("reverse", reverse), ("timer", UiValue.Of(timer)), ("value", Math.Max(value, 0))),
            });
        }));
    }

    // tg: PodSounds.tsx:8
    private static UiNode SoundsSection(TguiContext c)
    {
        double volume = c.Data.Num("soundVolume"), defaultVolume = c.Data.Num("defaultSoundVolume");
        return new UiNode(UiKind.Section)
        {
            Key = "sounds", Fill = true, Title = "Sounds",
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "soundVolume", Color = "transparent", Icon = "volume-up", Selected = volume != defaultVolume, Tooltip = "Sound Volume:" + volume.ToString(CultureInfo.InvariantCulture),
                OnClick = () => c.Act("soundVolume"),
            },
        }.With(Sounds.Select(s => new UiNode(UiKind.Button) { Key = s.Act, Text = s.Title, Selected = c.Data.Truthy(s.Act), Tooltip = s.Tooltip, OnClick = () => c.Act(s.Act) }));
    }

    // tg: StylePage.tsx:8
    private static UiNode Style(TguiContext c)
    {
        string styleChoice = c.Data.Str("styleChoice");
        return new UiNode(UiKind.Section)
        {
            Key = "style", Fill = true, Scrollable = true, Title = "Style",
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "effectName", Color = "transparent", Icon = "edit", Text = "Name", Selected = c.Data.Truthy("effectName"), Tooltip = "Edit pod's\nname/desc.",
                OnClick = () => c.Act("effectName"),
            },
        }.With(c.Data.Arr("podStyles").Select(page =>
        {
            string id = page.Str("id");
            return new UiNode(UiKind.ImageButton)
            {
                Key = "style:" + id, DmIcon = "icons/obj/supplypods.dmi", DmIconState = page.Str("icon_state"), Selected = styleChoice == id, Tooltip = page.Str("title"),
                OnClick = () => c.Act("setStyle", ("style", UiValue.Of(id))),
            };
        }));
    }

    // tg: ReverseMenu.tsx:9
    private static UiNode Reverse(TguiContext c)
    {
        bool reversing = c.Data.Truthy("effectReverse");
        int tab = c.UseState("tab", TabBay);
        UiValue options = c.Data.Get("reverse_option_list");

        // a tab left for the dropoff view when the reverse pod goes away or its dropoff is cleared
        void LeaveDropoff()
        {
            if (tab == TabDropoff)
            {
                c.SetState("tab", TabBay);
                c.Act("tabSwitch", ("tabIndex", TabBay));
            }
        }

        UiNode body = null;
        if (reversing)
            body = new UiNode(UiKind.Stack) { Fill = true, Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "dropoff" }.With(
                    new UiNode(UiKind.Button) { Key = "pickDropoffTurf", Text = "Dropoff Turf", Selected = c.Data.Truthy("picking_dropoff_turf"), Tooltip = "Where reverse pods\ngo after landing", OnClick = () => c.Act("pickDropoffTurf") },
                    new UiNode(UiKind.Button)
                    {
                        Key = "clearDropoffTurf", Disabled = !c.Data.Truthy("customDropoff"), Icon = "trash",
                        Tooltip = "Clears the custom dropoff\nlocation. Reverse pods will\ninstead dropoff at the\nselected bay.",
                        OnClick = () =>
                        {
                            c.Act("clearDropoffTurf");
                            LeaveDropoff();
                        },
                    }),
                new UiNode(UiKind.Divider) { Key = "reverse-divider" },
                new UiNode(UiKind.StackItem) { Key = "options" }.With(ReverseOptions.Select(option =>
                {
                    string key = option.Key ?? option.Title;
                    return new UiNode(UiKind.Button)
                    {
                        Key = "option:" + key, Icon = option.Icon, Selected = options.Truthy(key), Tooltip = option.Title,
                        OnClick = () => c.Act("reverseOption", ("reverseOption", UiValue.Of(key))),
                    };
                })));

        return new UiNode(UiKind.Section)
        {
            Key = "reverse", Fill = true, Title = "Reverse",
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "effectReverse", Icon = reversing ? "toggle-on" : "toggle-off", Selected = reversing, Tooltip = "Doesn't send items.\nAfer landing, returns to\ndropoff turf (or bay\nif none specified).",
                OnClick = () =>
                {
                    c.Act("effectReverse");
                    LeaveDropoff();
                },
            },
        }.With(body);
    }

    // tg: ViewTabHolder.tsx:9
    private static UiNode View(TguiContext c)
    {
        int tab = c.UseState("tab", TabBay);
        string oldArea = c.Data.Str("oldArea");
        UiNode TabButton(string key, string icon, string tooltip, int index) => new UiNode(UiKind.Button)
        {
            Key = key, Color = "transparent", Icon = icon, Selected = tab == index, Tooltip = tooltip,
            OnClick = () =>
            {
                c.SetState("tab", index);
                c.Act("tabSwitch", ("tabIndex", index));
            },
        };

        UiNode GoBack() => new UiNode(UiKind.Button)
        {
            Key = "teleportBack", Disabled = oldArea.Length == 0, Icon = "undo-alt", Text = oldArea.Length > 0 ? oldArea[..Math.Min(oldArea.Length, 17)] : "Go Back",
            OnClick = () => c.Act("teleportBack"),
        };

        // tg: Tabs.tsx:6  the note under the pod view, and the teleport buttons under the others
        UiNode page = tab switch
        {
            TabPod => new UiNode(UiKind.Box) { Color = "label", Text = "Note: You can right click on this\nblueprint pod and edit vars directly" },
            TabBay => new UiNode(UiKind.Fragment).With(new UiNode(UiKind.Button) { Key = "teleportCentcom", Icon = "street-view", Text = "Teleport", OnClick = () => c.Act("teleportCentcom") }, GoBack()),
            _ => new UiNode(UiKind.Fragment).With(new UiNode(UiKind.Button) { Key = "teleportDropoff", Icon = "street-view", Text = "Teleport", OnClick = () => c.Act("teleportDropoff") }, GoBack()),
        };

        string mapRef = c.Data.Str("mapRef");
        return new UiNode(UiKind.Section)
        {
            Key = "view", Fill = true, Title = "View",
            Buttons = new UiNode(UiKind.Fragment).With(
                c.Data.Truthy("customDropoff") && c.Data.Truthy("effectReverse") ? TabButton("tab-dropoff", "arrow-circle-down", "View Dropoff Location", TabDropoff) : null,
                TabButton("tab-pod", "rocket", "View Pod", TabPod),
                TabButton("tab-bay", "th", "View Source Bay", TabBay),
                new UiNode(UiKind.Box) { Key = "bar", Color = Grey, Text = "|" },
                new UiNode(UiKind.Button) { Key = "refreshView", Color = "transparent", Icon = "sync-alt", Tooltip = "Refresh view window in case it breaks", OnClick = () => c.Act("refreshView") }),
        }.With(
            new UiNode(UiKind.Stack) { Fill = true, Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "page" }.With(page),
                new UiNode(UiKind.StackItem) { Key = "map", Grow = 1 }.With(new UiNode(UiKind.ByondUi)
                {
                    Key = "map:" + mapRef, MapRef = mapRef, MapFrom = c.Data.Truthy("mapFrom") ? c.Data.Str("mapFrom") : null, Width = "100%", Height = "100%",
                })));
    }

    // tg: PresetsPage.tsx:26  hsl(hue, 50%, 50%) as #rrggbb
    public static string HueColor(double hue, double lightness = 0.5)
    {
        const double s = 0.5;
        double c = (1 - Math.Abs(2 * lightness - 1)) * s;
        double h = hue / 60 % 6;
        double x = c * (1 - Math.Abs(h % 2 - 1));
        (double r, double g, double b) = h switch { < 1 => (c, x, 0d), < 2 => (x, c, 0d), < 3 => (0d, c, x), < 4 => (0d, x, c), < 5 => (x, 0d, c), _ => (c, 0d, x) };
        double m = lightness - c / 2;
        int B(double v) => (int)Math.Round((v + m) * 255);
        return "#" + B(r).ToString("x2", CultureInfo.InvariantCulture) + B(g).ToString("x2", CultureInfo.InvariantCulture) + B(b).ToString("x2", CultureInfo.InvariantCulture);
    }

    // tg: PresetsPage.tsx:26
    private static UiNode Presets(TguiContext c)
    {
        List<Preset> presets = c.UseState<List<Preset>>("presets", null) ?? new List<Preset>();
        bool editing = c.UseState("presetEditing", false);
        string name = c.UseState("presetName", "");
        int hue = c.UseState("presetHue", 0);
        string selectedId = c.UseState("presetId", "");

        void Load(string id)
        {
            Preset preset = presets.FirstOrDefault(p => p.Id == id);
            if (preset != null)
                c.Act("loadDataFromPreset", ("payload", preset.Data));
        }

        UiNode Tool(string key, string icon, string tooltip, Action onClick) => new UiNode(UiKind.Button) { Key = key, Color = "transparent", Icon = icon, Tooltip = tooltip, OnClick = onClick };

        var buttons = new List<UiNode>();
        if (!editing)
            buttons.Add(Tool("new", "plus", "New Preset", () => c.SetState("presetEditing", true)));
        buttons.Add(Tool("save", "download", "Saves preset", () =>
        {
            if (selectedId.Length > 0)
                c.SetState("presets", presets.Select(p => p.Id == selectedId ? p with { Data = c.Data } : p).ToList());
        }));
        buttons.Add(Tool("load", "upload", "Loads preset", () => Load(selectedId)));
        buttons.Add(Tool("delete", "trash", "Deletes the selected preset", () =>
        {
            c.SetState("presets", presets.Where(p => p.Id != selectedId).ToList());
            c.SetState("presetId", "");
        }));

        var body = new List<UiNode>();
        if (editing)
            body.Add(new UiNode(UiKind.Stack) { Key = "editing", Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "name" }.With(
                    new UiNode(UiKind.Input) { Key = "presetName", AutoFocus = true, Tooltip = "Preset Name", TextValue = name, OnInput = v => c.SetState("presetName", v) },
                    new UiNode(UiKind.Button)
                    {
                        Key = "confirm", Icon = "check", Tooltip = "Confirm",
                        OnClick = () =>
                        {
                            if (name.Trim().Length > 0)
                                c.SetState("presets", presets.Append(new Preset(Guid.NewGuid().ToString("N"), name, hue, c.Data)).ToList());
                            c.SetState("presetName", "");
                            c.SetState("presetEditing", false);
                        },
                    },
                    new UiNode(UiKind.Button) { Key = "cancel", Icon = "window-close", Tooltip = "Cancel", OnClick = () => { c.SetState("presetName", ""); c.SetState("presetEditing", false); } }),
                new UiNode(UiKind.StackItem) { Key = "hue" }.With(
                    new UiNode(UiKind.Box) { Text = "Hue:" },
                    new UiNode(UiKind.NumberInput) { Key = "presetHue", MinValue = 0, MaxValue = 360, Step = 5, StepPixelSize = 5, Value = hue, Width = "40px", OnChange = v => c.SetState("presetHue", (int)v) },
                    new UiNode(UiKind.ColorBox) { Key = "hue-swatch", Color = HueColor(hue), Width = "20px", Height = "20px" }),
                new UiNode(UiKind.Divider) { Key = "editing-divider", Rule = true }));
        if (presets.Count == 0)
            body.Add(new UiNode(UiKind.Box) { Key = "empty", Color = Grey, Text = "Click [+] to define a new preset. They are kept while this window is open." });
        foreach (Preset preset in presets)
            body.Add(new UiNode(UiKind.Button)
            {
                Key = "preset:" + preset.Id, Fluid = true, Text = preset.Title, Background = HueColor(preset.Hue), Selected = selectedId == preset.Id,
                OnClick = () => c.SetState("presetId", preset.Id), OnDoubleClick = () => Load(preset.Id),
            });
        body.Add(new UiNode(UiKind.Box) { Key = "note", Color = Grey, Text = "NOTE: Custom sounds from outside the base game files will not save!" });

        return new UiNode(UiKind.Section) { Key = "presets", Fill = true, Scrollable = true, Title = "Presets", Buttons = new UiNode(UiKind.Fragment).With(buttons) }.With(body);
    }
}
