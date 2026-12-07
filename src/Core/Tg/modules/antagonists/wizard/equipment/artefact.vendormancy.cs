// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/artefact.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/artefact.dm:398
public partial class obj_item_runic_vendor_scepter : obj_item
{
    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:395  #define RUNIC_SCEPTER_MAX_CHARGES 3 (file-local, #undef at :520)
    private const int RUNIC_SCEPTER_MAX_CHARGES = 3;

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:426
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        RegisterSignal(this, COMSIG_ITEM_MAGICALLY_CHARGED, nameof(on_magic_charge));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:434
    public override DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null) =>
        ranged_interact_with_atom(interacting_with, user, modifiers);

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:437
    public override async DmTask<object> ranged_interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (Dm.truthy(scepter_is_busy_recharging))
        {
            user.balloon_alert(user, I18n.T("busy!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (!Dm.truthy(check_allowed_items(interacting_with, not_inside: TRUE)))
            return NONE;
        var tile = get_turf(interacting_with);
        var vendor = interacting_with as obj_machinery_vending_runic_vendor ??
            Dm.locate_type(typeof(obj_machinery_vending_runic_vendor), tile.contents) as obj_machinery_vending_runic_vendor;
        if (vendor != null)
        {
            await vendor.runic_explosion();
            return ITEM_INTERACT_SUCCESS;
        }
        if (!Dm.truthy(summon_vendor_charges) || get_dist(tile, this) > max_summon_range || get_turf(this) == tile || Dm.truthy(scepter_is_busy_summoning))
        {
            user.balloon_alert(user, !Dm.truthy(summon_vendor_charges) ? I18n.T("no charges!") : get_dist(tile, this) > max_summon_range
                ? I18n.T("too far!") : get_turf(this) == tile ? I18n.T("too close!") : I18n.T("already summoning!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(await tile.is_blocked_turf(TRUE)))
        {
            user.balloon_alert(user, I18n.T("blocked!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(summoning_time))
        {
            scepter_is_busy_summoning = TRUE;
            user.balloon_alert(user, I18n.T("summoning..."));
            var completed = await do_after(user, summoning_time, target: interacting_with);
            scepter_is_busy_summoning = FALSE;
            if (!Dm.truthy(completed))
                return ITEM_INTERACT_BLOCKING;
        }
        if (!Dm.truthy(summon_vendor_charges))
            return NONE;
        playsound(this, Dm.resource("sound/items/weapons/resonator_fire.ogg"), 50, TRUE);
        user.visible_message(span_warning(I18n.T("[] summons a runic vendor!", user)));
        Dm.@new<obj_machinery_vending_runic_vendor>(tile);
        summon_vendor_charges--;
        user.changeNext_move(CLICK_CD_MELEE);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:483
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        var result = await base.attack_self(user, modifiers, __extra);
        user.balloon_alert(user, I18n.T("recharging..."));
        scepter_is_busy_recharging = TRUE;
        var completed = await do_after(user, 50);
        scepter_is_busy_recharging = FALSE;
        if (Dm.truthy(completed))
        {
            user.balloon_alert(user, I18n.T("fully charged"));
            summon_vendor_charges = RUNIC_SCEPTER_MAX_CHARGES;
        }
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:494
    public override DmTask<object> ranged_interact_with_atom_secondary(atom interacting_with = null, mob_living user = null, DmList modifiers = null) =>
        interact_with_atom_secondary(interacting_with, user, modifiers);

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:497
    public override async DmTask<object> interact_with_atom_secondary(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        var vendor = interacting_with as obj_machinery_vending_runic_vendor ??
            Dm.locate_type(typeof(obj_machinery_vending_runic_vendor), get_turf(interacting_with).contents) as obj_machinery_vending_runic_vendor;
        if (vendor == null)
            return ITEM_INTERACT_BLOCKING;
        await vendor.throw_at(get_edge_target_turf(interacting_with, get_cardinal_dir(this, interacting_with)) as atom, 4, 20, user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/antagonists/wizard/equipment/artefact.dm:509
    [SignalHandler]
    public virtual object on_magic_charge(datum source, datum_action_cooldown_spell_charge spell, mob_living caster)
    {
        if (loc is not atom_movable)
            return null;
        summon_vendor_charges = RUNIC_SCEPTER_MAX_CHARGES;
        return COMPONENT_ITEM_CHARGED;
    }
}
