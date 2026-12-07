// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_action_cooldown_spell_conjure_item_clown_pockets : datum_action_cooldown_spell_conjure_item
{
    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:48
    public override async DmTask<object> before_cast(atom cast_on = null)
    {
        var result = await base.before_cast(cast_on);
        if (Dm.truthy(Dm.bitand(result, SPELL_CANCEL_CAST)))
            return result;
        casting = TRUE;
        cast_message(cast_on as mob);
        try
        {
            if (!Dm.truthy(await do_after(cast_on as atom_movable, cast_time, cast_on)))
            {
                cast_on.balloon_alert(cast_on as mob, I18n.T("interrupted!"));
                StartCooldown(2 * SECONDS);
                return Dm.bitor(result, SPELL_CANCEL_CAST);
            }
            return result;
        }
        finally
        {
            casting = FALSE;
        }
    }

    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:61
    public override object make_item(atom caster = null)
    {
        item_type = (Type)pick_weight(Dm.list(
            Dm.kv(typeof(obj_item_bikehorn), 5),
            Dm.kv(typeof(obj_item_food_pie_cream), 5),
            Dm.kv(typeof(obj_item_grown_bananapeel), 5),
            Dm.kv(typeof(obj_item_toy_balloon), 3),
            Dm.kv(typeof(obj_item_toy_snappop), 5),
            Dm.kv(typeof(obj_item_toy_waterballoon), 5),
            Dm.kv(typeof(obj_item_assembly_mousetrap), 3),
            Dm.kv(typeof(obj_item_bikehorn_airhorn), 2),
            Dm.kv(typeof(obj_item_reagent_containers_cup_soda_cans_canned_laughter), 2),
            Dm.kv(typeof(obj_item_soap), 2),
            Dm.kv(typeof(obj_item_stack_tile_fakeice_loaded), 2),
            Dm.kv(typeof(obj_item_stack_tile_fakepit_loaded), 2),
            Dm.kv(typeof(obj_item_stack_tile_fakespace_loaded), 2),
            Dm.kv(typeof(obj_item_storage_box_heretic_box), 2),
            Dm.kv(typeof(obj_item_toy_balloon_corgi), 2),
            Dm.kv(typeof(obj_item_toy_foamblade), 2),
            Dm.kv(typeof(obj_item_toy_gun), 2),
            Dm.kv(typeof(obj_item_toy_spinningtoy), 2),
            Dm.kv(typeof(obj_item_toy_spinningtoy_dark_matter), 1),
            Dm.kv(typeof(obj_item_bikehorn_golden), 1),
            Dm.kv(typeof(obj_item_dualsaber_toy), 1),
            Dm.kv(typeof(obj_item_restraints_legcuffs_beartrap), 1),
            Dm.kv(typeof(obj_item_toy_balloon_syndicate), 1),
            Dm.kv(typeof(obj_item_toy_balloon_arrest), 1),
            Dm.kv(typeof(obj_item_toy_crayon_spraycan_lubecan), 1),
            Dm.kv(typeof(obj_item_toy_dummy), 1)));
        return base.make_item(caster);
    }

    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:65
    public override void post_created(atom cast_on = null, atom created = null) =>
        cast_on.visible_message(span_notice(I18n.T("[] pulls out []!", cast_on, created)), span_notice(I18n.T("You pull out []!", created)));

    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:68
    public override async DmTask<object> can_cast_spell(float? feedback = null)
    {
        var result = await base.can_cast_spell(feedback);
        if (!Dm.truthy(result) || !Dm.truthy(casting))
            return result;
        if (Dm.truthy(feedback ?? TRUE))
            owner.balloon_alert(owner, I18n.T("can't rummage harder!"));
        return FALSE;
    }

    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:78
    public virtual void cast_message(mob caster) =>
        caster.visible_message(span_notice(I18n.T("[] reaches far deeper into [] pockets than you think should be possible and starts rummaging around for something.", caster, caster.p_their())),
            span_notice(I18n.T("You reach further down into your pockets than you ever have before and feel around for something.")));
}

public partial class datum_action_cooldown_spell_conjure_item_clown_pockets_enchantment : datum_action_cooldown_spell_conjure_item_clown_pockets
{
    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:87
    public override void cast_message(mob caster) =>
        caster.visible_message(span_notice(I18n.T("[] starts rummaging around in [] comically large pants.", caster, caster.p_their())),
            span_notice(I18n.T("You start rummaging around in your comically large pants.")));
}

public partial class obj_item_clothing_under_rank_civilian_clown_magic : obj_item_clothing_under_rank_civilian_clown
{
    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:95
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.Detach(add_item_action(Dm.@new<datum_action_cooldown_spell_conjure_item_clown_pockets_enchantment>(this)));
        return result;
    }
}

public partial class obj_item_clothing_under_plasmaman_clown_magic : obj_item_clothing_under_plasmaman_clown
{
    // tg: code/modules/antagonists/wizard/equipment/enchanted_clown_suit.dm:104
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.Detach(add_item_action(Dm.@new<datum_action_cooldown_spell_conjure_item_clown_pockets_enchantment>(this)));
        return result;
    }
}
