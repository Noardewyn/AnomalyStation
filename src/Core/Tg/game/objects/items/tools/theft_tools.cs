// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/tools/theft_tools.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the traitor's nuke screwdriver, which the syndicate toolbox carries; the nuke core and its container; the supermatter
// sliver, its bin, and the supermatter scalpel and tongs that extract it. The var blocks are generated (D111).

//snowflake screwdriver, works as a key to start nuke theft, traitor only
// tg: code/game/objects/items/tools/theft_tools.dm:86
public partial class obj_item_screwdriver_nuke : obj_item_screwdriver
{
    // tg: code/game/objects/items/tools/theft_tools.dm:101
    public override object get_belt_overlay()
    {
        return mutable_appearance(Dm.resource("icons/obj/clothing/belt_overlays.dmi"), "screwdriver_nuke");
    }
}

// STEALING THE NUKE (syndicate N1a, D316)

//the nuke core - objective item
// tg: code/game/objects/items/tools/theft_tools.dm:7
public partial class obj_item_nuke_core : obj_item
{
    // tg: code/game/objects/items/tools/theft_tools.dm:18
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        START_PROCESSING(SSobj, this);
        return dot;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:22
    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSobj, this);
        return base.Destroy(force);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:26
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (tool is not obj_item_nuke_core_container container)
            return NONE;
        await container.load(this, user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:32
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (cooldown < world.time - 60)
        {
            cooldown = world.time;
            flick(pulseicon, this);
            radiation_pulse(get_turf(this) as atom, max_range: 2, threshold: RAD_EXTREME_INSULATION);
        }
        return null;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:38
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        user.visible_message(span_suicide(I18n.T("[] is rubbing [] against []self! It looks like [] trying to commit suicide!", user, this, user.p_them(), user.p_theyre())));
        return TOXLOSS;
    }
}

//nuke core box, for carrying the core
// tg: code/game/objects/items/tools/theft_tools.dm:43
public partial class obj_item_nuke_core_container : obj_item
{
    // tg: code/game/objects/items/tools/theft_tools.dm:53
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref core);
        return base.Destroy(force);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:57
    // The argument is untyped in C# because the supermatter bin's override takes the extraction tongs (tg types neither).
    public virtual async DmTask<object> load(obj_item ncore_item = null, mob user = null)
    {
        if (core != null || ncore_item is not obj_item_nuke_core ncore)
            return FALSE;
        await ncore.forceMove(this);
        core = ncore;
        icon_state = "core_container_loaded";
        to_chat(user, span_warning(I18n.T("Container is sealing...")));
        _addtimer(Dm.@new<datum_callback>(this, nameof(seal)), 5 * SECONDS, file: "code/game/objects/items/tools/theft_tools.dm", line: 64);
        return TRUE;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:67
    public virtual void seal()
    {
        if (core != null)
        {
            STOP_PROCESSING(SSobj, core);
            icon_state = "core_container_sealed";
            playsound(this, "sound/items/deconstruct.ogg", 60, TRUE);
            if (ismob(loc))
                to_chat(loc, span_warning(I18n.T("[] is sealed, []'s radiation is contained.", this, core)));
        }
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:75
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (tool is not obj_item_nuke_core)
            return NONE;

        if (!Dm.truthy(await user.temporarilyRemoveItemFromInventory(tool)))
        {
            to_chat(user, span_warning(I18n.T("The [] is stuck to your hand!", tool)));
            return ITEM_INTERACT_BLOCKING;
        }

        await load(tool as obj_item_nuke_core, user);
        return ITEM_INTERACT_SUCCESS;
    }
}

