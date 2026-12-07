using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV871: the held walk key sends tg's toggle on its press and the same toggle on its release, and nothing for a mob with no walk/run button.</summary>
public class WalkHoldPairingTests
{
    [Fact]
    public void PressAndReleaseEachSendOneToggle()
    {
        var hold = new WalkHoldPairing();
        Assert.True(hold.Press(16, hasWalkButton: true));
        Assert.True(hold.Held);
        Assert.Equal(16, hold.Key);
        Assert.False(hold.Press(16, hasWalkButton: true)); // a second press while held sends none
        Assert.True(hold.Release());
        Assert.False(hold.Held);
    }

    [Fact]
    public void WithNoWalkButtonNeitherSendsAnything()
    {
        var hold = new WalkHoldPairing();
        Assert.False(hold.Press(16, hasWalkButton: false));
        Assert.False(hold.Held);
        Assert.False(hold.Release()); // the button appearing or the mob changing meanwhile does not owe a toggle
    }

    [Fact]
    public void AnyEndOfTheHoldSendsThePairedToggleOnce()
    {
        var hold = new WalkHoldPairing();
        hold.Press(16, hasWalkButton: true);
        Assert.True(hold.Release()); // the focus lost
        Assert.False(hold.Release()); // then the key's own release, or the frame check, finds nothing owed
        Assert.True(hold.Press(16, hasWalkButton: true)); // and a new hold pairs again
        Assert.True(hold.Release());
    }

    [Fact]
    public void AReleaseWithNoPressSendsNothing()
        => Assert.False(new WalkHoldPairing().Release());
}
