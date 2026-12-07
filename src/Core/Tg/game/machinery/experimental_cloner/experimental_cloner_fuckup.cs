// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the things that can go wrong with a clone made by the experimental cloner (a catgirl, a bald head, a brain trauma,
// scrambled organs, bad mutations, limbs of living flesh, a fly, a monkey, a skeleton, a heap of flesh). The var blocks are generated
// (CLONER_FAILURE_COMMON and CLONER_FAILURE_RARE are file-local #defines, only used in them).

/// Things we can do to mess up the clones
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:5
public partial class datum_experimental_cloner_fuckup : datum
{
    /// Can we actually mutate this thing?
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:9
    public virtual object is_valid(object species_type = null)
    {
        return TRUE;
    }

    /// What do we do to it
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:13
    public virtual async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await DmTask.CompletedTask;
        return;
    }

    /// What do we do after someone has taken over the mob
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:17
    public virtual async DmTask post_emerged(mob_living victim = null)
    {
        await DmTask.CompletedTask;
        return;
    }
}

/// Become cat
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:21
public partial class datum_experimental_cloner_fuckup_felinise : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:24
    public override object is_valid(object species_type = null)
    {
        return !ispath(species_type, typeof(datum_species_human_felinid));
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:27
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await DmTask.CompletedTask;
        if (Dm.truthy(is_species(victim, typeof(datum_species_human))))
            victim.set_species(typeof(datum_species_human_felinid));
        else // I think this is funnier
        {
            obj_item_organ_tail_cat new_tail = Dm.@new<obj_item_organ_tail_cat>(victim);
            obj_item_organ_ears_cat new_ears = Dm.@new<obj_item_organ_ears_cat>(victim);
            obj_item_organ_tongue_cat new_tongue = Dm.@new<obj_item_organ_tongue_cat>(victim);

            await new_tail.replace_into(victim);
            await new_ears.replace_into(victim);
            await new_tongue.replace_into(victim);
        }
    }
}

/// Bald
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:41
public partial class datum_experimental_cloner_fuckup_bald : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:44
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await DmTask.CompletedTask;
        victim.set_facial_hairstyle("Shaved", update: FALSE);
        victim.set_hairstyle("Bald", update: TRUE);
    }

    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:48
    public override object is_valid(object species_type = null)
    {
        if (!ispath(species_type))
            return null;
        datum_species proto_species = GLOB.species_prototypes[species_type] as datum_species;
        Type fucked_up_head = proto_species.bodypart_overrides[BODY_ZONE_HEAD] as Type;
        object head_flags = Dm.initial(fucked_up_head, "head_flags");

        return Dm.truthy(Dm.bitand(head_flags, HEAD_HAIR)) || Dm.truthy(Dm.bitand(head_flags, HEAD_FACIAL_HAIR));
    }
}

/// Give a brain trauma or two
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:57
public partial class datum_experimental_cloner_fuckup_brain_trauma : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:60
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await victim.gain_trauma_type();
        if (prob(50))
            return;
        await victim.gain_trauma_type();
    }
}

/// Roll the limb and organ dice a couple times
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:66
public partial class datum_experimental_cloner_fuckup_scramble : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:69
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await victim.bioscramble("your fucked up genes");
        if (prob(50))
            return;
        await victim.bioscramble("your fucked up genes");
        if (prob(75))
            return;
        await victim.bioscramble("your fucked up genes");
    }
}

/// Mess with the genes
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:79
public partial class datum_experimental_cloner_fuckup_mutate : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:82
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await victim.easy_random_mutate(NEGATIVE + MINOR_NEGATIVE);
        if (prob(50))
            return;
        await victim.easy_random_mutate(NEGATIVE + MINOR_NEGATIVE);
        if (prob(75))
            return;
        await victim.easy_random_mutate(NEGATIVE + MINOR_NEGATIVE);
    }
}

