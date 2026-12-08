using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/EventLogger/ (index.tsx, ControlBar, CategoryBar, SelectedEventsPanel, InfoPanel),
// the admin's Event Logger: start and stop recording, pick a thing to track by clicking it, the categories, the tracks with their events, the
// highlight of an event on the tiles and the jump to it, and the track's info and the snapshot an event carries.
// DEVIATION(DV1045): the timeline of boxes along a time axis is a list: the tracks are tabs, the selected track's events are rows (time since
// the start, kind, category, text) with a Show and a Go button each.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class EventLogger
{
    // tg: types.ts  LOG_TYPE_LABELS
    private static string Kind(string logType) => logType switch
    {
        "text" => "TXT", "location" => "LOC", "turfs" => "TURF", "lines" => "LINE", "path" => "PATH", "maptext" => "MAPTXT", _ => logType,
    };

    // the most event rows drawn (the server sends at most 1500 events)
    private const int MaxRows = 400;

    // tg: index.tsx  EventLogger
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        bool running = d.Truthy("running");
        double start = d.Num("time_start");
        double now = d.Num("time_current");
        IReadOnlyList<UiValue> tracks = d.Arr("tracks");
        string selected = d.Str("selected_ref");
        UiValue track = tracks.FirstOrDefault(t => t.Str("ref") == selected);

        var controls = new UiNode(UiKind.Stack) { Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "run" }.With(new UiNode(UiKind.Button) { Key = "run-button", Icon = running ? "stop" : "play", Color = running ? "bad" : "good", Text = running ? "Stop" : "Start", OnClick = () => c.Act("toggle_running") }),
            new UiNode(UiKind.StackItem) { Key = "clear" }.With(new UiNode(UiKind.Button) { Key = "clear-button", Icon = "trash", Text = "Clear", OnClick = () => c.Act("clear") }),
            new UiNode(UiKind.StackItem) { Key = "pick" }.With(new UiNode(UiKind.Button) { Key = "pick-button", Icon = "crosshairs", Selected = d.Truthy("awaiting_pick"), Text = d.Truthy("awaiting_pick") ? "Click a thing..." : "Pick Target", OnClick = () => c.Act("start_pick_target") }),
            new UiNode(UiKind.StackItem) { Key = "time", Color = "label", Text = start > 0 || running ? "Recording for " + Seconds(now - start) + "s" : "Not started" });

        var categories = new UiNode(UiKind.Stack) { Wrap = true };
        foreach (UiValue cat in d.Arr("categories"))
        {
            string name = cat.Str("name");
            categories.With(new UiNode(UiKind.StackItem) { Key = "cat:" + name }.With(new UiNode(UiKind.Button) { Key = "cat-button:" + name, Checkbox = cat.Truthy("enabled"), Text = name, OnClick = () => c.Act("toggle_category", ("name", name)) }));
        }

        var tabs = new UiNode(UiKind.Tabs);
        foreach (UiValue t in tracks)
        {
            string reference = t.Str("ref");
            tabs.With(new UiNode(UiKind.Tab) { Key = "track:" + reference, Selected = reference == selected, Text = t.Str("name"), OnClick = () => c.Act("select_track", ("ref", reference)) });
        }

        var body = new List<UiNode>();
        if (track == null)
            body.Add(new UiNode(UiKind.Box) { Key = "none", Color = "label", Text = tracks.Count == 0 ? "Pick a target and start recording." : "Select a track." });
        else
        {
            string reference = track.Str("ref");
            var enabled = new HashSet<string>(d.Arr("categories").Where(x => x.Truthy("enabled")).Select(x => x.Str("name")));
            var events = track.Arr("events").Where(e => enabled.Contains(e.Str("category"))).ToList();
            body.Add(new UiNode(UiKind.Stack) { Key = "track-buttons" }.With(
                new UiNode(UiKind.StackItem) { Key = "show-all" }.With(new UiNode(UiKind.Button) { Key = "show-all-button", Icon = "eye", Text = "Show all", OnClick = () => c.Act("select_events", ("ids", UiValue.ListOf(events.Select(e => UiValue.Of(e.Num("id"))).ToList()))) }),
                new UiNode(UiKind.StackItem) { Key = "hide" }.With(new UiNode(UiKind.Button) { Key = "hide-button", Icon = "eye-slash", Text = "Hide", OnClick = () => c.Act("select_events", ("ids", UiValue.ListOf(new List<UiValue>()))) }),
                new UiNode(UiKind.StackItem) { Key = "disable" }.With(new UiNode(UiKind.Button) { Key = "disable-button", Icon = "ban", Text = "Stop tracking", OnClick = () => c.Act("disable_evlogging", ("ref", reference)) }),
                new UiNode(UiKind.StackItem) { Key = "remove" }.With(new UiNode(UiKind.Button) { Key = "remove-button", Color = "bad", Icon = "times", Text = "Remove track", OnClick = () => c.Act("remove_track", ("ref", reference)) })));
            foreach (UiValue info in track.Arr("info"))
                body.Add(new UiNode(UiKind.Box) { Key = "info:" + info.Str("title"), Text = info.Str("title") + ": " + info.Str("entry") });

            var rows = new List<UiNode>();
            foreach (UiValue e in events.TakeLast(MaxRows))
            {
                double id = e.Num("id");
                string key = id.ToString("0", CultureInfo.InvariantCulture);
                bool hasPlace = e.Str("log_type") != "text";
                rows.Add(new UiNode(UiKind.TableRow) { Key = "evt:" + key, Candystripe = true }.With(
                    new UiNode(UiKind.TableCell) { Key = "time:" + key, Text = Seconds(e.Num("tick") - start) + "s" },
                    new UiNode(UiKind.TableCell) { Key = "kind:" + key, Text = Kind(e.Str("log_type")) },
                    new UiNode(UiKind.TableCell) { Key = "category:" + key, Text = e.Str("category") },
                    new UiNode(UiKind.TableCell) { Key = "text:" + key, Text = e.Str("info") },
                    new UiNode(UiKind.TableCell) { Key = "show:" + key }.With(new UiNode(UiKind.Button) { Key = "show-button:" + key, Icon = "eye", Disabled = !hasPlace, Tooltip = "Highlight in the world", OnClick = () => c.Act("select_events", ("ids", UiValue.ListOf(new List<UiValue> { UiValue.Of(id) }))) }),
                    new UiNode(UiKind.TableCell) { Key = "go:" + key }.With(new UiNode(UiKind.Button) { Key = "go-button:" + key, Icon = "location-arrow", Disabled = !hasPlace, Tooltip = "Teleport to the event", OnClick = () => c.Act("teleport_to_event", ("id", id)) })));
                // the snapshot the event carries (an AI controller's tree, its blackboard)
                foreach (UiValue snap in e.Arr("track_info"))
                    rows.Add(new UiNode(UiKind.TableRow) { Key = "snap:" + key + ":" + snap.Str("category") + ":" + snap.Str("title") }.With(
                        new UiNode(UiKind.TableCell) { Key = "snap-a:" + key + snap.Str("title"), Text = "" },
                        new UiNode(UiKind.TableCell) { Key = "snap-b:" + key + snap.Str("title"), Color = "label", Text = snap.Str("category") },
                        new UiNode(UiKind.TableCell) { Key = "snap-c:" + key + snap.Str("title"), Color = "label", Text = snap.Str("title") },
                        new UiNode(UiKind.TableCell) { Key = "snap-d:" + key + snap.Str("title"), Color = "label", Text = snap.Str("entry") }));
            }
            body.Add(new UiNode(UiKind.Table) { Key = "events" }.With(rows));
        }

        c.WindowTheme = "admin";
        return c.Window(900, 600, "Event Logger", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "controls" }.With(new UiNode(UiKind.Section).With(controls)),
            new UiNode(UiKind.StackItem) { Key = "categories" }.With(new UiNode(UiKind.Section) { Title = "Categories" }.With(categories)),
            new UiNode(UiKind.StackItem) { Key = "tracks" }.With(new UiNode(UiKind.Section) { Title = "Tracks" }.With(tabs)),
            new UiNode(UiKind.StackItem) { Key = "events", Grow = 1 }.With(new UiNode(UiKind.Section) { Title = "Events", Fill = true, Scrollable = true }.With(body))));
    }

    // deciseconds as seconds with one decimal
    private static string Seconds(double deciseconds) => (deciseconds / 10).ToString("0.0", CultureInfo.InvariantCulture);
}
