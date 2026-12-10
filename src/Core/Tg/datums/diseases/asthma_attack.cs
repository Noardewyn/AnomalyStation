// Translated from tgstation (snapshot 1d99bd7f): code/datums/diseases/asthma_attack.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the asthma quirk's attacks); the var blocks are generated.

// tg: code/datums/diseases/asthma_attack.dm:1
public partial class datum_disease_asthma_attack : datum_disease
{
    /// A assoc list of (severity -> string), where string will be suffixed to our name in (suffix) format.
    // tg: code/datums/diseases/asthma_attack.dm:40  (var/static/list)
    public static DmList severity_to_suffix => TgState.Current.datum_disease_asthma_attack__severity_to_suffix ??= Dm.list(
        Dm.kv(DISEASE_SEVERITY_MEDIUM, "Minor"),
        Dm.kv(DISEASE_SEVERITY_HARMFUL, "Moderate"),
        Dm.kv(DISEASE_SEVERITY_DANGEROUS, "Severe"),
        Dm.kv(DISEASE_SEVERITY_BIOHAZARD, "EXTREME"));

    // tg: code/datums/diseases/asthma_attack.dm:50
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        suffix_name();
        time_to_start_remission = world.time + rand(Dm.num(min_time_til_remission), Dm.num(max_time_til_remission));
    }

    // tg: code/datums/diseases/asthma_attack.dm:57
    public override async DmTask<object> try_infect(mob_living infectee = null, float? make_copy = null)
    {
        if (get_asthma_quirk() == null)
            return FALSE;
        if (HAS_TRAIT(infectee, TRAIT_NOBREATH))
            return FALSE;
        return await base.try_infect(infectee, make_copy);
    }

    /// Adds our suffix via [severity_to_suffix] in the format of (suffix) to our name.
    // tg: code/datums/diseases/asthma_attack.dm:66
    public virtual void suffix_name()
    {
        name = Dm.text("[] ([])", name, severity_to_suffix[severity]);
    }

    /// Returns the asthma quirk of our victim. As we can only be applied to asthmatics, this should never return null.
    // tg: code/datums/diseases/asthma_attack.dm:70
    public virtual datum_quirk_item_quirk_asthma get_asthma_quirk(mob_living target = null)
    {
        target ??= affected_mob;
        return Dm.locate<datum_quirk_item_quirk_asthma>(target?.quirks);
    }

    // tg: code/datums/diseases/asthma_attack.dm:75
    public override async DmTask<object> stage_act(object seconds_per_tick = null)
    {
        object dot = await base.stage_act(seconds_per_tick);
        if (!Dm.truthy(dot))
            return dot;

        if (HAS_TRAIT(affected_mob, TRAIT_NOBREATH))
        {
            await cure();
            return FALSE;
        }

        var asthma_quirk = get_asthma_quirk();
        object inflammation = stage_to_inflammation_per_second?[Dm.str(stage)];
        if (Dm.truthy(inflammation))
            asthma_quirk.adjust_inflammation(Dm.num(inflammation) * Dm.num(seconds_per_tick));

        if (!(world.time >= Dm.num(time_to_start_remission)))
            return dot;

        if (!Dm.truthy(in_remission))
        {
            in_remission = TRUE;
            stage_prob = 0;
            name = Dm.text("[] (Remission)", name);
            desc = Dm.text("[] <i>The attack has entered remission. It will slowly decrease in intensity before vanishing.</i>", desc);
        }
        progress_to_stage_demotion += (progress_to_demotion_per_second * Dm.num(seconds_per_tick));
        if (progress_to_stage_demotion >= progress_needed_to_demote)
        {
            progress_to_stage_demotion = 0;
            await update_stage(stage - 1);
        }
        return dot;
    }
}

// TYPES OF ASTHMA ATTACK

// tg: code/datums/diseases/asthma_attack.dm:104
public partial class datum_disease_asthma_attack_minor : datum_disease_asthma_attack
{
    // tg: code/datums/diseases/asthma_attack.dm:119
    public override async DmTask<object> stage_act(object seconds_per_tick = null)
    {
        object dot = await base.stage_act(seconds_per_tick);
        if (!Dm.truthy(dot))
            return FALSE;

        if (SPT_PROB(5, seconds_per_tick))
            to_chat(affected_mob, span_warning(Dm.str(pick(Dm.list(I18n.T("Mucous runs down the back of your throat."), I18n.T("You swallow excess mucus."))))));
        return dot;
    }
}

