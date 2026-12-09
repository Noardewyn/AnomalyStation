using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/LuaEditor/ (index.tsx, ListMapper, Log, TaskManager, CallModal,
// StateSelectModal, ChunkViewModal, types.ts), the admin's Lua editor: a text area to run, the states list, the log of every run with its
// return values, the tasks (sleeping and yielded, with kill and resume), the global table, and the arguments of a call.
// DEVIATION(DV1058): the File menu has States and Upload and Run (the server asks for the file); Open, which loads a file into the text area
// on the admin's computer, is not ported; the chunk viewer shows the code without syntax highlighting.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class LuaEditor
{
    // the most rows a list draws (the server pages the log and the globals can be long)
    private const int MaxRows = 400;

    // tg: ListMapper.tsx  ListPath: the positions that lead to a value inside nested lists
    private readonly record struct PathStep(int Index, string Type);

    // tg: ListMapper.tsx  a value with its variant: what the editor draws it as
    private readonly record struct Mapped(string Kind, UiValue Value, UiValue Param);

    private static UiValue PathValue(IEnumerable<PathStep> path)
        => UiValue.ListOf(path.Select(step => UiValue.ObjectOf(("index", UiValue.Of(step.Index)), ("type", UiValue.Of(step.Type)))));

    // tg: ListMapper.tsx:23 mapListVariantsInner
    private static Mapped MapVariant(UiValue value, UiValue variant)
    {
        if (variant != null && variant.Kind == UiValueKind.Array && variant.Items.Count > 0)
        {
            string inner = variant.Items[0].AsStr();
            UiValue param = variant.Items.Count > 1 ? variant.Items[1] : null;
            return inner switch
            {
                "list" => new Mapped("list", value, param),
                "cycle" => new Mapped("cycle", value, param),
                "ref" => new Mapped("ref", value, param),
                _ => new Mapped("plain", value, null),
            };
        }
        if (variant != null && variant.Kind == UiValueKind.String)
        {
            switch (variant.Text)
            {
                case "error":
                case "function":
                case "thread":
                case "userdata":
                case "error_as_value":
                    return new Mapped(variant.Text, value, null);
            }
        }
        return new Mapped("plain", value, null);
    }

    private static string Text(UiValue v) => v == null ? "" : v.Kind switch
    {
        UiValueKind.String => v.Text,
        UiValueKind.Number => v.Number.ToString("0.######", CultureInfo.InvariantCulture),
        UiValueKind.True => "true",
        UiValueKind.False => "false",
        UiValueKind.Null => "nil",
        _ => "",
    };

    // tg: ListMapper.tsx:149 ListMapper. The elements are {key, value} pairs; the variants say what each one is.
    private static UiNode ListMapper(TguiContext c, string key, IReadOnlyList<UiValue> list, UiValue variants, string name, bool collapsible, bool editable,
        bool skipNulls, IReadOnlyList<PathStep> path, Action<IReadOnlyList<PathStep>> vvAct, bool canCall)
    {
        path ??= Array.Empty<PathStep>();
        var rows = new List<UiNode>();
        for (int i = 0; i < list.Count && i < MaxRows; i++)
        {
            UiValue element = list[i];
            UiValue elementKey = element.Get("key");
            UiValue elementValue = element.Get("value");
            UiValue pair = variants != null && i < variants.Items.Count ? variants.Items[i] : null;
            bool numberKey = elementKey != null && elementKey.Kind == UiValueKind.Number;
            Mapped mappedKey = pair != null && pair.Kind == UiValueKind.Object ? MapVariant(elementKey, pair.Get("key")) : new Mapped("plain", elementKey, null);
            Mapped mappedValue = pair != null && pair.Kind == UiValueKind.Object ? MapVariant(elementValue, pair.Get("value")) : new Mapped("plain", elementValue, null);
            if (elementKey == null || (elementKey.IsNull && skipNulls))
                continue;

            var keyPath = path.Append(new PathStep(i + 1, "key")).ToArray();
            var valuePath = path.Append(new PathStep(i + 1, "value")).ToArray();
            var entryPath = path.Append(new PathStep(i + 1, "entry")).ToArray();
            string at = key + ":" + i;

            // finding a function only accessible as a table's key is too awkward to deal with; and tables, threads and userdata are compared by reference
            bool uniquelyIndexable = elementKey.Kind is UiValueKind.String or UiValueKind.Number || mappedKey.Kind == "ref";
            UiNode keyNode = ThingNode(c, at + ":k", mappedKey, keyPath, false, vvAct, skipNulls, editable, canCall);
            UiNode valueNode = ThingNode(c, at + ":v", mappedValue, numberKey ? keyPath : valuePath, uniquelyIndexable && canCall, vvAct, skipNulls, editable, canCall);

            var item = new UiNode(UiKind.LabeledItem) { Key = at, LabelNode = keyNode };
            if (editable)
            {
                int position = i;
                item.Buttons = new UiNode(UiKind.Fragment).With(
                    new UiNode(UiKind.Button) { Key = at + ":up", Icon = "arrow-up", Disabled = position == 0, Tooltip = "Move Up", OnClick = () => c.Act("moveArgUp", ("path", PathValue(entryPath))) },
                    new UiNode(UiKind.Button) { Key = at + ":down", Icon = "arrow-down", Disabled = position == list.Count - 1, Tooltip = "Move Down", OnClick = () => c.Act("moveArgDown", ("path", PathValue(entryPath))) },
                    new UiNode(UiKind.Button) { Key = at + ":remove", Icon = "window-close", Color = "red", Tooltip = "Remove", OnClick = () => c.Act("removeArg", ("path", PathValue(entryPath))) });
            }
            item.With(valueNode);
            rows.Add(item);
        }

        var inner = new List<UiNode> { new UiNode(UiKind.LabeledList) { Key = key + ":list" }.With(rows) };
        if (editable)
            inner.Add(new UiNode(UiKind.Button) { Key = key + ":add", Icon = "plus", Tooltip = "Add", OnClick = () => c.Act("addArg", ("path", PathValue(path))) });

        UiNode buttons = vvAct != null && list.Count > 0
            ? new UiNode(UiKind.Button) { Key = key + ":vv", Icon = "search", Tooltip = "VV List", OnClick = () => vvAct(path) }
            : null;
        return collapsible
            ? new UiNode(UiKind.Collapsible) { Key = key, Title = name, Buttons = buttons }.With(inner)
            : new UiNode(UiKind.Section) { Key = key, Title = name, Buttons = buttons }.With(inner);
    }

    // tg: ListMapper.tsx:166 ThingNode
    private static UiNode ThingNode(TguiContext c, string key, Mapped thing, IReadOnlyList<PathStep> path, bool canCall, Action<IReadOnlyList<PathStep>> vvAct,
        bool skipNulls, bool editable, bool listsCanCall)
    {
        switch (thing.Kind)
        {
            case "list":
                return NestedList(c, key, thing.Value, thing.Param, path, vvAct, skipNulls, editable, listsCanCall);
            case "cycle":
                return new UiNode(UiKind.Box) { Key = key, Bold = true, Color = "green", Text = "Circular Reference" };
            case "ref":
                return new UiNode(UiKind.Button) { Key = key, Tooltip = "Click to VV", Text = Text(thing.Value) + " " + Text(thing.Param), OnClick = vvAct == null ? null : () => vvAct(path) };
            case "error":
                return new UiNode(UiKind.Box) { Key = key, Bold = true, Color = "red", Tooltip = Text(thing.Value), Text = "Conversion Error" };
            case "function":
                if (canCall)
                {
                    var indices = path.Select(step => step.Index).ToArray();
                    return new UiNode(UiKind.Button)
                    {
                        Key = key, Tooltip = "Click to call", Text = Text(thing.Value), Color = "green",
                        OnClick = () =>
                        {
                            c.SetState("toCallAction", "callFunction");
                            c.SetState("toCallParams", UiValue.ObjectOf(("indices", UiValue.ListOf(indices.Select(i => UiValue.Of(i))))));
                            c.SetState("modal", "call");
                        },
                    };
                }
                return new UiNode(UiKind.Box) { Key = key, Bold = true, Color = "green", Text = Text(thing.Value) };
            case "thread":
                return new UiNode(UiKind.Box) { Key = key, Bold = true, Color = "yellow", Text = "Thread: " + Text(thing.Value) };
            case "userdata":
                return new UiNode(UiKind.Box) { Key = key, Bold = true, Color = "grey", Text = "Userdata: " + Text(thing.Value) };
            case "error_as_value":
                return new UiNode(UiKind.Box) { Key = key, Bold = true, Color = "red", Text = Text(thing.Value) };
            default:
                if (thing.Value != null && thing.Value.Kind == UiValueKind.Array)
                    return NestedList(c, key, thing.Value, null, path, vvAct, skipNulls, editable, listsCanCall);
                return new UiNode(UiKind.Box) { Key = key, Text = Text(thing.Value) };
        }
    }

    private static UiNode NestedList(TguiContext c, string key, UiValue value, UiValue variants, IReadOnlyList<PathStep> path, Action<IReadOnlyList<PathStep>> vvAct,
        bool skipNulls, bool editable, bool canCall)
        => ListMapper(c, key, value != null && value.Kind == UiValueKind.Array ? value.Items : Array.Empty<UiValue>(), variants, "List[" + (value?.Items.Count ?? 0) + "]", true, editable, skipNulls, path, vvAct, canCall);

    // tg: Log.tsx:57 Log
    private static List<UiNode> Log(TguiContext c, UiValue d)
    {
        var nodes = new List<UiNode>();
        IReadOnlyList<UiValue> entries = d.Arr("stateLog");
        for (int i = 0; i < entries.Count; i++)
        {
            UiValue element = entries[i];
            string status = element.Str("status");
            string chunk = element.Str("chunk");
            string messageColor = null;
            var output = new List<UiNode>();
            string at = "log:" + i;
            int entry = i + 1;
            switch (status)
            {
                case "sleep":
                    if (chunk.Length > 0)
                    {
                        messageColor = "blue";
                        output.Add(new UiNode(UiKind.Box) { Key = at + ":text", Text = element.Str("name") + " slept." });
                    }
                    break;
                case "yield":
                case "finished":
                {
                    IReadOnlyList<UiValue> returnValues = element.Arr("return_values");
                    string verb = status == "yield" ? " yielded" : " returned";
                    string count = returnValues.Count > 0 ? " " + returnValues.Count + " value" + (returnValues.Count > 1 ? "s" : "") : "";
                    output.Add(new UiNode(UiKind.Box) { Key = at + ":text", Text = element.Str("name") + verb + count + "." });
                    if (returnValues.Count > 0)
                    {
                        output.Add(ListMapper(c, at + ":values", returnValues, element.Get("variants"), "Return Values", true, false, true, null,
                            path => c.Act("vvReturnValue", ("entryIndex", entry), ("indices", UiValue.ListOf(path.Select(step => UiValue.ObjectOf(("index", UiValue.Of(step.Index)), ("type", UiValue.Of(step.Type))))))), false));
                    }
                    messageColor = status == "yield" ? "yellow" : "green";
                    break;
                }
                case "error":
                    output.Add(new UiNode(UiKind.Box) { Key = at + ":text", Text = element.Str("message") });
                    messageColor = "red";
                    break;
                case "panic":
                    output.Add(new UiNode(UiKind.Box) { Key = at + ":text", Color = "red", Text = element.Str("name") + " panicked: " + element.Str("message") });
                    break;
                case "runtime":
                    output.Add(new UiNode(UiKind.Box) { Key = at + ":text", Text = "Runtime at " + element.Str("file") + ":" + element.Str("line") + ": " + element.Str("message") });
                    output.Add(new UiNode(UiKind.Collapsible) { Key = at + ":stack", Title = "Stack Trace" }.With(
                        element.Arr("stack").Select((frame, k) => (UiNode)new UiNode(UiKind.Box) { Key = at + ":frame:" + k, Text = Text(frame) })));
                    messageColor = "red";
                    break;
                case "print":
                    output.Add(new UiNode(UiKind.Box) { Key = at + ":text", Text = element.Str("message") });
                    break;
            }
            if (output.Count == 0)
                continue;
            if (chunk.Length > 0)
            {
                output.Add(new UiNode(UiKind.Button)
                {
                    Key = at + ":source", Text = "View Source",
                    OnClick = () =>
                    {
                        c.SetState("viewedChunk", chunk);
                        c.SetState("modal", "viewChunk");
                    },
                });
            }
            if (i > 0)
                nodes.Add(new UiNode(UiKind.Divider) { Key = at + ":divider" });
            nodes.Add(new UiNode(UiKind.Box) { Key = at, Color = messageColor }.With(output));
            double repeats = element.Num("repeats");
            if (repeats > 0)
                nodes.Add(new UiNode(UiKind.Box) { Key = at + ":repeats", Background = messageColor, Text = "x" + (repeats + 1).ToString("0", CultureInfo.InvariantCulture) });
        }
        return nodes;
    }

    // tg: TaskManager.tsx:15 TaskManager
    private static UiNode Tasks(TguiContext c, UiValue d)
    {
        UiValue tasks = d.Get("tasks");
        IReadOnlyList<UiValue> sleeps = tasks.Arr("sleeps");
        IReadOnlyList<UiValue> yields = tasks.Arr("yields");
        var sleepRows = sleeps.Select((task, i) => (UiNode)new UiNode(UiKind.LabeledItem) { Key = "sleep:" + i, Label = task.Str("name") }.With(
            new UiNode(UiKind.Button) { Key = "kill-sleep:" + i, Color = "red", Icon = "window-close", Text = "Kill", OnClick = () => c.Act("killTask", ("is_sleep", true), ("index", task.Num("index"))) })).ToList();
        var yieldRows = yields.Select((task, i) => (UiNode)new UiNode(UiKind.LabeledItem) { Key = "yield:" + i, Label = task.Str("name") }.With(
            new UiNode(UiKind.Button)
            {
                Key = "call-yield:" + i, Text = "Call",
                OnClick = () =>
                {
                    c.SetState("toCallAction", "resumeTask");
                    c.SetState("toCallParams", UiValue.ObjectOf(("index", UiValue.Of(task.Num("index")))));
                    c.SetState("modal", "call");
                },
            },
            new UiNode(UiKind.Button) { Key = "kill-yield:" + i, Color = "red", Icon = "window-close", Text = "Kill", OnClick = () => c.Act("killTask", ("is_sleep", false), ("index", task.Num("index"))) })).ToList();
        return new UiNode(UiKind.Stack) { Key = "tasks", Fill = true, Justify = "space-around" }.With(
            new UiNode(UiKind.StackItem) { Key = "sleeps", Grow = 1 }.With(new UiNode(UiKind.Section) { Title = "Sleeps", Fill = true }.With(new UiNode(UiKind.LabeledList) { Key = "sleep-list" }.With(sleepRows))),
            new UiNode(UiKind.StackItem) { Key = "yields", Grow = 1 }.With(new UiNode(UiKind.Section) { Title = "Yields", Fill = true }.With(new UiNode(UiKind.LabeledList) { Key = "yield-list" }.With(yieldRows))));
    }

    // tg: StateSelectModal.tsx:12
    private static UiNode StateSelectModal(TguiContext c, UiValue d)
    {
        string input = c.UseState("newStateName", "");
        var states = new List<UiNode>();
        IReadOnlyList<UiValue> names = d.Arr("states");
        for (int i = 0; i < names.Count; i++)
        {
            int index = i + 1;
            states.Add(new UiNode(UiKind.Button)
            {
                Key = "state:" + i, Text = names[i].AsStr(),
                OnClick = () =>
                {
                    c.SetState<string>("modal", null);
                    c.Act("switchState", ("index", index));
                },
            });
        }
        return new UiNode(UiKind.Modal) { Key = "states-modal", Width = "30%" }.With(new UiNode(UiKind.Section)
        {
            Title = "States",
            Buttons = new UiNode(UiKind.Button) { Key = "states-cancel", Color = "red", Icon = "window-close", Text = "Cancel", OnClick = () => c.SetState<string>("modal", null) },
        }.With(states.Append(new UiNode(UiKind.Stack) { Key = "new-state" }.With(
            new UiNode(UiKind.StackItem) { Key = "new-state-name", Grow = 1 }.With(new UiNode(UiKind.Input) { Key = "new-state-input", Fluid = true, Tooltip = "New State", TextValue = input, OnInput = v => c.SetState("newStateName", v) }),
            new UiNode(UiKind.StackItem) { Key = "new-state-add" }.With(new UiNode(UiKind.Button)
            {
                Key = "new-state-button", Icon = "plus",
                OnClick = () =>
                {
                    c.SetState<string>("modal", null);
                    c.Act("newState", ("name", input));
                },
            })))));
    }

    // tg: ChunkViewModal.tsx:15
    private static UiNode ChunkViewModal(TguiContext c)
        => new UiNode(UiKind.Modal) { Key = "chunk-modal", Width = "50%" }.With(new UiNode(UiKind.Section)
        {
            Title = "Chunk", Scrollable = true,
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "chunk-close", Color = "red", Icon = "window-close", Text = "Close",
                OnClick = () =>
                {
                    c.SetState<string>("modal", null);
                    c.SetState<string>("viewedChunk", null);
                },
            },
        }.With(new UiNode(UiKind.Box) { Key = "chunk-text", Text = c.UseState<string>("viewedChunk", "") }));

    // tg: CallModal.tsx:14
    private static UiNode CallModal(TguiContext c, UiValue d)
    {
        string action = c.UseState<string>("toCallAction", null);
        UiValue parameters = c.UseState<UiValue>("toCallParams", null);
        void Close()
        {
            c.SetState<string>("modal", null);
            c.SetState<string>("toCallAction", null);
            c.SetState<UiValue>("toCallParams", null);
        }
        return new UiNode(UiKind.Modal) { Key = "call-modal", Width = "50%" }.With(new UiNode(UiKind.Section)
        {
            Title = "Call Function/Task", Scrollable = true,
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "call-cancel", Color = "red", Icon = "window-close", Text = "Cancel",
                OnClick = () =>
                {
                    Close();
                    c.Act("clearArgs");
                },
            },
        }.With(
            ListMapper(c, "arguments", d.Arr("callArguments"), null, "Arguments", false, true, false, null, null, false),
            new UiNode(UiKind.Button)
            {
                Key = "call-button", Text = "Call",
                OnClick = () =>
                {
                    Close();
                    if (action != null)
                        c.Act(action, parameters == null ? Array.Empty<(string, object)>() : parameters.Fields.Select(f => (f.Key, (object)f.Value)).ToArray());
                },
            }));
    }

    // tg: index.tsx:36 LuaEditor
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        bool noStateYet = d.Truthy("noStateYet");
        bool showGlobalTable = d.Truthy("showGlobalTable");
        double page = d.Num("page");
        double pageCount = d.Num("pageCount");
        string lastError = d.Str("lastError");

        // useLayoutEffect on mount: the window opens on the modal, the chunk and the input the server forced
        if (!c.UseState("started", false))
        {
            c.SetState("started", true);
            c.SetState<string>("modal", d.Truthy("forceModal") ? d.Str("forceModal") : noStateYet ? "states" : null);
            if (d.Truthy("forceViewChunk"))
                c.SetState("viewedChunk", d.Str("forceViewChunk"));
            if (d.Truthy("force_input"))
                c.SetState("scriptInput", d.Str("force_input"));
        }
        else if (d.Truthy("force_input"))
        {
            c.SetState("scriptInput", d.Str("force_input"));
        }
        string modal = c.UseState<string>("modal", null);
        string activeTab = c.UseState("activeTab", "log");
        string scriptInput = c.UseState("scriptInput", "");

        UiNode tabContent;
        switch (activeTab)
        {
            case "globals":
                UiValue globals = d.Get("globals");
                tabContent = globals == null
                    ? new UiNode(UiKind.Box) { Key = "no-globals", Text = "Could not retrieve the global table. Was it corrupted or shadowed?" }
                    : ListMapper(c, "globals", globals.Arr("values"), globals.Get("variants"), null, false, false, true, null,
                        path => c.Act("vvGlobal", ("indices", PathValue(path))), true);
                break;
            case "tasks":
                tabContent = d.Get("tasks") == null ? new UiNode(UiKind.Box) { Key = "no-tasks", Text = "Could not retrieve task info." } : Tasks(c, d);
                break;
            default:
                tabContent = new UiNode(UiKind.Fragment) { Key = "log" }.With(Log(c, d));
                break;
        }

        UiNode menu = new UiNode(UiKind.Stack) { Key = "menu" }.With(
            new UiNode(UiKind.StackItem) { Key = "states-item" }.With(
                new UiNode(UiKind.Button) { Key = "states-button", Text = "States", OnClick = () => c.SetState("modal", "states") }),
            new UiNode(UiKind.StackItem) { Key = "upload-item" }.With(
                new UiNode(UiKind.Button) { Key = "upload-button", Text = "Upload and Run", OnClick = () => c.Act("runCodeFile") }));

        UiNode body;
        if (noStateYet)
        {
            body = new UiNode(UiKind.Box) { Key = "no-state", TextAlign = "center", FontSize = "24px", Text = "Please select or create a lua state to get started." };
        }
        else
        {
            var tabs = new UiNode(UiKind.Tabs) { Key = "tabs" };
            if (showGlobalTable)
                tabs.With(new UiNode(UiKind.Tab) { Key = "tab-globals", Selected = activeTab == "globals", Text = "Globals", OnClick = () => c.SetState("activeTab", "globals") });
            tabs.With(
                new UiNode(UiKind.Tab) { Key = "tab-tasks", Selected = activeTab == "tasks", Text = "Tasks", OnClick = () => c.SetState("activeTab", "tasks") },
                new UiNode(UiKind.Tab) { Key = "tab-log", Selected = activeTab == "log", Text = "Log", OnClick = () => c.SetState("activeTab", "log") });

            UiNode logButtons = activeTab == "log"
                ? new UiNode(UiKind.Fragment).With(
                    new UiNode(UiKind.Button) { Key = "supress-runtimes", Checkbox = d.Truthy("supressRuntimes"), Text = "Supress Runtime Logging", OnClick = () => c.Act("toggleSupressRuntimes") },
                    c.ButtonConfirm("nuke-log", new UiNode(UiKind.Button) { Key = "nuke-log", Color = "red", Tooltip = "Delete All Logs", Icon = "trash-alt", OnClick = () => c.Act("nukeLog") }))
                : null;

            var rightColumn = new List<UiNode>
            {
                new UiNode(UiKind.StackItem) { Key = "right-tabs" }.With(new UiNode(UiKind.Stack) { Justify = "space-between" }.With(
                    new UiNode(UiKind.StackItem) { Key = "tabs-item" }.With(tabs),
                    new UiNode(UiKind.StackItem) { Key = "global-toggle" }.With(new UiNode(UiKind.Button)
                    {
                        Key = "show-global-table", Checkbox = showGlobalTable, Text = "Show Global Table",
                        Tooltip = "WARNING: Displaying the global table can cause significant lag for the entire server, especially when there is a large number of global variables.",
                        OnClick = () =>
                        {
                            if (showGlobalTable && activeTab == "globals")
                                c.SetState("activeTab", "tasks");
                            c.Act("toggleShowGlobalTable");
                        },
                    }))),
                new UiNode(UiKind.StackItem) { Key = "right-content", Grow = 1 }.With(new UiNode(UiKind.Section) { Key = "right-section", Fill = true, Scrollable = true, Buttons = logButtons }.With(tabContent)),
            };
            if (activeTab == "log" && pageCount > 1)
            {
                rightColumn.Add(new UiNode(UiKind.StackItem) { Key = "pages" }.With(new UiNode(UiKind.Stack) { Justify = "space-between" }.With(
                    new UiNode(UiKind.StackItem) { Key = "previous", Width = "25%" }.With(new UiNode(UiKind.Button) { Key = "previous-page", Fluid = true, Icon = "arrow-left", Disabled = page <= 0, OnClick = () => c.Act("previousPage") }),
                    new UiNode(UiKind.StackItem) { Key = "page", Width = "50%" }.With(new UiNode(UiKind.ProgressBar) { Key = "page-bar", Value = page / (pageCount - 1), Text = "Page " + (page + 1).ToString("0", CultureInfo.InvariantCulture) + "/" + pageCount.ToString("0", CultureInfo.InvariantCulture) }),
                    new UiNode(UiKind.StackItem) { Key = "next", Width = "25%" }.With(new UiNode(UiKind.Button) { Key = "next-page", Fluid = true, Icon = "arrow-right", Disabled = page >= pageCount - 1, OnClick = () => c.Act("nextPage") }))));
            }

            body = new UiNode(UiKind.Stack) { Key = "editor", Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "left", Grow = 1 }.With(new UiNode(UiKind.Stack) { Key = "left-stack", Vertical = true, Fill = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "script", Grow = 1 }.With(new UiNode(UiKind.Section) { Key = "script-section", Fill = true }.With(new UiNode(UiKind.Stack) { Key = "script-stack", Vertical = true, Fill = true }.With(
                        new UiNode(UiKind.StackItem) { Key = "script-area", Grow = 1 }.With(new UiNode(UiKind.TextArea) { Key = "script-input", Fluid = true, Fill = true, Tooltip = "Lua code...", TextValue = scriptInput, OnInput = v => c.SetState("scriptInput", v) }),
                        new UiNode(UiKind.StackItem) { Key = "run" }.With(new UiNode(UiKind.Button) { Key = "run-button", Text = "Run", OnClick = () => c.Act("runCode", ("code", scriptInput)) })))),
                    new UiNode(UiKind.StackItem) { Key = "error" }.With(new UiNode(UiKind.Box) { Key = "last-error", Bold = true, Color = "red", Text = lastError }))),
                new UiNode(UiKind.StackItem) { Key = "right", Grow = 1 }.With(new UiNode(UiKind.Stack) { Key = "right-stack", Vertical = true, Fill = true }.With(rightColumn)));
        }

        UiNode modalNode = modal switch
        {
            "states" => StateSelectModal(c, d),
            "viewChunk" => ChunkViewModal(c),
            "call" when c.UseState<string>("toCallAction", null) != null => CallModal(c, d),
            _ => null,
        };

        c.WindowTheme = "admin";
        var content = new List<UiNode> { menu, body };
        if (modalNode != null)
            content.Add(modalNode);
        return c.Window(1280, 720, "Lua", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            content.Select((node, i) => (UiNode)new UiNode(UiKind.StackItem) { Key = "item:" + i, Grow = i == 1 ? 1 : 0 }.With(node))));
    }
}
