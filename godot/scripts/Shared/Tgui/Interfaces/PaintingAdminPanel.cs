using System.Linq;
using System.Net;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/PaintingAdminPanel.tsx, the admin's Painting Admin Panel: a table
// of the archived paintings (title, author, a small picture, Edit) and, for the one being edited, its record with buttons to rename the
// title and the author, remove and add tags, and the Delete (with a confirm) and Reset Patronage actions. A painting's picture (tg's
// paintings_MD5 asset) is the runtime resource rsc/MD5.png (protocol 79).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class PaintingAdminPanel
{
    private static UiNode Picture(string key, UiValue painting, int size) => new UiNode(UiKind.Box)
    {
        Key = key, DmIcon = "rsc/" + painting.Str("md5") + ".png", DmIconState = "", Width = size + "px", Height = size + "px",
    };

    // tg: PaintingAdminPanel.tsx:30
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> paintings = c.Data.Arr("paintings");
        string chosenRef = c.UseState("chosenPaintingRef", "");
        UiValue chosen = chosenRef.Length > 0 ? paintings.FirstOrDefault(p => p.Str("ref") == chosenRef) : null;

        if (chosen != null)
        {
            string r = chosen.Str("ref");
            UiNode Item(string label, string text) => new UiNode(UiKind.LabeledItem) { Key = "item:" + label, Label = label, Text = text };
            UiNode tags = new UiNode(UiKind.LabeledItem) { Key = "item:tags", Label = "tags" };
            foreach (UiValue tag in chosen.Arr("tags"))
            {
                string name = tag.AsStr("");
                tags.With(new UiNode(UiKind.Button) { Key = "tag:" + name, Color = "red", Icon = "minus-circle", Text = name, OnClick = () => c.Act("remove_tag", ("tag", name), ("ref", r)) });
            }
            tags.With(new UiNode(UiKind.Button) { Key = "add-tag", Color = "green", Icon = "plus-circle", OnClick = () => c.Act("add_tag", ("ref", r)) });

            UiNode list = new UiNode(UiKind.LabeledList) { Key = "info" }.With(
                Item("md5", chosen.Str("md5")),
                new UiNode(UiKind.LabeledItem) { Key = "item:title", Label = "title" }.With(
                    new UiNode(UiKind.Box) { Key = "title", Text = WebUtility.HtmlDecode(chosen.Str("title")) },
                    new UiNode(UiKind.Button) { Key = "rename", Icon = "edit", OnClick = () => c.Act("rename", ("ref", r)) }),
                Item("creator ckey", chosen.Str("creator_ckey")),
                new UiNode(UiKind.LabeledItem) { Key = "item:creator name", Label = "creator name" }.With(
                    new UiNode(UiKind.Box) { Key = "creator", Text = chosen.Str("creator_name") },
                    new UiNode(UiKind.Button) { Key = "rename-author", Icon = "edit", OnClick = () => c.Act("rename_author", ("ref", r)) }),
                Item("creation date", chosen.Str("creation_date")),
                Item("creation round id", chosen.Str("creation_round_id")),
                Item("medium", chosen.Str("medium")),
                tags,
                Item("patron ckey", chosen.Str("patron_ckey")),
                Item("patron name", chosen.Str("patron_name")),
                Item("credit value", chosen.Str("credit_value")),
                Item("width", chosen.Str("width")),
                Item("height", chosen.Str("height")));

            return c.Window(800, 600, "Painting Admin Panel", new UiNode(UiKind.Section)
            {
                Key = "painting", Title = "Painting Information",
                Buttons = new UiNode(UiKind.Button) { Key = "close", Text = "Close", OnClick = () => c.SetState("chosenPaintingRef", "") },
            }.With(
                Picture("picture", chosen, 96),
                list,
                new UiNode(UiKind.Section) { Key = "actions", Title = "Actions" }.With(
                    c.ButtonConfirm("delete", new UiNode(UiKind.Button) { Key = "delete", Text = "Delete", OnClick = () => { c.SetState("chosenPaintingRef", ""); c.Act("delete", ("ref", r)); } }),
                    new UiNode(UiKind.Button) { Key = "dumpit", Text = "Reset Patronage", OnClick = () => c.Act("dumpit", ("ref", r)) })));
        }

        UiNode table = new UiNode(UiKind.Table) { Key = "paintings" }.With(new UiNode(UiKind.TableRow) { Key = "header" }.With(
            new UiNode(UiKind.TableCell) { Key = "h-title", Color = "label", Text = "Title" },
            new UiNode(UiKind.TableCell) { Key = "h-author", Color = "label", Text = "Author" },
            new UiNode(UiKind.TableCell) { Key = "h-preview", Color = "label", Text = "Preview" },
            new UiNode(UiKind.TableCell) { Key = "h-actions", Color = "label", Text = "Actions" }));
        foreach (UiValue painting in paintings)
        {
            string r = painting.Str("ref");
            table.With(new UiNode(UiKind.TableRow) { Key = "row:" + r, Candystripe = true }.With(
                new UiNode(UiKind.TableCell) { Key = "title:" + r, Text = WebUtility.HtmlDecode(painting.Str("title")) },
                new UiNode(UiKind.TableCell) { Key = "author:" + r, Text = painting.Str("creator_ckey") },
                new UiNode(UiKind.TableCell) { Key = "preview:" + r }.With(Picture("picture:" + r, painting, 36)),
                new UiNode(UiKind.TableCell) { Key = "edit:" + r }.With(new UiNode(UiKind.Button) { Key = "edit-button:" + r, Text = "Edit", OnClick = () => c.SetState("chosenPaintingRef", r) })));
        }
        return c.Window(800, 600, "Painting Admin Panel", table);
    }
}
