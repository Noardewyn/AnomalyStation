using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

public sealed class WizardNamingTests
{
    [Fact]
    public void Cancelling_the_private_name_prompt_accepts_the_offered_wizard_name()
    {
        using var w = new RealHeadlessWorld(strict: false);
        var player = w.Join("Alice");
        var human = w.MobOf(player);
        using (w.World.Enter())
        {
            // One entry from each pinned list makes the offered name deterministic in the small room.
            GlobalProcs.GLOB.wizard_first = Dm.list("Aberforth");
            GlobalProcs.GLOB.wizard_second = Dm.list("Borealis");
            var role = Dm.@new<datum_antagonist_wizard>();
            role.owner = human.mind;
            role.rename_wizard();
        }
        w.Run(20);
        var prompt = player.Session.Replica.UiWindows.Values.Single(ui => ui.Interface == "TextInputModal");
        var suggested = prompt.Merged.Str("placeholder");
        Assert.Equal("Aberforth Borealis", suggested);
        Assert.True(player.Session.UiAct(prompt.Window, "cancel", UiValue.ObjectOf()));
        w.Run(20);
        Assert.Equal(suggested, human.real_name);
        Assert.Equal(suggested, human.mind.name);
    }
}
