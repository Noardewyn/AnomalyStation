using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Lawpanel.tsx, the admin's Law Panel: every silicon in a
// collapsible with its laws (zeroth, hacked, inherent and supplied) and for each law a remove button (asking twice), Edit, and the move
// arrows of an inherent law; Add Law, the three announce buttons, and the Logs button. A cyborg synced to its AI is dimmed.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Lawpanel
{
    // tg: Lawpanel.tsx:17
    private static string LawColor(string lawtype) => lawtype switch
    {
        "inherent" => "white",
        "supplied" => "purple",
        "hacked" => "orange",
        "zeroth" => "red",
        _ => "pink",
    };

    // tg: Lawpanel.tsx:42  SyncedBorgDimmer
    private static UiNode SyncedBorgOverlay(string master) => new UiNode(UiKind.Stack) { Key = "synced", Vertical = true, TextAlign = "center" }.With(
        new UiNode(UiKind.StackItem) { Key = "wifi" }.With(new UiNode(UiKind.Icon) { Text = "wifi", Color = "green", Size = 10 }),
        new UiNode(UiKind.StackItem) { Key = "linked", FontSize = "18px", Text = "This cyborg is linked to \"" + master + "\"." },
        new UiNode(UiKind.StackItem) { Key = "modify", FontSize = "14px", Text = "Modify their laws instead." });

    // tg: Lawpanel.tsx:62  LawPrintout
    private static UiNode LawPrintout(TguiContext c, string cyborgRef, IReadOnlyList<UiValue> lawset)
    {
        int inherentCount = lawset.Count(l => l.Str("lawtype") == "inherent");
        var list = new UiNode(UiKind.LabeledList) { Key = "laws:" + cyborgRef };
        int index = 0;
        foreach (UiValue law in lawset)
        {
            string lawtype = law.Str("lawtype");
            string text = law.Str("law");
            double num = law.Num("num");
            string key = "law:" + cyborgRef + ":" + index++;
            UiNode buttons = new UiNode(UiKind.Stack) { Key = key + ":buttons" }.With(
                new UiNode(UiKind.StackItem) { Key = "remove" }.With(c.ButtonConfirm(key + ":remove", new UiNode(UiKind.Button)
                {
                    Icon = "trash", Color = "red",
                    OnClick = () => c.Act("remove_law", ("ref", cyborgRef), ("law", text), ("lawtype", lawtype)),
                })),
                new UiNode(UiKind.StackItem) { Key = "edit" }.With(new UiNode(UiKind.Button)
                {
                    Key = key + ":edit", Color = "green", Text = "Edit",
                    OnClick = () => c.Act("edit_law_text", ("ref", cyborgRef), ("law", text), ("lawtype", lawtype)),
                }));
            if (lawtype == "inherent")
            {
                // pressing up moves the law down the list and the other way round (tg's own comment: the server's list runs the other way)
                buttons.With(
                    new UiNode(UiKind.StackItem) { Key = "up" }.With(new UiNode(UiKind.Button)
                    {
                        Key = key + ":up", Icon = "arrow-up", Color = "green", Disabled = num == 1,
                        OnClick = () => c.Act("move_law", ("ref", cyborgRef), ("law", text), ("direction", "down")),
                    }),
                    new UiNode(UiKind.StackItem) { Key = "down" }.With(new UiNode(UiKind.Button)
                    {
                        Key = key + ":down", Icon = "arrow-down", Color = "green", Disabled = num == inherentCount,
                        OnClick = () => c.Act("move_law", ("ref", cyborgRef), ("law", text), ("direction", "up")),
                    }));
            }
            list.With(new UiNode(UiKind.LabeledItem)
            {
                Key = key, Label = num >= 0 ? TguiFormat.JsNumber(num) : "?!$", Color = LawColor(lawtype), Buttons = buttons, Text = text,
            });
            list.With(new UiNode(UiKind.Divider) { Key = key + ":divider" });
        }
        list.With(new UiNode(UiKind.LabeledItem) { Key = "add", Label = "???" }.With(new UiNode(UiKind.Button)
        {
            Key = "add-law:" + cyborgRef, Icon = "plus", Color = "green", Text = "Add Law", OnClick = () => c.Act("add_law", ("ref", cyborgRef)),
        }));
        list.With(new UiNode(UiKind.Divider) { Key = "add-divider" });
        return list;
    }

    // tg: Lawpanel.tsx:140  SiliconReadout
    private static UiNode SiliconReadout(TguiContext c, UiValue cyborg)
    {
        string cyborgRef = cyborg.Str("ref");
        UiValue laws = cyborg.Get("laws");
        UiNode lawsNode = laws == null || laws.Kind != UiValueKind.Array
            ? new UiNode(UiKind.Button)
            {
                Key = "null-laws:" + cyborgRef, Fluid = true, TextAlign = "center", Color = "danger",
                Text = "This silicon has a null law datum. This isn't supposed to ever happen! Issue report and then click this this give them one.",
                OnClick = () => c.Act("give_law_datum", ("ref", cyborgRef)),
            }
            : LawPrintout(c, cyborgRef, laws.Items);

        UiNode body = new UiNode(UiKind.Stack) { Key = "body:" + cyborgRef, Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "laws" }.With(lawsNode),
            new UiNode(UiKind.StackItem) { Key = "buttons" }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "state" }.With(new UiNode(UiKind.Button)
                {
                    Key = "state:" + cyborgRef, Icon = "bullhorn", Text = "Force State Laws",
                    Tooltip = "Forces the silicon to state laws. Only states inherent / core laws.",
                    OnClick = () => c.Act("force_state_laws", ("ref", cyborgRef)),
                }),
                new UiNode(UiKind.StackItem) { Key = "announce" }.With(new UiNode(UiKind.Button)
                {
                    Key = "announce:" + cyborgRef, Icon = "message", Text = "Privately Announce Laws",
                    Tooltip = "Displays all of the silicon's laws in their chat box. Also shows to all linked cyborgs for AIs.",
                    OnClick = () => c.Act("announce_law_changes", ("ref", cyborgRef)),
                }),
                new UiNode(UiKind.StackItem) { Key = "alert" }.With(new UiNode(UiKind.Button)
                {
                    Key = "alert:" + cyborgRef, Icon = "bell", Text = "\"Laws Updated\" Alert",
                    Tooltip = "Throws a screen alert to the silicon that their laws have been updated. Also displays the laws in chat and alerts deadchat.",
                    OnClick = () => c.Act("laws_updated_alert", ("ref", cyborgRef)),
                }))));

        string master = cyborg.Str("master_ai");
        UiNode section = new UiNode(UiKind.Section) { Key = "section:" + cyborgRef, Background = "black" };
        if (master.Length > 0 && cyborg.Truthy("borg_synced"))
            section.With(new UiNode(UiKind.Dimmer) { Key = "dimmer:" + cyborgRef }.With(body, SyncedBorgOverlay(master)));
        else
            section.With(body);

        return new UiNode(UiKind.Stack) { Key = "silicon:" + cyborgRef }.With(new UiNode(UiKind.StackItem) { Key = "item", Grow = 1 }.With(
            new UiNode(UiKind.Collapsible) { Key = "collapsible:" + cyborgRef, Title = cyborg.Str("borg_type") + ": " + cyborg.Str("borg_name") }.With(section)));
    }

    // tg: Lawpanel.tsx:211
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> silicons = c.Data.Arr("all_silicons");
        UiNode list = new UiNode(UiKind.Stack) { Key = "silicons", Vertical = true };
        if (silicons.Count > 0)
            list.With(silicons.Select(silicon => new UiNode(UiKind.StackItem) { Key = "item:" + silicon.Str("ref") }.With(SiliconReadout(c, silicon))));
        else
            list.With(new UiNode(UiKind.StackItem) { Key = "none" }.With(new UiNode(UiKind.NoticeBox) { Text = "There are no silicons in existence." }));

        return c.Window(800, 600, "Law Panel", new UiNode(UiKind.Section)
        {
            Key = "all", Fill = true, Scrollable = true, Title = "All Silicon Laws",
            Buttons = new UiNode(UiKind.Button) { Key = "logs", Icon = "robot", Text = "Logs", OnClick = () => c.Act("lawchange_logs") },
        }.With(list));
    }
}
