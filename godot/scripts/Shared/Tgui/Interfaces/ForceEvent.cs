using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ForceEvent.tsx, the admin's Trigger Event window: a tab for each
// event category, the events of the tab (or the ones the search matches) with a check box that blocks or unblocks the event's random
// run and a button that runs it, and the Announce check box. The window's theme is tgui's admin theme (the kit's default here).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ForceEvent
{
    private const int CategoryPageItems = 4, EventPageItems = 2, EventPageMaxChars = 48;

    // tg: ForceEvent.tsx:22  paginateEvents: the events in rows of at most maxPerPage, a row also ending when its names pass a character budget
    private static List<List<UiValue>> PaginateEvents(IEnumerable<UiValue> events, int maxPerPage)
    {
        var pages = new List<List<UiValue>>();
        var page = new List<UiValue>();
        int itemsToAdd = maxPerPage, maxChars = EventPageMaxChars;
        foreach (UiValue @event in events)
        {
            string name = @event.Str("name");
            if (name.Length > 0)
            {
                maxChars -= name.Length;
                if (maxChars <= 0)
                {
                    // would overflow the next line over
                    itemsToAdd = maxPerPage;
                    maxChars = EventPageMaxChars - name.Length;
                    pages.Add(page);
                    page = new List<UiValue>();
                }
            }
            page.Add(@event);
            itemsToAdd--;
            if (itemsToAdd == 0)
            {
                itemsToAdd = maxPerPage;
                maxChars = EventPageMaxChars;
                pages.Add(page);
                page = new List<UiValue>();
            }
        }
        if (page.Count > 0)
            pages.Add(page);
        return pages;
    }

    // the icon names come as Font Awesome classes ("fa-robot"); the kit's icons are named without the prefix
    private static string IconName(string icon) => icon.StartsWith("fa-", StringComparison.Ordinal) ? icon[3..] : icon;

    // tg: ForceEvent.tsx:84
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> categories = c.Data.Arr("categories");
        IReadOnlyList<UiValue> events = c.Data.Arr("events");
        if (categories.Count == 0)
            return c.Window(450, 450, "Force Event", new UiNode(UiKind.Box) { Key = "empty", Text = "There are no events." });

        bool announce = c.UseState("announce", true);
        string category = c.UseState("category", categories[0].Str("name"));
        string search = c.UseState("search", "");

        // tg: ForceEvent.tsx:222 EventTabs: the categories in rows of four tabs
        var tabRows = new List<UiNode>();
        foreach (UiValue[] row in categories.Chunk(CategoryPageItems))
            tabRows.Add(new UiNode(UiKind.Tabs) { Fluid = true, Key = "tabs:" + row[0].Str("name") }.With(row.Select(cat =>
            {
                string name = cat.Str("name");
                return new UiNode(UiKind.Tab) { Key = "tab:" + name, Text = name, Icon = IconName(cat.Str("icon")), Selected = category == name, OnClick = () => c.SetState("category", name) };
            }).ToArray()));

        // tg: ForceEvent.tsx:156 EventSection
        IEnumerable<UiValue> shown = events.Where(e => search.Length == 0 ? e.Str("category") == category : e.Str("name").Contains(search, StringComparison.OrdinalIgnoreCase));
        var rows = new List<UiNode>();
        foreach (List<UiValue> page in PaginateEvents(shown, EventPageItems))
            rows.Add(new UiNode(UiKind.StackItem) { Key = "page:" + string.Join("|", page.Select(e => e.Str("type"))) }.With(new UiNode(UiKind.Stack).With(page.Select(@event =>
            {
                string type = @event.Str("type");
                bool customized = @event.Truthy("has_customization");
                return new UiNode(UiKind.StackItem) { Key = "event:" + type, Grow = 1 }.With(new UiNode(UiKind.Stack) { Fill = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "block" }.With(new UiNode(UiKind.Button)
                    {
                        Key = "block-" + type, Fluid = true, Checkbox = !@event.Truthy("disabled"), Tooltip = "If unchecked, this event cannot randomly trigger.",
                        OnClick = () => c.Act("toggleevent", ("type", UiValue.Of(type))),
                    }),
                    new UiNode(UiKind.StackItem) { Key = "run", Grow = 1 }.With(new UiNode(UiKind.Button)
                    {
                        Key = "run-" + type, Fluid = true, Text = @event.Str("name"), Icon = customized ? "gear" : null,
                        Tooltip = @event.Str("description") + (customized ? " Includes admin customization." : ""),
                        OnClick = () => c.Act("forceevent", ("type", UiValue.Of(type)), ("announce", UiValue.Of(announce))),
                    })));
            }).ToArray())));

        UiNode options = new UiNode(UiKind.Stack) { Width = "240px" }.With(
            new UiNode(UiKind.StackItem) { Key = "search-icon" }.With(new UiNode(UiKind.Icon) { Text = "search" }),
            new UiNode(UiKind.StackItem) { Key = "search", Grow = 1 }.With(new UiNode(UiKind.Input)
            {
                Key = "search-input", Fluid = true, AutoFocus = true, Tooltip = "Search...", TextValue = search, OnInput = text => c.SetState("search", text),
            }),
            new UiNode(UiKind.StackItem) { Key = "announce" }.With(new UiNode(UiKind.Button)
            {
                Key = "announce-box", Fluid = true, Text = "Announce", Checkbox = announce, OnClick = () => c.SetState("announce", !announce),
            }));

        return c.Window(450, 450, "Force Event",
            new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "tabs" }.With(new UiNode(UiKind.Section).With(tabRows)),
                new UiNode(UiKind.StackItem) { Key = "events", Grow = 1 }.With(new UiNode(UiKind.Section)
                {
                    Fill = true, Scrollable = true, Title = search.Length > 0 ? "Searching..." : category + " Events", Buttons = options,
                }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(rows)))));
    }
}
