using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Core.Tests.M4bAudio;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// Telekinesis on walls, filing cabinets and the loot panel; butchering a person's limb, the neck slice and the bloodletter's
/// bleeding; the blocks of what a person wears or holds (the human's check_block).
/// </summary>
public class TelekinesisButcheringBlockTests
{
    private static string Diag(AudioRoom r, Feed feed) =>
        "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static mob_living_carbon_human Telekinetic(AudioRoom r, int x, int y, string key)
    {
        mob_living_carbon_human who = r.Join(x, y, key);
        r.Step(2);
        r.In(() => Waiting.NoSleep(who.dna.add_mutation(typeof(datum_mutation_telekinesis), MUTATION_SOURCE_ACTIVATED)));
        r.Step(2);
        return who;
    }

    private static List<T> On<T>(AudioRoom r, int x, int y) where T : atom =>
        r.In(() => Dm.each<T>((locate(x, y, 1) as turf).contents).ToList());

    private static List<T> Around<T>(AudioRoom r, atom center) where T : atom =>
        r.In(() => Dm.each<T>(range(1, center)).Where(a => a.loc is turf).ToList());

    // --- telekinesis ---

    [Fact]
    public void TelekinesisPullsAPaperOutOfAFilingCabinetAtRange()
    {
        var r = new AudioRoom(11, 7, seed: 16630);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = Telekinetic(r, 2, 3, "Bob");
        var cabinet = Place<obj_structure_filingcabinet>(r, 7, 3);
        r.In(() =>
        {
            for (int i = 0; i < 4; i++)
                Dm.@new<obj_item_paper>(cabinet);
        });
        r.World.Rng.Reseed(16630, 1);

        for (int i = 0; i < 12 && !feed.Any("out of the filing cabinet at random"); i++)
            Click(r, bob, cabinet);

        Assert.True(feed.Any("You pull a paper out of the filing cabinet at random."), Diag(r, feed));
        var pulled = Around<obj_item_paper>(r, cabinet);
        Assert.Single(pulled);
        Assert.Equal(3f, r.In(() => cabinet.contents.len));
        Assert.Null(r.In(() => bob.get_active_held_item())); // an anchored cabinet is searched, not grabbed
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnEmptyCabinetGivesNothingToTheTelekinetic()
    {
        var r = new AudioRoom(11, 7, seed: 16631);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = Telekinetic(r, 2, 3, "Bob");
        var cabinet = Place<obj_structure_filingcabinet>(r, 7, 3);

        Click(r, bob, cabinet);

        Assert.True(feed.Any("You find nothing in the filing cabinet."), Diag(r, feed));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMedicalCabinetFilesTheCrewsRecordsWhenATelekineticReachesIn()
    {
        var r = new AudioRoom(11, 7, seed: 16632);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = Telekinetic(r, 2, 3, "Bob");
        mob_living_carbon_human carol = r.Join(2, 5, "Carol");
        r.Step(2);
        r.In(() => carol.mind.set_assigned_role(SSjob.get_job_type(typeof(datum_job_assistant)) as datum_job));
        r.In(() => GLOB.manifest.inject(carol));
        r.Step(2);
        var medical = Place<obj_structure_filingcabinet_medical>(r, 7, 3);
        var security = Place<obj_structure_filingcabinet_security>(r, 7, 5);

        Click(r, bob, medical);
        r.Step(Second);
        Click(r, bob, security);

        Assert.Equal(0f, r.In(() => Dm.num(medical.virgin)));
        Assert.Equal(0f, r.In(() => Dm.num(security.virgin)));
        string carolName = r.In(() => Dm.str(carol.real_name));
        var records = r.In(() => Dm.each<obj_item_paper>(medical.contents).Concat(Dm.each<obj_item_paper>(range(1, medical))).ToList());
        Assert.Contains(records, p => r.In(() => Dm.str(p.name)).Contains(carolName, StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATelekineticClickOnAWallDoesNothing()
    {
        var r = new AudioRoom(11, 7, seed: 16633);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = Telekinetic(r, 2, 3, "Bob");
        turf_closed_wall wall = r.In(() => (turf_closed_wall)Waiting.NoSleep((locate(7, 3, 1) as turf).ChangeTurf(typeof(turf_closed_wall))));
        r.Step(2);

        Click(r, bob, wall);

        Assert.Same(wall, r.In(() => locate(7, 3, 1)));
        Assert.Null(r.In(() => wall.dent_decals));
        Assert.False(feed.Any("You push the wall"), Diag(r, feed));
        Assert.Empty(On<obj_effect_temp_visual_telekinesis>(r, 7, 3));
        Assert.Null(r.In(() => bob.get_active_held_item()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATelekineticWorksTheLootPanelOfAFarTile()
    {
        var r = new AudioRoom(13, 9, seed: 16634);
        mob_living_carbon_human bob = Telekinetic(r, 2, 4, "Bob");
        var crowbar = Place<obj_item_crowbar>(r, 8, 4);
        Take(bob);

        Click(r, bob, crowbar, "alt=1");

        datum_lootpanel panel = r.In(() => bob.client.loot_panel);
        Assert.NotNull(panel);
        Assert.Equal(UI_INTERACTIVE, r.In(() => Waiting.NoSleep(panel.ui_status(bob))));
        r.In(() => Waiting.NoSleep(bob.dna.remove_mutation(typeof(datum_mutation_telekinesis), MUTATION_SOURCE_ACTIVATED)));
        Assert.Equal(UI_UPDATE, r.In(() => Waiting.NoSleep(panel.ui_status(bob))));
        r.AssertNoRuntimes();
    }

    // --- butchering ---

    private static (obj_item_knife_kitchen Knife, datum_component_butchering Butchering) Knife(AudioRoom r, mob_living_carbon_human who)
    {
        return r.In(() =>
        {
            var knife = Dm.@new<obj_item_knife_kitchen>(who.loc);
            Waiting.NoSleep(who.put_in_active_hand(knife));
            who.set_combat_mode(TRUE);
            return (knife, (datum_component_butchering)knife.GetComponent(typeof(datum_component_butchering)));
        });
    }

    [Fact]
    public void ACutOpenSeveredArmIsButcheredIntoMeatAndABareSkeletonArm()
    {
        var r = new AudioRoom(9, 7, seed: 16635);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 3, "Bob");
        r.Step(2);
        Knife(r, bob);
        var arm = Place<obj_item_bodypart_arm_left>(r, 4, 3);

        Click(r, bob, arm);
        Assert.True(feed.Any("skin is still intact!"), Diag(r, feed));

        r.In(() => arm.surgery_state = Dm.bitor(arm.surgery_state, SURGERY_SKIN_OPEN));
        r.Step(Second);
        Click(r, bob, arm);
        r.Step(10 * Second);

        Assert.True(r.In(() => QDELETED(arm)), Diag(r, feed));
        Assert.True(feed.Any("You butcher the human left arm."), Diag(r, feed));
        Assert.Single(On<obj_item_bodypart_arm_left_skeleton_nonfunctional>(r, 4, 3));
        Assert.NotEmpty(On<obj_item_food_meat>(r, 4, 3));
        Assert.Contains(r.Sounds.Heard, s => (s.File ?? "").Contains("butcher", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ADeadPersonsArmIsButcheredOnATableAndASkeletonArmTakesItsPlace()
    {
        var r = new AudioRoom(9, 7, seed: 16636);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 3, "Bob");
        r.Step(2);
        var (knife, butchering) = Knife(r, bob);
        Place<obj_structure_table>(r, 4, 3);
        mob_living_carbon_human victim = r.Dummy(4, 3);
        r.In(() =>
        {
            victim.real_name = "Dave";
            victim.name = "Dave";
            Waiting.NoSleep(victim.death());
            var arm = (obj_item_bodypart)victim.get_bodypart(BODY_ZONE_L_ARM);
            arm.surgery_state = Dm.bitor(arm.surgery_state, SURGERY_SKIN_OPEN);
            bob.zone_selected = BODY_ZONE_L_ARM;
        });
        r.Step(2);

        r.In(() => Waiting.Detach(butchering.butcher_human(knife, victim, bob)));
        r.Step(15 * Second);

        Assert.True(feed.Any("You butcher Dave's left arm."), Diag(r, feed));
        Assert.IsType<obj_item_bodypart_arm_left_skeleton_nonfunctional>(r.In(() => victim.get_bodypart(BODY_ZONE_L_ARM)));
        var meat = On<obj_item_food_meat>(r, 4, 3);
        Assert.NotEmpty(meat);
        Assert.All(meat, m => Assert.StartsWith("Dave's ", r.In(() => Dm.str(m.name))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ANeckSliceLeavesACriticalCutThatBleedsUntilTheVictimDies()
    {
        var r = new AudioRoom(9, 7, seed: 16637);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 3, "Bob");
        r.Step(2);
        var (knife, butchering) = Knife(r, bob);
        mob_living_carbon_human victim = r.Dummy(4, 3);
        r.Step(2);

        r.In(() => Waiting.Detach(butchering.start_neck_slice(knife, victim, bob)));
        r.Step(8 * Second);

        Assert.True(feed.Any("You start slicing"), Diag(r, feed));
        var slice = r.In(() => victim.has_status_effect(typeof(datum_status_effect_neck_slice)) as datum_status_effect_neck_slice);
        Assert.NotNull(slice);
        var head = r.In(() => (obj_item_bodypart)victim.get_bodypart(BODY_ZONE_HEAD));
        Assert.Contains(r.In(() => Dm.each<datum_wound>(head.wounds).ToList()), w => r.In(() => w.severity) == WOUND_SEVERITY_CRITICAL);
        Assert.Contains("neck is cut and is bleeding profusely!", r.In(() => Dm.str(slice.get_examine_text(bob))));

        r.In(() => Waiting.Detach(butchering.start_neck_slice(knife, victim, bob)));
        r.Step(8 * Second);
        Assert.True(feed.Any("neck has already been already cut"), Diag(r, feed));

        r.In(() => Waiting.NoSleep(victim.death()));
        r.Step(2 * Second);
        Assert.Null(r.In(() => victim.has_status_effect(typeof(datum_status_effect_neck_slice))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBloodletterStacksBleedingThatBurstsAtSeven()
    {
        var r = new AudioRoom(9, 7, seed: 16638);
        mob_living_carbon_human bob = r.Join(3, 3, "Bob");
        r.Step(2);
        mob_living_carbon_human victim = r.Dummy(4, 3);
        var letter = r.In(() => Dm.@new<obj_item_knife_bloodletter>(bob.loc));
        var rock = Place<obj_item_crowbar>(r, 4, 4);

        r.In(() => Waiting.NoSleep(letter.afterattack(rock, bob)));
        r.In(() => Waiting.NoSleep(letter.afterattack(victim, bob)));
        var bleed = r.In(() => victim.has_status_effect(typeof(datum_status_effect_stacking_saw_bleed_bloodletting)) as datum_status_effect_stacking_saw_bleed_bloodletting);
        Assert.NotNull(bleed);
        Assert.Equal(3f, r.In(() => bleed.stacks));

        float bruteBefore = r.In(() => Dm.num(victim.get_brute_loss()));
        r.In(() => Waiting.NoSleep(letter.afterattack(victim, bob)));
        r.In(() => Waiting.NoSleep(letter.afterattack(victim, bob)));
        r.Step(2);

        Assert.Equal(bruteBefore + 20, r.In(() => Dm.num(victim.get_brute_loss())), 1);
        Assert.NotEmpty(On<obj_effect_temp_visual_bleed_explode>(r, 4, 3));
        r.AssertNoRuntimes();
    }

    // --- the blocks ---

    [Fact]
    public void AHeldShieldBlocksButOneOnTheBackDoesNot()
    {
        var r = new AudioRoom(9, 7, seed: 16639);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 3, "Bob");
        mob_living_carbon_human alice = r.Join(4, 3, "Alice");
        r.Step(2);
        var shield = r.In(() =>
        {
            var s = Dm.@new<obj_item_shield_riot>(alice.loc);
            s.block_chance = 100;
            Waiting.NoSleep(alice.put_in_active_hand(s));
            return s;
        });

        Assert.Equal(SUCCESSFUL_BLOCK, r.In(() => Waiting.NoSleep(alice.check_block(bob, 10, "the punch", MELEE_ATTACK))));
        string aliceName = r.In(() => Dm.str(alice.name));
        Assert.True(feed.Any(aliceName + " blocks the punch with the riot shield!"), Diag(r, feed));

        // a heavy hit takes a third of its damage off the chance
        Assert.Equal(FAILED_BLOCK, r.In(() => Waiting.NoSleep(alice.check_block(bob, 600, "the boulder", MELEE_ATTACK))));

        r.In(() =>
        {
            Waiting.NoSleep(alice.dropItemToGround(shield));
            Waiting.NoSleep(alice.equip_to_slot_if_possible(shield, ITEM_SLOT_BACK));
        });
        Assert.Same(shield, r.In(() => alice.back));
        Assert.Equal(FAILED_BLOCK, r.In(() => Waiting.NoSleep(alice.check_block(bob, 10, "the kick", MELEE_ATTACK))));
        r.AssertNoRuntimes();
    }

    // --- the types made live ---

    [Fact]
    public void TheNewlyLiveTypesAreMadeAndDestroyedCleanly()
    {
        var r = new AudioRoom(9, 7, seed: 16640);
        mob_living_carbon_human victim = r.Dummy(4, 3);
        r.In(() =>
        {
            foreach (Type t in new[] { typeof(obj_item_knife_bloodletter), typeof(obj_structure_filingcabinet), typeof(obj_structure_filingcabinet_security), typeof(obj_structure_filingcabinet_medical) })
            {
                var a = (atom)Dm.@new(t, locate(2, 2, 1));
                qdel(a);
            }
            Waiting.NoSleep(victim.apply_status_effect(typeof(datum_status_effect_neck_slice)));
        });
        r.Step(2 * Second);
        // with no bleeding cut on the head the slice heals at its first tick
        Assert.Null(r.In(() => victim.has_status_effect(typeof(datum_status_effect_neck_slice))));
        r.AssertNoRuntimes();
    }
}
