// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Spellbook
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

public static class WizardSpellbook
{
    // DEVIATION(DV1017): the illustrated spellbook uses invocation headings.
    private static readonly (string Category, string Heading)[] Pages =
    {
        ("Offensive", "Deadly Invocations"), ("Defensive", "Defensive Invocations"),
        ("Mobility", "Magical Transportation"), ("Assistance", "Assistance and Summoning"),
        ("Challenges", "Challenges"), ("Perks", "Perks"), ("Rituals", "Rituals"),
    };

    // tg: Spellbook/Loadouts.tsx:15-63  the four loadouts: id, name, icon, author and blurb
    private static readonly (string Id, string Name, string Icon, string Author, string Blurb)[] Loadouts =
    {
        ("loadout_classic", "The Classic Wizard", "fire", "Archchancellor Gray",
            "This is the classic wizard, crazy popular in the 2550's. Comes with Fireball, Magic Missile, Ei Nath, and Ethereal Jaunt. The key here is that every part of this kit is very easy to pick up and use."),
        ("loadout_hammer", "Mjolnir's Power", "hammer", "Jegudiel Worldshaker",
            "The power of the mighty Mjolnir! Best not to lose it. This loadout has Summon Item, Mutate, Blink, Force Wall, Tesla Blast, and Mjolnir. Mutate is your utility in this case: Use it for limited ranged fire and getting out of bad blinks."),
        ("loadout_army", "Fantastical Army", "pastafarianism", "Prospero Spellstone",
            "Why kill when others will gladly do it for you? Embrace chaos with your kit: Soulshards, Staff of Change, Necro Stone, Teleport, and Jaunt! Remember, no offense spells!"),
        ("loadout_tap", "Soul Tapper", "skull", "Tom the Empty",
            "Embrace the dark, and tap into your soul. You can recharge very long recharge spells like Ei Nath by jumping into new bodies with Mind Swap and starting Soul Tap anew."),
    };

    // tg: Spellbook/Locked.tsx:22 and Spellbook/Loadouts.tsx:12  the loadout and randomize pages need all ten points
    private const double FullPoints = 10;

    public static UiNode Render(TguiContext c)
    {
        var points = c.Data.Num("points");
        var entries = c.Data.Arr("entries");
        var selected = c.UseState("category", "");
        var contents = new UiNode(UiKind.Stack) { Wrap = true };
        var rows = new UiNode(UiKind.Section);
        foreach (var (category, heading) in Pages)
        {
            var page = new UiNode(UiKind.Section) { Title = heading };
            // tg: Spellbook/constants.ts:53 and CategoryDisplay.tsx:46  the Challenges page is locked
            var locked = category == "Challenges";
            if (locked)
                page.With(new UiNode(UiKind.Box) { Text = "The Wizard Federation has locked this page.", Color = "bad" });
            foreach (var entry in entries)
                if (entry.Str("cat") == category)
                    page.With(Row(c, entry, points, locked));
            if (page.Children.Count == (locked ? 1 : 0))
                continue;
            contents.With(new UiNode(UiKind.Button) { Key = category, Text = heading, Selected = selected == category,
                OnClick = () => c.SetState("category", selected == category ? "" : category) });
            if (selected == "" || selected == category)
                rows.With(page);
        }
        var notEnough = points < FullPoints;
        var random = new UiNode(UiKind.Stack) { Vertical = true };
        // tg: Spellbook/Randomize.tsx:12-48
        foreach (var (action, title, icon, color, blurb) in new[]
        {
            ("semirandomize", "Semi-Randomize", "dice-three", (string)null,
                $"Semi-Randomize will ensure you at least get some mobility and lethality. Guaranteed to have {c.Data.Num("semi_random_bonus")} points worth of spells."),
            ("randomize", "Full Random", "dice", "black",
                $"Full Random will give you anything. There's no going back, either! Guaranteed to have {c.Data.Num("full_random_bonus")} points worth of spells."),
        })
        {
            var button = c.ButtonConfirm(action, new UiNode(UiKind.Button) { Text = title, Icon = icon, Color = color, Disabled = notEnough,
                OnClick = () => c.Act(action) });
            if (c.UseState("confirm:" + action, false))
                button.Text = "Cowabunga it is?";
            random.With(new UiNode(UiKind.Box) { Text = blurb, Wrap = true }, button);
        }
        var loadouts = new UiNode(UiKind.Section) { Title = "Wizard Approved Loadouts" };
        if (notEnough)
            loadouts.With(new UiNode(UiKind.Box) { Text = "You do not have enough points to use this page.", Color = "purple" });
        foreach (var (id, name, icon, author, blurb) in Loadouts)
        {
            var buy = c.ButtonConfirm(id, new UiNode(UiKind.Button) { Text = "Purchase Loadout", Icon = icon, Disabled = notEnough,
                OnClick = () => c.Act("purchase_loadout", ("id", id)) });
            if (c.UseState("confirm:" + id, false))
            {
                buy.Text = "Confirm Purchase?";
                buy.Color = "good";
            }
            loadouts.With(new UiNode(UiKind.Section) { Key = $"loadout:{id}", Title = name }.With(
                new UiNode(UiKind.Box) { Text = blurb, Wrap = true }, buy, new UiNode(UiKind.Box) { Text = $"Added by {author}." }));
        }
        // The window scroller sizes its body from the spell rows.
        var book = new UiNode(UiKind.Stack) { Vertical = true }.With(
            new UiNode(UiKind.Section) { Title = $"Spell Points: {points}" }.With(contents, random),
            rows, loadouts);
        return c.Window(680, 510, null, book);
    }