// tg: code/game/objects/items/tools/theft_tools.dm:157
public partial class obj_item_nuke_core_supermatter_sliver : obj_item_nuke_core
{
    // tg: code/game/objects/items/tools/theft_tools.dm:164
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        RegisterSignal(this, COMSIG_FISHING_ROD_CAST, nameof(on_hook));
        return dot;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:168
    public virtual object on_hook(obj_item_nuke_core_supermatter_sliver source = null, obj_item_fishing_rod rod = null, mob user = null, params object[] __extra)
    {
        //hook gets dusted but the rod remains intact (tg's rod.hook is the installed hook, hook_value here)
        Waiting.NoSleep(attackby(rod.hook_value, user));

        return FISHING_ROD_CAST_HANDLED;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:176
    public override async DmTask<object> attack_tk(mob user = null) // no TK dusting memes
    {
        return null;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:179
    public override object can_be_pulled(object user = null, object force = null) // no drag memes
    {
        return FALSE;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:182
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (tool is obj_item_hemostat_supermatter tongs)
        {
            if (tongs.sliver != null)
            {
                to_chat(user, span_warning(I18n.T("\\The [] is already holding a supermatter sliver!", tongs)));
                return ITEM_INTERACT_BLOCKING;
            }
            await forceMove(tongs);
            tongs.sliver = this;
            tongs.update_appearance();
            to_chat(user, span_notice(I18n.T("You carefully pick up [] with [].", this, tongs)));
            return ITEM_INTERACT_SUCCESS;
        }

        if (tool is obj_item_scalpel_supermatter || tool is obj_item_nuke_core_container_supermatter) // we don't want it to dust
            return ITEM_INTERACT_BLOCKING;

        to_chat(user, span_notice(I18n.T("As it touches \\the [], both \\the [] and \\the [] burst into dust!", this, this, tool)));
        radiation_pulse(user, max_range: 2, threshold: RAD_EXTREME_INSULATION, chance: 40);
        playsound(this, Dm.resource("sound/effects/supermatter.ogg"), 50, TRUE);
        qdel(tool);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:204
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra)
    {
        if (!isliving(hit_atom))
            return base.throw_impact(hit_atom, throwingdatum, __extra);
        mob_living victim = (mob_living)hit_atom;
        if (Dm.truthy(victim.incorporeal_move) || HAS_TRAIT(victim, TRAIT_GODMODE)) //try to keep this in sync with supermatter's consume fail conditions
            return base.throw_impact(hit_atom, throwingdatum, __extra);
        mob thrower = throwingdatum?.get_thrower() as mob;
        if (thrower != null)
        {
            log_combat(thrower, hit_atom, "consumed", this);
            message_admins(Dm.text("[] has consumed [] [], thrown by [].", this, key_name_admin(victim), ADMIN_JMP(this), key_name_admin(thrower)));
            investigate_log(Dm.text("has consumed [], thrown by []", key_name(victim), key_name(thrower)), INVESTIGATE_ENGINE);
        }
        else
        {
            message_admins(Dm.text("[] has consumed [] [] via throw impact.", this, key_name_admin(victim), ADMIN_JMP(this)));
            investigate_log(Dm.text("has consumed [] via throw impact.", key_name(victim)), INVESTIGATE_ENGINE);
        }
        victim.visible_message(span_danger(I18n.T("As [] is hit by [], both flash into dust and silence fills the room...", victim, this)),
            span_userdanger(I18n.T("You're hit by [] and everything suddenly goes silent.\n[] flashes into dust, and soon as you can register this, you do as well.", this, this)),
            span_hear(I18n.T("Everything suddenly goes silent.")));
        victim.investigate_log(Dm.text("has been dusted by [].", this), INVESTIGATE_DEATHS);
        Waiting.NoSleep(victim.dust());
        radiation_pulse(this, max_range: 2, threshold: RAD_EXTREME_INSULATION, chance: 40);
        playsound(this, Dm.resource("sound/effects/supermatter.ogg"), 50, TRUE);
        qdel(this);
        return null;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:227
    public override async DmTask<object> pickup(mob user = null)
    {
        await base.pickup(user);
        if (!isliving(user) || HAS_TRAIT(user, TRAIT_GODMODE)) //try to keep this in sync with supermatter's consume fail conditions
            return FALSE;
        user.visible_message(span_danger(I18n.T("[] reaches out and tries to pick up []. [] body starts to glow and bursts into flames before flashing into dust!", user, this, user.p_their())),
            span_userdanger(I18n.T("You reach for [] with your hands. That was dumb.", this)),
            span_hear(I18n.T("Everything suddenly goes silent.")));
        radiation_pulse(user, max_range: 2, threshold: RAD_EXTREME_INSULATION, chance: 40);
        playsound(this, Dm.resource("sound/effects/supermatter.ogg"), 50, TRUE);
        user.investigate_log(Dm.text("has been dusted by [].", this), INVESTIGATE_DEATHS);
        await ((mob_living)user).dust();
        return null;
    }
}

// tg: code/game/objects/items/tools/theft_tools.dm:240
public partial class obj_item_nuke_core_container_supermatter : obj_item_nuke_core_container
{
    // tg: code/game/objects/items/tools/theft_tools.dm:244
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref sliver);
        return base.Destroy(force);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:248
    public override async DmTask<object> load(obj_item ncore_item = null, mob user = null)
    {
        if (ncore_item is not obj_item_hemostat_supermatter T || T.sliver == null)
            return FALSE;
        await T.sliver.forceMove(this);
        sliver = T.sliver;
        T.sliver = null;
        T.icon_state = "supermatter_tongs";
        icon_state = "core_container_loaded";
        to_chat(user, span_warning(I18n.T("Container is sealing...")));
        _addtimer(Dm.@new<datum_callback>(this, nameof(seal)), 5 * SECONDS, file: "code/game/objects/items/tools/theft_tools.dm", line: 257);
        return TRUE;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:260
    public override void seal()
    {
        if (sliver != null)
        {
            STOP_PROCESSING(SSobj, sliver);
            icon_state = "core_container_sealed";
            playsound(this, Dm.resource("sound/items/deconstruct.ogg"), 60, TRUE);
            if (ismob(loc))
                to_chat(loc, span_warning(I18n.T("[] is permanently sealed, [] is safely contained.", this, sliver)));
        }
    }
}

// tg: code/game/objects/items/tools/theft_tools.dm:269
public partial class obj_item_scalpel_supermatter : obj_item_scalpel
{
    // tg: code/game/objects/items/tools/theft_tools.dm:278
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        usesLeft = rand(2, 4);
        return dot;
    }
}

// tg: code/game/objects/items/tools/theft_tools.dm:283
public partial class obj_item_hemostat_supermatter : obj_item_hemostat
{
    // tg: code/game/objects/items/tools/theft_tools.dm:294
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_updates_onmob)));
        return dot;
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:298
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref sliver);
        return base.Destroy(force);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:302
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("supermatter_tongs[]", sliver != null ? "_loaded" : null);
        inhand_icon_state = Dm.text("supermatter_tongs[]", sliver != null ? "_loaded" : null);
        return await base.update_icon_state(__extra);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:307
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (sliver == null)
            return await base.interact_with_atom(interacting_with, user, modifiers);
        if (interacting_with is obj_item_nuke_core_container_supermatter container)
        {
            await container.load(this, user);
            return ITEM_INTERACT_SUCCESS;
        }
        if (ismovable(interacting_with) && interacting_with != sliver)
        {
            await Consume((atom_movable)interacting_with, user);
            return ITEM_INTERACT_SUCCESS;
        }
        return await base.interact_with_atom(interacting_with, user, modifiers);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:319
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra) // no instakill supermatter javelins
    {
        if (sliver != null)
        {
            Waiting.NoSleep(sliver.forceMove(loc));
            visible_message(span_notice(I18n.T("\\The [] falls out of \\the [] as it hits the ground.", sliver, this)));
            sliver = null;
            update_appearance();
        }
        return base.throw_impact(hit_atom, throwingdatum, __extra);
    }

    // tg: code/game/objects/items/tools/theft_tools.dm:327
    public virtual async DmTask Consume(atom_movable AM = null, mob_living user = null)
    {
        if (ismob(AM))
        {
            if (!isliving(AM))
                return;
            mob_living victim = (mob_living)AM;
            if (Dm.truthy(victim.incorporeal_move) || HAS_TRAIT(victim, TRAIT_GODMODE)) //try to keep this in sync with supermatter's consume fail conditions
                return;
            victim.investigate_log(Dm.text("has been dusted by [].", this), INVESTIGATE_DEATHS);
            await victim.dust();
            message_admins(Dm.text("[] has consumed [] [].", this, key_name_admin(victim), ADMIN_JMP(this)));
            investigate_log(Dm.text("has consumed [].", key_name(victim)), INVESTIGATE_ENGINE);
        }
        else if (AM is obj_singularity)
            return;
        else
        {
            investigate_log(Dm.text("has consumed [].", AM), INVESTIGATE_ENGINE);
            qdel(AM);
        }
        if (user != null)
        {
            log_combat(user, AM, "consumed", sliver, Dm.text("via []", this));
            user.visible_message(span_danger(I18n.T("As [] touches [] with \\the [], both flash into dust and silence fills the room...", user, AM, this)),
                span_userdanger(I18n.T("You touch [] with [], and everything suddenly goes silent.\n[] and [] flash into dust, and soon as you can register this, you do as well.", AM, this, AM, sliver)),
                span_hear(I18n.T("Everything suddenly goes silent.")));
            user.investigate_log(Dm.text("has been dusted by [].", this), INVESTIGATE_DEATHS);
            await user.dust();
        }
        radiation_pulse(this, max_range: 2, threshold: RAD_EXTREME_INSULATION, chance: 40);
        playsound(this, Dm.resource("sound/effects/supermatter.ogg"), 50, TRUE);
        QDEL_NULL(ref sliver);
        update_appearance();
    }
}
