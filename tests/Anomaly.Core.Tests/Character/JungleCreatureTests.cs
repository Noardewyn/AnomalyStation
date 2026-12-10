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
/// The jungle's mega arachnid (jungle/mega_arachnid/: its near-invisible ambush, the slippery acid trail and the fleshy snare that
/// legcuffs) and the seedling with its meanie (jungle/seedling/: the petal states of its two abilities, the solar beam that burns
/// people and heals plants, the trays it tends with a watering can, the bolt its jungle kin shrug off), and the jungle cell line and
/// the seed pack that make them.
/// </summary>
public class JungleCreatureTests
{
    // A still subject: the creature's AI would flee, fire and bite. Its abilities are read from the blackboard first.
    private static void Still(AudioRoom r, mob_living_basic mob) => r.In(() => qdel(mob.ai_controller as datum));

    private static (AudioRoom R, Feed Feed) Room(ulong seed)
    {
        var r = new AudioRoom(15, 11, seed: seed);
        return (r, Listen(r));
    }

    [Fact]
    public void The_mega_arachnid_lurks_almost_invisible_with_its_two_abilities_in_its_blackboard()
    {
        var (r, _) = Room(18690);
        var arachnid = Place<mob_living_basic_mega_arachnid>(r, 5, 5);
        Assert.False(r.In(() => InertSeam.IsInert(arachnid)));
        Assert.Equal(40, (int)arachnid.alpha);
        var controller = (datum_ai_controller)arachnid.ai_controller;
        Assert.IsType<datum_action_cooldown_mob_cooldown_secrete_acid>(r.In(() => controller.blackboard[BB_ARACHNID_SLIP]));
        Assert.IsType<datum_action_cooldown_spell_pointed_projectile_flesh_restraints>(r.In(() => controller.blackboard[BB_ARACHNID_RESTRAIN]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Secreting_acid_leaves_one_slippery_puddle_per_tile_walked_for_three_seconds_and_each_dries_in_five()
    {
        var (r, _) = Room(18691);
        var arachnid = Place<mob_living_basic_mega_arachnid>(r, 5, 5);
        var acid = (datum_action_cooldown_mob_cooldown_secrete_acid)r.In(() => ((datum_ai_controller)arachnid.ai_controller).blackboard[BB_ARACHNID_SLIP]);
        Still(r, arachnid);
        r.In(() => Waiting.Detach(acid.Activate(null)));
        r.Step(2);
        r.In(() => Waiting.NoSleep(arachnid.forceMove(locate(6, 5, 1))));
        r.In(() => Waiting.NoSleep(arachnid.forceMove(locate(7, 5, 1))));
        r.Step(2);
        Assert.NotNull(r.In(() => Dm.locate<obj_effect_slippery_acid>(locate(6, 5, 1))));
        Assert.NotNull(r.In(() => Dm.locate<obj_effect_slippery_acid>(locate(7, 5, 1))));
        Assert.NotNull(r.In(() => ((obj_effect_slippery_acid)Dm.locate<obj_effect_slippery_acid>(locate(7, 5, 1))).GetComponent(typeof(datum_component_slippery))));

        r.Step(4 * Second); // the secretion stops after 3 s
        r.In(() => Waiting.NoSleep(arachnid.forceMove(locate(8, 5, 1))));
        r.Step(2);
        Assert.Null(r.In(() => Dm.locate<obj_effect_slippery_acid>(locate(8, 5, 1))));
        r.Step(2 * Second);
        Assert.Null(r.In(() => Dm.locate<obj_effect_slippery_acid>(locate(6, 5, 1)))); // dried after 5 s
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_fleshy_snare_legcuffs_a_carbon_it_hits()
    {
        var (r, _) = Room(18692);
        mob_living_carbon_human bob = r.Dummy(6, 5);
        var snare = r.In(() => Dm.@new<obj_projectile_mega_arachnid>(locate(5, 5, 1)));
        r.In(() => Waiting.NoSleep(snare.on_hit(bob, 0f)));
        r.Step(Second);
        Assert.IsType<obj_item_restraints_legcuffs_beartrap_mega_arachnid>(bob.legcuffed);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_seedling_charges_then_fires_its_volley_and_its_petals_follow_each_state()
    {
        var (r, _) = Room(18693);
        var seedling = Place<mob_living_basic_seedling>(r, 5, 5);
        Assert.False(r.In(() => InertSeam.IsInert(seedling)));
        Assert.Equal("seedling", seedling.icon_state);
        var controller = (datum_ai_controller)seedling.ai_controller;
        var volley = (datum_action_cooldown_mob_cooldown_projectile_attack_rapid_fire_seedling)r.In(() => controller.blackboard[BB_RAPIDSEEDS_ABILITY]);
        Assert.NotNull(r.In(() => controller.blackboard[BB_SOLARBEAM_ABILITY] as datum_action_cooldown_mob_cooldown_solarbeam));
        Still(r, seedling);
        Assert.Equal(1f, volley.is_seedling);

        r.In(() => Waiting.Detach(volley.Activate(locate(9, 5, 1))));
        r.Step(2);
        Assert.Equal("seedling_charging", seedling.icon_state);
        Assert.Equal(FALSE, r.In(() => Dm.num(Waiting.NoSleep(volley.IsAvailable()))));
        r.Step(3 * Second); // the 3 s charge
        Assert.Equal("seedling_fire", seedling.icon_state);
        r.Step(5 * Second); // back to neutral 4 s later
        Assert.Equal("seedling", seedling.icon_state);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_solar_beam_burns_and_ignites_a_person_after_its_charge()
    {
        var (r, _) = Room(18694);
        var seedling = Place<mob_living_basic_seedling>(r, 5, 5);
        mob_living_carbon_human bob = r.Dummy(8, 5);
        var beam = (datum_action_cooldown_mob_cooldown_solarbeam)r.In(() => ((datum_ai_controller)seedling.ai_controller).blackboard[BB_SOLARBEAM_ABILITY]);
        Still(r, seedling);
        r.In(() => Waiting.Detach(beam.Activate(bob)));
        r.Step(2);
        Assert.Equal("seedling_charging", seedling.icon_state);
        Assert.NotNull(r.In(() => Dm.locate<obj_effect_temp_visual_solarbeam_killsat>(locate(8, 5, 1))));
        r.Step(3 * Second + 2);
        Assert.True(r.In(() => Dm.num(bob.get_fire_loss())) >= 30f);
        Assert.True(r.In(() => Dm.truthy(bob.on_fire)));
        Assert.Equal("seedling", seedling.icon_state);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_seedling_tends_a_tray_and_carries_a_watering_can()
    {
        var (r, _) = Room(18695);
        var seedling = Place<mob_living_basic_seedling>(r, 5, 5);
        Still(r, seedling);
        var tray = Place<obj_machinery_hydroponics_constructable>(r, 6, 5);
        r.In(() => tray.set_weedlevel(5));
        r.In(() => Waiting.NoSleep(seedling.early_melee_attack(tray)));
        Assert.Equal(0f, tray.weedlevel);

        var can = Place<obj_item_reagent_containers_cup_watering_can>(r, 5, 6);
        mob_living_carbon_human bob = r.Dummy(4, 5);
        r.In(() => Waiting.NoSleep(seedling.item_interaction(bob, can)));
        r.Step(2);
        Assert.Same(can, seedling.held_can);
        Assert.Same(seedling, can.loc);
        r.In(() => seedling.drop_can(seedling));
        r.Step(2);
        Assert.Null(seedling.held_can);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_seedling_bolt_passes_harmlessly_through_the_jungle_and_the_meanie_is_one_of_it()
    {
        var (r, _) = Room(18696);
        var arachnid = Place<mob_living_basic_mega_arachnid>(r, 6, 5);
        var meanie = Place<mob_living_basic_seedling_meanie>(r, 7, 5);
        Still(r, arachnid);
        Still(r, meanie);
        Assert.False(r.In(() => InertSeam.IsInert(meanie)));
        Assert.Equal(400f, meanie.maxHealth);
        var bolt = r.In(() => Dm.@new<obj_projectile_seedling>(locate(5, 5, 1)));
        Assert.Equal((object)BULLET_ACT_BLOCK, r.In(() => Waiting.NoSleep(bolt.on_hit(arachnid, 0f))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_jungle_cell_line_and_the_seed_pack_make_live_creatures()
    {
        var (r, _) = Room(18697);
        var line = r.In(() => Dm.@new<datum_micro_organism_cell_line_mega_arachnid>());
        Assert.Equal(typeof(mob_living_basic_mega_arachnid), line.resulting_atom);
        Assert.False(InertSeam.IsInertType(typeof(mob_living_basic_mega_arachnid)));
        Assert.False(InertSeam.IsInertType(typeof(mob_living_basic_seedling)));
        Assert.False(InertSeam.IsInertType(typeof(mob_living_basic_seedling_meanie)));
        Assert.False(InertSeam.IsInertType(typeof(mob_living_basic_morph)));
        r.AssertNoRuntimes();
    }
}
