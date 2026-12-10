// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/blood_deficiency.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/blood_deficiency.dm:1
public partial class datum_quirk_blooddeficiency : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/blood_deficiency.dm:14
    public override DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_HUMAN_ON_HANDLE_BLOOD, nameof(lose_blood));

        var human_holder = quirk_holder as mob_living_carbon_human;
        if (human_holder == null)
            return DmTask.CompletedTask;
        update_mail(human_quirk_holder: human_holder, new_blood_type: human_holder.get_bloodtype() as datum_blood_type); // matches the mail goodies blood bag to our blood type
        RegisterSignal(quirk_holder, COMSIG_CARBON_CHANGED_BLOOD_TYPE, nameof(update_mail));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/blood_deficiency.dm:24
    public override DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, Dm.list(COMSIG_HUMAN_ON_HANDLE_BLOOD, COMSIG_CARBON_CHANGED_BLOOD_TYPE));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/negative_quirks/blood_deficiency.dm:27
    public override object is_species_appropriate(object mob_species = null)
    {
        var species_traits = ((datum_species)GLOB.species_prototypes[mob_species]).inherent_traits;
        if (Dm.@in(TRAIT_NOBLOOD, species_traits))
            return FALSE;
        if (Dm.@in(TRAIT_NOBREATH, species_traits))
            return FALSE;
        return base.is_species_appropriate(mob_species);
    }

    // tg: code/datums/quirks/negative_quirks/blood_deficiency.dm:35
    [SignalHandler]
    public virtual void lose_blood(datum source = null, object seconds_per_tick = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;

        if (Dm.num(human_holder.stat) == DEAD)
            return;

        human_holder.adjust_blood_volume(-((datum_species)human_holder.dna.species).blood_deficiency_drain_rate * Dm.num(seconds_per_tick), minimum: min_blood);
    }

    /// Try to update the mail goodies to match the quirk holder's blood type. If we fail for whatever reason then it will just default to the initial O- blood pack that we start with.
    // tg: code/datums/quirks/negative_quirks/blood_deficiency.dm:46
    [SignalHandler]
    public virtual void update_mail(mob_living_carbon_human human_quirk_holder = null, datum_blood_type new_blood_type = null, object update_cached_blood_dna_info = null)
    {
        if (Dm.@in(TRAIT_NOBLOOD, ((datum_species)human_quirk_holder.dna.species).inherent_traits))
        {
            mail_goodies.Cut();
            return;
        }

        if (new_blood_type == null)
            return;

        foreach (Type blood_bag in Dm.each(typesof(typeof(obj_item_reagent_containers_blood))))
        {
            if (Dm.initial(blood_bag, (obj_item_reagent_containers_blood p) => p.blood_type) == new_blood_type.type)
            {
                mail_goodies = Dm.list(blood_bag);
                return;
            }
        }
    }
}
