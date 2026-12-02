using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The creatures a player plays: a pAI card slotted into a bot (_bots.dm:697), a lightgeist that dies when its player ghosts
/// (lightgeist.dm:68), the butter bear, the cake cat and the bread dog crafted from a brain with a mind in it (on_craft_completion),
/// the regal rat tearing a poster down (poster_tearer.dm), a spider pulling a canister slowly (nerfed_pulling.dm) and a player
/// trooper's full auto (ranged_mob_full_auto.dm).
/// </summary>
public class PlayerCreatureTests
{
    private const int Second = 20;
    private const string MouseParams = "icon-x=16;icon-y=16;left=1;button=left";

    private static DmList LeftClick() => Dm.list(Dm.kv(LEFT_CLICK, "1"));

    private static T Quiet<T>(AudioRoom r, T pawn) where T : mob_living
    {
        r.In(() =>
        {
            if (pawn.ai_controller is datum_ai_controller controller)
                Waiting.NoSleep(controller.force_ai_off());
        });
        return pawn;
    }

    // the window of the newest tgui modal of this interface shown to the player
    private static string Modal(AudioRoom r, mob who, string iface)
    {
        r.Step(4);
        string window = null;
        foreach (TguiOutput o in Take(who))
        {
            if (o.Kind != TguiOutputKind.Message)
                continue;
            using JsonDocument doc = JsonDocument.Parse(o.Json);
            if (doc.RootElement.GetProperty("type").GetString() == "update" && InterfaceOf(doc.RootElement.GetProperty("payload")) == iface)
                window = o.WindowId;
        }
        Assert.NotNull(window);
        return window;
    }

    private static void Possess(AudioRoom r, mob_living_carbon_human body, mob_living creature)
    {
        datum_mind mind = r.In(() => body.mind);
        r.In(() => Waiting.NoSleep(mind.transfer_to(creature)));
        r.Step(2);
        Assert.Same(creature, r.In(() => mind.current));
    }