    private static UiNode Row(TguiContext c, UiValue entry, double points, bool locked)
    {
        var reference = entry.Str("ref");
        var name = entry.Str("name");
        var buyword = entry.Str("buyword");
        var cost = entry.Num("cost");
        // tg: SpellTabDisplay.tsx:23-37 getTimeOrCat, :55-77 the points and the garb tooltip
        var times = entry.Num("times");
        var cooldown = entry.Num("cooldown");
        var detail = new List<string>
        {
            entry.Str("cat") == "Rituals" ? times > 0 ? $"Cast {times} times." : "Not cast yet." : cooldown > 0 ? $"{cooldown}s Cooldown" : "",
            $"{cost} points",
        };
        if (buyword == "Learn")
            detail.Add(entry.Truthy("requires_wizard_garb") ? "Requires wizard garb." : "Can be cast without wizard garb.");
        var actions = new UiNode(UiKind.Stack) { Wrap = true }.With(new UiNode(UiKind.Button) { Key = reference,
            Text = $"{buyword} {name} ({cost})",
            Icon = buyword switch { "Learn" => "plus", "Summon" => "hat-wizard", "Cast" => "meteor", _ => null },
            Disabled = locked || points < cost, OnClick = () => c.Act("purchase", ("spellref", reference)) });
        // tg: SpellTabDisplay.tsx:107-124
        if (entry.Truthy("refundable"))
            actions.With(new UiNode(UiKind.Button) { Key = $"refund:{reference}", Text = $"Refund {name}", Icon = "arrow-left",
                Disabled = locked, OnClick = () => c.Act("refund", ("spellref", reference)) });
        else
            actions.With(new UiNode(UiKind.Box) { Key = $"norefund:{reference}", Text = "No refunds." });

        var content = new UiNode(UiKind.Stack) { Vertical = true }.With(actions,
            new UiNode(UiKind.Box) { Text = string.Join(" · ", detail.Where(part => part.Length > 0)), Wrap = true },
            new UiNode(UiKind.Box) { Text = entry.Str("desc"), Wrap = true });
        var row = new UiNode(UiKind.Stack);
        // DEVIATION(DV1017): show the existing action, item or perk picture alongside the description.
        if (entry.Str("icon") is { Length: > 0 } icon && entry.Str("icon_state", null) is { } state)
            row.With(new UiNode(UiKind.StackItem).With(new UiNode(UiKind.Box) { DmIcon = icon, DmIconState = state }));
        return new UiNode(UiKind.Section).With(row.With(new UiNode(UiKind.StackItem) { Grow = 1 }.With(content)));
    }
}
