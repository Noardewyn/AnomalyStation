// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/mob_chain.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/mob_chain.dm:5
public partial class datum_component_mob_chain : datum_component
{
    // tg: code/datums/components/mob_chain.dm:17
    [DmParams("front", "pass_damage_back", "vary_icon_state")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        var result = await base.Initialize(__extra);
        if (parent is not mob_living body)
            return COMPONENT_INCOMPATIBLE;
        front = Dm.arg(__extra, 0) as mob_living;
        pass_damage_back = Dm.arg(__extra, 1) ?? TRUE;
        vary_icon_state = Dm.arg(__extra, 2) ?? FALSE;
        if (front != null)
        {
            front.SEND_SIGNAL(COMSIG_MOB_GAINED_CHAIN_TAIL, Dm.list(front, parent));
            await parent.AddComponent(typeof(datum_component_leash), front, 1);
            body.set_glide_size(front.glide_size);
        }
        return result;
    }

    // tg: code/datums/components/mob_chain.dm:31
    public override object Destroy(float? force = null)
    {
        front?.SEND_SIGNAL(COMSIG_MOB_LOST_CHAIN_TAIL, Dm.list(front, parent));
        front = null;
        back = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/mob_chain.dm:38
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_MOB_GAINED_CHAIN_TAIL, nameof(on_gained_tail));
        RegisterSignal(parent, COMSIG_MOB_LOST_CHAIN_TAIL, nameof(on_lost_tail));
        RegisterSignal(parent, COMSIG_MOB_CHAIN_CONTRACT, nameof(on_contracted));
        RegisterSignal(parent, COMSIG_LIVING_DEATH, nameof(on_death));
        RegisterSignal(parent, COMSIG_QDELETING, nameof(on_deletion));
        RegisterSignal(parent, COMSIG_MOVABLE_MOVED, nameof(on_moved));
        RegisterSignal(parent, COMSIG_ATOM_CAN_BE_PULLED, nameof(on_pulled));
        RegisterSignals(parent, Dm.list(COMSIG_LIVING_UNARMED_ATTACK, COMSIG_MOB_ATTACK_RANGED), nameof(on_attack));
        RegisterSignal(parent, COMSIG_MOVABLE_UPDATE_GLIDE_SIZE, nameof(on_glide_size_changed));
        if (Dm.truthy(vary_icon_state))
        {
            RegisterSignal(parent, COMSIG_ATOM_UPDATE_ICON_STATE, nameof(on_update_icon_state));
            update_mob_appearance();
        }
        if (Dm.truthy(pass_damage_back))
        {
            RegisterSignals(parent, Dm.list(COMSIG_LIVING_ADJUST_BRUTE_DAMAGE, COMSIG_LIVING_ADJUST_BURN_DAMAGE,
                COMSIG_LIVING_ADJUST_TOX_DAMAGE, COMSIG_LIVING_ADJUST_OXY_DAMAGE), nameof(on_adjust_damage));
            RegisterSignal(parent, COMSIG_LIVING_ADJUST_STAMINA_DAMAGE, nameof(on_adjust_stamina));
            RegisterSignal(parent, COMSIG_CARBON_LIMB_DAMAGED, nameof(on_limb_damage));
        }
        await Dm.@new<datum_action_cooldown_worm_contract>(parent).Grant((mob_living)parent);
    }

    // tg: code/datums/components/mob_chain.dm:59
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ATOM_CAN_BE_PULLED, COMSIG_ATOM_UPDATE_ICON_STATE, COMSIG_CARBON_LIMB_DAMAGED,
            COMSIG_LIVING_ADJUST_BRUTE_DAMAGE, COMSIG_LIVING_ADJUST_BURN_DAMAGE, COMSIG_LIVING_DEATH, COMSIG_LIVING_ADJUST_OXY_DAMAGE,
            COMSIG_LIVING_ADJUST_STAMINA_DAMAGE, COMSIG_LIVING_ADJUST_TOX_DAMAGE, COMSIG_LIVING_UNARMED_ATTACK, COMSIG_MOB_ATTACK_RANGED,
            COMSIG_MOB_CHAIN_CONTRACT, COMSIG_MOB_GAINED_CHAIN_TAIL, COMSIG_MOB_LOST_CHAIN_TAIL, COMSIG_MOVABLE_MOVED,
            COMSIG_MOVABLE_UPDATE_GLIDE_SIZE, COMSIG_QDELETING));
        qdel(parent.GetComponent(typeof(datum_component_leash)));
        qdel(Dm.locate_type(typeof(datum_action_cooldown_worm_contract), ((mob_living)parent).actions));
    }

    // tg: code/datums/components/mob_chain.dm:85
    public void update_mob_appearance()
    {
        if (Dm.truthy(vary_icon_state))
            ((mob_living)parent).update_appearance(UPDATE_ICON_STATE);
    }

    // tg: code/datums/components/mob_chain.dm:92
    [SignalHandler]
    public void on_gained_tail(mob_living body, mob_living tail)
    {
        back = tail;
        update_mob_appearance();
    }

    // tg: code/datums/components/mob_chain.dm:98
    [SignalHandler]
    public void on_lost_tail(mob_living body)
    {
        back = null;
        update_mob_appearance();
    }

    // tg: code/datums/components/mob_chain.dm:104
    [SignalHandler]
    public void on_contracted(mob_living shrinking)
    {
        if (back == null)
            return;
        Waiting.NoSleep(back.forceMove(shrinking.loc));
        if (Dm.locate_type(typeof(datum_action_cooldown_worm_contract), back.actions) is datum_action shrink)
            Waiting.Detach(shrink.Trigger());
    }

    // tg: code/datums/components/mob_chain.dm:115
    [SignalHandler]
    public void on_death()
    {
        if (back != null)
            Waiting.NoSleep(back.death());
        qdel(this);
    }

    // tg: code/datums/components/mob_chain.dm:121
    [SignalHandler]
    public void on_deletion()
    {
        qdel(back);
        back = null;
        front?.update_appearance(UPDATE_ICON);
    }

    // tg: code/datums/components/mob_chain.dm:127
    [SignalHandler]
    public void on_moved(mob_living mover, atom old_loc)
    {
        if (back != null && back.loc != old_loc)
            Waiting.NoSleep(back.Move(old_loc));
    }

    // tg: code/datums/components/mob_chain.dm:134
    [SignalHandler]
    public void on_update_icon_state(mob_living body)
    {
        body.icon_state = Dm.text("[]_[]", body.base_icon_state, front == null ? "start" : back == null ? "end" : "mid");
        if (body is mob_living_basic basic)
            basic.icon_living = body.icon_state;
    }

    // tg: code/datums/components/mob_chain.dm:150
    [SignalHandler]
    public object on_pulled() => front != null ? COMSIG_ATOM_CANT_PULL : null;

    // tg: code/datums/components/mob_chain.dm:156
    [SignalHandler]
    public object on_attack(mob_living body, atom target)
    {
        if (target == back || target == front)
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        if (back != null && !QDELETED(target))
            Waiting.Detach(back.ClickOn(target));
        return null;
    }

    // tg: code/datums/components/mob_chain.dm:165
    [SignalHandler]
    public void on_glide_size_changed(mob_living body, float? new_size) => back?.set_glide_size(new_size);

    // tg: code/datums/components/mob_chain.dm:170
    [SignalHandler]
    public void on_adjust_stamina(mob_living body, object type, object amount, float? forced)
    {
        if (!Dm.truthy(forced) && back != null)
            Waiting.NoSleep(back.adjust_stamina_loss(amount, forced: forced));
    }

    // tg: code/datums/components/mob_chain.dm:177
    [SignalHandler]
    public object on_adjust_damage(mob_living body, object type, object amount, float? forced)
    {
        if (back == null || Dm.truthy(forced))
            return null;
        switch (type)
        {
            case BRUTE: Waiting.NoSleep(back.adjust_brute_loss(amount, forced: forced)); break;
            case BURN: Waiting.NoSleep(back.adjust_fire_loss(amount, forced: forced)); break;
            case TOX: Waiting.NoSleep(back.adjust_tox_loss(amount, forced: forced)); break;
            case OXY: Waiting.NoSleep(back.adjust_oxy_loss(amount, forced: forced)); break;
        }
        return COMPONENT_IGNORE_CHANGE;
    }

    // tg: code/datums/components/mob_chain.dm:193
    [SignalHandler]
    public object on_limb_damage(mob_living body, object limb, object brute, object burn)
    {
        if (back == null)
            return null;
        if (Dm.truthy(brute))
            Waiting.NoSleep(back.adjust_brute_loss(brute, updating_health: FALSE));
        if (Dm.truthy(burn))
            Waiting.NoSleep(back.adjust_fire_loss(burn, updating_health: FALSE));
        if (Dm.truthy(brute) || Dm.truthy(burn))
            Waiting.NoSleep(back.updatehealth());
        return COMPONENT_PREVENT_LIMB_DAMAGE;
    }
}

// tg: code/datums/components/mob_chain.dm:208
public partial class datum_action_cooldown_worm_contract : datum_action_cooldown
{
    // tg: code/datums/components/mob_chain.dm:218
    public override DmTask<object> Activate(atom target = null)
    {
        owner.SEND_SIGNAL(COMSIG_MOB_CHAIN_CONTRACT, Dm.list(owner));
        StartCooldown();
        return DmTask<object>.FromResult(null);
    }
}
