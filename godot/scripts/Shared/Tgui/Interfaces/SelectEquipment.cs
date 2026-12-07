using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/SelectEquipment.jsx, Select Equipment: the outfits in tabs (the
// custom ones in their own tab with the button that opens the Outfit Manager), a search bar, favourites first, the selected outfit with
// a star to favourite it and a Confirm button, and what the outfit wears. DEVIATION: the TSX shows a picture of a dummy wearing the outfit
// (a base64 image); the client has none, so the items of the outfit are listed with their sprites instead.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class SelectEquipment
{
    private sealed record Entry(string Category, string Path, string Ref, string Name, bool Priority, bool Favorite)
    {
        // custom outfits give a ref keyword instead of path
        public string Key => Path.Length > 0 ? Path : Ref;
    }

    // tg: SelectEquipment.jsx:19
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        string name = d.Str("name");
        string currentOutfit = d.Str("current_outfit");
        var favorites = d.Arr("favorites").Select(f => f.AsStr()).ToHashSet();

        List<Entry> outfits = d.Arr("outfits").Concat(d.Arr("custom_outfits"))
            .Select(e => new Entry(e.Str("category"), e.Str("path"), e.Str("ref"), e.Str("name"), e.Truthy("priority"), favorites.Contains(e.Str("path")) && e.Str("path").Length > 0))
            .ToList();

        // even if no custom outfits were sent, we still want to make sure there's at least a 'Custom' tab so the button to create a new one pops up
        List<string> categories = outfits.Select(e => e.Category).Append("Custom").Distinct().ToList();
        string tab = c.UseState("tab", categories[0]);
        string searchText = c.UseState("search", "");

        List<Entry> visible = outfits
            .Where(e => e.Category == tab)
            .Where(e => searchText.Length == 0 || (e.Name + e.Path).Contains(searchText, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => !e.Favorite).ThenBy(e => !e.Priority).ThenBy(e => e.Name, StringComparer.Ordinal)
            .ToList();

        Entry current = outfits.FirstOrDefault(e => e.Key == currentOutfit);

        // tg: SelectEquipment.jsx:119 OutfitDisplay
        var buttons = new List<UiNode>();
        foreach (Entry entry in visible)
        {
            string key = entry.Key;
            buttons.Add(new UiNode(UiKind.Button)
            {
                Key = "outfit:" + key, Fluid = true, Text = entry.Name, Icon = entry.Favorite ? "star" : null, Tooltip = entry.Path.Length > 0 ? entry.Path : entry.Name,
                Selected = key == currentOutfit, OnClick = () => c.Act("preview", ("path", key)), OnDoubleClick = () => c.Act("applyoutfit", ("path", key)),
            });
        }
        if (tab == "Custom")
            buttons.Add(new UiNode(UiKind.Button) { Key = "custom", Color = "transparent", Icon = "plus", Fluid = true, Text = "Create a custom outfit...", OnClick = () => c.Act("customoutfit") });

        // tg: SelectEquipment.jsx:157 CurrentlySelectedDisplay
        var selectedRow = new List<UiNode>();
        if (current != null && current.Path.Length > 0)
            selectedRow.Add(new UiNode(UiKind.StackItem) { Key = "star" }.With(new UiNode(UiKind.Button)
            {
                Key = "favorite", Icon = "star", Color = current.Favorite ? "yellow" : "transparent", Tooltip = current.Favorite ? "Remove from the favourites" : "Add to the favourites",
                OnClick = () => c.Act("togglefavorite", ("path", current.Path)),
            }));
        selectedRow.Add(new UiNode(UiKind.StackItem) { Key = "selected", Grow = 1 }.With(
            new UiNode(UiKind.Box) { Color = "label", Text = "Currently selected:" },
            new UiNode(UiKind.Box) { Text = current?.Name ?? "", Tooltip = current?.Path }));
        selectedRow.Add(new UiNode(UiKind.StackItem) { Key = "confirm" }.With(new UiNode(UiKind.Button)
        {
            Key = "confirm-button", Color = "green", Text = "Confirm", OnClick = () => c.Act("applyoutfit", ("path", currentOutfit)),
        }));

        // what the selected outfit wears (in place of the dummy's picture)
        var wearing = new List<UiNode>();
        foreach (UiValue item in d.Arr("items"))
        {
            wearing.Add(new UiNode(UiKind.Stack) { Key = "item:" + item.Str("slot"), Align = "center" }.With(
                new UiNode(UiKind.StackItem) { Key = "sprite" }.With(new UiNode(UiKind.Box) { DmIcon = item.Str("icon"), DmIconState = item.Str("icon_state") }),
                new UiNode(UiKind.StackItem) { Key = "text", Grow = 1 }.With(
                    new UiNode(UiKind.Box) { Color = "label", Text = item.Str("slot") },
                    new UiNode(UiKind.Box) { Text = item.Str("name"), Tooltip = item.Str("path") })));
        }
        if (wearing.Count == 0)
            wearing.Add(new UiNode(UiKind.Box) { Key = "naked", Color = "label", TextAlign = "center", Text = "Wears nothing" });

        return c.Window(650, 415, "Select Equipment",
            new UiNode(UiKind.Stack) { Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "left", Width = "300px" }.With(new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "search" }.With(new UiNode(UiKind.Input)
                    {
                        Key = "search-input", Fluid = true, AutoFocus = true, Tooltip = "Search", TextValue = searchText, OnInput = v => c.SetState("search", v),
                    }),
                    new UiNode(UiKind.StackItem) { Key = "tabs" }.With(new UiNode(UiKind.Tabs).With(categories.Select(category => new UiNode(UiKind.Tab)
                    {
                        Key = "tab:" + category, Text = category, Selected = tab == category, OnClick = () => c.SetState("tab", category),
                    }))),
                    new UiNode(UiKind.StackItem) { Key = "list", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(buttons)))),
                new UiNode(UiKind.StackItem) { Key = "right", Grow = 1 }.With(new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "current" }.With(new UiNode(UiKind.Section).With(new UiNode(UiKind.Stack) { Align = "center" }.With(selectedRow))),
                    new UiNode(UiKind.StackItem) { Key = "dummy", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true, Title = name }.With(
                        new UiNode(UiKind.Stack) { Vertical = true }.With(wearing)))))));
    }
}
