// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/easy_ignite.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: what a flame, a hot tool, a burning shot or a welder sets alight (oil blood: a decal is lit by the last three). The var block is generated.

/// Creates a hotspot and deletes the owner atom upon being exposed to high temperatures, by Melbert
// tg: code/datums/elements/easy_ignite.dm:2
public partial class datum_element_easy_ignite : datum_element
{
    // tg: code/datums/elements/easy_ignite.dm:8
    [DmParams("target", "required_temp")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object required_temp = Dm.arg(__extra, 0) ?? 480;
        object dot = await base.Attach(target, __extra);
        if (!isatom(target) || isarea(target))
            return ELEMENT_INCOMPATIBLE;

        this.required_temp = Dm.num(required_temp);
        RegisterSignal(target, COMSIG_ATOM_ITEM_INTERACTION, nameof(attackby_react));
        RegisterSignal(target, COMSIG_ATOM_FIRE_ACT, nameof(flame_react));
        RegisterSignal(target, COMSIG_ATOM_BULLET_ACT, nameof(projectile_react));
        RegisterSignal(target, COMSIG_ATOM_TOOL_ACT(TOOL_WELDER), nameof(welder_react));
        if (isturf(target))
            RegisterSignal(target, COMSIG_TURF_EXPOSE, nameof(hotspots_react));
        return dot;
    }

    // tg: code/datums/elements/easy_ignite.dm:21
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, COMSIG_ATOM_ITEM_INTERACTION);
        UnregisterSignal(source, COMSIG_ATOM_FIRE_ACT);
        UnregisterSignal(source, COMSIG_ATOM_BULLET_ACT);
        UnregisterSignal(source, COMSIG_ATOM_TOOL_ACT(TOOL_WELDER));
        if (isturf(source))
            UnregisterSignal(source, COMSIG_TURF_EXPOSE);
        return dot;
    }

    // tg: code/datums/elements/easy_ignite.dm:30
    public virtual void ignite(atom igniting = null, mob user = null)
    {
        bool delete_after = true;

        igniting.visible_message(span_warning(I18n.T("[] catch[] fire!", igniting, igniting.p_es())), span_warning(I18n.T("You ignite into flames!")));
        Dm.@new<obj_effect_hotspot>(isturf(igniting) ? igniting : igniting.loc);

        if (isturf(igniting))
        {
            turf parent_turf = (turf)igniting;
            Waiting.NoSleep(parent_turf.ScrapeAway(1, CHANGETURF_INHERIT_AIR));
            delete_after = false;
        }

        // Logging-related
        string log_message = Dm.text("ignited []", igniting);
        if (user != null)
            user.log_message(log_message, LOG_ATTACK, log_globally: FALSE); //only individual log
        else
        {
            log_message = Dm.text("[] ", key_name(user)) + log_message + " by fire";
            log_attack(log_message);
        }

        if (delete_after && !QDELETED(igniting))
            qdel(igniting);
    }

    // tg: code/datums/elements/easy_ignite.dm:54
    [SignalHandler]
    public virtual void flame_react(atom source = null, object exposed_temperature = null, object exposed_volume = null)
    {
        if (Dm.num(exposed_temperature) > required_temp)
            ignite(source);
    }

    // tg: code/datums/elements/easy_ignite.dm:60
    [SignalHandler]
    public virtual void hotspots_react(atom source = null, object air = null, object exposed_temperature = null)
    {
        if (Dm.num(exposed_temperature) > required_temp)
            ignite(source);
    }

    // tg: code/datums/elements/easy_ignite.dm:66
    [SignalHandler]
    public virtual object attackby_react(atom source = null, mob user = null, obj_item tool = null, object modifiers = null)
    {
        if (Dm.num(tool.get_temperature()) < FIRE_MINIMUM_TEMPERATURE_TO_EXIST)
            return NONE;

        if (!item_ignition(source, tool, user))
            return ITEM_INTERACT_BLOCKING;

        ignite(source, user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/datums/elements/easy_ignite.dm:78
    [SignalHandler]
    public virtual void projectile_react(atom source = null, obj_projectile shot = null)
    {
        if (Dm.eq(shot.damage_type, BURN) && Dm.num(shot.damage) > 0)
            ignite(source, shot.firer as mob);
    }

    // tg: code/datums/elements/easy_ignite.dm:84
    [SignalHandler]
    public virtual object welder_react(atom source = null, mob user = null, obj_item tool = null)
    {
        if (Dm.num(tool.get_temperature()) < FIRE_MINIMUM_TEMPERATURE_TO_EXIST)
            return NONE;

        if (!item_ignition(source, tool, user))
            return ITEM_INTERACT_BLOCKING;
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/datums/elements/easy_ignite.dm:94
    public virtual bool item_ignition(atom source = null, obj_item tool = null, mob user = null)
    {
        if (Dm.num(tool.get_temperature()) >= required_temp)
        {
            source.visible_message(
                span_warning(I18n.T("[] ignites [] with []!", user, source, tool)),
                span_warning(I18n.T("You ignite [] with []!", source, tool)));
            ignite(source, user);
            return true;
        }

        source.visible_message(
            span_warning(I18n.T("[] tries to ignite [] with []!", user, source, tool)),
            span_warning(I18n.T("You try to ignite [] with [], but it's not hot enough!", source, tool)));
        return false;
    }
}
