using System.Collections.Generic;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ShuttleBlueprints.tsx: the shuttle blueprints' window
// (modules/shuttle/mobile_port/variants/custom/blueprints.dm ui_data and ui_static_data): with no shuttle linked, the direction of
// the shuttle to build from the frame the holder stands on and the link to the custom shuttle the holder stands in; with one linked, its
// areas (designate, rename, expand, release), the expansion with a frame and the clean-up of its empty space. A cyborg's database adds a
// dropdown of the shuttles it holds. Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ShuttleBlueprints
{
    // tg: ShuttleBlueprints.tsx constants.ts Direction
    private const int North = 1, South = 2, East = 4, West = 8, AllDirections = 15;

    private static readonly string[] BuildProblems =
    {
        "You are not on a shuttle frame.",
        "There are too many custom shuttles currently.",
        "This frame is too large.",
        "This frame includes the APC of a custom area, but does not enclose the entire area. Remove the APC or add the rest of the area to the frame.",
        "This frame encroaches on an area custom shuttles may not dock at.",
        "This frame includes an APC belonging to a non-custom area.",
    };

    private static readonly string[] ExpandProblems =
    {
        "You must be standing on the shuttle frame you wish to expand the shuttle with.",
        "This frame is not adjacent to the linked shuttle.",
        "This frame is too large.",
        "This frame includes the APC of a custom area, but does not enclose the entire area. Remove the APC or add the rest of the area to the frame.",
        "This frame encroaches on an area custom shuttles may not dock at.",
        "This frame includes an APC belonging to a non-custom area.",
    };

    // tg: ShuttleBlueprints.tsx:216
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        string linkedShuttle = data.Truthy("linkedShuttle") ? data.Str("linkedShuttle") : null;
        bool masterExists = data.Truthy("masterExists");
        bool isMaster = data.Truthy("isMaster");

        UiNode buttons = new UiNode(UiKind.Fragment);
        if (data.Field("shuttles") != null)
        {
            // tg: <Dropdown options={[{ displayText: 'None', value: 0 }, ...Object.entries(shuttles)]} selected={linkedShuttle ? shuttles[linkedShuttle] : 'None'}>
            List<(string Label, string Ref)> shuttles = UniqueLabels(data.Obj("shuttles"), "None");
            string selected = shuttles.Where(s => s.Ref == linkedShuttle).Select(s => s.Label).FirstOrDefault() ?? "None";
            buttons.With(new UiNode(UiKind.Dropdown)
            {
                Key = "shuttles",
                Options = new[] { "None" }.Concat(shuttles.Select(s => s.Label)).ToList(),
                TextValue = selected,
                OnSelected = value =>
                {
                    string picked = shuttles.Where(s => s.Label == value).Select(s => s.Ref).FirstOrDefault();
                    if (picked == null)
                        c.Act("unsetShuttle");
                    else
                        c.Act("switchShuttle", ("ref", picked));
                },
            });
        }
        if (linkedShuttle != null && !masterExists && !isMaster)
            buttons.With(c.ButtonConfirm("promote", new UiNode(UiKind.Button)
            {
                Key = "promote", Text = "Promote To Master Blueprint", OnClick = () => c.Act("promoteToMaster"),
            }));

        UiNode section = new UiNode(UiKind.Section) { Key = "shuttle", Fill = true, Buttons = buttons }
            .With(linkedShuttle != null ? Configuration(c) : Construction(c));

        // tg: ShuttleBlueprints.tsx:218  <Window width={450} height={340}>
        return c.Window(450, 340, null, section);
    }

    // tg: ShuttleBlueprints.tsx:91  DirectionPad
    // tg's Dropdowns pick by ref (option value); this one picks by text, so names that repeat (two "Unnamed Shuttle"s, a shuttle
    // named "None") get a number to stay apart.
    private static List<(string Label, string Ref)> UniqueLabels(IReadOnlyList<KeyValuePair<string, UiValue>> refsToNames, params string[] taken)
    {
        var used = new HashSet<string>(taken);
        var labels = new List<(string, string)>();
        foreach (var (reference, name) in refsToNames)
        {
            string label = name.AsStr();
            for (int n = 2; !used.Add(label); n++)
                label = name.AsStr() + " #" + n;
            labels.Add((label, reference));
        }
        return labels;
    }

    private static UiNode DirectionPad(string title, string tooltip, int enabledDirections, int selectedDirection, System.Action<int> onSelect)
    {
        UiNode Arrow(string key, int direction, string icon) => new UiNode(UiKind.StackItem) { Key = key }.With(new UiNode(UiKind.Button)
        {
            Key = key + "-button", Fluid = true, Icon = "arrow-" + icon,
            Selected = (selectedDirection & direction) != 0,
            Disabled = (enabledDirections & direction) == 0,
            OnClick = () => onSelect(direction),
        });
        return new UiNode(UiKind.Section) { Key = "direction-pad", Fill = true, Title = title, Tooltip = tooltip }.With(
            new UiNode(UiKind.Stack) { Key = "pad", Fill = true, Vertical = true, Align = "center", Justify = "center" }.With(
                Arrow("north", North, "up"),
                new UiNode(UiKind.StackItem) { Key = "middle" }.With(new UiNode(UiKind.Stack) { Key = "middle-row" }.With(
                    Arrow("west", West, "left"),
                    new UiNode(UiKind.StackItem) { Key = "gap", Width = "1rem" },
                    Arrow("east", East, "right"))),
                Arrow("south", South, "down")));
    }

    // tg: ShuttleBlueprints.tsx:132  VisualizationToggle
    private static UiNode VisualizationToggle(TguiContext c, bool visualizing, string key) => new UiNode(UiKind.Box)
    {
        Key = key, Text = "Visualization:",
        Tooltip = "Toggle a visualization of shuttle frames you can use to construct a shuttle. Red tiles indicate frame parts built in invalid areas, or parts of suitable areas that need frame parts built on them.",
    }.With(new UiNode(UiKind.Button)
    {
        Key = key + "-button", Color = "transparent", Icon = visualizing ? "toggle-on" : "toggle-off",
        OnClick = () => c.Act("toggleVisualization"),
    });

    // tg: ShuttleBlueprints.tsx:153  ProblemsTooltip: the description, then the problems whose bit is set
    private static string ProblemsTooltip(string description, string problemHeader, int problems, string[] problemStrings)
    {
        if (problems == 0)
            return description;
        string text = description + "\n" + problemHeader;
        for (int i = 0; i < problemStrings.Length; i++)
            if ((problems & (1 << i)) != 0)
                text += "\n● " + problemStrings[i];
        return text;
    }

    // tg: ShuttleBlueprints.tsx:172  the size bar of the frame under the holder
    private static UiNode SizeBar(string key, double size, double maxShuttleSize) => new UiNode(UiKind.ProgressBar)
    {
        Key = key, Value = size, MinValue = 0, MaxValue = maxShuttleSize,
        Ranges = new[]
        {
            ("green", 0d, maxShuttleSize * 0.5),
            ("yellow", maxShuttleSize * 0.5, maxShuttleSize * 0.75),
            ("orange", maxShuttleSize * 0.75, maxShuttleSize),
            ("red", maxShuttleSize, double.PositiveInfinity),
        },
        Text = TguiFormat.JsNumber(size) + "/" + TguiFormat.JsNumber(maxShuttleSize),
    };

    // tg: ShuttleBlueprints.tsx:169  ShuttleConstruction
    private static UiNode Construction(TguiContext c)
    {
        UiValue data = c.Data;
        int shuttleDirection = c.UseState("shuttleDirection", North);
        bool onShuttleFrame = data.Truthy("onShuttleFrame");
        bool visualizing = data.Truthy("visualizing");
        bool tooManyShuttles = data.Truthy("tooManyShuttles");
        bool onCustomShuttle = data.Truthy("onCustomShuttle");
        bool masterExists = data.Truthy("masterExists");
        double size = data.Num("size");
        double maxShuttleSize = data.Num("maxShuttleSize");
        int problems = (int)data.Num("problems");

        UiNode build = c.ButtonConfirm("build", new UiNode(UiKind.Button)
        {
            Key = "build", Text = "Build New Shuttle",
            Disabled = !onShuttleFrame || tooManyShuttles || problems != 0,
            Tooltip = ProblemsTooltip("Create a new shuttle using a shuttle frame.",
                "The following problems prevent you from creating a shuttle with this frame.", problems, BuildProblems),
            OnClick = () => c.Act("tryBuildShuttle", ("dir", shuttleDirection)),
        });

        UiNode link = c.ButtonConfirm("link", new UiNode(UiKind.Button)
        {
            Key = "link", Text = "Connect To Existing Shuttle",
            Disabled = !onCustomShuttle || masterExists,
            Tooltip = onCustomShuttle
                ? masterExists
                    ? "The master blueprint for this shuttle still exists. Whoever has it can copy it to this set of blueprints."
                    : null
                : "You must be on a custom shuttle to do this.",
            OnClick = () => c.Act("tryLinkShuttle"),
        });

        UiNode actions = new UiNode(UiKind.Stack) { Key = "actions", Fill = true, Vertical = true, Align = "end", Justify = "space-between" }.With(
            new UiNode(UiKind.StackItem) { Key = "visualization" }.With(VisualizationToggle(c, visualizing, "visualization-toggle")),
            new UiNode(UiKind.StackItem) { Key = "build-item" }.With(new UiNode(UiKind.Stack) { Key = "build-stack", Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "build-button" }.With(build),
                onShuttleFrame ? new UiNode(UiKind.StackItem) { Key = "size" }.With(SizeBar("size-bar", size, maxShuttleSize)) : null)),
            new UiNode(UiKind.StackItem) { Key = "link-item" }.With(link));

        return new UiNode(UiKind.Stack) { Key = "construction", Justify = "space-around" }.With(
            new UiNode(UiKind.StackItem) { Key = "direction", Grow = 1 }.With(DirectionPad("Shuttle Direction",
                "This specifies the direction that the shuttle being built is facing.", AllDirections, shuttleDirection,
                dir => c.SetState("shuttleDirection", dir))),
            new UiNode(UiKind.StackItem) { Key = "actions-item" }.With(actions));
    }

    // tg: ShuttleBlueprints.tsx:268  ShuttleConfiguration
    private static UiNode Configuration(TguiContext c)
    {
        UiValue data = c.Data;
        string name = c.UseState("name", "");
        string mergeAreaName = c.UseState("mergeAreaName", "");
        string mergeAreaRef = c.UseState("mergeAreaRef", "");
        bool visualizing = data.Truthy("visualizing");
        bool onShuttleFrame = data.Truthy("onShuttleFrame");
        bool onShuttle = data.Truthy("onShuttle");
        bool inDefaultArea = data.Truthy("inDefaultArea");
        UiValue currentArea = data.Field("currentArea");
        string currentAreaName = currentArea.Str("name");
        string currentAreaRef = currentArea.Str("ref");
        List<(string Label, string Ref)> neighboringAreas = UniqueLabels(data.Obj("neighboringAreas"));
        var apcs = data.Obj("apcs");
        bool defaultApc = data.Truthy("defaultApc");
        bool apcInMergeRegion = data.Truthy("apcInMergeRegion");
        bool idle = data.Truthy("idle");
        bool isMaster = data.Truthy("isMaster");
        double size = data.Num("size");
        double maxShuttleSize = data.Num("maxShuttleSize");
        int problems = (int)data.Num("problems");
        bool ApcOf(string areaRef) => apcs.Any(a => a.Key == areaRef && a.Value.Truthy);
        bool removalApcConflict = defaultApc && ApcOf(currentAreaRef);
        bool mergeApcConflict = apcInMergeRegion && ApcOf(mergeAreaRef);
        bool tooLarge = size > maxShuttleSize;

        UiNode designate = c.ButtonConfirm("designate", new UiNode(UiKind.Button)
        {
            Key = "designate", Text = "Designate New Area", Disabled = !(onShuttle && inDefaultArea),
            Tooltip = onShuttle
                ? inDefaultArea
                    ? "Designate a room within the shuttle as its own area."
                    : "You can only designate a new area from the default area."
                : "You must be on the linked shuttle to do this.",
            OnClick = () => c.Act("createNewArea", ("name", name)),
        });
        UiNode rename = c.ButtonConfirm("rename", new UiNode(UiKind.Button)
        {
            Key = "rename", Text = "Rename Current Area", Disabled = !onShuttle || inDefaultArea,
            Tooltip = onShuttle
                ? inDefaultArea ? "You cannot rename the default area." : null
                : "You must be on the linked shuttle to do this.",
            OnClick = () => c.Act("renameArea", ("name", name)),
        });
        UiNode merge = c.ButtonConfirm("merge", new UiNode(UiKind.Button)
        {
            Key = "merge", Text = "Expand Area", Disabled = !(onShuttle && inDefaultArea) || mergeApcConflict,
            Tooltip = "Expand the selected area with the connected section of the default area."
                + (onShuttle
                    ? inDefaultArea
                        ? mergeApcConflict
                            ? "\nBoth the selected area and the region that it would expand into have APCs. You must remove one first."
                            : ""
                        : "\nYou can only expand the selected area into the default area."
                    : "\nYou must be on the linked shuttle to do this."),
            OnClick = () => c.Act("mergeIntoArea", ("area", mergeAreaRef)),
        });
        UiNode expand = c.ButtonConfirm("expand", new UiNode(UiKind.Button)
        {
            Key = "expand", Text = "Expand Shuttle With Connected Frame", Disabled = !(idle && onShuttleFrame) || problems != 0 || tooLarge,
            Tooltip = ProblemsTooltip("Expand the linked shuttle with an adjacent shuttle frame.",
                "The following problems prevent you from expanding the shuttle.", problems, ExpandProblems),
            OnClick = () => c.Act("expandWithFrame"),
        });
        UiNode release = c.ButtonConfirm("release", new UiNode(UiKind.Button)
        {
            Key = "release", Text = "Undesignate Area", Disabled = !onShuttle || inDefaultArea || removalApcConflict,
            Tooltip = "Merge the current area into the default area."
                + (onShuttle
                    ? inDefaultArea
                        ? "\nYou are already in the default area."
                        : removalApcConflict
                            ? "\nBoth the current and default areas have APCs. You must remove one first."
                            : ""
                    : "\nYou must be on the linked shuttle to do this."),
            OnClick = () => c.Act("releaseArea"),
        });
        UiNode cleanup = c.ButtonConfirm("cleanup", new UiNode(UiKind.Button)
        {
            Key = "cleanup", Text = "Clean Up Empty Space", Disabled = !idle || !isMaster,
            Tooltip = "Remove all empty space from the shuttle."
                + (isMaster
                    ? idle
                        ? "\nThis will delete any areas left without any space, and will decommission the shuttle entirely if there is nothing left of it."
                        : "\nThe shuttle must be idle to do this."
                    : "\nOnly the master blueprint can do this."),
            OnClick = () => c.Act("cleanupEmptyTurfs"),
        });

        UiNode areaDropdown = new UiNode(UiKind.Dropdown)
        {
            Key = "merge-area", Tooltip = "Select Area",
            Options = neighboringAreas.Select(a => a.Label).ToList(),
            TextValue = mergeAreaName,
            OnSelected = value =>
            {
                c.SetState("mergeAreaName", value);
                c.SetState("mergeAreaRef", neighboringAreas.Where(a => a.Label == value).Select(a => a.Ref).FirstOrDefault() ?? "");
            },
        };

        return new UiNode(UiKind.Stack) { Key = "configuration", Fill = true, Vertical = true, Align = "center", Justify = "space-around" }.With(
            new UiNode(UiKind.StackItem) { Key = "current", TextAlign = "center" }.With(
                new UiNode(UiKind.Box) { Key = "current-label", Bold = true, FontSize = "150%", Text = "Current Area:" },
                new UiNode(UiKind.Box) { Key = "current-name", Bold = true, FontSize = "117%", Text = onShuttle ? (inDefaultArea ? "Default Area" : currentAreaName) : "Not on Shuttle" }),
            new UiNode(UiKind.StackItem) { Key = "naming" }.With(
                new UiNode(UiKind.Input) { Key = "area-name", Fluid = true, Tooltip = "New Area Name", TextValue = name, OnInput = value => c.SetState("name", value) },
                new UiNode(UiKind.Stack) { Key = "naming-buttons" }.With(
                    new UiNode(UiKind.StackItem) { Key = "designate-item" }.With(designate),
                    new UiNode(UiKind.StackItem) { Key = "rename-item" }.With(rename))),
            new UiNode(UiKind.StackItem) { Key = "merging", Width = "100%" }.With(
                new UiNode(UiKind.Stack) { Key = "merging-row", Fill = true, Justify = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "area-item" }.With(areaDropdown),
                    new UiNode(UiKind.StackItem) { Key = "merge-item" }.With(merge))),
            new UiNode(UiKind.StackItem) { Key = "expansion" }.With(new UiNode(UiKind.Stack) { Key = "expansion-column", Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "expansion-row" }.With(new UiNode(UiKind.Stack) { Key = "expansion-buttons" }.With(
                    new UiNode(UiKind.StackItem) { Key = "expand-item" }.With(expand),
                    new UiNode(UiKind.StackItem) { Key = "visualization-item" }.With(VisualizationToggle(c, visualizing, "visualization-toggle")))),
                new UiNode(UiKind.StackItem) { Key = "expansion-size" }.With(onShuttleFrame ? SizeBar("size-bar", size, maxShuttleSize) : null))),
            new UiNode(UiKind.StackItem) { Key = "release-item" }.With(release),
            new UiNode(UiKind.StackItem) { Key = "cleanup-item" }.With(cleanup));
    }
}
