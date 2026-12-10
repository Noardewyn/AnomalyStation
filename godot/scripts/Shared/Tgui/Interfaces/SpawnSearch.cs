using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/SpawnSearch.tsx, the Spawn Atom search: a list of the atom types
// that match the search bar, the search bar with its regex toggle, and the three toggles of the window's title bar (abstract types, name
// search, fancy type display). DEVIATION: the TSX fetches the JSON asset of every atom type and filters it itself; the atoms are too
// many for a window's data, so the server runs the same filter and sends the first matches (the search text goes to it as the "search"
// act). The title bar's buttons are the first row of the window.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class SpawnSearch
{
    // tg: SpawnSearch.tsx:68
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        bool regexSearch = d.Truthy("regexSearch");
        bool searchNames = d.Truthy("searchNames");
        bool fancyTypes = d.Truthy("fancyTypes");
        bool includeAbstracts = d.Truthy("includeAbstracts");
        bool invalidInput = d.Truthy("invalid");
        double spawnAmount = d.Num("amount", 1);
        IReadOnlyList<UiValue> items = d.Arr("results");

        string query = c.UseState<string>("query", null) ?? d.Str("query");
        int selected = Math.Clamp(c.UseState("selected", 0), 0, Math.Max(0, items.Count - 1));

        // tg: :195 handleSelect
        void HandleSelect(UiValue item)
        {
            if (item != null)
                c.Act("spawn", ("type", item.Str("typepath")), ("amount", spawnAmount));
        }
        UiValue Selected() => selected < items.Count ? items[selected] : null;

        // tg: :171 handleArrowKey, :183 Enter
        c.OnArrow = step =>
        {
            if (items.Count == 0)
                return;
            int len = items.Count - 1;
            int now = Math.Clamp(c.UseState("selected", 0), 0, len);
            c.SetState("selected", step > 0 ? (now >= len ? 0 : now + 1) : (now <= 0 ? len : now - 1));
        };
        c.OnEnter = () => HandleSelect(Selected());

        // tg: :214-224, handleKeyDown's Alt+R, Alt+N and Alt+F: the regex search, the name search and the fancy type display toggled
        c.OnAltLetter = letter =>
        {
            if (letter == 'r')
                c.Act("setRegexSearch", ("regexSearch", !regexSearch));
            else if (letter == 'n')
                c.Act("setNameSearch", ("searchNames", !searchNames));
            else if (letter == 'f')
                c.Act("setFancyTypes", ("fancyTypes", !fancyTypes));
        };

        // tg: :207 handleSearch
        void HandleSearch(string newQuery)
        {
            if (newQuery == c.UseState<string>("query", null))
                return;
            c.SetState("query", newQuery);
            c.SetState("selected", 0);
            c.Act("search", ("query", newQuery));
        }

        UiNode Toggle(string key, string icon, bool on, string tooltip, string action, string param) => new UiNode(UiKind.Button)
        {
            Key = key, Icon = icon, Selected = on, Tooltip = tooltip, OnClick = () => c.Act(action, (param, !on)),
        };

        var rows = new List<UiNode>();
        for (int index = 0; index < items.Count; index++)
        {
            UiValue item = items[index];
            int at = index;
            bool isAbstract = item.Truthy("abstract");
            string path = fancyTypes ? item.Str("display") : item.Str("typepath");
            rows.Add(new UiNode(UiKind.Button)
            {
                Key = "item:" + at, Fluid = true, Color = isAbstract ? "orange" : "transparent", Candystripe = true, Selected = at == selected,
                Text = path + "   " + item.Str("name") + (isAbstract ? "   Abstract" : ""),
                OnClick = () => { if (at != selected) c.SetState("selected", at); },
                OnDoubleClick = () => HandleSelect(item),
            });
        }
        double total = d.Num("total");
        if (total > items.Count)
            rows.Add(new UiNode(UiKind.Box) { Key = "more", Color = "label", TextAlign = "center", Text = "Showing the first " + items.Count + " of " + (int)total + " matches: refine the search." });

        string modeText = regexSearch ? "RegEx Mode" : "Standard Mode";

        return c.Window(400, 500, "Spawn Atom",
            new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "toggles" }.With(new UiNode(UiKind.Stack) { Justify = "flex-end" }.With(
                    new UiNode(UiKind.StackItem) { Key = "abstracts" }.With(Toggle("abstracts", "font", includeAbstracts, "Include Abstract Types", "setIncludeAbstracts", "includeAbstracts")),
                    new UiNode(UiKind.StackItem) { Key = "names" }.With(Toggle("names", "file-signature", searchNames, "Name Search", "setNameSearch", "searchNames")),
                    new UiNode(UiKind.StackItem) { Key = "fancy" }.With(Toggle("fancy", "wand-magic-sparkles", fancyTypes, "Fancy Type Display", "setFancyTypes", "fancyTypes")))),
                new UiNode(UiKind.StackItem) { Key = "list", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(rows)),
                new UiNode(UiKind.StackItem) { Key = "bar" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "regex", Width = "32px" }.With(new UiNode(UiKind.Button)
                    {
                        Key = "regex-toggle", Color = "transparent", Tooltip = modeText, OnClick = () => c.Act("setRegexSearch", ("regexSearch", !regexSearch)),
                        Icon = regexSearch ? null : "search", Text = regexSearch ? "re:" : null,
                    }),
                    new UiNode(UiKind.StackItem) { Key = "search", Grow = 1 }.With(new UiNode(UiKind.Input)
                    {
                        Key = "search-input", Fluid = true, AutoFocus = true, Tooltip = "Search...", TextValue = query, OnInput = HandleSearch,
                        OnEnter = () => HandleSelect(Selected()), Color = invalidInput ? "red" : null,
                    })))));
    }
}
