using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/PlayerTicketHistory.tsx, the admin's Player Ticket History: a Cache
// tab that asks the server to look up a key's last tickets, the keys cached so far, and a Ticket History tab with the selected key's tickets
// (newest first) and the entries of the one picked.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class PlayerTicketHistory
{
    private const int PageCache = 1;
    private const int PageTicketHistory = 2;

    // tg: PlayerTicketHistory.tsx:38
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        if (!d.Truthy("db_connected"))
            return c.Window(300, 300, "Player Ticket History",
                new UiNode(UiKind.NoticeBox) { Key = "disconnected", Text = "The database is not connected." });

        string target = d.Str("target_ckey");
        int page = c.UseState("page", target.Length > 0 ? PageTicketHistory : PageCache);

        return c.Window(300, 300, "Player Ticket History" + (target.Length > 0 ? " - " + target : ""),
            new UiNode(UiKind.Tabs) { Key = "tabs" }.With(
                new UiNode(UiKind.Tab) { Key = "cache", Selected = page == PageCache, Text = "Cache", OnClick = () => c.SetState("page", PageCache) },
                new UiNode(UiKind.Tab) { Key = "history", Selected = page == PageTicketHistory, Text = "Ticket History", OnClick = () => c.SetState("page", PageTicketHistory) }),
            page == PageTicketHistory ? TicketHistory(c) : Cache(c));
    }

    // tg: PlayerTicketHistory.tsx:111
    private static UiNode TicketHistory(TguiContext c)
    {
        UiValue d = c.Data;
        if (d.Get("ticket_cache") == null)
            return new UiNode(UiKind.Section) { Key = "history" }.With(new UiNode(UiKind.NoticeBox) { Text = "No player selected." });

        // sort by round then ticket number, descending
        List<UiValue> tickets = d.Arr("ticket_cache")
            .OrderByDescending(t => t.Num("round_id")).ThenByDescending(t => t.Num("ticket_number")).ToList();
        string active = c.UseState<string>("activeTicket", null);

        var buttons = new List<UiNode>();
        UiValue activeTicket = null;
        for (int index = 0; index < tickets.Count; index++)
        {
            UiValue ticket = tickets[index];
            string key = ticket.Num("round_id") + "-" + ticket.Num("ticket_number");
            bool selected = key == active;
            if (selected)
                activeTicket = ticket;
            buttons.Add(new UiNode(UiKind.StackItem) { Key = "ticket:" + index }.With(new UiNode(UiKind.Button)
            {
                Icon = "ticket", Selected = selected, Text = ticket.Num("round_id") + " #" + ticket.Num("ticket_number"),
                OnClick = () => c.SetState("activeTicket", key),
            }));
        }

        return new UiNode(UiKind.Section) { Key = "history" }.With(
            new UiNode(UiKind.Box) { Key = "intro", Text = "Tickets in order of most recent to oldest:" },
            new UiNode(UiKind.Divider) { Key = "d1" },
            new UiNode(UiKind.Section) { Key = "tickets", Scrollable = true }.With(new UiNode(UiKind.Stack).With(buttons)),
            new UiNode(UiKind.Divider) { Key = "d2" },
            activeTicket == null ? new UiNode(UiKind.NoticeBox) { Key = "none", Text = "No ticket selected." } : TicketView(c, activeTicket));
    }

    // tg: PlayerTicketHistory.tsx:80
    private static UiNode Cache(TguiContext c)
    {
        UiValue d = c.Data;
        string cacheInput = c.UseState("cacheInput", "");
        double cacheCount = c.UseState("cacheCount", 5d);

        var keys = d.Arr("cached_ckeys").Select(k => k.Text ?? "").Select(ckey => (UiNode)new UiNode(UiKind.Button)
        {
            Key = "ckey:" + ckey, Icon = "user", Text = ckey, OnClick = () => c.Act("select-user", ("target", ckey)),
        });

        return new UiNode(UiKind.Section) { Key = "cache" }.With(
            new UiNode(UiKind.Box) { Key = "query" }.With(
                new UiNode(UiKind.Box) { Key = "label", Text = "Query and cache: " },
                new UiNode(UiKind.Input) { Key = "input", TextValue = cacheInput, OnCommit = value => c.SetState("cacheInput", value.ToLowerInvariant()) },
                new UiNode(UiKind.NumberInput) { Key = "count", Step = 1, MinValue = 1, MaxValue = 20, Value = cacheCount, OnChange = value => c.SetState("cacheCount", value) },
                new UiNode(UiKind.Button)
                {
                    Key = "search", Icon = "search", Disabled = cacheInput.Length == 0,
                    OnClick = () => c.Act("cache-user", ("target", cacheInput), ("amount", cacheCount)),
                }),
            new UiNode(UiKind.Box) { Key = "keys" }.With(keys));
    }

    // tg: PlayerTicketHistory.tsx:174
    private static UiNode TicketView(TguiContext c, UiValue ticket)
    {
        bool forceExpand = c.UseState("forceExpand", false);

        // sort by timestamp
        List<UiValue> log = ticket.Arr("ticket_log").OrderBy(e => e.Str("timestamp"), StringComparer.Ordinal).ToList();

        var entries = new List<UiNode>();
        for (int index = 0; index < log.Count; index++)
        {
            UiValue entry = log[index];
            string targetCkey = entry.Str("target_ckey");
            entries.Add(new UiNode(UiKind.Collapsible)
            {
                Key = ticket.Num("round_id") + "-" + ticket.Num("ticket_number") + "-" + index, Open = forceExpand,
                Title = entry.Str("action") + " - " + entry.Str("origin_ckey") + (targetCkey.Length > 0 ? " -> " + targetCkey : ""),
            }.With(new UiNode(UiKind.Box) { Text = entry.Str("message") }));
        }

        return new UiNode(UiKind.Section)
        {
            Key = "view",
            Buttons = new UiNode(UiKind.Button) { Key = "expand", Icon = forceExpand ? "compress" : "expand", OnClick = () => c.SetState("forceExpand", !forceExpand) },
        }.With(entries);
    }
}