    [Fact]
    public void ABotTakesAPaiCardThroughItsOpenPanelAndEjectsIt()
    {
        var r = new AudioRoom(11, 9, seed: 16522);
        mob_living_carbon_human bob = r.Join(3, 5, "Bob");
        mob_living_carbon_human pip = r.Join(7, 5, "Pip");
        client pipClient = r.In(() => pip.client);
        r.In(() => (get_area(locate(5, 5, 1)) as area).requires_power = FALSE);
        r.In(() => Waiting.NoSleep(pip.make_pai(FALSE)));
        r.Step(2);
        var pai = Assert.IsType<mob_living_silicon_pai>(r.In(() => pipClient.mob));
        var card = Assert.IsType<obj_item_pai_card>(r.In(() => pai.loc));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(card)));
        var bot = r.In(() => Dm.@new<mob_living_basic_bot_cleanbot>(locate(4, 5, 1)));
        r.Step(Second);
        string botName = r.In(() => Dm.str(bot.name));
        string paiName = r.In(() => Dm.str(pai.name));

        r.In(() => Waiting.Detach(bot.insertpai(bob, card)));
        r.Step(2);
        Assert.Same(bob, r.In(() => card.loc)); // the panel is closed: "slot inaccessible!"

        r.In(() => bot.bot_access_flags = Dm.bitor(bot.bot_access_flags, BOT_COVER_MAINTS_OPEN));
        r.In(() => Waiting.Detach(bot.insertpai(bob, card)));
        r.Step(4);
        Assert.Same(bot, r.In(() => card.loc));
        Assert.Same(card, r.In(() => bot.paicard));
        Assert.Same(bot, r.In(() => pipClient.mob));
        Assert.Equal(paiName, r.In(() => Dm.str(bot.name)));

        r.In(() => Waiting.Detach(bot.ejectpai(bob)));
        r.Step(4);
        Assert.Null(r.In(() => bot.paicard));
        Assert.Same(r.In(() => bot.loc), r.In(() => card.loc));
        Assert.Same(pai, r.In(() => pipClient.mob));
        Assert.Null(r.In(() => bot.key));
        Assert.Equal(botName, r.In(() => Dm.str(bot.name)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APlayerLightgeistDiesWhenItsPlayerGhostsButNotWhenTheyStay()
    {
        var r = new AudioRoom(11, 9, seed: 16523);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        client player = r.In(() => bob.client);
        var geist = Quiet(r, r.In(() => Dm.@new<mob_living_basic_lightgeist>(locate(5, 4, 1))));
        r.Step(Second);
        Possess(r, bob, geist);

        r.In(() =>
        {
            World.Current.usr = geist;
            geist.ghost();
        });
        Act(r, geist, Modal(r, geist, "AlertModal"), "choose", ("choice", "Stay in Body"));
        r.Step(2);
        Assert.Same(geist, r.In(() => player.mob));
        Assert.NotEqual((float)DEAD, r.In(() => Dm.num(geist.stat)));

        r.In(() =>
        {
            World.Current.usr = geist;
            geist.ghost();
        });
        Act(r, geist, Modal(r, geist, "AlertModal"), "choose", ("choice", "Ghost"));
        r.Step(2);
        Assert.IsType<mob_dead_observer>(r.In(() => player.mob));
        Assert.Equal((float)DEAD, r.In(() => Dm.num(geist.stat)));
        r.AssertNoRuntimes();
    }

    public static IEnumerable<object[]> EdibleMobs() => new[]
    {
        new object[] { typeof(mob_living_basic_bear_butter), typeof(datum_crafting_recipe_food_butterbear), true, 16524UL },
        new object[] { typeof(mob_living_basic_pet_cat_cak), typeof(datum_crafting_recipe_food_cak), true, 16525UL },
        new object[] { typeof(mob_living_basic_pet_dog_breaddog), typeof(datum_crafting_recipe_food_breaddog), false, 16526UL },
    };

    // the butter bear and the cake cat pull their player in from the ghost (grab_ghost); the bread dog takes the mind, and its
    // player stays a ghost who may return to it (dog_subtypes.dm:104)
    [Theory]
    [MemberData(nameof(EdibleMobs))]
    public void AMobCraftedFromABrainWithAMindIsThatMindsAndMayBeRenamed(System.Type mobType, System.Type recipeType, bool grabsGhost, ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        mob_living_carbon_human victim = r.Join(6, 4, "Vic");
        client player = r.In(() => victim.client);
        datum_mind mind = r.In(() => victim.mind);
        var brain = r.In(() => (obj_item_organ_brain)victim.get_organ_slot(ORGAN_SLOT_BRAIN));
        r.In(() => DevCommands.Gib(victim, brain: true));
        r.Step(2);
        Assert.IsType<mob_dead_observer>(r.In(() => player.mob));
        Assert.Same(mind, r.In(() => brain.brainmob?.mind));

        var creature = Quiet(r, r.In(() => (mob_living)Dm.@new(mobType, locate(3, 4, 1))));
        var heart = r.In(() => Dm.@new<obj_item_organ_heart>(locate(3, 4, 1)));
        r.In(() => Waiting.NoSleep(brain.forceMove(locate(3, 4, 1))));
        r.Step(Second);
        r.In(() => Waiting.Detach(creature.on_craft_completion(Dm.list(brain, heart), (datum_crafting_recipe)Dm.@new(recipeType), null)));
        r.Step(4);

        Assert.Same(creature, r.In(() => brain.loc)); // a part of the recipe, kept inside
        Assert.Same(creature, r.In(() => mind.current));
        if (!grabsGhost)
        {
            Assert.IsType<mob_dead_observer>(r.In(() => player.mob));
            r.AssertNoRuntimes();
            return;
        }
        Assert.Same(creature, r.In(() => player.mob));
        Act(r, creature, Modal(r, creature, "TextInputModal"), "submit", ("entry", "Goldie"));
        r.Step(2);
        Assert.Equal("Goldie", r.In(() => Dm.str(creature.name)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ARegalRatTearsAPosterDown()
    {
        var r = new AudioRoom(11, 9, seed: 16527);
        var rat = Quiet(r, r.In(() => Dm.@new<mob_living_basic_regal_rat>(locate(4, 4, 1))));
        var poster = r.In(() => Dm.@new<obj_structure_sign_poster_official_here_for_your_safety>(locate(5, 4, 1)));
        r.Step(Second);

        r.In(() => Waiting.Detach(rat.UnarmedAttack(poster, TRUE, LeftClick())));
        r.Step(Second);
        Assert.False(r.In(() => QDELETED(poster)), "two seconds to tear it");
        r.Step(2 * Second);
        Assert.True(r.In(() => QDELETED(poster)));
        Assert.NotNull(r.In(() => Dm.locate<obj_structure_sign_poster_ripped>(locate(5, 4, 1))));
        r.AssertNoRuntimes();
    }

    // tg updates the pull slowdown when the puller moves (living.dm:1062) and when it lets go, not when it starts pulling a thing
    [Fact]
    public void ASpiderPullsACanisterSlowlyButNotACrate()
    {
        var r = new AudioRoom(11, 9, seed: 16528);
        var spider = Quiet(r, r.In(() => Dm.@new<mob_living_basic_spider_giant>(locate(6, 4, 1))));
        var canister = r.In(() => Dm.@new<obj_machinery_portable_atmospherics_canister>(locate(7, 4, 1)));
        var crate = r.In(() => Dm.@new<obj_structure_closet_crate>(locate(6, 5, 1)));
        r.Step(Second);

        r.In(() => Waiting.NoSleep(spider.start_pulling(canister)));
        Assert.Same(canister, r.In(() => spider.pulling));
        r.In(() => Waiting.NoSleep(spider.Move(locate(5, 4, 1), WEST)));
        Assert.NotNull(r.In(() => spider.has_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_pull))));
        r.In(() => Waiting.NoSleep(spider.stop_pulling()));
        Assert.Null(r.In(() => spider.has_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_pull))));

        r.In(() => Waiting.NoSleep(spider.start_pulling(crate)));
        Assert.Same(crate, r.In(() => spider.pulling));
        r.In(() => Waiting.NoSleep(spider.Move(locate(4, 4, 1), WEST)));
        Assert.Null(r.In(() => spider.has_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_pull))));
        r.In(() => Waiting.NoSleep(spider.stop_pulling()));

        r.In(() => Waiting.NoSleep(spider.PushAM(canister)));
        Assert.NotNull(r.In(() => spider.has_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_bump))));
        r.Step(2 * Second);
        Assert.Null(r.In(() => spider.has_movespeed_modifier(typeof(datum_movespeed_modifier_nerfed_bump)))); // a second later
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APlayerTrooperFiresFullAutoWhileTheButtonIsHeld()
    {
        var r = new AudioRoom(15, 9, seed: 16529);
        mob_living_carbon_human bob = r.Join(2, 4, "Bob");
        var trooper = Quiet(r, r.In(() => Dm.@new<mob_living_basic_trooper_syndicate_ranged>(locate(3, 4, 1))));
        r.Step(Second);
        Assert.NotNull(r.In(() => trooper.GetComponent(typeof(datum_component_ranged_mob_full_auto))));
        Possess(r, bob, trooper);
        client player = r.In(() => trooper.client);
        Assert.NotNull(player);
        turf far = r.In(() => (turf)locate(9, 4, 1)); // within the trooper's sight of 7 tiles (CAN_THEY_SEE)
        int Casings() => r.In(() => Enumerable.Range(1, 14).Sum(x => Dm.each<obj_item_ammo_casing>(locate(x, 4, 1)).Count()));

        r.In(() => player.click_intercept_time = 0);
        r.In(() => ClientSeam.MouseDown(player, far, MouseParams));
        r.Step(3 * Second);
        int held = Casings();
        var auto = r.In(() => (datum_component_ranged_mob_full_auto)trooper.GetComponent(typeof(datum_component_ranged_mob_full_auto)));
        Assert.True(held >= 2, r.In(() => $"{held} shots in three seconds of held fire; firing {auto.is_firing}, clicker {auto.clicker == player}, awaiting {auto.awaiting_status}, target {auto.target}"));

        r.In(() => ClientSeam.MouseUp(player, far, MouseParams));
        r.Step(2);
        int released = Casings();
        r.Step(2 * Second);
        Assert.Equal(released, Casings());
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesAreLiveAndLiveAndDieCleanly()
    {
        var r = new AudioRoom(11, 9, seed: 16530);
        foreach (System.Type t in new[] { typeof(datum_element_poster_tearer), typeof(datum_element_nerfed_pulling) })
            Assert.False(System.Attribute.IsDefined(t, typeof(DmInertAttribute), inherit: false), t.Name + " is inert");
        System.Type[] mobs =
        {
            typeof(mob_living_basic_lightgeist), typeof(mob_living_basic_regal_rat), typeof(mob_living_basic_spider_giant),
            typeof(mob_living_basic_bear_butter), typeof(mob_living_basic_pet_cat_cak), typeof(mob_living_basic_pet_dog_breaddog),
            typeof(mob_living_basic_trooper_syndicate_ranged), typeof(mob_living_basic_bot_cleanbot),
        };
        foreach (System.Type t in mobs)
        {
            var made = r.In(() => (mob_living)Dm.@new(t, locate(5, 4, 1)));
            r.Step(2);
            r.In(() => qdel(made));
            r.Step(2);
            Assert.True(r.In(() => QDELETED(made)), t.Name);
        }
        r.AssertNoRuntimes();
    }
}
