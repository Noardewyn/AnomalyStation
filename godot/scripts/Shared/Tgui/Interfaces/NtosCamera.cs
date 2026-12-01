using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/NtosCamera.tsx: the PDA's Camera app, the last photo with
// its name, description and caption, saving and printing it, and the aperture's sliders. Engine-free (compiled into the tests too).
// The photo is the picture's image resource (tg: a base64 PNG); the image is drawn at its own size, at most the window's width. The
// fields' placeholders are their tooltips.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class NtosCamera
{
    // tg: NtosCamera.tsx:37
    public static UiNode Render(TguiContext c) =>
        NtosWindow.Render(c, 400, 600, null, new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Grow = 1, Scrollable = true }.With(Content(c))));

    // tg: NtosCamera.tsx:47  NtosCameraContent
    public static UiNode Content(TguiContext c)
    {
        UiValue data = c.Data;
        string photo = data.Str("photo");
        double printCost = data.Num("printCost");
        double storedPaper = data.Num("storedPaper");
        bool canEdit = data.Truthy("canEditMetadata");
        var items = new List<UiNode>();
        if (!string.IsNullOrEmpty(photo))
        {
            items.Add(new UiNode(UiKind.StackItem) { Key = "photo", Align = "center" }.With(new UiNode(UiKind.Box)
            {
                Key = "photo",
                DmIcon = photo,
                DmIconState = "",
                Width = "320px",
                Height = "320px",
            }));
            items.Add(Field("name", "Name:", new UiNode(UiKind.Input)
            {
                Key = "name", Fluid = true, Disabled = !canEdit, TextValue = data.Str("name"), MaxLength = (int)data.Num("maxNameLength"),
                OnCommit = v => c.Act("setName", ("value", v ?? "")),
            }));
            items.Add(Field("desc", "Description:", new UiNode(UiKind.Input)
            {
                Key = "desc", Fluid = true, Disabled = !canEdit, TextValue = data.Str("desc"), MaxLength = (int)data.Num("maxDescLength"),
                OnCommit = v => c.Act("setDesc", ("value", v ?? "")),
            }));
            items.Add(Field("caption", "Caption:", new UiNode(UiKind.TextArea)
            {
                Key = "caption", Fluid = true, Height = "6rem", Wrap = true, Disabled = !canEdit, TextValue = data.Str("caption"),
                MaxLength = (int)data.Num("maxCaptionLength"), OnCommit = v => c.Act("setCaption", ("value", v ?? "")),
            }));
            items.Add(new UiNode(UiKind.StackItem) { Key = "save", Align = "center" }.With(new UiNode(UiKind.Button)
            {
                Text = "Save Photo", OnClick = () => c.Act("savePhoto"),
            }));
            items.Add(new UiNode(UiKind.StackItem) { Key = "print", Align = "center" }.With(new UiNode(UiKind.Button)
            {
                Text = "Print Photo",
                Disabled = storedPaper < printCost,
                Tooltip = storedPaper == 0 ? "You need at least " + TguiFormat.JsNumber(printCost) + " sheet" + (printCost == 1 ? "" : "s") + " of paper to print a photo." : null,
                OnClick = () => c.Act("printPhoto"),
            }));
        }
        else
        {
            items.Add(new UiNode(UiKind.StackItem) { Key = "notice" }.With(new UiNode(UiKind.NoticeBox)
            {
                Text = "Phototrasen Images - Tap (right-click) with your tablet to snap a photo!",
            }));
        }
        items.Add(new UiNode(UiKind.StackItem) { Key = "size", Align = "center", Text = data.Str("size") });
        items.Add(Aperture(c, "width", "Half Width Aperture:", "adjustWidth"));
        items.Add(Aperture(c, "height", "Half Height Aperture:", "adjustHeight"));
        return new UiNode(UiKind.Stack) { Vertical = true, Fill = true, Width = "100%" }.With(items);
    }

    private static UiNode Field(string key, string label, UiNode control) =>
        new UiNode(UiKind.StackItem) { Key = key }.With(
            new UiNode(UiKind.Box) { Key = "label", Bold = true, Color = "label", Text = label },
            control);

    private static UiNode Aperture(TguiContext c, string key, string label, string action) =>
        new UiNode(UiKind.StackItem) { Key = key, Align = "center" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "label" }.With(new UiNode(UiKind.Box) { Bold = true, Color = "label", Text = label }),
            new UiNode(UiKind.StackItem) { Key = "slider", Width = "150px" }.With(new UiNode(UiKind.Slider)
            {
                Key = key,
                Value = c.Data.Num(key),
                MinValue = c.Data.Num("minSize"),
                MaxValue = c.Data.Num("maxSize"),
                Step = 1,
                OnChange = value => c.Act(action, ("value", value)),
            })));
}
