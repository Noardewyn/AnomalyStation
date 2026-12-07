// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/conjure/simian.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/conjure/simian.dm:2
public partial class datum_action_cooldown_spell_conjure_simian : datum_action_cooldown_spell_conjure
{
    // tg: code/modules/spells/spell_types/conjure/simian.dm:27
    public override object Destroy(float? force = null)
    {
        var result = base.Destroy(force);
        QDEL_NULL(ref gorilla_transformation);
        return result;
    }

    // tg: code/modules/spells/spell_types/conjure/simian.dm:31
    public override async DmTask<object> level_spell(float? bypass_cap = null)
    {
        var result = await base.level_spell(bypass_cap);
        // DEVIATION(DV1027): a refused upgrade (at the cap) gives none of the spell's own extras; tg goes on after the refusal.
        if (!Dm.truthy(result))
            return result;
        summon_amount++;
        if (Dm.eq(spell_level, spell_max_level))
        {
            gorilla_transformation = Dm.@new<datum_action_cooldown_spell_shapeshift_gorilla>(owner);
            await gorilla_transformation.Grant(owner);
            spell_requirements = SPELL_REQUIRES_NO_ANTIMAGIC;
            to_chat(owner, span_notice(I18n.T("Your simian power has reached maximum capacity! You can now cast this spell naked, and have additionally been granted a gorilla transformation spell!")));
        }
        return result;
    }

    // tg: code/modules/spells/spell_types/conjure/simian.dm:40
    public override async DmTask<object> cast(atom cast_on = null)
    {
        var result = await base.cast(cast_on);
        if (cast_on is not mob_living cast_mob || Dm.truthy(cast_mob.has_faction(FACTION_MONKEY)))
            return result;

        cast_mob.add_faction(FACTION_MONKEY);
        _addtimer(Dm.@new<datum_callback>(this, nameof(remove_monky_faction), cast_mob), 1 * MINUTES);
        return result;
    }

    // tg: code/modules/spells/spell_types/conjure/simian.dm:50
    public virtual void remove_monky_faction(mob cast_mob = null) => cast_mob.remove_faction(FACTION_MONKEY);

    // tg: code/modules/spells/spell_types/conjure/simian.dm:53
    public override async DmTask post_summon(atom summoned_object = null, atom cast_on = null)
    {
        var alive_dude = (mob_living)summoned_object;
        alive_dude.add_faction(Dm.list(FACTION_MONKEY));
        if (HAS_TRAIT(alive_dude, TRAIT_LESSER_HUMANOID))
            await equip_monky((mob_living_carbon_human_species_monkey)alive_dude);
    }

    // tg: code/modules/spells/spell_types/conjure/simian.dm:63
    public virtual async DmTask equip_monky(mob_living_carbon_human_species_monkey summoned_monkey = null)
    {
        var monky_controller = (datum_ai_controller_monkey)summoned_monkey.ai_controller;
        monky_controller.set_trip_mode(mode: FALSE);
        await summoned_monkey.fully_replace_character_name(summoned_monkey.real_name, Dm.text("primal []", summoned_monkey.name));

        var monkey_gear_tier = (int)min(rand(0, 5) + (spell_level - 1), 5);
        obj_item weapon = null;
        if (monkey_gear_tier != 0)
        {
            var options = equip_monky__monky_weapon[monkey_gear_tier - 1];
            var weapon_type = (Type)pick(options[0], options[1]);
            weapon = (obj_item)Dm.@new(weapon_type, summoned_monkey);
            await summoned_monkey.equip_to_slot_or_del(weapon, ITEM_SLOT_HANDS);
        }
        if (weapon is obj_item_gun_syringe_blowgun blowgun)
        {
            var dart = Dm.@new<obj_item_reagent_containers_syringe_crude_tribal>(summoned_monkey);
            await blowgun.attempt_insert_syringe(summoned_monkey, dart);
        }
        if (weapon is obj_item_spear or obj_item_fireaxe)
            await weapon.attack_self(summoned_monkey);

        var stylish_monkey_hat = monkey_gear_tier == 0 ? null : equip_monky__monky_hats[Math.Min(monkey_gear_tier, equip_monky__monky_hats.Length) - 1];
        if (stylish_monkey_hat != null)
            await summoned_monkey.equip_to_slot_or_del((obj_item)Dm.@new(stylish_monkey_hat, summoned_monkey), ITEM_SLOT_HEAD);
    }

    // tg: code/modules/spells/spell_types/conjure/simian.dm:75  (proc-level var/static in equip_monky, translation-rules 10.6)
    private static Type[][] equip_monky__monky_weapon => TgState.Current.datum_action_cooldown_spell_conjure_simian__equip_monky__monky_weapon;

    // tg: code/modules/spells/spell_types/conjure/simian.dm:102  (proc-level var/static in equip_monky, translation-rules 10.6)
    private static Type[] equip_monky__monky_hats => TgState.Current.datum_action_cooldown_spell_conjure_simian__equip_monky__monky_hats;
}

public sealed partial class TgState
{
    // tg: code/modules/spells/spell_types/conjure/simian.dm:75
    internal Type[][] datum_action_cooldown_spell_conjure_simian__equip_monky__monky_weapon =
    [
        [typeof(obj_item_food_grown_banana), typeof(obj_item_grown_bananapeel)],
        [typeof(obj_item_tailclub), typeof(obj_item_knife_combat_bone)],
        [typeof(obj_item_shovel_serrated), typeof(obj_item_spear_bamboospear)],
        [typeof(obj_item_spear_bonespear), typeof(obj_item_fireaxe_boneaxe)],
        [typeof(obj_item_gun_syringe_blowgun), typeof(obj_item_gun_ballistic_revolver)],
    ];

    // tg: code/modules/spells/spell_types/conjure/simian.dm:102
    internal Type[] datum_action_cooldown_spell_conjure_simian__equip_monky__monky_hats =
    [
        null,
        typeof(obj_item_clothing_head_costume_garland),
        typeof(obj_item_clothing_head_helmet_durathread),
        typeof(obj_item_clothing_head_helmet_skull),
    ];
}