/// Makes your limbs mad at you
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:92
public partial class datum_experimental_cloner_fuckup_lively_flesh : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:95
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        DmList valid_zones = GLOB.limb_zones.Copy();
        for (float i = 1, i__end = rand(1, 3); i <= i__end; i++)
        {
            object target_zone = pick_n_take(valid_zones);

            Type part_type = null;
            switch (Dm.str(target_zone))
            {
                case BODY_ZONE_L_ARM:
                    part_type = typeof(obj_item_bodypart_arm_left_flesh);
                    break;
                case BODY_ZONE_R_ARM:
                    part_type = typeof(obj_item_bodypart_arm_right_flesh);
                    break;
                case BODY_ZONE_L_LEG:
                    part_type = typeof(obj_item_bodypart_leg_left_flesh);
                    break;
                case BODY_ZONE_R_LEG:
                    part_type = typeof(obj_item_bodypart_leg_right_flesh);
                    break;
            }

            obj_item_bodypart old_bodypart = victim.get_bodypart(Dm.str(target_zone)) as obj_item_bodypart;
            obj_item_bodypart new_bodypart = Dm.@new(part_type) as obj_item_bodypart;
            await new_bodypart.replace_limb(victim);
            qdel(old_bodypart);
        }
    }
}

/// Contaminated sample
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:119
public partial class datum_experimental_cloner_fuckup_fly_mishap : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:122
    public override async DmTask apply_to_mob(mob_living_carbon_human victim = null)
    {
        await DmTask.CompletedTask;
        victim.set_species(typeof(datum_species_fly));
    }
}

/// Return to monkey
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:126
public partial class datum_experimental_cloner_fuckup_monkey : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:129
    public override async DmTask post_emerged(mob_living victim = null)
    {
        await DmTask.CompletedTask;
        victim.visible_message(
            span_boldwarning(I18n.T("[]'s hair begins to grow rapidly!", victim)),
            span_boldwarning(I18n.T("As you emerge from the pod, all the hair on your body starts to grow!")));
        (victim as mob_living_carbon).monkeyize();
    }
}

/// No skin
// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:136
public partial class datum_experimental_cloner_fuckup_skeletised : datum_experimental_cloner_fuckup
{
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:139
    public override async DmTask post_emerged(mob_living victim = null)
    {
        await victim.emote("scream");
        victim.visible_message(
            span_boldwarning(I18n.T("[]'s flesh slithers off in a disgusting heap!", victim)),
            span_boldwarning(I18n.T("As you emerge from the pod, your skin slithers off onto the ground!")));
        victim.set_species(typeof(datum_species_skeleton));
        Dm.@new<obj_effect_gibspawner_human_bodypartless>(victim.drop_location(), victim);
    }
}

// tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:155
public partial class datum_experimental_cloner_fuckup_total_failure : datum_experimental_cloner_fuckup
{
    // tg defines this proc twice for the total failure; the later definition, below, replaces this one (so the psyker fuckup, whose
    // proc this really was meant to be, does nothing)
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:151
    public async DmTask post_emerged__d0(mob_living victim = null)
    {
        await (victim as mob_living_carbon_human).slow_psykerize();
    }

    /// Just fuck me up
    // tg: code/game/machinery/experimental_cloner/experimental_cloner_fuckup.dm:158
    public override async DmTask post_emerged(mob_living victim = null)
    {
        await victim.emote("scream");
        victim.visible_message(
            span_boldwarning(I18n.T("[] collapses bonelessly into a writhing heap of flesh!", victim)),
            span_boldwarning(I18n.T("As you emerge from the pod, your boneless flesh collapses into a writhing heap!")));
        mob_living_basic_fleshblob blob = Dm.@new<mob_living_basic_fleshblob>(victim.drop_location());
        blob.name = Dm.str(victim.real_name);
        blob.real_name = Dm.str(victim.real_name);
        if (victim.mind != null)
            await victim.mind.transfer_to(blob, TRUE);
        await victim.gib();
    }
}
