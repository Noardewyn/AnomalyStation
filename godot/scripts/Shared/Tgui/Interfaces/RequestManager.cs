using System.Linq;
using System.Net;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/RequestManager.tsx, the admin's Requests Manager: the prayers,
// CentCom and Syndicate messages, nuke code requests and faxes of the round, with a search, a type filter, the Auto-print Faxes switch and
// the row of admin buttons (PP, VV, SM, FLW, TP, LOGS, SMITE, RPLY and the buttons of the request's type) of a player still connected.
// DEVIATION(DV1012): the filter panel is a collapsible list of check boxes (its floating panel has no counterpart), and the row's buttons are
// always shown (the page shows them on hover).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class RequestManager
{
    // tg: RequestManager.tsx:41  displayTypeMap, with the colors of RequestManager.scss
    private static readonly (string Type, string Label, string Color)[] DisplayTypes =
    {
        ("request_prayer", "PRAYER", "purple"),
        ("request_centcom", "CENTCOM", "yellow"),
        ("request_syndicate", "SYNDICATE", "red"),
        ("request_nuke", "NUKE CODE", "orange"),
        ("request_fax", "FAX", "green"),
        ("request_internet_sound", "INTERNET SOUND", "teal"),
    };

    private static (string Label, string Color) TypeOf(string type)
    {
        foreach ((string t, string label, string color) in DisplayTypes)
            if (t == type)
                return (label, color);
        return (type, null);
    }

    // tg: RequestManager.tsx:53
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> requests = c.Data.Arr("requests");
        string searchText = c.UseState("search", "");

        // tg: :66  the type filter and the search over the owner's name and the message
        IEnumerable<UiValue> displayed = requests.Where(r => c.UseState("filter:" + r.Str("req_type"), true));
        if (searchText.Length > 0)
            displayed = displayed.Where(r => (r.Str("owner_name") + WebUtility.HtmlDecode(r.Str("message"))).Contains(searchText, StringComparison.OrdinalIgnoreCase));

        UiNode filterPanel = new UiNode(UiKind.Collapsible) { Key = "filter", Title = "Type Filter", Icon = "cog" };
        foreach ((string type, string label, string color) in DisplayTypes)
        {
            string key = "filter:" + type;
            bool on = c.UseState(key, true);
            filterPanel.With(new UiNode(UiKind.Button) { Key = key, Checkbox = on, Color = color, Text = label, OnClick = () => c.SetState(key, !on) });
        }

        UiNode buttons = new UiNode(UiKind.Stack) { Key = "tools" }.With(
            new UiNode(UiKind.StackItem) { Key = "print-item" }.With(
                new UiNode(UiKind.Button)
                {
                    Key = "toggleprint", Checkbox = c.Data.Truthy("fax_autoprinting"), Text = "Auto-print Faxes",
                    Tooltip = "Enables automatic printing of fax requests to the admin fax machine. By default, this fax is located in the briefing room at the central command station",
                    OnClick = () => c.Act("toggleprint"),
                },
                new UiNode(UiKind.Input) { Key = "search", Tooltip = "Search...", TextValue = searchText, OnInput = v => c.SetState("search", v ?? "") }),
            new UiNode(UiKind.StackItem) { Key = "filter-item" }.With(filterPanel));

        var rows = new List<UiNode>();
        foreach (UiValue request in displayed)
            rows.Add(Row(c, request));

        c.WindowTheme = "admin";
        return c.Window(575, 600, "Request Manager", new UiNode(UiKind.Section) { Key = "requests", Title = "Requests", Buttons = buttons }.With(rows));
    }

    // tg: RequestManager.tsx:117  the row of one request
    private static UiNode Row(TguiContext c, UiValue request)
    {
        string id = request.Str("id");
        bool connected = request.Truthy("owner");
        (string label, string color) = TypeOf(request.Str("req_type"));

        UiNode controls = new UiNode(UiKind.Stack) { Key = "controls:" + id };
        if (connected)
        {
            void Add(string action, string text) => controls.With(new UiNode(UiKind.Button) { Key = id + ":" + action, Text = text, OnClick = () => c.Act(action, ("id", id)) });
            Add("pp", "PP");
            Add("vv", "VV");
            Add("sm", "SM");
            Add("flw", "FLW");
            Add("tp", "TP");
            Add("logs", "LOGS");
            Add("smite", "SMITE");
            string type = request.Str("req_type");
            if (type != "request_prayer")
                Add("rply", "RPLY");
            if (type == "request_nuke")
                Add("setcode", "SETCODE");
            if (type == "request_fax")
            {
                Add("show", "SHOW");
                Add("print", "PRINT");
            }
            if (type == "request_internet_sound")
                Add("play", "PLAY");
        }

        return new UiNode(UiKind.Box) { Key = "row:" + id, Candystripe = true }.With(
            new UiNode(UiKind.Box) { Key = "header:" + id, Bold = true, Color = "label", Text = request.Str("owner_name") + (connected ? "" : " [DC]") + "   " + request.Str("timestamp_str") },
            new UiNode(UiKind.Box) { Key = "message:" + id, Wrap = true }.With(
                new UiNode(UiKind.Box) { Key = "type:" + id, Bold = true, Color = color, Text = label + ": " },
                new UiNode(UiKind.Box) { Key = "text:" + id, Text = WebUtility.HtmlDecode(request.Str("message")) }),
            controls);
    }
}
