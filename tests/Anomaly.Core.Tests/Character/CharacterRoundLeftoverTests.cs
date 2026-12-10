using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Character;

/// <summary>
/// Small pieces of the character and the round: the uplink entries that force a round event (stealthy_tools.dm:124, :138,
/// job.dm:41), the Blood Brother's preference picture (brother.dm:136), the veteran's playtime reward cloak and its preference
/// (_job.dm:388, playtime_reward_cloak.dm), an outfit's underwear (outfit.dm:221) and the wooden peg limbs (ghetto_parts.dm).
/// </summary>
public class CharacterRoundLeftoverTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(15, 11, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.In(() =>
        {
            // a station level for the grid check's APCs and the events' station checks
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            SSmapping.z_list = Dm.list(Dm.@new<datum_space_level>(1, "station", Dm.list(Dm.kv(ZTRAIT_STATION, TRUE))));
            GLOB.the_station_areas = Dm.list(((area)get_area(bob)).type);
        });
        r.Step(Second);
        return (r, bob);
    }

    private static datum_round_event_control Control(AudioRoom r, Type type) =>
        r.In(() => Dm.each<datum_round_event_control>(SSevents.control).First(c => c.GetType() == type));

    [Theory]
    [InlineData(typeof(datum_uplink_item_stealthy_tools_telecomm_blackout), typeof(datum_round_event_control_communications_blackout), 18300UL)]
    [InlineData(typeof(datum_uplink_item_stealthy_tools_blackout), typeof(datum_round_event_control_grid_check), 18301UL)]
    [InlineData(typeof(datum_uplink_item_role_restricted_bureaucratic_error), typeof(datum_round_event_control_bureaucratic_error), 18302UL)]
    public void An_uplink_entry_that_forces_an_event_is_listed_and_runs_its_event(Type entryType, Type controlType, ulong seed)
    {
        var (r, bob) = Room(seed);
        datum_round_event_control control = Control(r, controlType);
        Assert.Equal(0f, r.In(() => control.occurrences));
        var entry = r.In(() => (datum_uplink_item)Dm.@new(entryType));
        Assert.False(r.In(() => uplink_item_hidden(entry)), entryType.Name + " is hidden");

        object returned = null;
        r.In(() => Waiting.Detach(Run()));
        async DmTask Run() => returned = await entry.spawn_item(null, bob, null, bob);
        r.Step(5 * Second);

        Assert.Equal(1f, r.In(() => control.occurrences)); // force_event ran the event once
        Assert.Same(bob, returned); // the source is returned, for the purchase log's icon
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_blood_brothers_preference_picture_is_an_ethereal_and_a_moth_with_their_blood()
    {
        var (r, _) = Room(18303);
        icon picture = r.In(() => Waiting.NoSleep(Dm.@new<datum_antagonist_brother>().get_preview_icon()) as icon);
        r.Step(Second);
        Assert.NotNull(picture);
        string recipe = picture.dm_resource();
        Assert.Contains("ethereal", recipe, StringComparison.Ordinal); // the quartermaster ethereal's body
        Assert.Contains("moth", recipe, StringComparison.Ordinal); // the scientist moth's body and wings
        Assert.Contains("maskblood", recipe, StringComparison.Ordinal);
        Assert.Contains("uniformblood", recipe, StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    private static void Equip(AudioRoom r, mob_living_carbon_human who)
    {
        r.In(() => Waiting.Detach(SSjob.equip_rank(who, (datum_job)SSjob.get_job_type(typeof(datum_job_assistant)), who.client)));
        r.Step(3);
    }

    [Fact]
    public void A_veteran_with_the_preference_gets_the_playtime_reward_cloak()
    {
        var (r, bob) = Room(18304);
        var cloak = r.In(() => (datum_preference)GLOB.preference_entries[typeof(datum_preference_toggle_playtime_reward_cloak)]);

        // under five thousand hours the preference is not offered and the outfit has no cloak
        r.In(() => bob.client.prefs.exp[EXP_TYPE_LIVING] = PLAYTIME_VETERAN - 1);
        Assert.False(r.In(() => Dm.truthy(cloak.is_accessible(bob.client.prefs))));

        // a veteran is offered it; turned off, the outfit has no cloak
        r.In(() =>
        {
            bob.client.prefs.exp[EXP_TYPE_LIVING] = PLAYTIME_VETERAN;
            bob.client.prefs.write_preference(cloak, FALSE);
        });
        Assert.True(r.In(() => Dm.truthy(cloak.is_accessible(bob.client.prefs))));
        Equip(r, bob);
        Assert.IsNotType<obj_item_clothing_neck_cloak_skill_reward_playing>(r.In(() => bob.wear_neck));

        // on (a toggle's default), the job's outfit puts the legendary veteran's cloak on her neck
        mob_living_carbon_human alice = r.Join(5, 4, "Alice");
        r.In(() => alice.client.prefs.exp[EXP_TYPE_LIVING] = PLAYTIME_VETERAN);
        Assert.True(r.In(() => Dm.truthy(alice.client.prefs.read_preference(typeof(datum_preference_toggle_playtime_reward_cloak)))));
        Equip(r, alice);
        Assert.IsType<obj_item_clothing_neck_cloak_skill_reward_playing>(r.In(() => alice.wear_neck));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void An_outfits_undershirt_underwear_and_socks_are_put_on_by_name()
    {
        var (r, bob) = Room(18305);
        r.In(() =>
        {
            var outfit = Dm.@new<datum_outfit>();
            outfit.undershirt = typeof(datum_sprite_accessory_clothing_undershirt_bluejersey);
            Waiting.NoSleep(bob.equipOutfit(outfit));
        });
        Assert.Equal("Jersey (Blue)", r.In(() => bob.undershirt));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_peg_limbs_attach_without_surgery_and_the_bioscrambler_never_picks_them()
    {
        var (r, bob) = Room(18306);
        Type[] pegs =
        {
            typeof(obj_item_bodypart_arm_left_ghetto), typeof(obj_item_bodypart_arm_right_ghetto),
            typeof(obj_item_bodypart_leg_left_ghetto), typeof(obj_item_bodypart_leg_right_ghetto),
        };
        foreach (Type peg in pegs)
        {
            Assert.False(InertSeam.IsInertType(peg), peg.Name + " is inert");
            var limb = r.In(() => (obj_item_bodypart)Dm.@new(peg, locate(4, 4, 1)));
            Assert.True(r.In(() => HAS_TRAIT(limb, TRAIT_EASY_ATTACH)), peg.Name);
            Assert.True(r.In(() => Dm.truthy(Dm.bitand(limb.bodytype, BODYTYPE_PEG))), peg.Name + " is a peg");
            r.In(() => qdel(limb));
        }

        // tg's lists leave out the peg body type; every bodypart type in them is live
        r.In(() => bob.init_bioscrambler_lists());
        DmList parts = r.In(() => GLOB.bioscrambler_valid_parts);
        Assert.All(pegs, peg => Assert.False(r.In(() => Dm.@in(peg, parts)), peg.Name));
        Assert.All(Dm.each<Type>(parts), part => Assert.False(InertSeam.IsInertType(part), part.Name + " is inert"));
        r.AssertNoRuntimes();
    }
}
