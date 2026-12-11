// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the ruins' and the academy's wizard, a basic mob dressed as one of five wizard corpses with a staff in hand, a
// targeted spell, a secondary spell and a blink its AI casts. Its AI controller and its two lesser spells (wizard_ai.dm,
// wizard_spells.dm) are data. The var blocks are generated.

// tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:1
public partial class mob_living_basic_wizard : mob_living_basic
{
    /// A list of possible wizard corpses, and therefore wizard outfits, to select from
    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:25  var/static/list/wizard_outfits (a type-level static, rules 10.6)
    public static ref DmList wizard_outfits => ref TgState.Current.mob_living_basic_wizard__wizard_outfits;

    /// List of possible targeted spells to pick from
    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:40  var/static/list/targeted_spell_list
    public static ref DmList targeted_spell_list => ref TgState.Current.mob_living_basic_wizard__targeted_spell_list;

    /// List of possible secondary spells to pick from
    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:48  var/static/list/secondary_spell_list
    public static ref DmList secondary_spell_list => ref TgState.Current.mob_living_basic_wizard__secondary_spell_list;

    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:55
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (selected_outfit == null)
            selected_outfit = pick_weight(wizard_outfits) as Type;
        apply_dynamic_human_appearance(this, mob_spawn_path: selected_outfit, r_hand: typeof(obj_item_staff));
        DmList remains = string_list(Dm.list(
            selected_outfit,
            typeof(obj_item_staff))) as DmList;
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), remains));
        Waiting.NoSleep(AddElement(typeof(datum_element_footstep), Dm.named("footstep_type", FOOTSTEP_MOB_SHOE)));

        if (targeted_spell_path == null)
            targeted_spell_path = pick(targeted_spell_list) as Type;
        if (secondary_spell_path == null)
            secondary_spell_path = pick(secondary_spell_list) as Type;

        var controller = (datum_ai_controller)ai_controller;

        datum_action_cooldown_spell targeted_spell = Dm.@new(targeted_spell_path, this) as datum_action_cooldown_spell;
        targeted_spell.spell_requirements = Dm.num(Dm.bitand(targeted_spell.spell_requirements, Dm.bitnot(Dm.bitor(Dm.bitor(SPELL_REQUIRES_HUMAN, SPELL_REQUIRES_WIZARD_GARB), SPELL_REQUIRES_MIND))));
        Waiting.NoSleep(targeted_spell.Grant(this));
        controller.set_blackboard_key(BB_WIZARD_TARGETED_SPELL, targeted_spell);

        datum_action_cooldown_spell secondary_spell = Dm.@new(secondary_spell_path, this) as datum_action_cooldown_spell;
        secondary_spell.spell_requirements = Dm.num(Dm.bitand(secondary_spell.spell_requirements, Dm.bitnot(Dm.bitor(Dm.bitor(SPELL_REQUIRES_HUMAN, SPELL_REQUIRES_WIZARD_GARB), SPELL_REQUIRES_MIND))));
        Waiting.NoSleep(secondary_spell.Grant(this));
        controller.set_blackboard_key(BB_WIZARD_SECONDARY_SPELL, secondary_spell);

        var blink_spell = Dm.@new<datum_action_cooldown_spell_teleport_radius_turf_blink_lesser>(this);
        Waiting.NoSleep(blink_spell.Grant(this));
        controller.set_blackboard_key(BB_WIZARD_BLINK_SPELL, blink_spell);
        return dot;
    }

    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:87
    public override object get_unconscious_appearance()
    {
        return get_generic_humanoid_static_appearance();
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:25  var/static/list/wizard_outfits
    internal DmList mob_living_basic_wizard__wizard_outfits = Dm.list(
        Dm.kv(typeof(obj_effect_mob_spawn_corpse_human_wizard), 5),
        Dm.kv(typeof(obj_effect_mob_spawn_corpse_human_wizard_red), 3),
        Dm.kv(typeof(obj_effect_mob_spawn_corpse_human_wizard_yellow), 3),
        Dm.kv(typeof(obj_effect_mob_spawn_corpse_human_wizard_black), 3),
        Dm.kv(typeof(obj_effect_mob_spawn_corpse_human_wizard_marisa), 1)
        //The tape wizard should go here, but its hat doesn't render correctly for some reason.
    );

    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:40  var/static/list/targeted_spell_list
    internal DmList mob_living_basic_wizard__targeted_spell_list = Dm.list(
        typeof(datum_action_cooldown_spell_pointed_projectile_fireball_lesser),
        typeof(datum_action_cooldown_spell_pointed_projectile_lightningbolt));

    // tg: code/modules/mob/living/basic/ruin_defender/wizard/wizard.dm:48  var/static/list/secondary_spell_list
    internal DmList mob_living_basic_wizard__secondary_spell_list = Dm.list(
        typeof(datum_action_cooldown_spell_aoe_magic_missile),
        typeof(datum_action_cooldown_spell_charged_beam_tesla),
        typeof(datum_action_cooldown_spell_aoe_repulse),
        typeof(datum_action_cooldown_spell_conjure_the_traps));
}
