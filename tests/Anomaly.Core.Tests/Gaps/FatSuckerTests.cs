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
/// The lipid extractor (fat_sucker.dm) in a booted toy room with a player. A well fed carbon shut inside loses nutrition into the
/// machine's store while its door, smoke, stack and green lamp show and the microwave loop hums; opened, the store comes out as
/// slabs of the subject's meat and raw cutlets, with a cookie in the subject's hand for a big haul. A subject not fat enough is
/// refused. The emag drops the access check on the safety hatch and lowers both thresholds, so a thin subject is drained to nothing.
/// </summary>
public class FatSuckerTests
{
    private static string Diag(Feed feed, AudioRoom r) => "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static List<string> OverlayStates(AudioRoom r, atom a) => r.In(() => Dm.each(a.overlays).Select(o => o is IDmAppearance x ? x.icon_state : Dm.str(o)).ToList());

    private static List<T> On<T>(AudioRoom r, int x, int y) where T : atom => r.In(() => Dm.each<T>(locate(x, y, 1) as turf).ToList());

    // Opens the machine, lays a dummy fed to `nutrition` on its tile and shuts it in.
    private static mob_living_carbon_human ShutIn(AudioRoom r, obj_machinery_fat_sucker sucker, float nutrition)
    {
        r.In(() => Waiting.NoSleep(sucker.open_machine()));
        var subject = r.Dummy(6, 6);
        r.Step(2);
        r.In(() => Waiting.NoSleep(subject.set_nutrition(nutrition)));
        r.In(() => Waiting.NoSleep(sucker.close_machine(subject)));
        r.In(() => Assert.Same(subject, sucker.occupant));
        return subject;
    }

    [Fact]
    public void A_fat_subject_is_drained_into_meat_and_a_cookie_and_a_thin_one_refused()
    {
        var r = new AudioRoom(13, 9, seed: 18010);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var sucker = Place<obj_machinery_fat_sucker>(r, 6, 6);
        r.In(() =>
        {
            Assert.False(InertSeam.IsInert(sucker));
            Assert.Equal("lipid extractor", Dm.str(sucker.name));
            Assert.Equal(10f, sucker.bite_size); // one tier 1 micro laser: 7.5 + 2.5 (fat_sucker.dm:38)
            Assert.Equal(85f, sucker.nutrient_to_meat); // 90 - 5
            var examined = string.Join("\n", Dm.each(Waiting.NoSleep(sucker.examine(bob)) as DmList).Select(Dm.str));
            Assert.Contains("Removing 10 nutritional units per operation.", examined);
        });
        Assert.Contains("fat_red", OverlayStates(r, sucker)); // closed and empty

        // a subject below 450 nutrition is refused two seconds after the door shuts
        var thin = ShutIn(r, sucker, 400);
        r.Step(3 * Second);
        Assert.True(feed.Any("Subject not fat enough."), Diag(feed, r));
        Assert.Contains(r.Sounds.Heard, s => (s.File ?? "").EndsWith("buzz-sigh.ogg", StringComparison.Ordinal));
        r.In(() => Assert.Equal(0f, sucker.processing));
        Assert.Contains("fat_yellow", OverlayStates(r, sucker));
        r.In(() => Waiting.NoSleep(sucker.interact(bob)));
        r.In(() => Assert.Equal(1f, Dm.num(sucker.state_open)));
        r.In(() => Waiting.NoSleep(thin.forceMove(locate(8, 6, 1))));

        // a fat one is drained
        var fat = ShutIn(r, sucker, 1000);
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.Equal(1f, sucker.processing);
            Assert.Equal(2f, Dm.num(sucker.light_range));
        });
        var running = OverlayStates(r, sucker);
        foreach (string state in new[] { "fat_door_on", "fat_stack", "fat_smoke", "fat_green" })
            Assert.Contains(state, running);
        r.Step(20 * Second);
        Assert.Contains(r.Sounds.Heard, s => (s.File ?? "").Contains("microwave-mid", StringComparison.Ordinal));
        float stored = r.In(() => Dm.num(sucker.nutrients));
        r.In(() => Assert.True(fat.nutrition < 1000 - stored + 1, $"nutrition {fat.nutrition}, stored {stored}"));
        Assert.True(stored >= 170, $"stored {stored}");

        // opened by a bystander: the store comes out as meat, the subject gets a cookie
        int slabs = (int)(stored / 85);
        int cutlets = (int)((stored - slabs * 85) / (85f / 3));
        r.In(() => Waiting.NoSleep(sucker.interact(bob)));
        r.In(() =>
        {
            Assert.Equal(1f, Dm.num(sucker.state_open));
            Assert.Equal(0f, sucker.processing);
            Assert.Equal(0f, Dm.num(sucker.nutrients));
            Assert.Equal(0f, Dm.num(sucker.light_range));
            Assert.Contains(Dm.each(fat.held_items).Cast<object>(), o => o is obj_item_food_cookie);
        });
        Assert.Equal(slabs, On<obj_item_food_meat_slab>(r, 6, 6).Count);
        Assert.Equal(cutlets, On<obj_item_food_meat_rawcutlet_plain>(r, 6, 6).Count);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_emag_unlocks_the_hatch_and_drains_a_thin_subject_to_nothing()
    {
        var r = new AudioRoom(13, 9, seed: 18011);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var sucker = Place<obj_machinery_fat_sucker>(r, 6, 6);

        // no kitchen access: the hatch stays as it is
        r.In(() => Assert.Equal(CLICK_ACTION_BLOCKING, Waiting.NoSleep(sucker.click_alt(bob))));
        Assert.True(feed.Any("You lack the required access."), Diag(feed, r));

        r.In(() => Assert.Equal(TRUE, Waiting.NoSleep(sucker.emag_act(bob, null))));
        Assert.True(feed.Any("You remove the access restrictions and lower the automatic ejection threshold!"), Diag(feed, r));
        r.In(() =>
        {
            Assert.Equal(100f, sucker.start_at);
            Assert.Equal(0f, sucker.stop_at);
            Assert.True(Dm.truthy(Dm.bitand(sucker.obj_flags, EMAGGED)));
            Assert.Equal(FALSE, Waiting.NoSleep(sucker.emag_act(bob, null))); // once only
        });

        // a subject at 300 nutrition, under the safe threshold, is taken and the hatch locked on him
        var subject = ShutIn(r, sucker, 300);
        r.In(() => Assert.Equal(CLICK_ACTION_SUCCESS, Waiting.NoSleep(sucker.click_alt(bob))));
        Assert.True(feed.Any("Safety hatch locked."), Diag(feed, r));
        r.Step(3 * Second);
        r.In(() => Assert.Equal(1f, sucker.processing));
        r.In(() => Waiting.NoSleep(sucker.interact(bob)));
        Assert.True(feed.Any("The safety hatch has been disabled!"), Diag(feed, r));
        r.In(() => Assert.Equal(0f, Dm.num(sucker.state_open)));

        // drained to nothing, then thrown out with the chime of the microwave's end
        r.Step(40 * Second);
        r.In(() =>
        {
            Assert.Equal(1f, Dm.num(sucker.state_open));
            Assert.Null(sucker.occupant);
            Assert.True(subject.nutrition <= 0, $"nutrition {subject.nutrition}");
        });
        Assert.Contains(r.Sounds.Heard, s => (s.File ?? "").EndsWith("microwave-end.ogg", StringComparison.Ordinal));
        Assert.True(On<obj_item_food_meat_slab>(r, 6, 6).Count >= 3, "300 nutrition makes three slabs or more");
        r.AssertNoRuntimes();
    }
}
