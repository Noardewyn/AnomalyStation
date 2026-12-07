using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AntagInfoWizard.tsx: the Space Wizard's info window,
// from /datum/antagonist/wizard's ui_static_data and ui_data (wizard.dm): the objectives, the Grand Ritual's progress, the spellbook
// and gear notes. Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AntagInfoWizard
{
    // tg: AntagInfoWizard.tsx:12-46  the page and ritual styles
    private const string TeleportColor = "yellow";
    private const string RobeColor = "lightblue";
    private const string DestructionColor = "red";
    private const string DefenseColor = "orange";
    private const string TransportColor = "yellow";
    private const string SummonColor = "cyan";
    private const string RitualColor = "violet";
    private const string GrandRitualColor = "#bd54e0";

    // tg: AntagInfoWizard.tsx:59
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        c.WindowTheme = "wizard";
        return c.Window(620, 630, null,
            new UiNode(UiKind.Stack) { Key = "wizard", Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "info", Grow = 1 }.With(
                    new UiNode(UiKind.Section) { Key = "info", Scrollable = true, Fill = true }.With(
                        new UiNode(UiKind.Stack) { Key = "info", Vertical = true }.With(
                            new UiNode(UiKind.StackItem) { Key = "you_are" }.With(
                                new UiNode(UiKind.Box) { Color = "red", FontSize = "20px", Text = "You are the Space Wizard!" }),
                            new UiNode(UiKind.StackItem) { Key = "objectives" }.With(Objectives.ObjectivePrintout(data.Arr("objectives"),
                                titleMessage: "The Space Wizard Federation has given you the following tasks",
                                objectiveFollowup: Objectives.ReplaceObjectivesButton(c, data.Truthy("can_change_objective"), "Declare Personal Quest", "violet"))),
                            new UiNode(UiKind.StackItem) { Key = "ritual" }.With(RitualPrintout(data.Get("ritual")))))),
                new UiNode(UiKind.StackItem) { Key = "spellbook" }.With(
                    new UiNode(UiKind.Section) { Key = "spellbook", Title = "Spellbook", Fill = true }.With(
                        new UiNode(UiKind.Stack) { Key = "spellbook", Vertical = true, Fill = true }.With(
                            new UiNode(UiKind.StackItem) { Key = "pages" }.With(
                                new UiNode(UiKind.Box) { Wrap = true, Text = "You have a spellbook which is bound to you. You can use it to choose a magical arsenal." },
                                new UiNode(UiKind.Box) { Wrap = true, Color = DestructionColor, Text = "The deadly page has the offensive spells, to destroy your enemies." },
                                new UiNode(UiKind.Box) { Wrap = true, Color = DefenseColor, Text = "The defensive page has defensive spells, to keep yourself alive. Remember, you may be powerful, but you are still only human." },
                                new UiNode(UiKind.Box) { Wrap = true, Color = TransportColor, Text = "The transport page has mobility spells, very important aspect of staying alive and getting things done." },
                                new UiNode(UiKind.Box) { Wrap = true, Color = SummonColor, Text = "The summoning page has summoning and other helpful spells for not fighting alone. Careful, not every summon is on your side." },
                                new UiNode(UiKind.Box) { Wrap = true, Color = RitualColor, Text = "The rituals page has powerful global effects, that will pit the station against itself. Do mind that these are either expensive, or just for panache." }),
                            new UiNode(UiKind.StackItem) { Key = "loadouts" }.With(new UiNode(UiKind.Box)
                            {
                                Wrap = true, Color = "lightgreen",
                                Text = "(If you are unsure what to get or are new to the Federation, go to the \"Wizard Approved Loadouts\" section. There you will find some kits that work fairly well for new wizards.)",
                            })))),
                new UiNode(UiKind.StackItem) { Key = "gear" }.With(
                    new UiNode(UiKind.Section) { Key = "gear", Title = "Misc Gear" }.With(
                        new UiNode(UiKind.Box) { Wrap = true, Color = TeleportColor, Text = "Teleport scroll:" },
                        new UiNode(UiKind.Box) { Wrap = true, Text = "4 uses to teleport wherever you want. You will not be able to come back to the den, so be sure you have everything ready before departing." },
                        new UiNode(UiKind.Box) { Wrap = true, Color = RobeColor, Text = "Wizard robes:" },
                        new UiNode(UiKind.Box) { Wrap = true, Text = "Used to cast most spells. Your spellbook will let you know which spells cannot be cast without a garb." })),
                new UiNode(UiKind.StackItem) { Key = "remember" }.With(
                    new UiNode(UiKind.Section) { Key = "remember" }.With(
                        new UiNode(UiKind.Box) { Color = "red", FontSize = "20px", Text = "Remember: Do not forget to prepare your spells." }))));
    }

    // tg: AntagInfoWizard.tsx:166  RitualPrintout: nothing until the ritual has a next area
    private static UiNode RitualPrintout(UiValue ritual)
    {
        if (ritual == null || string.IsNullOrEmpty(ritual.Str("next_area")))
            return null;
        return new UiNode(UiKind.Box) { Key = "ritual" }.With(
            new UiNode(UiKind.Box) { Wrap = true, Text = "Alternately, complete the Grand Ritual by invoking a ritual circle at several nexuses of power." },
            new UiNode(UiKind.Box) { Wrap = true, Color = GrandRitualColor, Bold = true, Text = $"You must complete the ritual {ritual.Num("remaining")} more times." },
            new UiNode(UiKind.Box) { Wrap = true, Color = GrandRitualColor, Bold = true, Text = $"Your next ritual location is the {ritual.Str("next_area")}." });
    }
}
