using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's achievements given in play: every award a ported site gives is one SSachievements knows and unlocks once, the plushes' third
/// embrace gives rule 8, the self-ouch goes only to a player who hits themself, and the sites with their own conditions (the legendary
/// miner to the meteors and the fish catalog) give their awards only when tg would.
/// </summary>
public class AchievementsInPlayTests
{
    private static AudioRoom Room(ulong seed, out AchievementsTests.Feed feed)
    {
        var db = new AchievementsDb();
        var r = new AudioRoom(9, 9, seed: seed, configure: w => AdminSqlSeam.Install(w, db.Proxy));
        feed = new AchievementsTests.Feed();
        PresentationSinks.Of(r.World).Messages = feed;
        return r;
    }

    private static string Name(AudioRoom r, Type award) => r.In(() => Dm.str(((datum_award)SSachievements.awards[award]).name));

    private static int Unlocks(AudioRoom r, AchievementsTests.Feed feed, Type award)
    {
        string line = "Achievement unlocked: " + Name(r, award) + "!";
        return feed.Chat.Count(c => c.Html.Contains(line, StringComparison.Ordinal));
    }

    // the awards of the sites that call give_award as tg does
    public static TheoryData<Type> SiteAwards => new()
    {
        typeof(datum_award_achievement_misc_swirlie), typeof(datum_award_achievement_misc_samaritan), typeof(datum_award_achievement_misc_rule8),
        typeof(datum_award_achievement_misc_ascension), typeof(datum_award_achievement_misc_getting_an_upgrade), typeof(datum_award_achievement_misc_gamer),
        typeof(datum_award_achievement_misc_pulse), typeof(datum_award_achievement_misc_clever_girl), typeof(datum_award_achievement_jobs_bag_of_holding),
        typeof(datum_award_achievement_misc_souvenir), typeof(datum_award_achievement_misc_red_pill), typeof(datum_award_achievement_misc_gods_wrath),
        typeof(datum_award_achievement_jobs_frenching), typeof(datum_award_achievement_misc_springlock), typeof(datum_award_achievement_jobs_sandman),
        typeof(datum_award_achievement_misc_tram_surfer), typeof(datum_award_achievement_misc_vendor_squish), typeof(datum_award_achievement_misc_selfouch),
        typeof(datum_award_achievement_skill_legendary_miner), typeof(datum_award_achievement_misc_cigarettes), typeof(datum_award_achievement_jobs_theoretical_limits),
        typeof(datum_award_achievement_mafia_universally_hated), typeof(datum_award_achievement_misc_sisyphus), typeof(datum_award_achievement_misc_spicy_handshake),
        typeof(datum_award_achievement_misc_cleanboss), typeof(datum_award_achievement_misc_cayenne_disk), typeof(datum_award_achievement_jobs_helbitaljanken),
        typeof(datum_award_achievement_misc_lookoutsir), typeof(datum_award_achievement_misc_rocket_holdup), typeof(datum_award_achievement_misc_desensitized),
        typeof(datum_award_achievement_jobs_snail), typeof(datum_award_achievement_misc_gottem), typeof(datum_award_achievement_misc_down_low_too_slow),
        typeof(datum_award_achievement_misc_time_waste), typeof(datum_award_achievement_misc_hot_damn), typeof(datum_award_achievement_misc_earthquake_victim),
        typeof(datum_award_achievement_misc_healthy), typeof(datum_award_achievement_jobs_feat_of_strength), typeof(datum_award_achievement_misc_kong),
        typeof(datum_award_achievement_misc_no_parking), typeof(datum_award_achievement_misc_meteor_examine), typeof(datum_award_achievement_misc_meteor_punch),
        typeof(datum_award_achievement_misc_clickbait), typeof(datum_award_achievement_skill_legendary_fisher),
    };

