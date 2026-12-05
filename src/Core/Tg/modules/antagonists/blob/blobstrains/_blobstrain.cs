// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/blob/blobstrains/_blobstrain.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the strain framework (the strains the overmind may roll, the bonuses a strain gives its core, nodes,
// factories, blobs and mobs, the core's points and regeneration, and the reactions every strain may override). The var blocks
// are generated (D111).

public partial class datum_controller_global_vars
{
    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:1  GLOBAL_LIST_INIT(valid_blobstrains, subtypesof(/datum/blobstrain) - list(/datum/blobstrain/reagent, /datum/blobstrain/multiplex))
    public DmList valid_blobstrains;

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:1  (GLOBAL_MANAGED(valid_blobstrains, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalvalid_blobstrains()
    {
        valid_blobstrains = Dm.sub(subtypesof(typeof(datum_blobstrain)), Dm.list(typeof(datum_blobstrain_reagent), typeof(datum_blobstrain_multiplex))) as DmList;
        // DEVIATION(DV926): a strain whose own procs or whose reagent's are not translated yet (inert, types-converter.md 4) is left
        // out, so an overmind never rolls a strain that would run the base's reactions or a reagent that does nothing; the blob's
        // other strains drop this filter.
        foreach (Type strain in Dm.each_cast<Type>(valid_blobstrains.Copy()))
        {
            Type strain_reagent = Dm.initial(strain, (datum_blobstrain p) => (p as datum_blobstrain_reagent)?.reagent) as Type;
            if (strain.IsDefined(typeof(DmInertAttribute), inherit: false) || strain_reagent == null || strain_reagent.IsDefined(typeof(DmInertAttribute), inherit: false))
                valid_blobstrains.Remove(strain);
        }
        Dm.append(ref gvars_datum_init_order, "valid_blobstrains");
    }
}

// tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:3
public partial class datum_blobstrain : datum
{
    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:65
    [DmParams("new_overmind")]
    public override async DmTask New(params object[] __extra)
    {
        mob_eye_blob new_overmind = Dm.arg<mob_eye_blob>(__extra, 0);
        if (new_overmind != null)
            overmind = new_overmind;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:69
    public override object Destroy(float? force = null)
    {
        overmind = null;
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:73
    public virtual async DmTask on_gain()
    {
        overmind.color = complementary_color;

        if (overmind.blob_core != null)
        {
            overmind.blob_core.claim_range += core_range_bonus;
            overmind.blob_core.pulse_range += core_range_bonus;
            overmind.blob_core.expand_range += core_range_bonus;
            overmind.blob_core.strong_reinforce_range += core_strong_reinforcement_range_bonus;
            overmind.blob_core.reflector_reinforce_range += core_reflector_reinforcement_range_bonus;
        }

        foreach (obj_structure_blob_special_node N in Dm.each_cast<obj_structure_blob_special_node>(overmind.node_blobs))
        {
            N.claim_range += node_range_bonus;
            N.pulse_range += node_range_bonus;
            N.expand_range += node_range_bonus;
            N.strong_reinforce_range += node_strong_reinforcement_range_bonus;
            N.reflector_reinforce_range += node_reflector_reinforcement_range_bonus;
        }

        foreach (obj_structure_blob_special_factory F in Dm.each_cast<obj_structure_blob_special_factory>(overmind.factory_blobs))
            F.max_spores += factory_spore_bonus;

        foreach (obj_structure_blob B in Dm.each_cast<obj_structure_blob>(overmind.all_blobs))
        {
            await B.modify_max_integrity(B.max_integrity * max_structure_health_multiplier);
            B.update_appearance();
        }

        foreach (mob_living blob_mob in Dm.each_cast<mob_living>(overmind.blob_mobs))
        {
            blob_mob.maxHealth *= max_mob_health_multiplier;
            blob_mob.health *= max_mob_health_multiplier;
            await blob_mob.update_icons(); //If it's getting a new strain, tell it what it does!
            to_chat(blob_mob, I18n.T("Your overmind's blob strain is now: <b><font color=\"[]\">[]</b></font>!", color, name));
            to_chat(blob_mob, I18n.T("The <b><font color=\"[]\">[]</b></font> strain []", color, name, Dm.truthy(shortdesc) ? I18n.T("[]", shortdesc) : I18n.T("[]", description)));
        }
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:104
    public virtual async DmTask on_lose()
    {
        if (overmind.blob_core != null)
        {
            overmind.blob_core.claim_range -= core_range_bonus;
            overmind.blob_core.expand_range -= core_range_bonus;
            overmind.blob_core.strong_reinforce_range -= core_strong_reinforcement_range_bonus;
            overmind.blob_core.reflector_reinforce_range -= core_reflector_reinforcement_range_bonus;
        }

        foreach (obj_structure_blob_special_node N in Dm.each_cast<obj_structure_blob_special_node>(overmind.node_blobs))
        {
            N.claim_range -= node_range_bonus;
            N.expand_range -= node_range_bonus;
            N.strong_reinforce_range -= node_strong_reinforcement_range_bonus;
            N.reflector_reinforce_range -= node_reflector_reinforcement_range_bonus;
        }

        foreach (obj_structure_blob_special_factory F in Dm.each_cast<obj_structure_blob_special_factory>(overmind.factory_blobs))
            F.max_spores -= factory_spore_bonus;

        foreach (obj_structure_blob B in Dm.each_cast<obj_structure_blob>(overmind.all_blobs))
            await B.modify_max_integrity(Dm.div(B.max_integrity, max_structure_health_multiplier));

        foreach (mob_living blob_mob in Dm.each_cast<mob_living>(overmind.blob_mobs))
        {
            blob_mob.maxHealth = Dm.div(blob_mob.maxHealth, max_mob_health_multiplier);
            blob_mob.health = Dm.div(blob_mob.health, max_mob_health_multiplier);
        }
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:128
    public virtual async DmTask on_sporedeath(mob_living dead_minion = null, object death_cloud_size = null)
    {
        return;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:131
    public virtual void send_message(mob_living M = null)
    {
        string totalmessage = message;
        if (Dm.truthy(message_living) && !issilicon(M))
            totalmessage = (string)Dm.add(totalmessage, message_living);
        totalmessage += "!";
        to_chat(M, span_userdanger(I18n.T("[]", totalmessage)));
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:138
    public virtual async DmTask core_process()
    {
        if (resource_delay <= world.time)
        {
            resource_delay = world.time + 10; // 1 second
            overmind.add_points(point_rate + point_rate_bonus);
        }
        await overmind.blob_core.repair_damage(base_core_regen + core_regen_bonus);
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:144
    public virtual async DmTask attack_living(mob_living L = null, DmList nearby_blobs = null) // When the blob attacks people
    {
        send_message(L);
    }

    /// When this blob's blobbernaut attacks any atom
    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:148
    [SignalHandler]
    public virtual void blobbernaut_attack(mob_living blobbernaut = null, atom victim = null)
    {
        return;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:152
    public virtual async DmTask<object> damage_reaction(obj_structure_blob B = null, object damage = null, object damage_type = null, object damage_flag = null, float? coefficient = null) //when the blob takes damage, do this
    {
        coefficient ??= 1;
        return Dm.num(coefficient) * Dm.num(damage);
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:155
    public virtual async DmTask<object> death_reaction(obj_structure_blob B = null, object damage_flag = null, float? coefficient = null) //when a blob dies, do this
    {
        coefficient ??= 1;
        return null;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:158
    public virtual async DmTask<object> expand_reaction(obj_structure_blob B = null, obj_structure_blob newB = null, turf T = null, mob_eye_blob O = null, float? coefficient = null) //when the blob expands, do this
    {
        coefficient ??= 1;
        return null;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:161
    public virtual object tesla_reaction(obj_structure_blob B = null, object power = null, float? coefficient = null) //when the blob is hit by a tesla bolt, do this
    {
        coefficient ??= 1;
        return TRUE; //return 0 to ignore damage
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:164
    public virtual async DmTask<object> extinguish_reaction(obj_structure_blob B = null, float? coefficient = null) //when the blob is hit with water, do this
    {
        coefficient ??= 1;
        return null;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:167
    public virtual async DmTask<object> emp_reaction(obj_structure_blob B = null, object severity = null, float? coefficient = null) //when the blob is hit with an emp, do this
    {
        coefficient ??= 1;
        return null;
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:170
    public virtual object examine(mob user = null)
    {
        return Dm.list(I18n.T("<b>Progress to Critical Mass:</b> []", span_notice(I18n.T("[]/[].", overmind.blobs_legit.len, overmind.blobwincount))));
    }

    // tg: code/modules/antagonists/blob/blobstrains/_blobstrain.dm:173
    public virtual async DmTask<object> on_blobmob_atom_interacted(mob_living minion = null, atom interacted_atom = null, object adjacent = null, object modifiers = null)
    {
        return null;
    }
}
