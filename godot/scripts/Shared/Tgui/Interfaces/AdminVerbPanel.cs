using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AdminVerbPanel.tsx, the Admin Verb Panel: categories, a
// search box, the verb list, the selected verb's description and argument form, and the target table of its entity argument.
// Left out: the favourites and the user-made categories (the TSX keeps them in the browser's storage; the client has no persistent
// local store), the backtick key that hides the window, the sound argument (the TSX shows a stub too), and the typepath
// autocompletion from the spawn menu's JSON asset (a typepath is typed as plain text). The search also matches a verb's description.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AdminVerbPanel
{
    // tg: code/__DEFINES/verb.dm:191 VERB_ARG_TYPE_*
    private const int ArgText = 1 << 0, ArgNum = 1 << 1, ArgMessage = 1 << 2, ArgSound = 1 << 3, ArgMob = 1 << 5, ArgTypepath = 1 << 11;
    private const int ArgEntity = ArgMob | (1 << 6) | (1 << 7) | (1 << 8) | (1 << 9) | (1 << 10);
    private const int ArgPrimitive = ArgText | ArgNum | ArgMessage | ArgSound | ArgTypepath;

    private static bool IsPickableEntity(UiValue arg) =>
        ((int)arg.Num("arg_type") & ArgEntity) != 0 && arg.Str("source") is "world" or "view";

    // tg: AdminVerbPanel.tsx:73
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> verbs = c.Data.Arr("verbs");
        List<string> categories = c.Data.Arr("categories").Select(v => v.AsStr()).ToList();
        string search = c.UseState("search", "");
        string category = c.UseState("category", "");
        string selectedType = c.UseState("verb", "");
        string selectedTarget = c.UseState("target", "");
        string targetSearch = c.UseState("targetSearch", "");
        Dictionary<string, object> argValues = c.UseState("args", new Dictionary<string, object>());

        UiValue selected = verbs.FirstOrDefault(v => v.Str("type") == selectedType);
        UiValue entityArg = selected?.Arr("arguments").FirstOrDefault(IsPickableEntity);

        bool Matches(UiValue v) => search.Length == 0
            || v.Str("name").Contains(search, StringComparison.OrdinalIgnoreCase)
            || v.Str("description").Contains(search, StringComparison.OrdinalIgnoreCase);

        // tg: :225 the categories left are the ones with a match; :234 getVisibleVerbs
        List<string> shownCategories = search.Length == 0
            ? categories
            : categories.Where(cat => verbs.Any(v => Matches(v) && v.Str("category") == cat)).ToList();
        string activeCategory = category.Length > 0 ? category : search.Length > 0 ? "" : categories.FirstOrDefault() ?? "";
        List<UiValue> visible = verbs.Where(v => Matches(v) && (activeCategory.Length == 0 || v.Str("category") == activeCategory)).ToList();

        void SelectCategory(string cat)
        {
            c.SetState("category", cat);
            c.SetState("verb", "");
            c.SetState("target", "");
        }

        void SetArg(string name, object value) => c.SetState("args", new Dictionary<string, object>(argValues) { [name] = value });

        void Invoke()
        {
            // tg: :184 invokeVerb: the picked target fills an entity argument left empty; the server prompts for the rest
            var args = new Dictionary<string, object>(argValues);
            if (selectedTarget.Length > 0 && entityArg != null && !args.ContainsKey(entityArg.Str("name")))
                args[entityArg.Str("name")] = selectedTarget;
            // TguiContext.ToValue passes a UiValue through, so the args go as one nested object
            UiValue argsValue = UiValue.ObjectOf(args.Select(kv => new KeyValuePair<string, UiValue>(kv.Key, TguiContext.ToValue(kv.Value))));
            c.Act("invoke", ("verb_type", selected.Str("type")), ("args", argsValue));
        }

        UiNode Row(string key, string label, UiNode control) => new UiNode(UiKind.Stack) { Key = "row:" + key, Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "label" }.With(new UiNode(UiKind.Box) { Text = label, Width = "100px" }),
            new UiNode(UiKind.StackItem) { Key = "control", Grow = 1 }.With(control));

        // tg: :547 ArgInput, with the same order of checks
        UiNode ArgInput(UiValue arg)
        {
            string name = arg.Str("name");
            int type = (int)arg.Num("arg_type");
            string key = "arg:" + name;
            argValues.TryGetValue(name, out object value);
            if ((type & ArgNum) != 0)
                return Row(key, name, new UiNode(UiKind.NumberInput)
                {
                    Key = key, Value = value is double d ? d : 0, Width = "80px", CommitOnly = true, OnChange = v => SetArg(name, v),
                });
            if ((type & ArgMessage) != 0)
                return new UiNode(UiKind.Stack) { Key = "row:" + key, Vertical = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "label" }.With(new UiNode(UiKind.Box) { Text = name }),
                    new UiNode(UiKind.StackItem) { Key = "control" }.With(new UiNode(UiKind.TextArea)
                    {
                        Key = key, Fluid = true, Height = "80px", TextValue = value as string ?? "", OnInput = v => SetArg(name, v),
                    }));
            if (arg.Str("source") == "list" && arg.Field("options") != null)
                return Row(key, name, new UiNode(UiKind.Dropdown)
                {
                    Key = key, Width = "100%", Options = arg.Arr("options").Select(o => o.AsStr()).ToList(), TextValue = value as string, OnSelected = v => SetArg(name, v),
                });
            if ((type & (ArgTypepath | ArgText)) != 0)
                return Row(key, name, new UiNode(UiKind.Input)
                {
                    Key = key, Fluid = true, TextValue = value as string ?? "", Tooltip = (type & ArgTypepath) != 0 ? "/datum/..." : name, OnInput = v => SetArg(name, v),
                });
            return Row(key, name, new UiNode(UiKind.Box) { Color = "label", Text = (type & ArgSound) != 0 ? "Sound input not yet supported" : "Unknown arg type" });
        }

        UiNode categoryColumn = new UiNode(UiKind.Section) { Key = "categories", Title = "Categories", Fill = true, Scrollable = true }.With(
            shownCategories.Select(cat => new UiNode(UiKind.Button)
            {
                Key = "cat:" + cat, Text = cat, Fluid = true, TextAlign = "left", Color = cat == activeCategory ? "good" : "transparent", OnClick = () => SelectCategory(cat),
            }));

        UiNode verbColumn = new UiNode(UiKind.Stack) { Key = "verbs", Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "search-item" }.With(new UiNode(UiKind.Input)
            {
                Key = "search", Fluid = true, Tooltip = "Search...", TextValue = search,
                OnInput = v =>
                {
                    c.SetState("search", v);
                    c.SetState("category", "");
                },
            }),
            new UiNode(UiKind.StackItem) { Key = "list", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(
                visible.Select(v => new UiNode(UiKind.Button)
                {
                    Key = "verb:" + v.Str("type"), Text = v.Str("name"), Fluid = true, TextAlign = "left", Tooltip = v.Str("description"),
                    Color = v.Str("type") == selectedType ? "good" : "transparent",
                    OnClick = () =>
                    {
                        // tg: :172 selectVerb
                        c.SetState("verb", v.Str("type"));
                        c.SetState("args", new Dictionary<string, object>());
                        c.SetState("target", "");
                        c.Act("select_verb", ("verb_type", v.Str("type")));
                    },
                }))));

        // the target table of the entity argument (tg: :409)
        bool isMobList = entityArg != null && ((int)entityArg.Num("arg_type") & ArgMob) != 0;
        IEnumerable<UiValue> targets = c.Data.Arr("targets").Where(t => targetSearch.Length == 0
            || t.Str("name").Contains(targetSearch, StringComparison.OrdinalIgnoreCase)
            || t.Str("ckey").Contains(targetSearch, StringComparison.OrdinalIgnoreCase));
        UiNode Cell(string text, bool bold = false, string color = null) => new UiNode(UiKind.TableCell) { Text = text, Bold = bold, Color = color };
        UiNode targetSection = entityArg == null ? null : new UiNode(UiKind.Section)
        {
            Key = "targets", Title = "Target", Fill = true, Scrollable = true,
            Buttons = new UiNode(UiKind.Input) { Key = "targetSearch", Tooltip = "Filter...", Width = "120px", TextValue = targetSearch, OnInput = v => c.SetState("targetSearch", v) },
        }.With(new UiNode(UiKind.Table).With(
            new[] { new UiNode(UiKind.TableRow) { Key = "header" }.With(isMobList ? new[] { Cell("Name", true), Cell("Job", true), Cell("CKey", true) } : new[] { Cell("Name", true) }) }
            .Concat(targets.Select(t =>
            {
                string tref = t.Str("ref");
                bool picked = selectedTarget == tref;
                return new UiNode(UiKind.TableRow) { Key = "target:" + tref, Candystripe = picked, OnClick = () => c.SetState("target", tref) }.With(
                    isMobList
                        ? new[] { Cell(t.Str("name"), picked, picked ? "good" : null), Cell(t.Str("job")), Cell(t.Str("ckey"), false, "label") }
                        : new[] { Cell(t.Str("name"), picked, picked ? "good" : null) });
            }))));

        // the selected verb: description, arguments, invoke (tg: :458)
        UiNode detail;
        if (selected == null)
            detail = new UiNode(UiKind.Section) { Key = "detail", Fill = true }.With(new UiNode(UiKind.Box) { Color = "label", Text = "Select a verb from the list." });
        else
        {
            var items = new List<UiNode>();
            if (selected.Str("description").Length > 0)
                items.Add(new UiNode(UiKind.StackItem) { Key = "description" }.With(new UiNode(UiKind.Box) { Color = "label", Text = selected.Str("description") }));
            foreach (UiValue arg in selected.Arr("arguments").Where(a => ((int)a.Num("arg_type") & ArgPrimitive) != 0))
                items.Add(new UiNode(UiKind.StackItem) { Key = "item:" + arg.Str("name") }.With(ArgInput(arg)));
            detail = new UiNode(UiKind.Section)
            {
                Key = "detail", Fill = true, Title = selected.Str("name"),
                Buttons = new UiNode(UiKind.Button) { Key = "invoke", Icon = "play", Color = "good", Tooltip = "Invoke", OnClick = Invoke },
            }.With(new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(items));
        }

        var rightItems = new List<UiNode>();
        if (targetSection != null)
            rightItems.Add(new UiNode(UiKind.StackItem) { Key = "targets", Grow = 1 }.With(targetSection));
        rightItems.Add(new UiNode(UiKind.StackItem) { Key = "detail", Grow = 1 }.With(detail));

        return c.Window(800, 520, "Admin Verb Panel",
            new UiNode(UiKind.Stack) { Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "categories", Width = "140px" }.With(categoryColumn),
                new UiNode(UiKind.Divider),
                new UiNode(UiKind.StackItem) { Key = "verbs", Width = "200px" }.With(verbColumn),
                new UiNode(UiKind.Divider),
                new UiNode(UiKind.StackItem) { Key = "right", Grow = 1 }.With(new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(rightItems))));
    }
}
