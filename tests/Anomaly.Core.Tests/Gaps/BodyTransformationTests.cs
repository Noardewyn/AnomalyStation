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
/// The body's transformations and species changes: the instability meltdowns that turn a body into a corgi or a crab, pour the
/// advanced mutation toxin into it or make it vomit an organ that may come alive; an item, a gun and a limb animated into
/// mimics; the plasma fist's apotheosis turning its user into a plasmaman; the replica pod growing a pod person; the monkey
/// species carrying the monkey mutation; radiation's random mutation.
/// </summary>
public class BodyTransformationTests
{
    private static string Diag(AudioRoom r, Feed feed) =>
        "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static T Meltdown<T>(AudioRoom r, mob_living_carbon_human victim) where T : datum_instability_meltdown =>
        r.In(() =>
        {
            var meltdown = Dm.@new<T>();
            Waiting.Detach(meltdown.meltdown(victim));
            return meltdown;
        });

    private static List<T> On<T>(AudioRoom r, int x, int y) where T : atom =>
        r.In(() => Dm.each<T>((locate(x, y, 1) as turf).contents).ToList());

    [Fact]
    public void CorgiMeltdownTurnsThePlayerIntoACorgi()
    {
        var r = new AudioRoom(7, 7, seed: 16601);
        Feed feed = Listen(r);
        mob_living_carbon_human victim = r.Join(3, 3, "Corgi");
        r.Step(2);
        object key = r.In(() => victim.key);
        var wrench = r.In(() =>
        {
            var w = Dm.@new<obj_item_wrench>(victim.loc);
            Waiting.NoSleep(victim.put_in_active_hand(w));
            return w;
        });
        Meltdown<datum_instability_meltdown_corgi>(r, victim);
        r.Step(2);

        var corgi = On<mob_living_basic_pet_dog_corgi>(r, 3, 3).Single();
        Assert.True(r.In(() => QDELETED(victim)), Diag(r, feed));
        Assert.Equal(key, r.In(() => corgi.key));
        Assert.NotNull(r.In(() => corgi.client));
        Assert.True(r.In(() => Dm.truthy(corgi.combat_mode)));
        Assert.True(feed.Any("You are now a Corgi. Yap Yap!"), Diag(r, feed));
        Assert.Same(r.In(() => locate(3, 3, 1)), r.In(() => wrench.loc)); // what the body held drops to its turf
        r.AssertNoRuntimes();
    }

