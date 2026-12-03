using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/NtosNanopaint/ (index.tsx, NanopaintMenuBar.tsx and the
// New, Select, Confirm and Error dialogs) with the parts of common/SpriteEditor it uses: the NanoPaint app's picture as its pixels (the
// visible layers laid over each other, the first at the bottom), the pencil, eraser, bucket and eyedropper the workspace allows (a click
// is one point, as in the Canvas window), undo and redo, zoom, the colour picker, the palette, and the layers (pick the one painted on,
// show or hide one, add one, delete one). The menu bar's File and Edit menus are rows of buttons; the grid overlay, the shift-scroll zoom
// and the layers' rename, move and flatten are not drawn. Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class NtosNanopaint
{
    // tg: SpriteEditor/Types/types.ts: the tool flags
    private const int ToolPencil = 1, ToolEraser = 2, ToolDropper = 4, ToolBucket = 8;
    private const int MinZoom = 1, MaxZoom = 20;

    // tg: NtosNanopaint/index.tsx:29
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        UiValue editor = data.Get("editorData");
        bool workspaceOpen = data.Truthy("workspaceOpen");
        UiValue sprite = workspaceOpen ? editor?.Get("sprite") : null;
        int zoom = c.UseState("zoom", 1);
        IReadOnlyList<UiValue> undo = editor?.Arr("undoStack") ?? Array.Empty<UiValue>();
        IReadOnlyList<UiValue> redo = editor?.Arr("redoStack") ?? Array.Empty<UiValue>();

        var toolbar = new UiNode(UiKind.Stack) { Key = "toolbar" };
        if (sprite != null)
        {
            int toolFlags = (int)editor.Num("toolFlags");
            string tool = c.UseState("tool", "pencil");
            foreach ((string name, string icon, int flag) in new[] { ("pencil", "pencil", ToolPencil), ("eraser", "eraser", ToolEraser), ("bucket", "fill-drip", ToolBucket), ("dropper", "eye-dropper", ToolDropper) })
            {
                if ((toolFlags & flag) == 0)
                    continue;
                string chosen = name;
                toolbar.Children.Add(new UiNode(UiKind.StackItem) { Key = name }.With(new UiNode(UiKind.Button)
                {
                    Key = name, Icon = icon, Tooltip = char.ToUpperInvariant(name[0]) + name[1..], Selected = tool == name, OnClick = () => c.SetState("tool", chosen),
                }));
            }
            toolbar.Children.Add(new UiNode(UiKind.StackItem) { Key = "undo" }.With(new UiNode(UiKind.Button)
            {
                Key = "undo", Icon = "undo", Tooltip = undo.Count > 0 ? "Undo " + undo[^1].AsStr() : "Undo", Disabled = undo.Count == 0,
                OnClick = () => c.Act("spriteEditorCommand", ("command", "undo")),
            }));
            toolbar.Children.Add(new UiNode(UiKind.StackItem) { Key = "redo" }.With(new UiNode(UiKind.Button)
            {
                Key = "redo", Icon = "redo", Tooltip = redo.Count > 0 ? "Redo " + redo[^1].AsStr() : "Redo", Disabled = redo.Count == 0,
                OnClick = () => c.Act("spriteEditorCommand", ("command", "redo")),
            }));
            toolbar.Children.Add(new UiNode(UiKind.StackItem) { Key = "zoomout" }.With(new UiNode(UiKind.Button)
            {
                Key = "zoomout", Icon = "search-minus", Tooltip = "Zoom Out", Disabled = zoom <= MinZoom, OnClick = () => c.SetState("zoom", zoom - 1),
            }));
            toolbar.Children.Add(new UiNode(UiKind.StackItem) { Key = "zoomin" }.With(new UiNode(UiKind.Button)
            {
                Key = "zoomin", Icon = "search-plus", Tooltip = "Zoom In", Disabled = zoom >= MaxZoom, OnClick = () => c.SetState("zoom", zoom + 1),
            }));
        }

        string selected = editor?.Str("serverSelectedColor");
        var sidebar = new UiNode(UiKind.Stack) { Key = "sidebar", Vertical = true, Width = "420px" }.With(
            new UiNode(UiKind.StackItem) { Key = "picker" }.With(new UiNode(UiKind.ColorPicker)
            {
                Key = "picker", TextValue = selected, OnInput = colour => c.Act(editor.Str("onSelectServerColor", "onSelectColor"), ("color", colour)),
            }),
            new UiNode(UiKind.StackItem) { Key = "palette" }.With(Canvas.Palette(c, editor, selected, (int)(editor?.Num("maxServerColors") ?? 0))),
            sprite != null ? new UiNode(UiKind.StackItem) { Key = "layers", Grow = 1 }.With(Layers(c, sprite)) : null);

        var main = new UiNode(UiKind.Stack) { Fill = true }.With(new UiNode(UiKind.StackItem) { Key = "side" }.With(sidebar));
        if (sprite != null)
            main.Children.Add(new UiNode(UiKind.StackItem) { Key = "canvas", Grow = 1, TextAlign = "center", Scrollable = true }.With(Picture(c, editor, sprite, zoom)));

        UiNode screen = new UiNode(UiKind.Stack) { Fill = true, Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "menu" }.With(MenuBar(c, workspaceOpen, undo.Count, redo.Count)),
            new UiNode(UiKind.StackItem) { Key = "tools" }.With(toolbar),
            new UiNode(UiKind.StackItem) { Key = "main", Grow = 1 }.With(main));
        if (Dialog(c, data) is UiNode dialog)
            screen = new UiNode(UiKind.Dimmer) { Key = "dialog", Fill = true }.With(screen, dialog);
        return NtosWindow.Render(c, 1280, 720, null, screen);
    }

    // tg: NanopaintMenuBar.tsx: File (New, Open, Save, Save As) and Edit (Undo, Redo)
    private static UiNode MenuBar(TguiContext c, bool workspaceOpen, int undoCount, int redoCount) => new UiNode(UiKind.Stack) { Key = "menubar" }.With(
        new UiNode(UiKind.StackItem) { Key = "filemenu", Bold = true, Text = "File:" },
        new UiNode(UiKind.StackItem) { Key = "new" }.With(new UiNode(UiKind.Button) { Key = "new", Text = "New", OnClick = () => c.Act("newDialog") }),
        new UiNode(UiKind.StackItem) { Key = "open" }.With(new UiNode(UiKind.Button) { Key = "open", Text = "Open", OnClick = () => c.Act("openDialog") }),
        new UiNode(UiKind.StackItem) { Key = "save" }.With(new UiNode(UiKind.Button) { Key = "save", Text = "Save", Disabled = !workspaceOpen, OnClick = () => c.Act("save") }),
        new UiNode(UiKind.StackItem) { Key = "saveAs" }.With(new UiNode(UiKind.Button) { Key = "saveAs", Text = "Save As", Disabled = !workspaceOpen, OnClick = () => c.Act("saveAsDialog") }),
        new UiNode(UiKind.StackItem) { Key = "editmenu", Bold = true, Text = "Edit:" },
        new UiNode(UiKind.StackItem) { Key = "editundo" }.With(new UiNode(UiKind.Button) { Key = "editundo", Text = "Undo", Disabled = !workspaceOpen || undoCount == 0, OnClick = () => c.Act("spriteEditorCommand", ("command", "undo")) }),
        new UiNode(UiKind.StackItem) { Key = "editredo" }.With(new UiNode(UiKind.Button) { Key = "editredo", Text = "Redo", Disabled = !workspaceOpen || redoCount == 0, OnClick = () => c.Act("spriteEditorCommand", ("command", "redo")) }));

    // tg: SpriteEditor/Components/LayerManager.tsx: the layer painted on, its eye, a new layer and a layer's delete
    private static UiNode Layers(TguiContext c, UiValue sprite)
    {
        IReadOnlyList<UiValue> layers = sprite.Arr("layers");
        int current = Math.Clamp(c.UseState("layer", 1), 1, Math.Max(1, layers.Count));
        var list = new UiNode(UiKind.Section)
        {
            Key = "layers", Title = "Layers", Fill = true, Scrollable = true,
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "addlayer", Icon = "plus", Tooltip = "Add Layer",
                OnClick = () => c.Act("spriteEditorCommand", ("command", "transaction"), ("transaction", UiValue.ObjectOf(("type", UiValue.Of("addLayer")), ("name", UiValue.Of("Add Layer"))))),
            },
        };
        for (int i = 0; i < layers.Count; i++)
        {
            int index = i + 1;
            string name = layers[i].Str("name", "Layer " + index);
            bool visible = layers[i].Truthy("visible");
            list.Children.Add(new UiNode(UiKind.Stack) { Key = "layer" + index }.With(
                new UiNode(UiKind.StackItem) { Key = "eye" }.With(new UiNode(UiKind.Button)
                {
                    Key = "eye", Icon = visible ? "eye" : "eye-slash", Tooltip = visible ? "Hide" : "Show",
                    OnClick = () => c.Act("spriteEditorCommand", ("command", "toggleVisible"), ("layer", index)),
                }),
                new UiNode(UiKind.StackItem) { Key = "pick", Grow = 1 }.With(new UiNode(UiKind.Button)
                {
                    Key = "pick", Fluid = true, Text = name, Selected = index == current, OnClick = () => c.SetState("layer", index),
                }),
                new UiNode(UiKind.StackItem) { Key = "delete" }.With(new UiNode(UiKind.Button)
                {
                    Key = "delete", Icon = "trash", Tooltip = "Delete", Disabled = layers.Count <= 1,
                    OnClick = () => c.Act("spriteEditorCommand", ("command", "transaction"), ("transaction", UiValue.ObjectOf(
                        ("type", UiValue.Of("deleteLayer")), ("name", UiValue.Of("Delete " + name)), ("layer", UiValue.Of(index))))),
                })));
        }
        return list;
    }

    // The picture: the visible layers' south frames laid over each other at the zoom, a click paints the picked layer
    private static UiNode Picture(TguiContext c, UiValue editor, UiValue sprite, int zoom)
    {
        int width = Math.Max(1, (int)sprite.Num("width", 1)), height = Math.Max(1, (int)sprite.Num("height", 1));
        IReadOnlyList<UiValue> layers = sprite.Arr("layers");
        var rgba = new uint[width * height];
        foreach (UiValue layer in layers)
        {
            if (!layer.Truthy("visible"))
                continue;
            IReadOnlyList<UiValue> rows = layer.Get("data")?.Get("2")?.Items ?? Array.Empty<UiValue>();
            for (int y = 0; y < height && y < rows.Count; y++)
            {
                IReadOnlyList<UiValue> row = rows[y].Items;
                for (int x = 0; x < width && x < row.Count; x++)
                    rgba[y * width + x] = Over(Canvas.Rgba(row[x].AsStr()), rgba[y * width + x]);
            }
        }
        var pixels = new UiPixels(width, height, rgba);
        // tg's canvas fits the picture to the view, then zooms it: here a picture is drawn at least 320 px on its long side
        double unit = Math.Max(1, Math.Floor(320.0 / Math.Max(width, height))) * zoom;
        double renderWidth = width * unit, renderHeight = height * unit;
        string tool = c.UseState("tool", "pencil");
        int layerIndex = Math.Clamp(c.UseState("layer", 1), 1, Math.Max(1, layers.Count));
        string selected = editor.Str("serverSelectedColor");
        return new UiNode(UiKind.Box)
        {
            Key = "picture",
            Pixels = pixels,
            Width = renderWidth + "px",
            Height = renderHeight + "px",
            OnClickAt = (x, y) => Paint(c, editor, pixels, tool, selected, layerIndex, width, height, renderWidth, renderHeight, x, y),
        };
    }

    // A click on the picture (x from its left, y from its bottom): the tool at that cell, a transaction of points from the top left, 0-based
    private static void Paint(TguiContext c, UiValue editor, UiPixels pixels, string tool, string selected, int layer, int width, int height, double renderWidth, double renderHeight, double x, double y)
    {
        int px = (int)Math.Floor(x / renderWidth * width), py = height - 1 - (int)Math.Floor(y / renderHeight * height);
        if (px < 0 || py < 0 || px >= width || py >= height)
            return;
        if (tool == "dropper")
        {
            uint p = pixels.Rgba[py * width + px];
            c.Act(editor.Str("onSelectServerColor", "onSelectColor"), ("color", "#" + p.ToString("x8", CultureInfo.InvariantCulture)));
            return;
        }
        UiValue point = UiValue.ListOf(new[] { UiValue.Of(px), UiValue.Of(py) });
        UiValue transaction;
        if (tool == "eraser")
            transaction = UiValue.ObjectOf(("type", UiValue.Of("eraser")), ("name", UiValue.Of("Eraser")), ("layer", UiValue.Of(layer)), ("dir", UiValue.Of("2")), ("points", UiValue.ListOf(new[] { point })));
        else
        {
            if (string.IsNullOrEmpty(selected))
                return;
            string colour = selected.Length == 7 ? selected + "ff" : selected;
            transaction = tool == "bucket"
                ? UiValue.ObjectOf(("type", UiValue.Of("bucket")), ("name", UiValue.Of("Flood Fill")), ("layer", UiValue.Of(layer)), ("dir", UiValue.Of("2")), ("color", UiValue.Of(colour)), ("point", point))
                : UiValue.ObjectOf(("type", UiValue.Of("pencil")), ("name", UiValue.Of("Pencil")), ("layer", UiValue.Of(layer)), ("dir", UiValue.Of("2")), ("color", UiValue.Of(colour)), ("points", UiValue.ListOf(new[] { point })));
        }
        c.Act("spriteEditorCommand", ("command", "transaction"), ("transaction", transaction));
    }

    // A pixel (RGBA) laid over another, as the browser draws a canvas over the one under it
    private static uint Over(uint top, uint under)
    {
        uint a = top & 0xFF;
        if (a == 255 || (under & 0xFF) == 0)
            return a == 0 ? under : top;
        if (a == 0)
            return under;
        uint ua = under & 0xFF;
        uint outA = a + ua * (255 - a) / 255;
        uint Mix(int shift) => (((top >> shift) & 0xFF) * a + ((under >> shift) & 0xFF) * ua * (255 - a) / 255) / Math.Max(1, outA);
        return Mix(24) << 24 | Mix(16) << 16 | Mix(8) << 8 | outA;
    }

    // tg: index.tsx:62  the dialog over the window
    private static UiNode Dialog(TguiContext c, UiValue data)
    {
        UiValue dialog = data.Get("dialog");
        if (dialog == null || dialog.IsNull)
            return null;
        switch (dialog.Str("type"))
        {
            case "new":
                return NewDialog(c, data);
            case "select":
                return SelectDialog(c, data, dialog);
            case "confirm":
            {
                // tg: NanopaintConfirmDialog.tsx
                UiValue @params = dialog.Get("params");
                (string, object)[] args = @params?.Fields.Select(f => (f.Key, (object)f.Value)).ToArray() ?? Array.Empty<(string, object)>();
                return new UiNode(UiKind.Section) { Key = "confirm", Title = dialog.Str("title"), Width = "400px" }.With(
                    new UiNode(UiKind.Box) { Key = "message", Wrap = true, Text = dialog.Str("message") },
                    new UiNode(UiKind.Stack) { Key = "buttons", Justify = "end" }.With(
                        new UiNode(UiKind.StackItem) { Key = "yes" }.With(new UiNode(UiKind.Button) { Key = "yes", Text = "Yes", OnClick = () => c.Act(dialog.Str("action"), args) }),
                        new UiNode(UiKind.StackItem) { Key = "no" }.With(new UiNode(UiKind.Button) { Key = "no", Text = "No", OnClick = () => c.Act("closeDialog") })));
            }
            case "error":
                // tg: NanopaintErrorDialog.tsx
                return new UiNode(UiKind.Section) { Key = "error", Title = "Error", Width = "400px" }.With(
                    new UiNode(UiKind.Box) { Key = "message", Wrap = true, Text = dialog.Str("message") },
                    new UiNode(UiKind.Stack) { Key = "buttons", Justify = "end" }.With(
                        new UiNode(UiKind.StackItem) { Key = "ok" }.With(new UiNode(UiKind.Button) { Key = "ok", Text = "OK", OnClick = () => c.Act("closeDialog") })));
            default:
                return null;
        }
    }

    // tg: NanopaintNewDialog.tsx: the width and height (32 x 32 at first), a canvas size as a template
    private static UiNode NewDialog(TguiContext c, UiValue data)
    {
        int min = (int)data.Num("minSize", 1), max = (int)data.Num("maxSize", 64);
        int width = c.UseState("newWidth", 32), height = c.UseState("newHeight", 32);
        UiValue templates = data.Get("templateSizes");
        var templateButtons = new List<UiNode>();
        foreach (KeyValuePair<string, UiValue> template in templates?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>())
        {
            string name = template.Key;
            IReadOnlyList<UiValue> size = template.Value.Items;
            if (size.Count < 2)
                continue;
            int w = (int)size[0].AsNum(), h = (int)size[1].AsNum();
            templateButtons.Add(new UiNode(UiKind.Button)
            {
                Key = "template:" + name, Text = name + " (" + w + "x" + h + ")",
                OnClick = () => { c.SetState("newWidth", w); c.SetState("newHeight", h); },
            });
        }
        return new UiNode(UiKind.Section) { Key = "newdialog", Title = "New Image", Width = "400px" }.With(
            new UiNode(UiKind.LabeledList) { Key = "size" }.With(
                new UiNode(UiKind.LabeledItem) { Key = "width", Label = "Width" }.With(new UiNode(UiKind.NumberInput)
                {
                    Key = "width", Value = width, MinValue = min, MaxValue = max, Step = 1, OnChange = v => c.SetState("newWidth", (int)Math.Round(v)),
                }),
                new UiNode(UiKind.LabeledItem) { Key = "height", Label = "Height" }.With(new UiNode(UiKind.NumberInput)
                {
                    Key = "height", Value = height, MinValue = min, MaxValue = max, Step = 1, OnChange = v => c.SetState("newHeight", (int)Math.Round(v)),
                })),
            templateButtons.Count > 0 ? new UiNode(UiKind.Collapsible) { Key = "templates", Title = "Templates" }.With(templateButtons) : null,
            new UiNode(UiKind.Stack) { Key = "buttons", Justify = "end" }.With(
                new UiNode(UiKind.StackItem) { Key = "ok" }.With(new UiNode(UiKind.Button) { Key = "create", Text = "OK", OnClick = () => c.Act("new", ("width", width), ("height", height)) }),
                new UiNode(UiKind.StackItem) { Key = "cancel" }.With(new UiNode(UiKind.Button) { Key = "cancel", Text = "Cancel", OnClick = () => c.Act("closeDialog") })));
    }

    // tg: NanopaintSelectDialog.tsx: the drive's or the disk's files, a name typed or picked, the file type, the confirm
    private static UiNode SelectDialog(TguiContext c, UiValue data, UiValue dialog)
    {
        bool diskInserted = data.Truthy("diskInserted");
        string tab = c.UseState("selectTab", "drive");
        if (tab == "disk" && !diskInserted)
            tab = "drive";
        string path = c.UseState("selectPath", "");
        IReadOnlyList<UiValue> types = data.Arr("saveableTypes");
        int typeIndex = Math.Clamp(c.UseState("selectType", 0), 0, Math.Max(0, types.Count - 1));
        string extension = types.Count > 0 ? types[typeIndex].Str("extension") : "";
        string typepath = types.Count > 0 ? types[typeIndex].Str("typepath") : "";
        IReadOnlyList<UiValue> files = data.Arr(tab == "drive" ? "driveFiles" : "diskFiles");

        var tabs = new UiNode(UiKind.Tabs) { Key = "tabs", Vertical = true }.With(
            new UiNode(UiKind.Tab) { Key = "drive", Text = "Local Drive", Selected = tab == "drive", OnClick = () => c.SetState("selectTab", "drive") },
            diskInserted ? new UiNode(UiKind.Tab) { Key = "disk", Text = "Data Disk", Selected = tab == "disk", OnClick = () => c.SetState("selectTab", "disk") } : null);
        var list = new UiNode(UiKind.Stack) { Key = "files", Vertical = true };
        for (int i = 0; i < files.Count; i++)
        {
            string filePath = files[i].Str("name") + "." + files[i].Str("extension");
            list.Children.Add(new UiNode(UiKind.StackItem) { Key = "file" + i }.With(new UiNode(UiKind.Button)
            {
                Key = "file", Fluid = true, Text = filePath, Selected = path == filePath, OnClick = () => c.SetState("selectPath", filePath),
            }));
        }

        void Confirm()
        {
            string[] split = path.Split('.');
            UiValue desc = split.Length > 1 ? types.FirstOrDefault(t => t.Str("extension") == split[^1]) : null;
            string name = desc != null ? string.Join(".", split[..^1]) : path;
            string inputExtension = desc != null ? split[^1] : extension;
            string inputTypepath = desc?.Str("typepath") ?? typepath;
            UiValue match = files.FirstOrDefault(f => f.Str("name") == name && f.Str("extension") == inputExtension);
            c.Act(dialog.Str("action"), ("name", name), ("uid", match?.Get("uid")), ("onDisk", tab == "disk"), ("typepath", inputTypepath));
        }

        return new UiNode(UiKind.Section) { Key = "selectdialog", Title = dialog.Str("title"), Width = "500px" }.With(
            new UiNode(UiKind.Stack) { Key = "browser", Height = "300px" }.With(
                new UiNode(UiKind.StackItem) { Key = "tabs" }.With(tabs),
                new UiNode(UiKind.StackItem) { Key = "list", Grow = 1, Scrollable = true }.With(list)),
            new UiNode(UiKind.Stack) { Key = "pathrow", Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "path", Grow = 1 }.With(new UiNode(UiKind.Input) { Key = "path", Fluid = true, TextValue = path, OnInput = v => c.SetState("selectPath", v ?? "") }),
                new UiNode(UiKind.StackItem) { Key = "type" }.With(new UiNode(UiKind.Dropdown)
                {
                    Key = "type",
                    Options = types.Select(t => t.Str("displayText")).ToList(),
                    TextValue = types.Count > 0 ? types[typeIndex].Str("displayText") : "",
                    OnSelected = value =>
                    {
                        int picked = Math.Max(0, types.ToList().FindIndex(t => t.Str("displayText") == value));
                        string newExtension = types[picked].Str("extension");
                        string current = c.UseState("selectPath", "");
                        string[] parts = current.Split('.');
                        if (current.Length != 0 && parts[^1] != newExtension)
                            c.SetState("selectPath", string.Join(".", parts.Length > 1 ? parts[..^1] : parts) + "." + newExtension);
                        c.SetState("selectType", picked);
                    },
                })),
            new UiNode(UiKind.Stack) { Key = "buttons", Justify = "end" }.With(
                new UiNode(UiKind.StackItem) { Key = "confirm" }.With(new UiNode(UiKind.Button) { Key = "confirm", Text = dialog.Str("confirmText"), OnClick = Confirm }),
                new UiNode(UiKind.StackItem) { Key = "cancel" }.With(new UiNode(UiKind.Button) { Key = "cancel", Text = "Cancel", OnClick = () => c.Act("closeDialog") })));
    }
}
