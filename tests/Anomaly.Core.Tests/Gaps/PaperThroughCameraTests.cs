using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// A paper held up to a security camera (camera_construction.dm:182): a person watching through that camera follows the chat's link
/// (carbon.dm:141, show_paper_note) and reads the paper's copy in its window; someone not looking through the camera cannot.
/// </summary>
public class PaperThroughCameraTests
{
    [Fact]
    public void APersonWatchingTheCameraReadsThePaperHeldUpToIt()
    {
        var r = new AudioRoom(12, 9, seed: 16210);
        mob_living_carbon_human bob = r.Join(2, 2, "Bob");
        mob_living_carbon_human alice = r.Join(8, 5, "Alice");
        r.Step(Second);
        var camera = r.In(() => Dm.@new<obj_machinery_camera>(locate(9, 5, 1)));
        var paper = r.In(() => Dm.@new<obj_item_paper>(alice.loc));
        r.In(() =>
        {
            paper.add_raw_text("Meet me in maintenance.");
            Waiting.NoSleep(alice.put_in_active_hand(paper));
        });

        object Follow(mob who) => r.In(() =>
        {
            mob caller = usr;
            usr = who;
            try
            {
                return Waiting.NoSleep(who.Topic(null, Dm.list(Dm.kv("show_paper_note", REF(camera.last_shown_paper)))));
            }
            finally
            {
                usr = caller;
            }
        });

        r.In(() => Waiting.NoSleep(camera.paper_act(alice, paper)));
        var copy = r.In(() => camera.last_shown_paper);
        Assert.NotNull(copy);
        Assert.NotSame(paper, copy);

        // Bob is not looking through the camera: the link opens nothing
        Follow(bob);
        Assert.Null(r.In(() => SStgui.get_open_ui(bob, copy)));

        r.In(() => bob.client.eye = camera);
        Follow(bob);
        Assert.NotNull(r.In(() => SStgui.get_open_ui(bob, copy))); // the PaperSheet window of the paper's copy
        r.AssertNoRuntimes();
    }
}
