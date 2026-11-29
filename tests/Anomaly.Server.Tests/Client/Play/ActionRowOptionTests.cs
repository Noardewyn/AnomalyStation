using System.Collections.Generic;
using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV795: the HUD option that shows all nine slots of the top-left action row (<see cref="ActionSlots.Drawn"/>).</summary>
public class ActionRowOptionTests
{
    [Fact]
    public void OffTheRowDrawsOnlyFilledSlotsAndEmptyOnesWhileDragging()
    {
        var slots = new ActionSlots();
        slots.Sync(new long[] { 501 });
        Assert.True(slots.Drawn(1, dragging: false));
        for (int slot = 2; slot <= ActionSlots.Count; slot++)
        {
            Assert.False(slots.Drawn(slot, dragging: false));
            Assert.False(slots.Drawn(slot, dragging: false, all: false));
            Assert.True(slots.Drawn(slot, dragging: true));
        }
    }

    [Fact]
    public void OnTheRowDrawsAllNineSlotsAndNoneBeyond()
    {
        var slots = new ActionSlots();
        for (int slot = 1; slot <= ActionSlots.Count; slot++)
            Assert.True(slots.Drawn(slot, dragging: false, all: true));
        Assert.False(slots.Drawn(0, dragging: false, all: true));
        Assert.False(slots.Drawn(ActionSlots.Count + 1, dragging: false, all: true));
    }

    [Fact]
    public void TheOptionRoundTripsAndWritesNothingAtItsDefault()
    {
        Assert.DoesNotContain("hud.action_row", new PlayOptions().ToText());
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.action_row=all\n", errors);
        Assert.Empty(errors);
        Assert.True(options.Hud.ActionRow);
        Assert.Equal(options.ToText(), PlayOptions.Parse(options.ToText(), errors).ToText());
        Assert.False(PlayOptions.Parse("hud.action_row=filled\n", errors).Hud.ActionRow);
        Assert.Empty(errors);
        PlayOptions.Parse("hud.action_row=yes\n", errors);
        Assert.Single(errors);
    }
}
