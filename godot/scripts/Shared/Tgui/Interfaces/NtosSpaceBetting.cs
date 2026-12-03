using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/NtosSpaceBetting.tsx: the SpaceBet app, the bets running
// on the station, the money put on their options and the creation of a bet. Engine-free (compiled into the tests too). An option's
// total is the server's "amount" (tg's window reads a "total_amount" the server never sends, so it always shows 0). The fields'
// placeholders are their tooltips (the kit's Input shows its Tooltip as one).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class NtosSpaceBetting
{
    // tg: NtosSpaceBetting.tsx:46
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        string bankName = data.Str("bank_name");
        bool hasName = !string.IsNullOrEmpty(bankName);
        var content = new List<UiNode>
        {
            new UiNode(UiKind.Section) { Key = "user", Title = "User Information" }.With(
                new UiNode(UiKind.Stack).With(
                    new UiNode(UiKind.StackItem) { Key = "icon" }.With(new UiNode(UiKind.Icon) { Icon = "id-card", Size = 3, Color = hasName ? "green" : "red" }),
                    new UiNode(UiKind.StackItem) { Key = "info", Grow = 1 }.With(new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                        new UiNode(UiKind.StackItem) { Key = "name", Text = "Username: " + bankName },
                        new UiNode(UiKind.StackItem) { Key = "money", Text = "Money Available: " + TguiFormat.JsNumber(data.Num("bank_money")) + "cr" })))),
            Polls(c),
        };
        if (data.Truthy("can_create_bet"))
            content.Add(Creation(c));
        return NtosWindow.Render(c, 500, 620, null, new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Grow = 1, Scrollable = true }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(content))));
    }

    // tg: NtosSpaceBetting.tsx:83  PollsSection
    private static UiNode Polls(TguiContext c)
    {
        IReadOnlyList<UiValue> bets = c.Data.Get("active_bets")?.Items ?? Array.Empty<UiValue>();
        string winner = c.UseState("winner", "");
        var section = new UiNode(UiKind.Section) { Key = "polls" };
        if (bets.Count == 0)
            return section.With(new UiNode(UiKind.Box) { Text = "There's currently no active polls to bet on, create one below!" });
        var polls = new List<UiNode>();
        foreach (UiValue bet in bets)
        {
            string name = bet.Str("name");
            bool owner = bet.Truthy("owner");
            bool locked = bet.Truthy("locked");
            var body = new List<UiNode>
            {
                new UiNode(UiKind.Box) { Key = "description", Text = bet.Str("description") },
                new UiNode(UiKind.Divider) { Key = "divider" },
            };
            foreach (UiValue option in bet.Get("current_bets")?.Items ?? Array.Empty<UiValue>())
            {
                string optionName = option.Str("option_name");
                UiNode control = !owner
                    ? new UiNode(UiKind.NumberInput)
                    {
                        Key = "bet",
                        Value = option.Num("personally_invested"),
                        Unit = "cr",
                        Width = "15px",
                        Disabled = locked,
                        MinValue = 0,
                        MaxValue = 10000,
                        Step = 1,
                        OnChange = value => c.Act("place_bet", ("bet_selected", name), ("option_selected", optionName), ("money_betting", value)),
                    }
                    : new UiNode(UiKind.Button)
                    {
                        Key = "winner",
                        Checkbox = winner == optionName,
                        Tooltip = "Whether this answer won.",
                        OnClick = () => c.SetState("winner", optionName),
                    };
                body.Add(new UiNode(UiKind.Box) { Key = "option:" + optionName, Candystripe = true }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "label", Text = optionName + " (Has " + TguiFormat.JsNumber(option.Num("amount")) + "cr bet on it)" },
                    new UiNode(UiKind.StackItem) { Key = "control" }.With(control))));
            }
            if (owner)
            {
                body.Add(!locked
                    ? c.ButtonConfirm("lock:" + name, new UiNode(UiKind.Button)
                    {
                        Key = "lock",
                        Fluid = true,
                        Icon = "minus",
                        Text = "Lock Betting",
                        Tooltip = "Lock the ability to place/retract bets. This is irreversible!",
                        OnClick = () => c.Act("lock_betting", ("bet_selected", name)),
                    })
                    : c.ButtonConfirm("finalize:" + name, new UiNode(UiKind.Button)
                    {
                        Key = "finalize",
                        Fluid = true,
                        Icon = "plus",
                        Text = "Finalize Results",
                        Tooltip = "Finalize results as the checked answer being the winner.",
                        OnClick = () => c.Act("select_winner", ("bet_selected", name), ("winning_answer", winner)),
                    }));
            }
            polls.Add(new UiNode(UiKind.Section) { Key = "bet:" + name, Title = name + " - Created by " + bet.Str("creator") }.With(
                new UiNode(UiKind.Stack).With(
                    new UiNode(UiKind.StackItem) { Key = "body", Grow = 1 }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(body)),
                    new UiNode(UiKind.StackItem) { Key = "cancel" }.With(new UiNode(UiKind.Button)
                    {
                        Fluid = true,
                        Icon = "minus",
                        Text = "Cancel Bet",
                        Disabled = locked,
                        Tooltip = "If you have any bets, this will remove them and refund the money.",
                        OnClick = () => c.Act("cancel_bet", ("bet_selected", name)),
                    }))));
        }
        return section.With(polls);
    }

    // tg: NtosSpaceBetting.tsx:192  BettingCreation
    private static UiNode Creation(TguiContext c)
    {
        int maxTitle = (int)c.Data.Num("max_title_length");
        int maxDescription = (int)c.Data.Num("max_description_length");
        string title = c.UseState("title", "");
        string description = c.UseState("description", "");
        string[] options = { c.UseState("option1", ""), c.UseState("option2", ""), c.UseState("option3", ""), c.UseState("option4", "") };
        string[] placeholders = { "Option 1", "Option 2", "Option 3 (Optional)", "Option 4 (Optional)" };
        var rows = new List<UiNode>
        {
            new UiNode(UiKind.StackItem) { Key = "title" }.With(new UiNode(UiKind.Input)
            {
                Key = "title", Fluid = true, Tooltip = "Title", MaxLength = maxTitle, TextValue = title, OnInput = v => c.SetState("title", v ?? ""),
            }),
            new UiNode(UiKind.StackItem) { Key = "description" }.With(new UiNode(UiKind.TextArea)
            {
                Key = "description", Fluid = true, Height = "100px", Width = "100%", MaxLength = maxDescription, Tooltip = "Description",
                Wrap = true, TextValue = description, OnInput = v => c.SetState("description", v ?? ""),
            }),
        };
        for (int i = 0; i < options.Length; i++)
        {
            string key = "option" + (i + 1);
            rows.Add(new UiNode(UiKind.StackItem) { Key = key }.With(new UiNode(UiKind.Input)
            {
                Key = key, Fluid = true, Tooltip = placeholders[i], MaxLength = maxTitle, TextValue = options[i], OnInput = v => c.SetState(key, v ?? ""),
            }));
        }
        rows.Add(new UiNode(UiKind.StackItem) { Key = "create" }.With(new UiNode(UiKind.Button)
        {
            Fluid = true,
            Text = "Create Bet!",
            OnClick = () => c.Act("create_bet", ("title", title), ("description", description), ("option1", options[0]), ("option2", options[1]),
                ("option3", options[2]), ("option4", options[3])),
        }));
        return new UiNode(UiKind.Collapsible) { Key = "creation", Title = "Bet Creation" }.With(new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(rows));
    }
}
