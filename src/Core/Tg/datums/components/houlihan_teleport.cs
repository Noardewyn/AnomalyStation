// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/houlihan_teleport.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the salvation signpost's way home. The var block is generated.

/// Teleports interactors onto a safe turf randomly picked from a list of z-levels.
// tg: code/datums/components/houlihan_teleport.dm:2
public partial class datum_component_houlihan_teleport : datum_component
{
    // tg: code/datums/components/houlihan_teleport.dm:9
    [DmParams("question", "zlevels")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object question = Dm.arg(__extra, 0);
        object zlevels = Dm.arg(__extra, 1);
        object dot = await base.Initialize(__extra);
        if (!isstructure(parent))
            return COMPONENT_INCOMPATIBLE;

        if (question != null && (!istext(question) || !Dm.truthy(Dm.length(question))))
        {
            stack_trace("received bad question argument, falling back to default", "code/datums/components/houlihan_teleport.dm", 15);
            question = null;
        }
        this.question = Dm.str(Dm.truthy(question) ? question : Dm.initial(this, nameof(this.question)));

        if (zlevels != null && (!islist(zlevels) || !Dm.truthy(Dm.length(zlevels))))
        {
            stack_trace("received bad zlevels argument, falling back to default", "code/datums/components/houlihan_teleport.dm", 20);
            zlevels = null;
        }
        this.zlevels = (Dm.truthy(zlevels) ? zlevels : SSmapping.levels_by_trait(ZTRAIT_STATION)) as DmList;
        return dot;
    }

    // tg: code/datums/components/houlihan_teleport.dm:24
    public override async DmTask RegisterWithParent()
    {
        RegisterSignals(parent, Dm.list(COMSIG_ATOM_ATTACK_ROBOT, COMSIG_ATOM_ATTACK_PAW, COMSIG_ATOM_ATTACK_ANIMAL, COMSIG_ATOM_ATTACK_LARVA), nameof(handle_generic_attack));
        RegisterSignal(parent, COMSIG_ATOM_ATTACK_HAND, nameof(handle_attack_hand));
        RegisterSignal(parent, COMSIG_ATOM_ATTACKBY, nameof(handle_attackby));
    }

    // tg: code/datums/components/houlihan_teleport.dm:29
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(
            COMSIG_ATOM_ATTACK_ROBOT, COMSIG_ATOM_ATTACK_PAW, COMSIG_ATOM_ATTACK_ANIMAL, COMSIG_ATOM_ATTACK_LARVA, //handle_generic_attack
            COMSIG_ATOM_ATTACK_HAND, //handle_attack_hand
            COMSIG_ATOM_ATTACKBY //handle_attackby
        ));
    }

    // tg: code/datums/components/houlihan_teleport.dm:36
    public virtual async DmTask get_me_outta_here(obj_structure source = null, mob_living user = null)
    {
        bool said_yes = Dm.eq(await tgui_alert(user, question, source.name, Dm.list("Yes", "No")), "Yes");
        if (!said_yes || !Dm.truthy(await source.Adjacent(user)))
            return;

        turf destination_turf = zlevels != null ? find_safe_turf(zlevels) as turf : get_safe_random_station_turf_equal_weight();
        if (destination_turf == null)
        {
            source.balloon_alert(user, I18n.T("uh oh..."));
            to_chat(user, span_warning(I18n.T("Nothing happens. You feel like this is a bad sign.")));
            return;
        }

        turf user_turf = get_turf(user);
        atom_movable dragged = user.pulling;
        await user.forceMove(destination_turf);
        user_turf.balloon_alert_to_hearers(I18n.T("*pop*"));
        if (dragged != null)
        {
            turf dragged_turf = get_turf(dragged);
            await dragged.forceMove(destination_turf);
            await user.start_pulling(dragged, force: TRUE);
            dragged_turf.balloon_alert_to_hearers(I18n.T("*pop*"));
        }

        to_chat(Dm.list(user, dragged), span_notice(I18n.T("You blink and find yourself in <b>[]</b>.", get_area_name(destination_turf))));
        await user.emote("blink");
        if (astype(dragged, typeof(mob)) is mob dragged_mob) // shhhhh just let it happen
            await dragged_mob.emote("blink");
    }

    // tg: code/datums/components/houlihan_teleport.dm:63
    [SignalHandler]
    public virtual object handle_generic_attack(obj_structure source = null, mob_living user = null, DmList modifiers = null)
    {
        if (Dm.truthy(user.combat_mode))
            return NONE;

        if (iscyborg(user) && !Dm.truthy(Waiting.NoSleep(source.Adjacent(user))))
            return NONE;

        Waiting.Detach(get_me_outta_here(source, user)); // INVOKE_ASYNC
        return COMPONENT_NO_AFTERATTACK;
    }

    // tg: code/datums/components/houlihan_teleport.dm:75
    [SignalHandler]
    public virtual object handle_attack_hand(obj_structure source = null, mob user = null, DmList modifiers = null)
    {
        if (!isliving(user))
            return NONE;

        mob_living living_user = user as mob_living;
        if (Dm.truthy(living_user.combat_mode))
            return NONE;

        Waiting.Detach(get_me_outta_here(source, living_user)); // INVOKE_ASYNC
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/datums/components/houlihan_teleport.dm:87
    [SignalHandler]
    public virtual object handle_attackby(obj_structure source = null, obj_item item = null, mob_living user = null, DmList modifiers = null)
    {
        if (Dm.truthy(user.combat_mode))
            return NONE;

        Waiting.Detach(get_me_outta_here(source, user)); // INVOKE_ASYNC
        return COMPONENT_NO_AFTERATTACK;
    }
}
