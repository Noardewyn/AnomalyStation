// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/meateor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the meateor's paper, the perforated tiger cultist corpse, the ritual wine, the bloody, sloshing base, the flesh pod
// that hides an organ prize, the hollowed pod and the meaty eggs. The var blocks are generated.

/// Tiger cultist corpse but with an exit wound
// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:14
public partial class obj_effect_mob_spawn_corpse_human_tigercultist_perforated : obj_effect_mob_spawn_corpse_human_tigercultist
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:16
    public override void special(mob_living spawned_mob = null, mob mob_possessor = null, object apply_prefs = null)
    {
        base.special(spawned_mob, mob_possessor, apply_prefs);

        var spawned_human = (mob_living_carbon_human)spawned_mob;
        obj_item_bodypart_chest their_chest = spawned_human.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart_chest;
        if (their_chest == null)
            return;

        Waiting.NoSleep(spawned_human.cause_wound_of_type_and_severity(WOUND_PIERCE, their_chest, WOUND_SEVERITY_CRITICAL));
    }
}

/// Abstract holder object for shared behaviour
// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:42
public partial class obj_structure_meateor_fluff : obj_structure
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:46
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_bloody_spreader)));
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:50
    public override object play_attack_sound(object damage_amount = null, string damage_type = null, object damage_flag = null, params object[] __extra)
    {
        switch (damage_type)
        {
            case BRUTE:
                if (Dm.truthy(damage_amount))
                    playsound(loc as atom, Dm.resource("sound/effects/blob/attackblob.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
                else
                    playsound(loc as atom, Dm.resource("sound/effects/meatslap.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
                break;
            case BURN:
                playsound(loc as atom, Dm.resource("sound/effects/wounds/sizzle1.ogg"), vol: 100, vary: TRUE, pressure_affected: FALSE);
                break;
        }
        return null;
    }
}

/// A sort of loot box for organs, cut it open and find a prize
// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:62
public partial class obj_structure_meateor_fluff_flesh_pod : obj_structure_meateor_fluff
{
    /// Types of organ we can spawn
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:72  var/static/list/allowed_organs
    private static DmList allowed_organs => TgState.Current.obj_structure_meateor_fluff_flesh_pod__allowed_organs ??= Dm.list(
        Dm.kv(typeof(obj_item_organ_heart_gland_egg), 7),
        Dm.kv(typeof(obj_item_organ_heart_gland_plasma), 7),
        Dm.kv(typeof(obj_item_organ_alien_plasmavessel), 5),
        Dm.kv(typeof(obj_item_organ_heart_gland_chem), 5),
        Dm.kv(typeof(obj_item_organ_heart_gland_mindshock), 5),
        Dm.kv(typeof(obj_item_organ_heart_gland_spiderman), 5),
        Dm.kv(typeof(obj_item_organ_heart_gland_transform), 5),
        Dm.kv(typeof(obj_item_organ_heart_gland_slime), 4),
        Dm.kv(typeof(obj_item_organ_heart_gland_trauma), 4),
        Dm.kv(typeof(obj_item_organ_heart_carp), 3),
        Dm.kv(typeof(obj_item_organ_heart_rat), 3),
        Dm.kv(typeof(obj_item_organ_heart_gland_electric), 3),
        Dm.kv(typeof(obj_item_organ_monster_core_brimdust_sac), 3),
        Dm.kv(typeof(obj_item_organ_monster_core_regenerative_core), 3),
        Dm.kv(typeof(obj_item_organ_monster_core_rush_gland), 3),
        Dm.kv(typeof(obj_item_organ_tongue_carp), 3),
        Dm.kv(typeof(obj_item_organ_fangs_carp), 3),
        Dm.kv(typeof(obj_item_organ_alien_acid), 2),
        Dm.kv(typeof(obj_item_organ_alien_resinspinner), 2),
        Dm.kv(typeof(obj_item_organ_eyes_night_vision_goliath), 2),
        Dm.kv(typeof(obj_item_organ_eyes_night_vision_rat), 2),
        Dm.kv(typeof(obj_item_organ_heart_gland_ventcrawling), 1));

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:97
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        stored_organ = pick_weight(allowed_organs);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:101
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(Dm.bitand(tool.get_sharpness(), SHARP_EDGED)))
            return NONE;

        await cut_open(user);
        return ITEM_INTERACT_SUCCESS;
    }

    /// Cut the pod open and destroy it
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:108
    public virtual async DmTask cut_open(mob user = null)
    {
        balloon_alert(user, I18n.T("slicing..."));
        if (!Dm.truthy(await do_after(user, 3 * SECONDS, target: this)))
            return;
        await take_damage(max_integrity);
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:114
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        Dm.@new(stored_organ as Type, loc);
        Dm.@new<obj_effect_decal_cleanable_blood>(loc);
        Dm.@new<obj_structure_meateor_fluff_flesh_pod_open>(loc);
        playsound(loc as atom, Dm.resource("sound/effects/wounds/blood3.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
        await base.atom_destruction(damage_flag);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:72  var/static/list/allowed_organs
    internal DmList obj_structure_meateor_fluff_flesh_pod__allowed_organs;
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:120
public partial class obj_structure_meateor_fluff_flesh_pod_open : obj_structure_meateor_fluff
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:126
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        Dm.@new<obj_effect_gibspawner_human>(loc);
        await base.atom_destruction(damage_flag);
    }
}

/// Decorative fluff egg object
// tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:131
public partial class obj_structure_meateor_fluff_abandoned_headcrab_egg : obj_structure_meateor_fluff
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/meateor.dm:137
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        Dm.@new<obj_effect_decal_cleanable_blood_xeno>(loc);
        playsound(loc as atom, Dm.resource("sound/effects/footstep/gib_step.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
        await base.atom_destruction(damage_flag);
    }
}
