using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tools;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>Counts the overlay light signals of a light and of the mob that holds it.</summary>
public class datum_world_effects_light_probe : datum
{
    public int Applied, HolderApplied, Removed, HolderRemoved;
    public object LastMask;

    [SignalHandler]
    public virtual void on_applied(datum source = null, object mask = null, object cone = null, object holder = null) => Applied++;

    [SignalHandler]
    public virtual void on_holder_applied(datum source = null, object mask = null, object cone = null, object light = null)
    {
        HolderApplied++;
        LastMask = mask;
    }

    [SignalHandler]
    public virtual void on_removed(datum source = null, object holder = null) => Removed++;

    [SignalHandler]
    public virtual void on_holder_removed(datum source = null, object light = null) => HolderRemoved++;
}

/// <summary>
/// The world and effects left over by their systems: an alternate appearance's copy of its target's overlays and its ghost version
/// (alternate_appearance.dm:117,126,159), the dimensional anomaly's disco floor and food materials (anomalies_dimensional_themes.dm:39,
/// :232, :446), the pyroclastic anomaly's slime and the ghost who plays it (anomalies_pyroclastic.dm:43,50), mother's leash and the fake
/// shuttle alert (mother.dm:22, station_message.dm:32), the overlay light's signals (overlay_lighting.dm:224,241) and the detective
/// scanner's note on a transforming item (transforming.dm:169).
/// </summary>
public class WorldEffectsLeftoverTests
{
    private const int Second = 20;

    /// <summary>A player who joins on (x, y) and ghosts: their client is on the observer.</summary>
    private static mob_dead_observer Ghost(AudioRoom r, int x, int y, string key)
    {
        mob_living_carbon_human body = r.Join(x, y, key);
        client player = body.client;
        r.In(() => body.ghostize(TRUE));
        r.Step(2);
        return Assert.IsType<mob_dead_observer>(player.mob);
    }

    private static bool Sees(AudioRoom r, mob who, image img) => r.In(() => Dm.@in(img, who.client.images));

