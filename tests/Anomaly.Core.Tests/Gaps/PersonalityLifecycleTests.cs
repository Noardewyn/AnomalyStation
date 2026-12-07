using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class PersonalityLifecycleTests
{
    [Fact]
    public void BootRegistersKeyedSingletonsAndCloningPreservesMembership()
    {
        var room = new AudioRoom(7, 7);
        var feed = GapsHarness.Listen(room);
        var person = room.Join(3, 3, "Reader");
        room.In(() =>
        {
            var registry = SSpersonalities;
            var introvert = Assert.IsType<datum_personality_introvert>(registry.personalities_by_key["introvert"]);
            Assert.Same(introvert, registry.personalities_by_type[typeof(datum_personality_introvert)]);
            Assert.True(Dm.@in(typeof(datum_personality_introvert), (DmList)registry.incompatibilities_by_group[introvert.groups[1]]));
            registry.init_personalities();
            Assert.Same(introvert, registry.personalities_by_key["introvert"]);
            person.job = "Assistant";
            Waiting.NoSleep(person.add_personalities(Dm.list(typeof(datum_personality_introvert), typeof(datum_personality_callous))));
            Assert.True(HAS_TRAIT(person, TRAIT_INTROVERT));
            var description = Assert.IsType<string>(person.get_parsonality_string());
            Assert.Contains("Introverted", description);
            Assert.Contains("Callous", description);
            Assert.Contains(Dm.str(introvert.desc), description);
            var clone = Assert.IsType<mob_living_carbon_human>(Waiting.NoSleep(person.make_full_human_copy(locate(4, 3, 1) as turf)));
            Assert.True(HAS_TRAIT(clone, TRAIT_INTROVERT));
            Assert.True(Dm.@in(typeof(datum_personality_callous), clone.personalities));
            person.mob_mood.print_mood(person);
            person.clear_personalities();
            Assert.False(HAS_TRAIT(person, TRAIT_INTROVERT));
            Assert.False(Dm.truthy(Dm.length(person.personalities)));
            Assert.True(HAS_TRAIT(clone, TRAIT_INTROVERT));
        });
        Assert.True(feed.Any("You know yourself to be"));
        Assert.True(feed.Any("Introverted"));
        room.AssertNoRuntimes();
    }

    [Fact]
    public void ProcessedMembershipIsRemovedOnMobDeletion()
    {
        var room = new AudioRoom(7, 7);
        var person = room.Dummy(3, 3);
        room.In(() =>
        {
            var singleton = Assert.IsType<datum_personality_paranoid>(SSpersonalities.personalities_by_type[typeof(datum_personality_paranoid)]);
            var members = Assert.IsType<DmList>(SSpersonalities.processing_personalities[singleton]);
            Assert.True(Dm.@in(singleton, SSpersonalities.processing));
            Waiting.NoSleep(person.add_personality(singleton.type));
            Assert.True(Dm.@in(person, members));
            qdel(person);
            Assert.False(Dm.@in(person, members));
        });
        room.AssertNoRuntimes();
    }
}