    [Fact]
    public void CrabMeltdownTurnsABodyIntoACrab()
    {
        var r = new AudioRoom(7, 7, seed: 16602);
        Feed feed = Listen(r);
        mob_living_carbon_human victim = r.Join(3, 3, "Crab");
        r.Step(2);
        Meltdown<datum_instability_meltdown_crab>(r, victim);
        r.Step(2);

        var crab = On<mob_living_basic_crab>(r, 3, 3).Single();
        Assert.True(r.In(() => QDELETED(victim)));
        Assert.NotNull(r.In(() => crab.client));
        Assert.True(feed.Any("Your DNA mutates into the ultimate biological form!"), Diag(r, feed));
        Assert.True(feed.Any("You have evolved into a crab!"), Diag(r, feed));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void SlimeMeltdownPoursTheAdvancedMutationToxinIntoTheBlood()
    {
        var r = new AudioRoom(7, 7, seed: 16603);
        mob_living_carbon_human victim = r.Dummy(3, 3);
        r.Step(2);
        Meltdown<datum_instability_meltdown_slime>(r, victim);
        r.Step();
        Assert.Equal(10f, r.In(() => Dm.num(((datum_reagents)victim.reagents).get_reagent_amount(typeof(datum_reagent_aslimetoxin)))), 3);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void OrganVomitMeltdownThrowsUpAnInnerOrgan()
    {
        var r = new AudioRoom(7, 7, seed: 16604);
        mob_living_carbon_human victim = r.Dummy(3, 3);
        r.Step(2);
        int before = (int)r.In(() => victim.organs.len);
        Meltdown<datum_instability_meltdown_organ_vomit>(r, victim);
        r.Step(2);
        // the vomited organ lies on the floor, or inside the mimic it became (prob 20)
        int loose = On<obj_item_organ>(r, 3, 3).Count + On<mob_living_basic_mimic_copy>(r, 3, 3).Count;
        Assert.Equal(1, loose);
        r.AssertNoRuntimes();
        Assert.True(before > 0);
    }

    [Fact]
    public void AnimatedItemsGunsAndLimbsBecomeMimics()
    {
        var r = new AudioRoom(9, 7, seed: 16605);
        r.Step();
        var organ = r.In(() => Dm.@new<obj_item_organ_heart>(locate(2, 2, 1)));
        var gun = r.In(() => Dm.@new<obj_item_gun_ballistic_automatic_pistol>(locate(4, 2, 1)));
        var arm = r.In(() => Dm.@new<obj_item_bodypart_arm_left>(locate(6, 2, 1)));
        var leg = r.In(() => Dm.@new<obj_item_bodypart_leg_left>(locate(6, 4, 1)));
        var head = r.In(() => Dm.@new<obj_item_bodypart_head>(locate(4, 4, 1)));
        r.Step();

        var organMimic = r.In(() => Waiting.NoSleep(organ.animate_atom_living()) as mob_living_basic_mimic_copy);
        var gunMimic = r.In(() => Waiting.NoSleep(gun.animate_atom_living()) as mob_living_basic_mimic_copy);
        var armMimic = r.In(() => Waiting.NoSleep(arm.animate_atom_living()) as mob_living_basic);
        var legMimic = r.In(() => Waiting.NoSleep(leg.animate_atom_living()) as mob_living_basic);
        var headMimic = r.In(() => Waiting.NoSleep(head.animate_atom_living()) as mob_living_basic);
        r.Step();

        Assert.NotNull(organMimic);
        Assert.Same(organMimic, r.In(() => organ.loc));
        Assert.IsType<mob_living_basic_mimic_copy_ranged>(gunMimic);
        Assert.Same(gunMimic, r.In(() => gun.loc));
        Assert.Equal("punch", r.In(() => armMimic.attack_verb_simple));
        Assert.Equal("kick", r.In(() => legMimic.attack_verb_simple));
        Assert.Equal("bite", r.In(() => headMimic.attack_verb_simple));
        Assert.Equal(ATTACK_EFFECT_BITE, r.In(() => headMimic.attack_vis_effect));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ApotheosisMakesThePlasmaFistUserAPlasmaman()
    {
        var r = new AudioRoom(9, 9, seed: 16606);
        mob_living_carbon_human user = r.Dummy(4, 4);
        r.Step(2);
        r.In(() => Waiting.Detach(Dm.@new<datum_martial_art_plasma_fist>().Apotheosis(user, user)));
        r.Step();
        Assert.IsType<datum_species_plasmaman>(r.In(() => user.dna.species)); // the bomb-immune body stands until the art's end
        Assert.True(r.In(() => HAS_TRAIT(user, TRAIT_BOMBIMMUNE)));
    }

    [Fact]
    public void ReplicaPodGrowsAPodPersonForTheDeadPlayer()
    {
        var r = new AudioRoom(9, 7, seed: 16607);
        Feed feed = Listen(r);
        r.In(() => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_revival_pod_plants), TRUE)));
        mob_living_carbon_human donor = r.Join(2, 2, "Donor");
        mob_living_carbon_human gardener = r.Dummy(5, 3);
        var tray = r.In(() => Dm.@new<obj_machinery_hydroponics_constructable>(locate(4, 3, 1)));
        r.Step(2);
        var seed = r.In(() =>
        {
            var pod = Dm.@new<obj_item_seeds_replicapod>(tray);
            DmList blood = Waiting.NoSleep(donor.get_blood_data()) as DmList;
            pod.mind = donor.mind;
            pod.ckey = donor.ckey;
            pod.realName = donor.real_name;
            pod.blood_gender = donor.gender;
            pod.blood_type = blood[BLOOD_DATA_TYPE];
            pod.features = blood["features"] as DmList;
            pod.factions = blood["factions"];
            pod.quirks = blood["quirks"] as DmList;
            pod.contains_sample = TRUE;
            tray.myseed = pod;
            Waiting.NoSleep(donor.death());
            return pod;
        });
        r.Step(2);
        r.In(() => Waiting.Detach(seed.harvest(gardener)));
        r.Step(2);

        var podman = On<mob_living_carbon_human>(r, 4, 3).Single();
        Assert.IsType<datum_species_pod>(r.In(() => podman.dna.species));
        Assert.Equal(r.In(() => donor.real_name), r.In(() => podman.real_name));
        Assert.True(r.In(() => podman.client) != null, r.In(() => $"podman key {podman.key} ckey {podman.ckey}; donor key {donor.key} client {donor.client != null} stat {donor.stat}; mind current {donor.mind?.current?.GetType().Name} mind key {donor.mind?.key}; ghosts {Dm.each<mob_dead_observer>().Count()}") + Diag(r, feed));
        var bloodType = r.In(() => podman.dna.blood_type as datum_blood_type_random_chemical);
        Assert.True(bloodType != null, r.In(() => $"blood type {podman.dna.blood_type?.GetType().Name} {podman.dna.blood_type?.id}; ") + Diag(r, feed));
        Assert.Equal(typeof(datum_reagent_water), r.In(() => bloodType.reagent_type)); // the replica pod's seed adds no reagent
        Assert.Same(bloodType, r.In(() => get_blood_type(typeof(datum_reagent_water))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void MonkeysCarryTheMonkeyMutationAndLoseItWithTheSpecies()
    {
        var r = new AudioRoom(7, 7, seed: 16608);
        var monkey = r.In(() => Dm.@new<mob_living_carbon_human_species_monkey>(locate(3, 3, 1)));
        r.Step(2);
        Assert.NotNull(r.In(() => monkey.dna.get_mutation(typeof(datum_mutation_race))));
        r.In(() => monkey.set_species(typeof(datum_species_human)));
        r.Step(30); // past a transformation's length: nothing turns it back
        Assert.Null(r.In(() => monkey.dna.get_mutation(typeof(datum_mutation_race))));
        Assert.IsType<datum_species_human>(r.In(() => monkey.dna.species));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void RadiationGivesARandomNegativeMutation()
    {
        var r = new AudioRoom(7, 7, seed: 16609);
        Feed feed = Listen(r);
        mob_living_carbon_human victim = r.Join(3, 3, "Rads");
        r.Step(2);
        float before = r.In(() => Dm.num(length(victim.dna.mutations)));
        r.In(() => Waiting.Detach(((datum_species)victim.dna.species).handle_radiation(victim, RAD_MOB_MUTATE + 1, 1000)));
        r.Step(2);
        Assert.True(feed.Any("You mutate!"), Diag(r, feed));
        Assert.True(r.In(() => Dm.num(length(victim.dna.mutations))) > before, Diag(r, feed));
    }

    [Fact]
    public void TheTypesMadeLiveAreMadeAndDestroyedCleanly()
    {
        var r = new AudioRoom(7, 7, seed: 16610);
        r.Step();
        foreach (Type type in new[] { typeof(mob_living_basic_pet_dog_corgi), typeof(mob_living_basic_crab), typeof(mob_living_carbon_human_species_monkey) })
        {
            atom made = r.In(() => (atom)Dm.@new(type, locate(3, 3, 1)));
            r.Step(2);
            Assert.False(r.In(() => InertSeam.IsInert(made)), type.Name);
            r.In(() => qdel(made));
            r.Step(2);
        }
        var chem = r.In(() => Dm.@new<datum_blood_type_random_chemical>(typeof(datum_reagent_consumable_nutriment)));
        Assert.Equal(typeof(datum_reagent_consumable_nutriment), r.In(() => chem.type_key()));
        Assert.Equal(r.In(() => Dm.initial(typeof(datum_reagent_consumable_nutriment), (datum_reagent p) => p.name)), r.In(() => chem.name));
        r.AssertNoRuntimes();
    }
}
