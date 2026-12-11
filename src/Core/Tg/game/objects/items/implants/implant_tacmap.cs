// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/implants/implant_tacmap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The tactical map implant: the minimap action (its display's blips, drawn on the client's minimap) and the wearer's own blip.

public partial class obj_item_implant_tacmap : obj_item_implant
{
    // tg: code/game/objects/items/implants/implant_tacmap.dm:10  var/static/list/minimap_refresh_signals
    private static DmList minimap_refresh_signals => Dm.list(COMSIG_MOB_STATCHANGE, COMSIG_LIVING_REVIVE, COMSIG_MOB_GHOSTIZED);

    // tg: code/game/objects/items/implants/implant_tacmap.dm:16
    public override async DmTask<object> implant(mob_living target = null, mob user = null, float? silent = null, float? force = null, params object[] __extra)
    {
        object dot = await base.implant(target, user, silent, force, __extra);
        if (Dm.truthy(dot))
        {
            configure_minimap_action();
            RegisterSignals(target, minimap_refresh_signals, nameof(refresh_minimap_icon));
            // Mobs are spawned inside nullspace sometimes so this avoids that hijinks.
            _addtimer(Dm.@new<datum_callback>(this, nameof(update_minimap_icon), target), 0.1f * SECONDS, file: "code/game/objects/items/implants/implant_tacmap.dm", line: 21);
        }
        return dot;
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:23
    public override async DmTask<object> removed(mob_living source = null, float? silent = null, float? special = null)
    {
        UnregisterSignal(source, minimap_refresh_signals);
        remove_minimap(source);
        return await base.removed(source, silent, special);
    }

    ///Remove all action of type minimap from the wearer, and make him disappear from the minimap
    // tg: code/game/objects/items/implants/implant_tacmap.dm:29
    public virtual void remove_minimap(mob user = null)
    {
        remove_minimap_blip(MINIMAP_NUKEOP_BLIP, user);
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:32
    [SignalHandler]
    public virtual void refresh_minimap_icon()
    {
        if (imp_in != null)
            update_minimap_icon(imp_in);
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:37
    public virtual object resolve_fixed_minimap_z_level()
    {
        if (minimap_fixed_z_trait != null)
        {
            DmList trait_levels = SSmapping.levels_by_trait(minimap_fixed_z_trait) as DmList;
            if (Dm.truthy(length(trait_levels)))
                return trait_levels[1];
        }
        return null;
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:44
    public virtual void configure_minimap_action()
    {
        datum_action_minimap minimap_action = Dm.locate<datum_action_minimap>(actions);
        if (minimap_action == null)
            return;
        minimap_action.fixed_z_level = resolve_fixed_minimap_z_level();
        minimap_action.can_draw = can_draw_on_personal_minimap;
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:51
    public virtual object get_minimap_icon_state(mob_living wearer = null)
    {
        return wearer_icon_state;
    }

    ///Updates the wearer's minimap icon
    // tg: code/game/objects/items/implants/implant_tacmap.dm:55
    [SignalHandler]
    public virtual void update_minimap_icon(mob wearer = null)
    {
        remove_minimap_blip(MINIMAP_NUKEOP_BLIP, wearer);
        add_minimap_blip(wearer, MINIMAP_NUKEOP_BLIP, get_minimap_icon_state(wearer as mob_living));
    }
}

// Nukie subtype, map shows you nuke disk, operatives, cayenne and the nuke
public partial class obj_item_implant_tacmap_nuclear : obj_item_implant_tacmap
{
    // tg: code/game/objects/items/implants/implant_tacmap.dm:64
    public override async DmTask<object> implant(mob_living target = null, mob user = null, float? silent = null, float? force = null, params object[] __extra)
    {
        object dot = await base.implant(target, user, silent, force, __extra);
        if (Dm.truthy(dot))
            RegisterSignal(target, COMSIG_MINIMAP_ACTION_TRIGGER, nameof(deny_nukie_base_open));
        return dot;
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:69
    public override object get_minimap_icon_state(mob_living wearer = null)
    {
        if (wearer.stat != DEAD && istype(wearer, typeof(mob_living_basic_carp_pet_cayenne)))
            return "cayenne";
        return base.get_minimap_icon_state(wearer);
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:74
    public override async DmTask<object> removed(mob_living source = null, float? silent = null, float? special = null)
    {
        UnregisterSignal(source, COMSIG_MINIMAP_ACTION_TRIGGER);
        return await base.removed(source, silent, special);
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:78
    [SignalHandler]
    public virtual object deny_nukie_base_open(mob_living user = null)
    {
        turf user_turf = get_turf(user);
        if (Dm.truthy(user_turf.onSyndieBase()))
        {
            user.balloon_alert(user, I18n.T("can't use implant in the base, go to the holotable!"));
            return COMSIG_MINIMAP_ACTION_TRIGGER_CANCEL;
        }
        return null;
    }
}

// Leader subtype lets him draw on the map
public partial class obj_item_implant_tacmap_nuclear_leader : obj_item_implant_tacmap_nuclear
{
    // tg: code/game/objects/items/implants/implant_tacmap.dm:92
    public override async DmTask<object> implant(mob_living target = null, mob user = null, float? silent = null, float? force = null, params object[] __extra)
    {
        object dot = await base.implant(target, user, silent, force, __extra);
        if (Dm.truthy(dot))
            ADD_TRAIT(target, TRAIT_MINIMAP_TABLE_DRAW, REF(this));
        return dot;
    }

    // tg: code/game/objects/items/implants/implant_tacmap.dm:97
    public override async DmTask<object> removed(mob_living source = null, float? silent = null, float? special = null)
    {
        REMOVE_TRAIT(source, TRAIT_MINIMAP_TABLE_DRAW, REF(this));
        return await base.removed(source, silent, special);
    }
}

// Subtype that just lets them open it off-base.
public partial class obj_item_implant_tacmap_nuclear_offbase : obj_item_implant_tacmap_nuclear
{
    // tg: code/game/objects/items/implants/implant_tacmap.dm:106
    public override object deny_nukie_base_open(mob_living user = null)
    {
        return null;
    }
}
