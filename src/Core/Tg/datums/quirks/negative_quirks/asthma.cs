// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/asthma.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/asthma.dm:1
public partial class datum_quirk_item_quirk_asthma : datum_quirk_item_quirk
{
    /// Assoc list of (/datum/disease/asthma_attack typepath -> number). Used in pickweight for when we pick a random asthma attack to apply.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:55  (var/static/list)
    public static DmList asthma_attack_rarities => TgState.Current.datum_quirk_item_quirk_asthma__asthma_attack_rarities ??= Dm.list(
        Dm.kv(typeof(datum_disease_asthma_attack_minor), 300),
        Dm.kv(typeof(datum_disease_asthma_attack_moderate), 400),
        Dm.kv(typeof(datum_disease_asthma_attack_severe), 100),
        Dm.kv(typeof(datum_disease_asthma_attack_critical), 1)); // this can quickly kill you, so its rarity is justified

    // tg: code/datums/quirks/negative_quirks/asthma.dm:62
    public override async DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_CARBON_EXPOSED_TO_SMOKE, nameof(holder_exposed_to_smoke));
        RegisterSignal(quirk_holder, COMSIG_CARBON_LOSE_ORGAN, nameof(organ_removed));
        RegisterSignal(quirk_holder, COMSIG_ATOM_EXPOSE_REAGENTS, nameof(exposed_to_reagents));
        RegisterSignal(quirk_holder, COMSIG_LIVING_POST_FULLY_HEAL, nameof(on_full_heal));
        RegisterSignal(quirk_holder, COMSIG_LIVING_LIFE, nameof(on_life));
        await DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/asthma.dm:69
    public override async DmTask add_unique(client client_source = null)
    {
        await base.add_unique(client_source);

        var rescue_inhaler = Dm.@new<obj_item_inhaler_albuterol_asthma>(get_turf(quirk_holder));
        await give_item_to_holder(rescue_inhaler, Dm.list(LOCATION_BACKPACK, LOCATION_HANDS), flavour_text: I18n.T("You can use this to quickly relieve the symptoms of your asthma."));

        next_attack_cooldown = world.time + time_first_attack_can_happen; // COOLDOWN_START
    }

    // tg: code/datums/quirks/negative_quirks/asthma.dm:77
    public override async DmTask remove(params object[] __extra)
    {
        await base.remove(__extra);

        if (current_attack != null)
            await current_attack.cure();
        UnregisterSignal(quirk_holder, Dm.list(COMSIG_CARBON_EXPOSED_TO_SMOKE, COMSIG_CARBON_LOSE_ORGAN, COMSIG_ATOM_EXPOSE_REAGENTS, COMSIG_LIVING_POST_FULLY_HEAL, COMSIG_LIVING_LIFE));
    }

    // tg: code/datums/quirks/negative_quirks/asthma.dm:83
    public virtual void on_life(mob_living source = null, object seconds_per_tick = null)
    {
        if (quirk_holder.stat == DEAD || HAS_TRAIT(quirk_holder, TRAIT_STASIS))
            return;

        var holder_lungs = quirk_holder.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs;
        if (holder_lungs == null)
            return;

        float spt = Dm.num(seconds_per_tick);
        adjust_inflammation(-passive_inflammation_reduction * spt);

        var holder_histamine = ((datum_reagents)quirk_holder.reagents).has_reagent(typeof(datum_reagent_toxin_histamine)) as datum_reagent_toxin_histamine;
        if (holder_histamine != null)
        {
            if (Dm.truthy(holder_histamine.overdosed)) // uh oh!
            {
                if (SPT_PROB(15, seconds_per_tick))
                    to_chat(quirk_holder, span_boldwarning(I18n.T("You feel your neck swelling, squeezing on your windpipe more and more!")));
                adjust_inflammation(histamine_OD_inflammation * spt);
            }
            else
            {
                if (SPT_PROB(5, seconds_per_tick))
                    to_chat(quirk_holder, span_warning(I18n.T("You find yourself wheezing a little harder as your neck swells...")));
                adjust_inflammation(histamine_inflammation * spt);
            }
        }

        var albuterol = ((datum_reagents)quirk_holder.reagents).has_reagent(typeof(datum_reagent_medicine_albuterol)) as datum_reagent_medicine_albuterol;
        if (albuterol == null) // sanity - couldve been purged. can be 0 or null which is why we just use a !
            inhaled_albuterol = 0;
        else
            inhaled_albuterol = min(Dm.num(albuterol.volume), inhaled_albuterol);

        if (inhaled_albuterol > 0)
            adjust_inflammation(-(albuterol_inflammation_reduction * spt));

        // asthma attacks dont happen if theres no client, because they can just kill you and some need immediate response
        else if (quirk_holder.client != null && current_attack == null && world.time >= next_attack_cooldown && SPT_PROB(chance_for_attack_to_happen_per_second, seconds_per_tick))
            do_asthma_attack();
    }

    /// Causes an asthma attack via infecting our owner with the attack disease. Notifies ghosts.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:120
    public virtual void do_asthma_attack()
    {
        var typepath = (Type)pick_weight(asthma_attack_rarities);

        current_attack = (datum_disease_asthma_attack)Dm.@new(typepath);
        Waiting.NoSleep(current_attack.infect(quirk_holder, make_copy: FALSE)); // dont leave make_copy on TRUE. worst mistake ive ever made
        RegisterSignal(current_attack, COMSIG_QDELETING, nameof(attack_deleting));

        if (Dm.truthy(current_attack.alert_ghosts))
            notify_ghosts(I18n.T("[] is having an asthma attack: []!", quirk_holder, current_attack.name), source: quirk_holder, notify_flags: NOTIFY_CATEGORY_NOFLASH, header: I18n.T("Asthma attack!"));
    }

    /// Setter proc for [inflammation]. Adjusts the amount by lung health, adjusts pressure mult, gives feedback messages if silent is FALSE.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:131
    public virtual void adjust_inflammation(object amount = null, float? silent = null)
    {
        silent ??= FALSE;
        float amt = Dm.num(amount);
        float old_inflammation = inflammation;

        var holder_lungs = quirk_holder.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs;
        float health_mult = get_lung_health_mult();
        if (amt > 0) // make it worse
            amt *= (2 - health_mult);
        else // reduce the reduction
            amt *= health_mult;

        float old_pressure_mult = get_pressure_mult();
        inflammation = Dm.clamp(inflammation + amt, 0, max_inflammation);
        float difference = (old_inflammation - inflammation);
        if (difference != 0)
        {
            float new_pressure_mult = get_pressure_mult();
            float pressure_difference = new_pressure_mult - old_pressure_mult;

            holder_lungs?.adjust_received_pressure_mult(pressure_difference);

            if (!Dm.truthy(silent))
                Waiting.Detach(do_inflammation_change_feedback(difference)); // INVOKE_ASYNC
        }
    }

    /// Setter proc for [inhaled_albuterol]. Adjusts inflammation immediately.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:154
    public virtual void adjust_albuterol_levels(object adjustment = null)
    {
        float adj = Dm.num(adjustment);
        if (adj > 0)
        {
            var holder_lungs = quirk_holder.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs;

            if (holder_lungs == null || holder_lungs.received_pressure_mult <= 0) // it didnt go into the lungs get fucked
                return;

            adjust_inflammation(-(albuterol_inflammation_reduction * albuterol_immediate_reduction_mult));
        }

        inhaled_albuterol += adj;
    }

    /// Returns the pressure mult to be applied to our lungs.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:166
    public virtual float get_pressure_mult()
    {
        float virtual_max = (max_inflammation * hit_max_mult_at_inflammation_percent);

        return (1 - (min(inflammation / virtual_max, 1)));
    }

    /// Sends feedback to our owner of which direction our asthma is intensifying/recovering.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:172
    public virtual async DmTask do_inflammation_change_feedback(object difference = null)
    {
        float diff = Dm.num(difference);
        float change_mult = 1 + (diff / 300); // 300 is arbitrary
        if (diff > 0) // it decreased
        {
            if (prob(1 * change_mult))
            {
                // in my experience with asthma an inhaler causes a bunch of mucous and you tend to cough it up
                to_chat(quirk_holder, span_notice(I18n.T("The phlem in your throat forces you to cough!")));
                await quirk_holder.emote("cough");
            }
        }
        else if (diff < 0) // it increased
        {
            if (prob(1 * change_mult))
                await quirk_holder.emote("wheeze");
            if (prob(5 * change_mult))
                to_chat(quirk_holder, span_warning(I18n.T("You feel your windpipe tightening...")));
        }
    }

    /// Returns the % of health our lungs have, from 1-0. Used in reducing recovery and intensifying inflammation.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:187
    public virtual float get_lung_health_mult()
    {
        var carbon_quirk_holder = quirk_holder as mob_living_carbon;
        var holder_lungs = carbon_quirk_holder.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs;
        if (holder_lungs == null)
            return 1;
        if (Dm.truthy(Dm.bitand(holder_lungs.organ_flags, ORGAN_FAILING)))
            return 0;
        return (1 - (Dm.num(holder_lungs.damage) / holder_lungs.maxHealth));
    }

    /// Signal proc for when we are exposed to smoke. Increases inflammation.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:197
    public virtual void holder_exposed_to_smoke(datum signal_source = null, object seconds_per_tick = null)
    {
        adjust_inflammation(inflammation_on_smoke * Dm.num(seconds_per_tick));
    }

    /// Signal proc for when our lungs are removed. Resets all our variables.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:203
    public virtual void organ_removed(datum signal_source = null, obj_item_organ removed = null)
    {
        if (removed is obj_item_organ_lungs)
            reset_asthma();
    }

    /// Signal proc for when our owner receives reagents. If we receive albuterol via inhalation, we adjust inhaled albuterol by that amount. If we are smoking, we increase inflammation.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:210
    public virtual void exposed_to_reagents(atom source = null, DmList reagents = null, datum_reagents source_reagents = null, object methods = null, object show_message = null)
    {
        float final_total = 0;

        foreach (datum_reagent reagent in Dm.each_cast<datum_reagent>(reagents))
        {
            float amount = Dm.num(reagents[reagent]);
            if (reagent is datum_reagent_medicine_albuterol)
                adjust_albuterol_levels(amount);
            final_total += amount;
        }

        if (!Dm.truthy(Dm.bitand(methods, INHALE)))
            return;
        if (source_reagents?.my_atom is obj_item_cigarette) // smoking is bad, kids
            adjust_inflammation(inflammation_on_smoke * final_total * 5);
    }

    /// Signal proc for when our asthma attack qdels. Unsets our refs to it and resets [next_attack_cooldown].
    // tg: code/datums/quirks/negative_quirks/asthma.dm:227
    public virtual void attack_deleting(datum signal_source = null)
    {
        UnregisterSignal(current_attack, COMSIG_QDELETING);
        current_attack = null;

        next_attack_cooldown = world.time + rand(min_time_between_attacks, max_time_between_attacks); // COOLDOWN_START
    }

    /// Signal handler for COMSIG_LIVING_POST_FULLY_HEAL. Heals our asthma.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:236
    public virtual void on_full_heal(datum signal_source = null, object heal_flags = null)
    {
        if (Dm.truthy(Dm.bitand(heal_flags, HEAL_ORGANS)))
            reset_asthma();
    }

    /// Resets our asthma to normal. No inflammation, no pressure mult.
    // tg: code/datums/quirks/negative_quirks/asthma.dm:243
    public virtual void reset_asthma()
    {
        inflammation = 0;
        var holder_lungs = quirk_holder.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs;
        holder_lungs?.set_received_pressure_mult(Dm.initial(holder_lungs, (obj_item_organ_lungs p) => p.received_pressure_mult)); // holder_lungs::received_pressure_mult
    }
}

public sealed partial class TgState
{
    // tg: code/datums/quirks/negative_quirks/asthma.dm:55  /datum/quirk/item_quirk/asthma's var/static/list/asthma_attack_rarities
    internal DmList datum_quirk_item_quirk_asthma__asthma_attack_rarities;
}