    [Fact]
    public void AnAppearanceShownToTheLivingCopiesItsTargetsOverlaysAndShowsTheGhostsAHalfTransparentVersion()
    {
        var r = new AudioRoom(11, 9, seed: 17015);
        mob_living_carbon_human bob = r.Join(3, 3, "Bob");
        mob_dead_observer gina = Ghost(r, 8, 3, "Gina");
        obj_item_crowbar target = Place<obj_item_crowbar>(r, 5, 5);
        r.In(() => target.add_overlay(Dm.image(icon: "icons/effects/effects.dmi", icon_state: "shield")));
        r.Step(2);

        var hud = r.In(() => (datum_atom_hud_alternate_appearance_basic_everyone)target.add_alt_appearance(
            typeof(datum_atom_hud_alternate_appearance_basic_everyone), "disguise",
            Dm.image(icon: "icons/obj/toys/toy.dmi", loc: target, icon_state: "cardboard_cutout"), AA_MATCH_TARGET_OVERLAYS));
        image look = r.In(() => (image)target.hud_list["disguise"]);
        Assert.Equal(1, r.In(() => look.overlays.Count));

        // the ghost version: the same icon at half alpha, not an override, seen by the ghost alone; the living see the true disguise
        datum_atom_hud_alternate_appearance_basic_observers ghosts = hud.ghost_appearance;
        Assert.NotNull(ghosts);
        image ghostLook = r.In(() => (image)target.hud_list["disguise_observer"]);
        Assert.Equal(128f, ghostLook.alpha);
        Assert.Equal(0f, ghostLook.@override);
        Assert.Equal("cardboard_cutout", ghostLook.icon_state);
        Assert.True(Sees(r, gina, ghostLook));
        Assert.False(Sees(r, gina, look));
        Assert.True(Sees(r, bob, look));
        Assert.False(Sees(r, bob, ghostLook));

        // a later copy replaces the overlays
        r.In(() => hud.copy_overlays(bob, TRUE));
        Assert.Equal(r.In(() => bob.overlays.Count), r.In(() => look.overlays.Count));

        r.In(() => target.remove_alt_appearance("disguise"));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(ghosts)));
        Assert.False(Sees(r, gina, ghostLook));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDiscoThemeLaysLightFloorsOfARandomColourAndTheMeatThemeAMeatFloor()
    {
        var r = new AudioRoom(11, 9, seed: 17016);
        r.In(() =>
        {
            Waiting.NoSleep(locate(4, 4, 1).ChangeTurf(typeof(turf_open_floor_iron)));
            Waiting.NoSleep(locate(6, 4, 1).ChangeTurf(typeof(turf_open_floor_iron)));
        });
        r.Step(2);

        var disco = r.In(() => Dm.@new<datum_dimension_theme_disco>());
        r.In(() => Waiting.NoSleep(disco.apply_theme(locate(4, 4, 1))));
        var floor = Assert.IsType<turf_open_floor_light>(r.In(() => locate(4, 4, 1)));
        Assert.Contains(floor.currentcolor, r.In(() => Dm.each(turf_open_floor_light.coloredlights).Select(c => Dm.str(c)).ToList()));
        Assert.Equal(floor.currentcolor, r.In(() => Dm.str(floor.light_color)));

        var meat = r.In(() => Dm.@new<datum_dimension_theme_meat>());
        var meatMaterial = r.In(() => (datum_material)Waiting.NoSleep(SSmaterials.get_material(typeof(datum_material_meat))));
        Assert.Equal(meatMaterial.color, meat.window_colour);
        r.In(() => Waiting.NoSleep(meat.apply_theme(locate(6, 4, 1))));
        var meatFloor = Assert.IsType<turf_open_floor_material>(r.In(() => locate(6, 4, 1)));
        Assert.True(r.In(() => Dm.each(meatFloor.custom_materials).Any(m => m is datum_material_meat)), "the floor is made of meat");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APyroclasticAnomalyLeavesAnEnragedSlimeAndTheGhostWhoSignedUpPlaysIt()
    {
        var r = new AudioRoom(11, 9, seed: 17017);
        mob_dead_observer gina = Ghost(r, 8, 2, "Gina");
        var pyro = r.In(() => Dm.@new<obj_effect_anomaly_pyro>(locate(4, 4, 1)));
        r.In(() => pyro.immortal = TRUE);
        r.Step(2);

        // with nobody to play it, the slime is an adult red or orange one, rabid
        r.In(() => Waiting.Detach(pyro.makepyroslime()));
        r.Step(2);
        mob_living_basic_slime wild = r.In(() => Dm.each<mob_living_basic_slime>(get_turf(pyro)).Single());
        Assert.Equal(SLIME_LIFE_STAGE_ADULT, wild.life_stage);
        Assert.True(wild.slime_type is datum_slime_type_red or datum_slime_type_orange);
        Assert.True(r.In(() => Dm.truthy((wild.ai_controller as datum_ai_controller).blackboard[BB_SLIME_RABID])));
        r.In(() => qdel(wild));

        // the poll offers the slime to the ghosts; the one who signs up becomes it, with the pyroclastic slime's antagonist datum
        r.In(() => Waiting.Detach(pyro.start_poll()));
        r.Step(2);
        datum_candidate_poll poll = r.In(() => Dm.each<datum_candidate_poll>(SSpolling.currently_polling).Single());
        Assert.Equal("pyroclastic anomaly slime", r.In(() => Dm.str(poll.role)));
        r.In(() => poll.sign_up(gina, TRUE));
        r.Step(11 * Second);
        Assert.Same(gina, pyro.chosen_one);

        r.In(() => Waiting.Detach(pyro.makepyroslime()));
        r.Step(2);
        mob_living_basic_slime played = r.In(() => Dm.each<mob_living_basic_slime>(get_turf(pyro)).Single());
        Assert.Equal("Gina", played.key);
        Assert.NotNull(r.In(() => played.mind.has_antag_datum(typeof(datum_antagonist_pyro_slime))));
        Assert.Null(pyro.chosen_one);
        r.AssertNoRuntimes();
    }

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Alice, mob_living_carbon_human Bob) HallucinationRoom(ulong seed)
    {
        var r = new AudioRoom(21, 13, seed: seed);
        r.In(() => TgStrings.Mount(DmWorldState.Of(r.World).Files, TgClone.Root)); // mother's lines
        r.In(() =>
        {
            for (int x = 2; x <= 19; x++)
                for (int y = 2; y <= 11; y++)
                    Waiting.NoSleep(locate(x, y, 1).ChangeTurf(typeof(turf_open_floor_iron), Dm.list(typeof(turf_open_space), typeof(turf_open_floor_plating))));
        });
        mob_living_carbon_human alice = r.Join(6, 6, "Alice");
        mob_living_carbon_human bob = r.Join(16, 6, "Bob");
        Feed feed = Listen(r);
        r.Step(Second);
        return (r, feed, alice, bob);
    }

    [Fact]
    public void MotherFollowsTheHallucinatorOnHerLeash()
    {
        var (r, _, alice, _) = HallucinationRoom(17018);
        var hallucination = r.In(() => Waiting.NoSleep(alice.cause_hallucination(typeof(datum_hallucination_your_mother), "test"))) as datum_hallucination_your_mother;
        Assert.NotNull(hallucination);
        var mother = hallucination.mother;
        var leash = r.In(() => mother.GetComponent(typeof(datum_component_leash)) as datum_component_leash);
        Assert.NotNull(leash);
        float reach = r.In(() => Dm.num(leash.distance));
        Assert.Equal(r.In(() => (float)get_dist(alice, mother)), reach);

        for (int i = 0; i < 6; i++)
        {
            r.In(() => Waiting.NoSleep(alice.forceMove(get_step(alice, EAST))));
            r.Step(5);
        }
        r.Step(Second);
        Assert.True(r.In(() => get_dist(alice, mother)) <= reach, "she keeps within her leash");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFakeShuttleAlertReachesTheHallucinatorAlone()
    {
        var (r, feed, alice, bob) = HallucinationRoom(17019);
        r.In(() => Waiting.NoSleep(alice.cause_hallucination(typeof(datum_hallucination_station_message_shuttle_dock), "test")));
        r.Step(2);
        bool To(object target, mob who) => target == who || target == r.In(() => who.client);
        Assert.Contains(feed.Chat, c => To(c.Target, alice) && c.Html.Contains("has docked with the station. You have"));
        Assert.Contains(feed.Chat, c => To(c.Target, alice) && c.Html.Contains("Emergency Shuttle Arrival"));
        Assert.DoesNotContain(feed.Chat, c => To(c.Target, bob) && c.Html.Contains("has docked with the station"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHeldLightTellsItselfAndItsHolderWhenItsLightIsShownAndHidden()
    {
        var r = new AudioRoom(11, 9, seed: 17020);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        obj_item_flashlight light = Place<obj_item_flashlight>(r, 4, 4);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_hands(light)))));
        var probe = r.In(() => Dm.@new<datum_world_effects_light_probe>());
        r.In(() =>
        {
            probe.RegisterSignal(light, COMSIG_ATOM_OVERLAY_LIGHT_APPLIED, nameof(datum_world_effects_light_probe.on_applied));
            probe.RegisterSignal(light, COMSIG_ATOM_OVERLAY_LIGHT_REMOVED, nameof(datum_world_effects_light_probe.on_removed));
            probe.RegisterSignal(bob, COMSIG_ATOM_HOLDER_OVERLAY_LIGHT_APPLIED, nameof(datum_world_effects_light_probe.on_holder_applied));
            probe.RegisterSignal(bob, COMSIG_ATOM_HOLDER_OVERLAY_LIGHT_REMOVED, nameof(datum_world_effects_light_probe.on_holder_removed));
        });

        r.In(() => Waiting.NoSleep(light.toggle_light(bob)));
        r.Step(2);
        // a change of range, power or colour hides the light and shows it again, as in tg: switched on, it ends shown once more than hidden
        Assert.True(probe.Applied >= 1);
        Assert.Equal(probe.Applied, probe.HolderApplied);
        Assert.Equal(probe.Applied - 1, probe.Removed);
        Assert.Equal(probe.Removed, probe.HolderRemoved);
        // a copy of the mask, so a listener cannot change the light's own
        var overlayLight = r.In(() => light.GetComponent(typeof(datum_component_overlay_lighting)) as datum_component_overlay_lighting);
        Assert.IsType<mutable_appearance>(probe.LastMask);
        Assert.NotSame(overlayLight.visible_mask, probe.LastMask);

        r.In(() => Waiting.NoSleep(light.toggle_light(bob)));
        r.Step(2);
        Assert.Equal(probe.Applied, probe.Removed);
        Assert.Equal(probe.Removed, probe.HolderRemoved);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDetectiveScannerNotesThatATransformingItemChangesState()
    {
        var r = new AudioRoom(11, 9, seed: 17021);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        obj_item_detective_scanner scanner = Place<obj_item_detective_scanner>(r, 4, 4);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_hands(scanner)))));
        obj_item_crowbar_power jaws = Place<obj_item_crowbar_power>(r, 5, 4);

        r.In(() => Waiting.Detach(scanner.safe_scan(bob, jaws)));
        r.Step(4 * Second);
        var log = r.In(() => Dm.each<datum_detective_scanner_log>(scanner.log_data).Last());
        string data = r.In(() => json_encode(Waiting.NoSleep(log.ui_data(bob))));
        Assert.Contains("Readings suggest some form of state changing.", data);
        Assert.Contains(DETSCAN_CATEGORY_NOTES, data);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesMadeLiveSpawnAndAreDestroyedCleanly()
    {
        var r = new AudioRoom(11, 9, seed: 17022);
        r.In(() =>
        {
            var antag = Dm.@new<datum_antagonist_pyro_slime>();
            var objective = Dm.@new<datum_objective_pyro_slime>();
            qdel(objective);
            qdel(antag);
        });
        r.Step(Second);
        r.AssertNoRuntimes();
    }
}