    [Theory]
    [MemberData(nameof(SiteAwards))]
    public void EachSitesAwardIsKnownAndUnlocksOnce(Type award)
    {
        AudioRoom r = Room(19021, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Assert.IsAssignableFrom<datum_award_achievement>(r.In(() => SSachievements.awards[award]));
        r.In(() => bob.client.give_award(award, bob));
        r.In(() => bob.client.give_award(award, bob));
        r.Step();
        Assert.Equal(TRUE, r.In(() => bob.client.get_award_status(award)));
        Assert.Equal(1, Unlocks(r, feed, award));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePlushesThirdEmbraceMakesAChildAndGivesRuleEight()
    {
        AudioRoom r = Room(19022, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        var romeo = r.In(() => Dm.@new<obj_item_toy_plush_carpplushie>(bob.loc));
        var juliet = r.In(() => Dm.@new<obj_item_toy_plush_carpplushie>(bob.loc));
        r.In(() => Waiting.NoSleep(juliet.item_interaction(bob, romeo)));
        r.In(() => Waiting.NoSleep(juliet.item_interaction(bob, romeo)));
        Assert.Equal(0, Unlocks(r, feed, typeof(datum_award_achievement_misc_rule8)));
        r.In(() => Waiting.NoSleep(juliet.item_interaction(bob, romeo)));
        r.Step();
        Assert.Equal(1, Unlocks(r, feed, typeof(datum_award_achievement_misc_rule8)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSelfOuchGoesOnlyToAPlayerWhoHitsThemself()
    {
        AudioRoom r = Room(19023, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human ann = r.Join(5, 4, "Ann");
        var toolbox = r.In(() => Dm.@new<obj_item_storage_toolbox>(bob.loc));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(toolbox)));
        r.In(() => Waiting.Detach(toolbox.attack__proc(ann, bob)));
        r.Step();
        Assert.Equal(FALSE, r.In(() => bob.client.get_award_status(typeof(datum_award_achievement_misc_selfouch))));
        r.In(() => Waiting.Detach(toolbox.attack__proc(bob, bob)));
        r.Step();
        Assert.Equal(TRUE, r.In(() => bob.client.get_award_status(typeof(datum_award_achievement_misc_selfouch))));
        Assert.Equal(1, Unlocks(r, feed, typeof(datum_award_achievement_misc_selfouch)));
        r.AssertNoRuntimes();
    }

    private static bool Has(AudioRoom r, mob m, Type award) => r.In(() => Dm.truthy(m.client.get_award_status(award)));

    [Fact]
    public void OnlyAMasterMinerDrillingAStrongRockIsALegendaryMiner()
    {
        AudioRoom r = Room(19024, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_skill_legendary_miner);
        turf rock = r.In(() => (turf)Waiting.NoSleep(((turf)locate(4, 5, 1)).ChangeTurf(typeof(turf_closed_mineral_strong))));
        r.In(() => bob.mind.set_level(typeof(datum_skill_mining), SKILL_LEVEL_EXPERT, silent: TRUE));
        r.In(() => Waiting.NoSleep(((turf_closed_mineral_strong)rock).gets_drilled(bob)));
        Assert.False(Has(r, bob, award));
        Assert.IsType<turf_closed_mineral_strong>(r.In(() => locate(4, 5, 1)));
        r.In(() => bob.mind.set_level(typeof(datum_skill_mining), SKILL_LEVEL_MASTER, silent: TRUE));
        r.In(() => Waiting.NoSleep(((turf_closed_mineral_strong)rock).gets_drilled(bob)));
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
    }

    [Fact]
    public void TheFiveHundredthEatenCigaretteGivesTheAward()
    {
        AudioRoom r = Room(19025, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_cigarettes);
        var cig = r.In(() => Dm.@new<obj_item_cigarette>(bob.loc));
        r.In(() => { for (int i = 0; i < 499; i++) cig.on_consume(bob, bob); return 0; });
        Assert.False(Has(r, bob, award));
        r.In(() => cig.on_consume(bob, bob));
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheIntentoScoreKeepsTheBestGame()
    {
        AudioRoom r = Room(19026, out _);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_score_intento_score);
        var toy = r.In(() => Dm.@new<obj_item_toy_intento>(bob.loc));
        float Play(float score)
        {
            r.In(() => { toy.score = score; Waiting.NoSleep(toy.process_end(bob)); return 0; });
            return r.In(() => Dm.num(bob.client.get_award_status(award)));
        }
        Assert.Equal(5f, Play(5));
        Assert.Equal(5f, Play(3));
        Assert.Equal(8f, Play(8));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnEngineerWhoSavedTheCrystalGetsTheoreticalLimitsOnceItCalms()
    {
        AudioRoom r = Room(19027, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_jobs_theoretical_limits);
        var sm = r.In(() => Dm.@new<obj_machinery_power_supermatter_crystal_engine>(locate(6, 6, 1)));
        r.In(() => { LAZYADD(ref sm.saviors, WEAKREF(bob)); return sm.process_atmos(); });
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Null(r.In(() => sm.saviors));
        Assert.Equal(1, Unlocks(r, feed, award));
    }

    [Fact]
    public void MafiaAwardsTheRolesBody()
    {
        AudioRoom r = Room(19028, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_mafia_universally_hated);
        r.In(() =>
        {
            var game = Dm.@new<datum_mafia_controller>();
            var role = Dm.@new<datum_mafia_role>(game);
            role.body = bob;
            game.award_role(award, role);
            return 0;
        });
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
    }

    [Fact]
    public void ABoulderCarriedFromLavalandToTheEvacuationAreaIsSisyphus()
    {
        AudioRoom r = Room(19029, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_sisyphus);
        // a boulder picked up outside lavaland loses its awarder
        var station = r.In(() => Dm.@new<obj_item_boulder>(bob.loc));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(station)));
        Assert.Null(r.In(() => station.GetComponent(typeof(datum_component_sisyphus_awarder))));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(station)));

        r.In(() =>
        {
            var lavaland = Dm.@new<area_lavaland_surface>();
            var evac = Dm.@new<area_centcom_central_command_areas_evacuation>();
            foreach (turf t in Dm.each<turf>(block(2, 2, 1, 4, 7, 1)))
                t.change_area((area)t.loc, lavaland);
            foreach (turf t in Dm.each<turf>(block(5, 2, 1, 7, 7, 1)))
                t.change_area((area)t.loc, evac);
            return 0;
        });
        var boulder = r.In(() => Dm.@new<obj_item_boulder>(bob.loc));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(boulder)));
        Assert.NotNull(r.In(() => boulder.GetComponent(typeof(datum_component_sisyphus_awarder))));
        Assert.False(Has(r, bob, award));
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(5, 4, 1))));
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
        Assert.Null(r.In(() => boulder.GetComponent(typeof(datum_component_sisyphus_awarder))));
    }

    [Fact]
    public void AHighFiveTakenOffAShockingHandIsASpicyHandshake()
    {
        AudioRoom r = Room(19030, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human ann = r.Join(4, 5, "Ann");
        Type award = typeof(datum_award_achievement_misc_spicy_handshake);
        r.In(() =>
        {
            var spell = Dm.@new<datum_action_cooldown_spell_touch_shock>(bob);
            Waiting.NoSleep(spell.Grant(bob));
            Waiting.NoSleep(spell.create_hand(bob));
            // offered to oneself, the hand can't hit: no award
            spell.on_hand_taken(spell.attached_hand as obj_item, bob, bob);
            Assert.False(Dm.truthy(bob.client.get_award_status(award)));
            return spell.on_hand_taken(spell.attached_hand as obj_item, bob, ann);
        });
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.False(Has(r, ann, award));
        Assert.Equal(1, Unlocks(r, feed, award));
    }

    [Fact]
    public void ExaminingAnAscendedCleanbotIsCleanboss()
    {
        AudioRoom r = Room(19031, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_cleanboss);
        var bot = r.In(() => Dm.@new<mob_living_basic_bot_cleanbot>(locate(4, 5, 1)));
        r.In(() => Waiting.NoSleep(bot.examine(bob)));
        Assert.False(Has(r, bob, award));
        r.In(() => { bot.ascended = TRUE; return Waiting.NoSleep(bot.examine(bob)); });
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void CayenneGetsTheDiskAwardOnlyForTheRealDisk()
    {
        AudioRoom r = Room(19032, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_cayenne_disk);
        var cayenne = r.In(() => Dm.@new<mob_living_basic_carp_pet_cayenne>(locate(5, 5, 1)));
        r.In(() => Waiting.NoSleep(bob.mind.transfer_to(cayenne)));
        r.In(() => { cayenne.got_disk(Dm.@new<obj_item_disk_nuclear_fake>(cayenne.loc)); return 0; });
        Assert.False(Has(r, cayenne, award));
        r.In(() => { cayenne.got_disk(Dm.@new<obj_item_disk_nuclear>(cayenne.loc)); return 0; });
        r.Step();
        Assert.True(Has(r, cayenne, award));
        Assert.Equal(1, Unlocks(r, feed, award));
    }

    [Fact]
    public void OnlyAPillThatCountsRaisesTheMaintenancePillScore()
    {
        AudioRoom r = Room(19033, out _);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_score_maintenance_pill);
        float Eat(bool counts)
        {
            r.In(() =>
            {
                var pill = Dm.@new<obj_item_reagent_containers_applicator_pill_maintenance_achievement>(bob.loc);
                pill.count_towards_achievement = counts ? TRUE : FALSE;
                return Waiting.NoSleep(pill.on_consumption(bob, bob));
            });
            return r.In(() => Dm.num(bob.client.get_award_status(award)));
        }
        Assert.Equal(1f, Eat(true));
        Assert.Equal(1f, Eat(false));
        Assert.Equal(2f, Eat(true));
    }

    [Fact]
    public void TheThirtySixthWitnessedDeathIsDesensitized()
    {
        AudioRoom r = Room(19034, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_desensitized);
        var dead = r.In(() => Dm.@new<mob_living_carbon_human>(locate(6, 6, 1)));
        r.In(() => { for (int i = 0; i < 35; i++) bob.mind.witnessed_death(dead); return 0; });
        Assert.False(Has(r, bob, award));
        r.In(() => { bob.mind.witnessed_death(dead); return 0; });
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ARiggedPdaExplodingInItsReadersHandsIsClickbait()
    {
        AudioRoom r = Room(19035, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_clickbait);
        var pda = r.In(() => Dm.@new<obj_item_modular_computer_pda>(bob.loc));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(pda)));
        Assert.False(Has(r, bob, award));
        r.In(() => Waiting.Detach(pda.explode(bob, null)));
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACowboysTableSlamYellsAndGivesHotDamn()
    {
        AudioRoom r = Room(19036, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_achievement_misc_hot_damn);
        var boots = r.In(() => Dm.@new<obj_item_clothing_shoes_cowboy>(bob.loc));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_or_del(boots, ITEM_SLOT_FEET)))));
        r.In(() => { bob.SEND_SIGNAL(COMSIG_LIVING_SLAM_TABLE, Dm.list(bob, null)); return 0; });
        r.Step();
        Assert.True(Has(r, bob, award));
        Assert.Equal(1, Unlocks(r, feed, award));
        Assert.Contains(feed.Chat, c => c.Html.Contains("Hot damn!") || c.Html.Contains("Hoo-wee!") || c.Html.Contains("Got-dang!"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void OnlyANaturalMeteorGivesItsExamineAndPunchAwards()
    {
        AudioRoom r = Room(19037, out AchievementsTests.Feed feed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type examine = typeof(datum_award_achievement_misc_meteor_examine), punch = typeof(datum_award_achievement_misc_meteor_punch);
        r.In(() =>
        {
            var admin_spawned = Dm.@new<obj_effect_meteor_dust>(locate(1, 1, 1), locate(9, 9, 1));
            admin_spawned.flags_1 = Dm.num(Dm.bitor(admin_spawned.flags_1, ADMIN_SPAWNED_1));
            Waiting.NoSleep(admin_spawned.examine(bob));
            var changeling = Dm.@new<obj_effect_meteor_meaty_changeling>(locate(1, 9, 1), locate(9, 1, 1));
            Waiting.NoSleep(changeling.examine(bob));
            var sand = Dm.@new<obj_effect_meteor_sand>(locate(9, 1, 1), locate(1, 9, 1));
            ((datum_component_meteor_combat)sand.GetComponent(typeof(datum_component_meteor_combat))).check_punch_award(bob);
            qdel(admin_spawned);
            qdel(changeling);
            qdel(sand);
        });
        Assert.False(Has(r, bob, examine));
        Assert.False(Has(r, bob, punch));
        r.In(() =>
        {
            var dust = Dm.@new<obj_effect_meteor_dust>(locate(9, 9, 1), locate(1, 1, 1));
            Waiting.NoSleep(dust.examine(bob));
            ((datum_component_meteor_combat)dust.GetComponent(typeof(datum_component_meteor_combat))).check_punch_award(bob);
            qdel(dust);
        });
        r.Step();
        Assert.True(Has(r, bob, examine));
        Assert.True(Has(r, bob, punch));
        Assert.Equal(1, Unlocks(r, feed, examine));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void OnlyALiveCatchThatCountsJoinsTheFishCatalog()
    {
        AudioRoom r = Room(19038, out _);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        Type award = typeof(datum_award_score_progress_fish);
        var toilet = r.In(() => Dm.@new<obj_structure_toilet>(locate(6, 4, 1)));
        r.In(() => Waiting.NoSleep(toilet.AddComponent(typeof(datum_component_fishing_spot), GLOB.preset_fish_sources[typeof(datum_fish_source_toilet)])));
        var rod = r.In(() => Dm.@new<obj_item_fishing_rod>(bob.loc));
        string fish_id = r.In(() => Dm.str(Dm.initial(typeof(obj_item_fish_sludgefish), (obj_item_fish p) => p.fish_id)));
        List<string> Catalog() => r.In(() => Dm.each(bob.client.get_award_status(award) as DmList).Select(o => Dm.str(o)).ToList());
        void Catch(Func<object> reward) => r.In(() =>
        {
            var challenge = Dm.@new<datum_fishing_challenge>(toilet.GetComponent(typeof(datum_component_fishing_spot)), rod, bob);
            challenge.reward_path = reward();
            challenge.complete(TRUE);
        });
        Catch(() =>
        {
            var aquarium_fish = Dm.@new<obj_item_fish_sludgefish>(bob.loc);
            ADD_TRAIT(aquarium_fish, TRAIT_NO_FISHING_ACHIEVEMENT, TRAIT_GENERIC);
            return aquarium_fish;
        });
        Assert.DoesNotContain(fish_id, Catalog());
        Catch(() => typeof(obj_item_fish_sludgefish));
        Assert.Contains(fish_id, Catalog());
        r.AssertNoRuntimes();
    }
}
