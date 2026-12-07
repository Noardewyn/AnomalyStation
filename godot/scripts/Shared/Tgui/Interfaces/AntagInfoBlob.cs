using System.Net;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AntagInfoBlob.tsx (the blob B3): the blob's info window,
// from /datum/antagonist/blob's ui_data (blob_antag.dm:55): the overview with the strain's name in its colour, the basics, the structures,
// the minions and the objectives. The lines that mix a coloured word into the text are the chat's HTML text (UiKind.Html, which reads
// inline color). Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AntagInfoBlob
{
    // tg: AntagInfoBlob.tsx:22
    private const string BlobColor = "#556b2f";

    private static string Span(string color, string text) => "<span style='color:" + WebUtility.HtmlEncode(color) + "'>" + WebUtility.HtmlEncode(text) + "</span>";

    // The chat's HTML text does not size itself to its lines in a scrolling section (as AntagInfoGlitch's): each line takes the height its
    // words wrap to in the 400 px window (about 52 characters a line of 13 px text, 21 px each).
    private static UiNode Line(string key, string html)
    {
        int characters = WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]*>", "")).Length;
        int lines = Math.Max(1, (characters + 51) / 52);
        return new UiNode(UiKind.StackItem) { Key = key }.With(new UiNode(UiKind.Html) { Key = key, TextValue = html, Height = (lines * 21 + 4) + "px" });
    }

    // tg: AntagInfoBlob.tsx:24
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        return c.Window(400, 550, null,
            new UiNode(UiKind.Section) { Key = "blob", Fill = true, Scrollable = true }.With(
                Overview(data),
                new UiNode(UiKind.Divider) { Key = "divider" },
                Basics(),
                Structures(),
                Minions(),
                ObjectiveDisplay(data)));
    }

    // tg: AntagInfoBlob.tsx:41  Overview
    private static UiNode Overview(UiValue data)
    {
        string color = data.Str("color"), description = data.Str("description"), effects = data.Str("effects"), name = data.Str("name");
        var stack = new UiNode(UiKind.Stack) { Key = "overview", Vertical = true };
        if (string.IsNullOrEmpty(name))
        {
            return stack.With(
                new UiNode(UiKind.StackItem) { Key = "title" }.With(new UiNode(UiKind.Box) { Key = "title", Bold = true, FontSize = "14px", Color = BlobColor, Text = "You haven't revealed your true form yet!" }),
                new UiNode(UiKind.StackItem) { Key = "pop" }.With(new UiNode(UiKind.Box) { Key = "pop", Wrap = true, Text = "You must succumb to the infection. Find somewhere safe and pop!" }));
        }
        stack.With(
            new UiNode(UiKind.StackItem) { Key = "title" }.With(new UiNode(UiKind.Box) { Key = "title", Bold = true, FontSize = "24px", Color = BlobColor, Text = "You are the Blob!" }),
            new UiNode(UiKind.StackItem) { Key = "control" }.With(new UiNode(UiKind.Box) { Key = "control", Text = "As the overmind, you can control the blob." }),
            Line("reagent", "Your blob reagent is: " + Span(color, name)),
            Line("description", "The " + Span(color, name) + " reagent " + WebUtility.HtmlEncode(description)));
        if (!string.IsNullOrEmpty(effects))
            stack.With(Line("effects", "The " + Span(color, name) + " reagent " + WebUtility.HtmlEncode(effects)));
        return stack;
    }

    private static UiNode Item(string key, string label, string text)
        => new UiNode(UiKind.LabeledItem) { Key = key, Label = label }.With(new UiNode(UiKind.Box) { Key = key, Wrap = true, Text = text });

    // tg: AntagInfoBlob.tsx:102  Basics
    private static UiNode Basics()
    {
        return new UiNode(UiKind.Collapsible) { Key = "basics", Title = "The Basics" }.With(new UiNode(UiKind.LabeledList) { Key = "basics" }.With(
            Item("attacking", "Attacking", "You can expand, which will attack people, damage objects, or place a Normal Blob if the tile is clear."),
            Item("placement", "Placement", "You will be able to manually place your blob core by pressing the Place Blob Core button in the bottom right corner of the screen.\n\n"
                + "If you are the blob infection, you can place the core where you are standing by pressing the pop button on the top left corner of the screen."),
            Item("hud", "HUD", "In addition to the buttons on your HUD, there are a few click shortcuts to speed up expansion and defense."),
            Item("shortcuts", "Shortcuts", "Click = Expand Blob\nMiddle Mouse Click = Rally Spores\nCtrl Click = Create Shield Blob\nAlt Click = Remove Blob"),
            Item("comms", "Comms", "Attempting to talk will send a message to all other overminds, allowing you to coordinate with them.")));
    }

    // tg: AntagInfoBlob.tsx:138  Minions
    private static UiNode Minions()
    {
        return new UiNode(UiKind.Collapsible) { Key = "minions", Title = "Minions" }.With(new UiNode(UiKind.LabeledList) { Key = "minions" }.With(
            Item("blobbernauts", "Blobbernauts", "This unit can be produced from factories for a cost. They are hard to kill, powerful, and moderately smart. The factory used to create one will become fragile and briefly unable to produce spores."),
            Item("spores", "Spores", "Produced automatically from factories, these are weak, but can be rallied to attack enemies. They will also attack enemies near the factory and attempt to zombify corpses.")));
    }

    // tg: AntagInfoBlob.tsx:157  Structures
    private static UiNode Structures()
    {
        return new UiNode(UiKind.Collapsible) { Key = "structures", Title = "Structures" }.With(
            new UiNode(UiKind.Box) { Key = "normal", Wrap = true, Text = "Normal Blobs will expand your reach and can be upgraded into special blobs that perform certain functions. Bear in mind that expanding into space has an 80% chance of failing!" },
            new UiNode(UiKind.Box) { Key = "upgrade", Wrap = true, Text = "\nYou can upgrade normal blobs into the following types of blob:" },
            new UiNode(UiKind.Divider) { Key = "divider" },
            new UiNode(UiKind.LabeledList) { Key = "structures" }.With(
                Item("strong", "Strong Blobs", "Strong blobs are expensive but take more damage. In additon, they are fireproof and can block air, use these to protect yourself from station fires."),
                Item("reflective", "Reflective Blobs", "Upgrading strong blobs creates reflective blobs, capable of reflecting most projectiles at the cost of reduced resistance to explosions."),
                Item("resource", "Resource Blobs", "Blobs which produce more resources for you, build as many of these as possible to consume the station. This type of blob must be placed near node blobs or your core to work."),
                Item("factory", "Factory Blobs", "Blobs that spawn blob spores which will attack nearby enemies. This type of blob must be placed near node blobs or your core to work."),
                Item("node", "Node Blobs", "Blobs which grow, like the core. Like the core it can activate resource and factory blobs.")));
    }

    // tg: AntagInfoBlob.tsx:196  ObjectiveDisplay
    private static UiNode ObjectiveDisplay(UiValue data)
    {
        string color = data.Str("color");
        var list = new UiNode(UiKind.LabeledList) { Key = "objectives" };
        IReadOnlyList<UiValue> objectives = data.Arr("objectives");
        for (int index = 0; index < objectives.Count; index++)
        {
            list.With(new UiNode(UiKind.LabeledItem) { Key = "objective" + index, Label = (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), Color = string.IsNullOrEmpty(color) ? "white" : color }
                .With(new UiNode(UiKind.Box) { Key = "explanation", Wrap = true, Text = objectives[index].Str("explanation") }));
        }
        return new UiNode(UiKind.Collapsible) { Key = "objectives", Title = "Objectives" }.With(list);
    }
}
