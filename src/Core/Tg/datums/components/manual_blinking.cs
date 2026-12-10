// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/manual_blinking.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/components/manual_blinking.dm:1
public partial class datum_component_manual_blinking : datum_component
{
    // tg: code/datums/components/manual_blinking.dm:20
    [DmParams("damage_rate", "warning_delay", "grace_period", "display_message")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object damage_rate = Dm.arg(__extra, 0) ?? 1;
        object warning_delay = Dm.arg(__extra, 1) ?? 20 * SECONDS;
        object grace_period = Dm.arg(__extra, 2) ?? 6 * SECONDS;
        object display_message = Dm.arg(__extra, 3) ?? TRUE;
        if (!iscarbon(parent))
            return COMPONENT_INCOMPATIBLE;

        this.damage_rate = Dm.num(damage_rate);
        this.warning_delay = Dm.num(warning_delay);
        this.grace_period = Dm.num(grace_period);
        this.display_message = Dm.num(display_message);

        var carbon_parent = parent as mob_living_carbon;
        ADD_TRAIT(carbon_parent, TRAIT_PREVENT_BLINK_LOOPS, REF(this));
        await carbon_parent.update_eyes();
        parent_eyes = carbon_parent.get_organ_slot(ORGAN_SLOT_EYES) as obj_item_organ_eyes;

        if (parent_eyes == null || Dm.truthy(IS_ROBOTIC_ORGAN(parent_eyes)))
            return null;

        START_PROCESSING(SSdcs, this);
        last_blink = world.time;
        if (Dm.truthy(display_message))
            to_chat(carbon_parent, span_notice(I18n.T("You suddenly realize you're blinking manually.")));
        return null;
    }

    // tg: code/datums/components/manual_blinking.dm:43
    public override object Destroy(float? force = null)
    {
        REMOVE_TRAIT(parent, TRAIT_PREVENT_BLINK_LOOPS, REF(this));
        parent_eyes = null;
        STOP_PROCESSING(SSdcs, this);
        if (Dm.truthy(display_message))
            to_chat(parent, span_notice(I18n.T("You revert back to automatic blinking.")));
        var carbon_parent = parent as mob_living_carbon;
        carbon_parent.cure_blind(REF(this));
        Waiting.NoSleep(carbon_parent.update_eyes());
        return base.Destroy(force);
    }

    // tg: code/datums/components/manual_blinking.dm:54
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_MOB_EMOTE, nameof(check_emote));
        RegisterSignal(parent, COMSIG_CARBON_GAIN_ORGAN, nameof(check_added_organ));
        RegisterSignal(parent, COMSIG_CARBON_LOSE_ORGAN, nameof(check_removed_organ));
        RegisterSignal(parent, COMSIG_LIVING_REVIVE, nameof(restart));
        RegisterSignal(parent, COMSIG_LIVING_DEATH, nameof(pause));
        RegisterSignal(parent, COMSIG_MOB_REAGENTS_DROPPED_INTO_EYES, nameof(on_dropper));
    }

    // tg: code/datums/components/manual_blinking.dm:62
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_MOB_EMOTE, COMSIG_CARBON_GAIN_ORGAN, COMSIG_CARBON_LOSE_ORGAN, COMSIG_LIVING_REVIVE, COMSIG_LIVING_DEATH, COMSIG_MOB_REAGENTS_DROPPED_INTO_EYES));
        await base.UnregisterFromParent(__extra);
    }

    // tg: code/datums/components/manual_blinking.dm:65
    [SignalHandler]
    public virtual void restart()
    {
        START_PROCESSING(SSdcs, this);
    }

    // tg: code/datums/components/manual_blinking.dm:70
    [SignalHandler]
    public virtual void pause()
    {
        STOP_PROCESSING(SSdcs, this);
    }

    // tg: code/datums/components/manual_blinking.dm:75
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        float last = Dm.num(last_blink);
        if (world.time > (last + warning_delay + grace_period))
        {
            if (!Dm.truthy(warn_dying))
            {
                to_chat(parent, span_userdanger(I18n.T("Your eyes begin to wither, you need to blink!")));
                warn_dying = TRUE;
            }
            Waiting.NoSleep(parent_eyes.apply_organ_damage(damage_rate));
        }
        else if (world.time > (last + warning_delay))
        {
            if (!Dm.truthy(warn_grace))
            {
                to_chat(parent, span_danger(I18n.T("You feel a need to blink!")));
                warn_grace = TRUE;
            }
        }
        return null;
    }

    // tg: code/datums/components/manual_blinking.dm:86
    [SignalHandler]
    public virtual void check_added_organ(mob who_cares = null, obj_item_organ added_organ = null)
    {
        if (added_organ is obj_item_organ_eyes added_eyes)
        {
            parent_eyes = added_eyes;
            if (Dm.truthy(IS_ROBOTIC_ORGAN(parent_eyes)))
            {
                parent_eyes = null;
                return;
            }
            last_blink = world.time;
            START_PROCESSING(SSdcs, this);
        }
    }

    // tg: code/datums/components/manual_blinking.dm:98
    [SignalHandler]
    public virtual void check_removed_organ(mob who_cares = null, obj_item_organ removed_organ = null)
    {
        if (removed_organ == parent_eyes)
        {
            parent_eyes = null;
            STOP_PROCESSING(SSdcs, this);
        }
    }

    // tg: code/datums/components/manual_blinking.dm:105
    [SignalHandler]
    public virtual void check_emote(mob_living_carbon user = null, datum_emote emote = null)
    {
        if (!Dm.@in(emote.type, valid_emotes))
            return;

        warn_grace = FALSE;
        warn_dying = FALSE;
        last_blink = world.time;
        Waiting.NoSleep(user.become_blind(REF(this)));
        _addtimer(Dm.@new<datum_callback>(user, nameof(mob_living.remove_status_effect), typeof(datum_status_effect_grouped_blindness), REF(this)), 0.15f * SECONDS, file: "code/datums/components/manual_blinking.dm", line: 116);
    }

    // tg: code/datums/components/manual_blinking.dm:118
    [SignalHandler]
    public virtual void on_dropper(datum source = null, mob_living user = null, atom dropper = null, datum_reagents reagents = null, object fraction = null)
    {
        float saline_amount = Dm.num(reagents.get_reagent_amount(typeof(datum_reagent_medicine_salglu_solution))) * Dm.num(fraction);
        if (saline_amount >= min_saline)
        {
            warn_grace = FALSE;
            warn_dying = FALSE;
            last_blink = world.time;
        }
    }
}
