// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/dart_insert.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a pen or a syringe pushed into a modified foam dart rides in its projectile, drawn on the casing and the
// projectile, changes the projectile's damage, speed, penetration, wounds and embedding, comes out by using the dart in hand and
// moves to the dart the projectile leaves behind. The var block is generated.

/**
 * Component for allowing items to be inserted into foam darts.
 * The parent can register signal handlers for `COMSIG_DART_INSERT_ADDED`,
 * `COMSIG_DART_INSERT_REMOVED` to define custom behavior for when the item
 * is added to/removed from a dart, and `COMSIG_DART_INSERT_GET_VAR_MODIFIERS`
 * to define the modifications the item makes to the vars of the fired projectile.
 */
// tg: code/datums/components/dart_insert.dm:8
public partial class datum_component_dart_insert : datum_component
{
    // tg: code/datums/components/dart_insert.dm:26
    [DmParams("_casing_overlay_icon", "_casing_overlay_icon_state", "_projectile_overlay_icon", "_projectile_overlay_icon_state", "_modifier_getter")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (!isitem(parent))
            return COMPONENT_INCOMPATIBLE;
        casing_overlay_icon = Dm.arg(__extra, 0);
        casing_overlay_icon_state = Dm.arg(__extra, 1);
        projectile_overlay_icon = Dm.arg(__extra, 2);
        projectile_overlay_icon_state = Dm.arg(__extra, 3);
        modifier_getter = Dm.arg(__extra, 4) as datum_callback;
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/datums/components/dart_insert.dm:35
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_ITEM_PRE_ATTACK, nameof(on_preattack));
        RegisterSignal(parent, COMSIG_OBJ_RESKIN, nameof(on_reskin));
    }

    // tg: code/datums/components/dart_insert.dm:40
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        obj_item parent_item = (obj_item)parent;
        atom parent_loc = parent_item.loc;
        if (parent_loc != null && (parent_loc == holder_casing || parent_loc == holder_projectile))
            await parent_item.forceMove(get_turf(parent_item));
        remove_from_dart(holder_casing, holder_projectile);
        UnregisterSignal(parent, COMSIG_ITEM_PRE_ATTACK);
    }

    // tg: code/datums/components/dart_insert.dm:49
    public virtual object on_preattack(datum source = null, atom target = null, mob user = null, DmList modifiers = null)
    {
        // SIGNAL_HANDLER
        if (target is not obj_item_ammo_casing_foam_dart dart)
            return null;
        if (!Dm.truthy(dart.modified))
        {
            to_chat(user, span_warning(I18n.T("The safety cap prevents you from inserting [] into [].", parent, dart)));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        if (HAS_TRAIT(dart, TRAIT_DART_HAS_INSERT))
        {
            to_chat(user, span_warning(I18n.T("There's already something in [].", dart)));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        Waiting.NoSleep(add_to_dart(dart, user));
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/datums/components/dart_insert.dm:63
    public virtual void on_reskin(datum source = null, object skin = null)
    {
        // SIGNAL_HANDLER
        if (Dm.truthy(parent._listen_lookup?[COMSIG_DART_INSERT_PARENT_RESKINNED]))
            parent._SendSignal(COMSIG_DART_INSERT_PARENT_RESKINNED, Dm.list(this, skin));
    }

    // tg: code/datums/components/dart_insert.dm:67
    public virtual async DmTask add_to_dart(obj_item_ammo_casing dart = null, mob user = null)
    {
        obj_projectile dart_projectile = dart.loaded_projectile;
        obj_item parent_item = (obj_item)parent;
        if (user != null)
        {
            if (!Dm.truthy(await user.transferItemToLoc(parent_item, dart_projectile)))
                return;
            to_chat(user, span_notice(I18n.T("You insert [] into [].", parent_item, dart)));
        }
        else
            await parent_item.forceMove(dart_projectile);
        ADD_TRAIT(dart, TRAIT_DART_HAS_INSERT, REF(this));
        RegisterSignal(dart, COMSIG_ITEM_ATTACK_SELF, nameof(on_dart_attack_self));
        RegisterSignal(dart, COMSIG_ATOM_EXAMINE_MORE, nameof(on_dart_examine_more));
        RegisterSignals(parent, Dm.list(COMSIG_QDELETING, COMSIG_MOVABLE_MOVED), nameof(on_leave_dart));
        RegisterSignal(dart, COMSIG_ATOM_UPDATE_OVERLAYS, nameof(on_casing_update_overlays));
        RegisterSignal(dart_projectile, COMSIG_ATOM_UPDATE_OVERLAYS, nameof(on_projectile_update_overlays));
        RegisterSignals(dart_projectile, Dm.list(COMSIG_PROJECTILE_ON_SPAWN_DROP, COMSIG_PROJECTILE_ON_SPAWN_EMBEDDED), nameof(on_spawn_drop));
        await apply_var_modifiers(dart_projectile);
        dart.harmful = Dm.num(dart_projectile.damage) > 0 || dart_projectile.wound_bonus > 0 || dart_projectile.exposed_wound_bonus > 0 ? TRUE : FALSE;
        if (Dm.truthy(parent._listen_lookup?[COMSIG_DART_INSERT_ADDED]))
            parent._SendSignal(COMSIG_DART_INSERT_ADDED, Dm.list(parent, dart));
        dart.update_appearance();
        dart_projectile.update_appearance();
        holder_casing = dart;
        holder_projectile = dart_projectile;
    }

    // tg: code/datums/components/dart_insert.dm:93
    public virtual void remove_from_dart(obj_item_ammo_casing dart = null, obj_projectile projectile = null, mob user = null)
    {
        holder_casing = null;
        holder_projectile = null;
        if (dart != null)
        {
            UnregisterSignal(dart, Dm.list(COMSIG_ITEM_ATTACK_SELF, COMSIG_ATOM_EXAMINE_MORE, COMSIG_ATOM_UPDATE_OVERLAYS));
            REMOVE_TRAIT(dart, TRAIT_DART_HAS_INSERT, REF(this));
            dart.update_appearance();
        }
        if (projectile != null)
        {
            remove_var_modifiers(projectile);
            UnregisterSignal(projectile, Dm.list(COMSIG_PROJECTILE_ON_SPAWN_DROP, COMSIG_PROJECTILE_ON_SPAWN_EMBEDDED, COMSIG_ATOM_UPDATE_OVERLAYS));
            if (dart?.loaded_projectile == projectile)
                dart.harmful = Dm.num(projectile.damage) > 0 || projectile.wound_bonus > 0 || projectile.exposed_wound_bonus > 0 ? TRUE : FALSE;
            projectile.update_appearance();
        }
        if (Dm.truthy(parent._listen_lookup?[COMSIG_DART_INSERT_REMOVED]))
            parent._SendSignal(COMSIG_DART_INSERT_REMOVED, Dm.list(parent, dart, projectile, user));
        UnregisterSignal(parent, Dm.list(COMSIG_QDELETING, COMSIG_MOVABLE_MOVED));
        if (user != null)
        {
            Waiting.Detach(user.put_in_hands(parent as obj_item));
            to_chat(user, span_notice(I18n.T("You remove [] from [].", parent, dart)));
        }
    }

    // tg: code/datums/components/dart_insert.dm:115
    public virtual void on_dart_attack_self(datum source = null, mob user = null)
    {
        // SIGNAL_HANDLER
        remove_from_dart(holder_casing, holder_projectile, user);
    }

    // tg: code/datums/components/dart_insert.dm:119
    public virtual void on_dart_examine_more(datum source = null, mob user = null, DmList examine_list = null)
    {
        obj_item parent_item = (obj_item)parent;
        Dm.append(examine_list, span_notice(I18n.T("You can see a [] inserted into it.", parent_item.name)));
    }

    // tg: code/datums/components/dart_insert.dm:123
    public virtual void on_leave_dart(params object[] __extra)
    {
        // SIGNAL_HANDLER
        remove_from_dart(holder_casing, holder_projectile);
    }

    // tg: code/datums/components/dart_insert.dm:127
    public virtual void on_spawn_drop(datum source = null, obj_item_ammo_casing new_casing = null, params object[] __extra)
    {
        // SIGNAL_HANDLER
        UnregisterSignal(parent, Dm.list(COMSIG_QDELETING, COMSIG_MOVABLE_MOVED));
        Waiting.NoSleep(add_to_dart(new_casing));
    }

    // tg: code/datums/components/dart_insert.dm:132
    public virtual void on_casing_update_overlays(datum source = null, DmList new_overlays = null)
    {
        // SIGNAL_HANDLER
        Dm.append(new_overlays, mutable_appearance(casing_overlay_icon, Dm.str(casing_overlay_icon_state)));
    }

    // tg: code/datums/components/dart_insert.dm:136
    public virtual void on_projectile_update_overlays(datum source = null, DmList new_overlays = null)
    {
        // SIGNAL_HANDLER
        Dm.append(new_overlays, mutable_appearance(projectile_overlay_icon, Dm.str(projectile_overlay_icon_state)));
    }

    // tg: code/datums/components/dart_insert.dm:140
    public virtual async DmTask apply_var_modifiers(obj_projectile projectile = null)
    {
        if (modifier_getter == null)
            return;
        var_modifiers = await modifier_getter.Invoke(projectile) as DmList;
        projectile.damage = Dm.num(projectile.damage) + Dm.num(var_modifiers["damage"]);
        projectile.speed += Dm.num(var_modifiers["speed"]);
        projectile.armour_penetration += Dm.num(var_modifiers["armour_penetration"]);
        projectile.wound_bonus += Dm.num(var_modifiers["wound_bonus"]);
        projectile.exposed_wound_bonus += Dm.num(var_modifiers["exposed_wound_bonus"]);
        projectile.demolition_mod += Dm.num(var_modifiers["demolition_mod"]);
        if (Dm.truthy(var_modifiers["embedding"]))
            projectile.set_embed(var_modifiers["embedding"]);
    }

    // tg: code/datums/components/dart_insert.dm:152
    public virtual void remove_var_modifiers(obj_projectile projectile = null)
    {
        projectile.damage = Dm.num(projectile.damage) - Dm.num(var_modifiers?["damage"]);
        projectile.speed -= Dm.num(var_modifiers?["speed"]);
        projectile.armour_penetration -= Dm.num(var_modifiers?["armour_penetration"]);
        projectile.wound_bonus -= Dm.num(var_modifiers?["wound_bonus"]);
        projectile.exposed_wound_bonus -= Dm.num(var_modifiers?["exposed_wound_bonus"]);
        projectile.demolition_mod -= Dm.num(var_modifiers?["demolition_mod"]);
        if (Dm.truthy(var_modifiers?["embedding"]))
            projectile.set_embed(Dm.initial(projectile, (obj_projectile p) => p.embed_type));
        var_modifiers?.Cut();
    }
}