// tg: code/datums/diseases/asthma_attack.dm:127
public partial class datum_disease_asthma_attack_moderate : datum_disease_asthma_attack
{
    // tg: code/datums/diseases/asthma_attack.dm:143
    public override async DmTask<object> stage_act(object seconds_per_tick = null)
    {
        object dot = await base.stage_act(seconds_per_tick);
        if (!Dm.truthy(dot))
            return FALSE;

        if (SPT_PROB(15, seconds_per_tick))
            to_chat(affected_mob, span_warning(Dm.str(pick(Dm.list(I18n.T("Mucous runs down the back of your throat."), I18n.T("You swallow excess mucus."))))));
        if (stage < 4 || !SPT_PROB(10, seconds_per_tick))
            return dot;
        to_chat(affected_mob, span_warning(I18n.T("You briefly choke on the mucus piling in your throat!")));
        affected_mob.losebreath++;
        return dot;
    }
}

// tg: code/datums/diseases/asthma_attack.dm:157
public partial class datum_disease_asthma_attack_severe : datum_disease_asthma_attack
{
    // tg: code/datums/diseases/asthma_attack.dm:177
    public override async DmTask<object> stage_act(object seconds_per_tick = null)
    {
        object dot = await base.stage_act(seconds_per_tick);
        if (!Dm.truthy(dot))
            return FALSE;

        if (stage > 1)
            visibility_flags = Dm.bitand(visibility_flags, Dm.bitnot(HIDDEN_SCANNER)); // revealed

        if (SPT_PROB(15, seconds_per_tick))
            to_chat(affected_mob, span_warning(Dm.str(pick(Dm.list(I18n.T("Mucous runs down the back of your throat."), I18n.T("You swallow excess mucus."))))));
        else if (SPT_PROB(20, seconds_per_tick))
            await affected_mob.emote("cough");

        if (stage < 4 || !SPT_PROB(15, seconds_per_tick))
            return dot;
        to_chat(affected_mob, span_warning(I18n.T("You briefly choke on the mucus piling in your throat!")));
        affected_mob.losebreath++;
        return dot;
    }
}

// tg: code/datums/diseases/asthma_attack.dm:195
public partial class datum_disease_asthma_attack_critical : datum_disease_asthma_attack
{
    // tg: code/datums/diseases/asthma_attack.dm:219
    public override async DmTask<object> stage_act(object seconds_per_tick = null)
    {
        object dot = await base.stage_act(seconds_per_tick);
        if (!Dm.truthy(dot))
            return FALSE;

        if (stage < 5)
        {
            if (SPT_PROB(75, seconds_per_tick))
                to_chat(affected_mob, span_warning(Dm.str(pick(Dm.list(I18n.T("Mucous runs down the back of your throat."), I18n.T("You swallow excess mucus."))))));
        }

        float wheeze_chance = 0;
        if (!Dm.truthy(warned_user) && stage >= 5)
        {
            to_chat(affected_mob, span_userdanger(I18n.T("You feel like your lungs are filling with fluid! It's getting incredibly hard to breathe!")));
            warned_user = TRUE;
        }

        switch ((int)stage)
        {
            case 1:
                wheeze_chance = 0;
                break;
            case 2:
                wheeze_chance = 20;
                break;
            case 3:
                wheeze_chance = 40;
                break;
            case 4:
                wheeze_chance = 60;
                break;
            case 5:
                wheeze_chance = 80;
                if (!Dm.truthy(in_remission))
                    stage_prob = 10; // slow it down significantly
                break;
            case 6:
                if (!Dm.truthy(max_stage_reached))
                {
                    max_stage_reached = TRUE;
                    to_chat(affected_mob, span_userdanger(I18n.T("You feel your windpipe squeeze shut!")));
                }
                wheeze_chance = 0;
                if (SPT_PROB(10, seconds_per_tick))
                    await affected_mob.emote("gag");
                var asthma_quirk = get_asthma_quirk();
                asthma_quirk.adjust_inflammation(float.PositiveInfinity);
                break;
        }

        if (SPT_PROB(wheeze_chance, seconds_per_tick))
            await affected_mob.emote("wheeze");

        if (stage < 4 || !SPT_PROB(15, seconds_per_tick))
            return dot;
        to_chat(affected_mob, span_warning(I18n.T("You briefly choke on the mucus piling in your throat!")));
        affected_mob.losebreath++;
        return dot;
    }
}

public sealed partial class TgState
{
    // tg: code/datums/diseases/asthma_attack.dm:40  /datum/disease/asthma_attack's var/static/list/severity_to_suffix
    internal DmList datum_disease_asthma_attack__severity_to_suffix;
}
