using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

/// <summary>
/// DEVIATION(DV724): with the option on, the world interact key on a seat (and a plain click, <see cref="ClickSits"/>) sends the wheel's Buckle (tg's drag of oneself onto it, D230) instead of
/// tg's empty-hand click. Only where the server offers Buckle for the thing, and only where tg's empty-hand click would do nothing there: a
/// thing whose empty-hand click acts (the server's empty-hand line while an item is held, tg's plain left-click line with the hand empty) keeps
/// it. A seat one is buckled to needs nothing: tg's empty-hand click on it unbuckles.
/// </summary>
public static class InteractToSit
{
    /// <summary>
    /// The label of the server's Buckle entry (RadialExtras.cs; I18n.T("Buckle")). The entry is told apart by this English label, as
    /// RadialModel.ClimbsIn tells Climb in apart: if the server's label is ever translated, this no longer matches and the key falls back to
    /// tg's empty-hand click (nothing breaks, the seat is just not sat in).
    /// </summary>
    public const string BuckleLabel = "Buckle";

    /// <summary>
    /// The label of the server's wheel entry for a thing's own empty-hand click that no tg screentip names (HintExtras.Clicks; I18n.T("Left
    /// click"), sent as an entry that is no click): told apart by this English label, as <see cref="BuckleLabel"/> is.
    /// </summary>
    public const string OwnLeftClickLabel = "Left click";

    public static bool Buckles(ContextHintsMessage hints, bool holdsItem)
    {
        if (hints == null || !hints.Hints.Exists(h => h.Action == ContextHintAction.DropSelf && h.Label == BuckleLabel))
            return false;
        return holdsItem
            ? hints.EmptyHand == null
            : !hints.Hints.Exists(h => h.Action == ContextHintAction.Click && h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None
                || h.Action == ContextHintAction.Extra && h.Label == OwnLeftClickLabel); // tg's empty-hand click has code of its own here
    }

    /// <summary>
    /// DEVIATION(DV724): whether a plain left click on <paramref name="target"/> sits one in it instead of tg's empty-hand click: with the option
    /// on, on a thing (not a HUD entry or a turf) for which <see cref="Buckles"/> holds with the hand empty, never with an item in the active hand
    /// (tg's click uses the item) and never in combat mode, so a click mid-fight does not sit one down.
    /// </summary>
    public static bool ClickSits(bool option, in ClickTarget target, long held, bool combat, ContextHintsMessage hints)
        => option && target.Kind == TargetKind.Entity && held == 0 && !combat && Buckles(hints, holdsItem: false);
}
