using System.Collections.Generic;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV724: the world interact key sits in a seat only where the server offers Buckle and tg's empty-hand click would do nothing.</summary>
public class InteractToSitTests
{
    private static ContextHintsMessage Hints(string emptyHand = null, params ContextHint[] hints)
    {
        var message = new ContextHintsMessage { EmptyHand = emptyHand };
        message.Hints.AddRange(hints);
        return message;
    }

    private static readonly ContextHint Buckle = new(ClickButton.Left, ClickModifiers.None, InteractToSit.BuckleLabel, ContextHintAction.DropSelf);

    [Fact]
    public void AFreeSeatBucklesWithEitherHand()
    {
        Assert.True(InteractToSit.Buckles(Hints(null, Buckle), holdsItem: false));
        Assert.True(InteractToSit.Buckles(Hints(null, Buckle, new ContextHint(ClickButton.Right, ClickModifiers.None, "Rotate")), holdsItem: true));
    }

    [Fact]
    public void AThingWithItsOwnEmptyHandClickKeepsIt()
    {
        Assert.False(InteractToSit.Buckles(Hints(null, new ContextHint(ClickButton.Left, ClickModifiers.None, "Unbuckle"), Buckle), holdsItem: false));
        Assert.False(InteractToSit.Buckles(Hints("Unbuckle", Buckle), holdsItem: true));
        // an empty-hand click with code of its own and no tg screentip: the server's "Left click" entry (HintExtras.Clicks) keeps it
        Assert.False(InteractToSit.Buckles(Hints(null, Buckle, new ContextHint(ClickButton.Left, ClickModifiers.None, InteractToSit.OwnLeftClickLabel, ContextHintAction.Extra)), holdsItem: false));
    }

    [Fact]
    public void ClimbingClimbingInAndNoAnswerAreNotSitting()
    {
        Assert.False(InteractToSit.Buckles(Hints(null, new ContextHint(ClickButton.Left, ClickModifiers.None, "Climb", ContextHintAction.DropSelf)), holdsItem: false));
        Assert.False(InteractToSit.Buckles(Hints(null, new ContextHint(ClickButton.Left, ClickModifiers.None, "Climb in", ContextHintAction.DropSelf)), holdsItem: false));
        Assert.False(InteractToSit.Buckles(null, holdsItem: false));
        Assert.False(InteractToSit.Buckles(Hints(), holdsItem: false));
    }

    [Fact]
    public void TheSwitchFollowsTheDefaultAndATurnedOffSwitchSurvivesTheFile()
    {
        var options = new PlayOptions();
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, options.InteractToSit);
        Assert.DoesNotContain("interact_to_sit", options.ToText());
        options.InteractToSit = !PlayOptions.Ss14FillInsByDefault;
        var errors = new List<string>();
        Assert.Equal(!PlayOptions.Ss14FillInsByDefault, PlayOptions.Parse(options.ToText(), errors).InteractToSit);
        Assert.Empty(errors);
        PlayOptions.Parse("interact_to_sit=maybe\n", errors);
        Assert.Single(errors);
    }

    private static readonly ClickTarget Chair = new(TargetKind.Entity, 42, 0, 0, 0, 16, 16);

    // DV724: a plain left click sits one in a free seat on the same rule as the interact key, but only with the hand empty and out of combat mode
    [Fact]
    public void AClickSitsInAFreeSeatOnlyWithTheSwitchAnEmptyHandAndCombatModeOff()
    {
        ContextHintsMessage free = Hints(null, Buckle);
        Assert.True(InteractToSit.ClickSits(true, Chair, held: 0, combat: false, free));
        Assert.False(InteractToSit.ClickSits(false, Chair, held: 0, combat: false, free)); // the switch off: tg's click
        Assert.False(InteractToSit.ClickSits(true, Chair, held: 7, combat: false, free)); // an item in hand: tg's click uses it
        Assert.False(InteractToSit.ClickSits(true, Chair, held: 0, combat: true, free)); // combat mode: tg's click
        Assert.False(InteractToSit.ClickSits(true, Chair, held: 0, combat: false, Hints(null, new ContextHint(ClickButton.Left, ClickModifiers.None, "Unbuckle"), Buckle))); // occupied
        Assert.False(InteractToSit.ClickSits(true, Chair, held: 0, combat: false, null)); // no answer for it yet
        Assert.False(InteractToSit.ClickSits(true, new ClickTarget(TargetKind.Turf, 0, 3, 4, 1, 16, 16), held: 0, combat: false, free));
        Assert.False(InteractToSit.ClickSits(true, new ClickTarget(TargetKind.Screen, 42, 0, 0, 0, 16, 16), held: 0, combat: false, free));
    }

    // DV724: the click follows the switch, which is on for SS14-style (a new player's) and off for Classic TG, where a click is tg's exactly
    [Fact]
    public void AClickSitsWithSs14StyleAndIsTgsWithClassicTg()
    {
        var options = new PlayOptions();
        Assert.True(InteractToSit.ClickSits(options.InteractToSit, Chair, 0, false, Hints(null, Buckle)));
        options.LoadControlPreset(ControlPreset.ClassicTg);
        Assert.False(InteractToSit.ClickSits(options.InteractToSit, Chair, 0, false, Hints(null, Buckle)));
    }
}
