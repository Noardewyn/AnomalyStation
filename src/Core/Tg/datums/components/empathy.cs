// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/empathy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// Empath quirk component, it's a component because it can be applied in ways that don't give you the quirk. (For health analyzer purposes)
// tg: code/datums/components/empathy.dm:3
public partial class datum_component_empathy : datum_component
{
    // tg: code/datums/components/empathy.dm:25
    [DmParams("seen_it", "visible_info", "self_empath", "sense_dead", "sense_whisper", "smite_target")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object seen_it = Dm.arg(__extra, 0) ?? FALSE;
        object visible_info = Dm.arg(__extra, 1) ?? ALL;
        object self_empath = Dm.arg(__extra, 2) ?? FALSE;
        object sense_dead = Dm.arg(__extra, 3) ?? FALSE;
        object sense_whisper = Dm.arg(__extra, 4) ?? TRUE;
        object smite_target = Dm.arg(__extra, 5) ?? TRUE;
        if (!isliving(parent))
            return COMPONENT_INCOMPATIBLE;
        this.seen_it = Dm.num(seen_it);
        this.visible_info = Dm.num(visible_info);
        this.self_empath = Dm.num(self_empath);
        this.sense_dead = Dm.num(sense_dead);
        this.sense_whisper = Dm.num(sense_whisper);
        this.smite_target = Dm.num(smite_target);

        if (Dm.truthy(sense_whisper))
            ADD_TRAIT(parent, TRAIT_SEE_MASK_WHISPER, REF(this));
        return null;
    }

    // tg: code/datums/components/empathy.dm:38
    public override DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_CARBON_MID_EXAMINE, nameof(get_empath_info));
        RegisterSignal(parent, COMSIG_ON_LAY_ON_HANDS, nameof(on_hands_laid));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/components/empathy.dm:42
    [SignalHandler]
    public virtual void get_empath_info(datum source = null, mob_living target = null, DmList examine_list = null)
    {
        if (Dm.eq(target.stat, DEAD))
            return;
        if (HAS_TRAIT(target, TRAIT_FAKEDEATH))
        {
            if (Dm.truthy(sense_dead))
                Dm.append(ref examine_list, I18n.T("Something about this dead body doesn't look right..."));
            else
                return;
        }
        var living_parent = parent as mob_living;
        if (target == living_parent && !Dm.truthy(self_empath))
            return;

        object t_They = target.p_They();
        object t_their = target.p_their();
        object t_Their = target.p_Their();
        object t_are = target.p_are();
        // tg calls p_s() on the component itself, a datum, whose p_s() is always "s" (kept as tg has it)
        object s = p_s();

        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_COMBAT)) && Dm.truthy(target.combat_mode))
            Dm.append(ref examine_list, I18n.T("[] seem[] to be on guard.", t_They, s));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_OXY)) && Dm.num(target.get_oxy_loss()) >= 10)
            Dm.append(ref examine_list, I18n.T("[] seem[] winded.", t_They, s));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_TOX)) && Dm.num(target.get_tox_loss()) >= 10)
            Dm.append(ref examine_list, I18n.T("[] seem[] sickly.", t_They, s));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_SANITY)) && Dm.num(target.mob_mood.sanity) <= SANITY_DISTURBED)
            Dm.append(ref examine_list, I18n.T("[] seem[] distressed.", t_They, s));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_BLIND)) && Dm.truthy(target.is_blind()))
            Dm.append(ref examine_list, I18n.T("[] appear[] to be staring off into space.", t_They, s));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_DEAF)) && HAS_TRAIT(target, TRAIT_DEAF))
            Dm.append(ref examine_list, I18n.T("[] appear[] to not be responding to noises.", t_They, s));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_HOT)) && Dm.num(target.bodytemperature) > Dm.num(target.get_body_temp_heat_damage_limit()))
            Dm.append(ref examine_list, I18n.T("[] [] flushed and wheezing.", t_They, t_are));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_COLD)) && Dm.num(target.bodytemperature) < Dm.num(target.get_body_temp_cold_damage_limit()))
            Dm.append(ref examine_list, I18n.T("[] [] shivering.", t_They, t_are));
        if (Dm.truthy(Dm.bitand(visible_info, EMPATH_SEE_EVIL)) && HAS_TRAIT(target, TRAIT_EVIL))
        {
            Dm.append(ref examine_list, I18n.T("[] eyes radiate with a unfeeling, cold detachment. There is nothing but darkness within [] soul.", t_Their, t_their));
            if (Dm.num(living_parent.mind?.holy_role) >= HOLY_ROLE_PRIEST)
                Dm.append(ref examine_list, span_warning(I18n.T("PERFECT FOR SMITING!!")));
            else if (!Dm.truthy(seen_it))
            {
                seen_it = TRUE;
                Waiting.NoSleep(living_parent.add_mood_event("encountered_evil", typeof(datum_mood_event_encountered_evil)));
                Waiting.NoSleep(living_parent.set_jitter_if_lower(15 * SECONDS));
            }
        }
    }

    // tg: code/datums/components/empathy.dm:83
    [SignalHandler]
    public virtual object on_hands_laid(datum source = null, mob_living_carbon smiter = null)
    {
        if (iscarbon(parent))
        {
            var carbon_parent = (mob_living_carbon)parent;
            if (Dm.truthy(Dm.bitand(carbon_parent.mob_biotypes, MOB_UNDEAD)))
                return FALSE;
        }
        if (Dm.truthy(smite_target) && HAS_TRAIT(smiter, TRAIT_EVIL))
            return TRUE;
        return FALSE;
    }

    // tg: code/datums/components/empathy.dm:93
    public override DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, COMSIG_CARBON_MID_EXAMINE);
        return DmTask.CompletedTask;
    }

    // tg: code/datums/components/empathy.dm:96
    public override object Destroy(float? force = null)
    {
        REMOVE_TRAIT(parent, TRAIT_SEE_MASK_WHISPER, REF(this));
        return base.Destroy(force);
    }
}
