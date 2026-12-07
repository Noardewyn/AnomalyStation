// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/phylactery.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/phylactery.dm:7
public partial class datum_component_phylactery : datum_component
{
    // tg: code/datums/components/phylactery.dm:26
    [DmParams("lich_mind", "base_respawn_time", "time_per_resurrection", "stun_per_resurrection", "phylactery_color")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (parent is not obj obj_parent)
            return COMPONENT_INCOMPATIBLE;
        lich_mind = Dm.arg<datum_mind>(__extra, 0);
        if (lich_mind == null)
        {
            stack_trace(Dm.text("A [] was created with no target lich mind!", type), "code/datums/components/phylactery.dm", 38);
            return COMPONENT_INCOMPATIBLE;
        }
        base_respawn_time = Dm.num(Dm.arg(__extra, 1) ?? 3 * MINUTES);
        time_per_resurrection = Dm.num(Dm.arg(__extra, 2));
        stun_per_resurrection = Dm.num(Dm.arg(__extra, 3) ?? 20 * SECONDS);
        phylactery_color = Dm.str(Dm.arg(__extra, 4) ?? COLOR_VERY_DARK_LIME_GREEN);

        RegisterSignal(lich_mind, COMSIG_QDELETING, nameof(on_lich_mind_lost));
        RegisterSignal(SSdcs, COMSIG_GLOB_MOB_DEATH, nameof(check_if_lich_died));
        obj_parent.name = I18n.T("ensouled []", obj_parent.name);
        await obj_parent.add_atom_colour(phylactery_color, ADMIN_COLOUR_PRIORITY);
        await obj_parent.AddComponent(typeof(datum_component_stationloving), FALSE, TRUE);
        RegisterSignal(obj_parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        await SSpoints_of_interest.make_point_of_interest(obj_parent);
        return null;
    }

    // tg: code/datums/components/phylactery.dm:58
    public override object Destroy(float? force = null)
    {
        if (lich_mind != null && parent is obj obj_parent)
        {
            obj_parent.name = Dm.initial(obj_parent.GetType(), (obj value) => value.name);
            Waiting.NoSleep(obj_parent.remove_atom_colour(ADMIN_COLOUR_PRIORITY, phylactery_color));
            qdel(obj_parent.GetComponent(typeof(datum_component_stationloving)));
            UnregisterSignal(obj_parent, COMSIG_ATOM_EXAMINE);
            UnregisterSignal(SSdcs, COMSIG_GLOB_MOB_DEATH);
            if (lich_mind.current != null)
                UnregisterSignal(lich_mind.current, COMSIG_LIVING_REVIVE);
            UnregisterSignal(lich_mind, COMSIG_QDELETING);
        }
        if (revive_timer != null)
            deltimer(revive_timer);
        revive_timer = null;
        lich_mind = null;
        return base.Destroy(force);
    }

    // tg: code/datums/components/phylactery.dm:78
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        if (Dm.truthy(user?.mind?.has_antag_datum(typeof(datum_antagonist_wizard))) || isobserver(user))
        {
            if (user.mind == lich_mind)
            {
                var minutes = (base_respawn_time + num_resurrections * time_per_resurrection) / MINUTES;
                examine_list.Add(span_green(I18n.T("Your phylactery. The next time you meet an untimely demise, you will revive at this object in <b>[] minutes</b>.", minutes)));
            }
            else
                examine_list.Add(span_green(I18n.T("A lich's phylactery. This one belongs to [].", lich_mind)));
            if (num_resurrections > 0)
                examine_list.Add(span_green(I18n.T("<i>There's [] notches in the side of it.</i>", num_resurrections)));
        }
        else
            examine_list.Add(span_green(I18n.T("A terrible aura surrounds this item. Its very existence is offensive to life itself...")));
    }

    // tg: code/datums/components/phylactery.dm:102
    [SignalHandler]
    public virtual void on_lich_mind_lost(datum source = null) => qdel(this);

    // tg: code/datums/components/phylactery.dm:119
    [SignalHandler]
    public virtual void check_if_lich_died(datum source = null, mob_living died = null, object gibbed = null)
    {
        if (died?.mind == null || died.mind != lich_mind)
            return;
        if (!Dm.truthy(gibbed))
            RegisterSignal(died, COMSIG_LIVING_REVIVE, nameof(stop_timer));

        var time_to_revive = base_respawn_time + num_resurrections * time_per_resurrection;
        revive_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(revive_lich), died), time_to_revive,
            Dm.num(Dm.bitor(TIMER_UNIQUE, TIMER_STOPPABLE)));
        to_chat(died, span_green(I18n.T("You feel your soul being dragged back to this world... <b>you will revive at your phylactery in [] minutes.</b>", time_to_revive / MINUTES)));
    }

    // tg: code/datums/components/phylactery.dm:144
    [SignalHandler]
    public virtual void stop_timer(mob_living source = null, object full_heal_flags = null)
    {
        deltimer(revive_timer);
        revive_timer = null;
        UnregisterSignal(source, COMSIG_LIVING_REVIVE);
    }

    // tg: code/datums/components/phylactery.dm:158
    public virtual async DmTask<object> revive_lich(mob_living corpse = null)
    {
        if (lich_mind.current != null && !Dm.eq(lich_mind.current.stat, DEAD))
            throw Dm.CRASH(Dm.text("[] attempted revival while the current body was alive.", type));
        var parent_turf = get_turf(parent as atom);
        if (parent_turf == null)
            throw Dm.CRASH(Dm.text("[] attempted revival without a phylactery location.", type));

        revive_timer = null;
        var lich = Dm.@new<mob_living_carbon_human>(parent_turf);
        ADD_TRAIT(lich, TRAIT_NO_SOUL, LICH_TRAIT);
        if (lich.get_organ_slot(ORGAN_SLOT_BRAIN) is obj_item_organ_brain new_lich_brain)
        {
            new_lich_brain.organ_flags = Dm.bitand(new_lich_brain.organ_flags, ~ORGAN_VITAL);
            new_lich_brain.decoy_override = TRUE;
        }
        await lich.equip_to_slot_or_del(Dm.@new<obj_item_clothing_shoes_sandal_magic>(lich), ITEM_SLOT_FEET);
        await lich.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_color_black>(lich), ITEM_SLOT_ICLOTHING);
        await lich.equip_to_slot_or_del(Dm.@new<obj_item_clothing_suit_wizrobe_black>(lich), ITEM_SLOT_OCLOTHING);
        await lich.equip_to_slot_or_del(Dm.@new<obj_item_clothing_head_wizard_black>(lich), ITEM_SLOT_HEAD);
        lich.dna.real_name = lich_mind.name;
        lich.real_name = lich_mind.name;
        await lich_mind.transfer_to(lich);
        lich_mind.grab_ghost(force: TRUE);
        lich.set_species(typeof(datum_species_skeleton));
        lich.dna.generate_unique_enzymes();
        to_chat(lich, span_green(I18n.T("Your bones clatter and shudder as you are pulled back into this world!")));
        num_resurrections++;
        await lich.Paralyze(stun_per_resurrection * num_resurrections);

        if (!QDELETED(corpse))
        {
            UnregisterSignal(corpse, COMSIG_LIVING_REVIVE);
            if (corpse is mob_living_carbon carbon_body)
            {
                foreach (var to_drop in Dm.each<obj_item_organ>(carbon_body.organs.Copy()))
                {
                    if (to_drop is obj_item_organ_brain)
                        continue;
                    await to_drop.Remove(carbon_body);
                    await to_drop.forceMove(corpse.drop_location() as atom);
                }
            }
            var body_turf = get_turf(corpse);
            var direction = dir2text(get_dir(body_turf, parent_turf));
            if (Dm.truthy(direction))
            {
                corpse.visible_message(span_warning(I18n.T("Suddenly, []'s corpse falls to pieces! You see a strange energy rise from the remains, and speed off towards the []!", corpse.name, direction)));
                body_turf?.Beam(parent_turf, icon_state: "lichbeam", time: 1 * SECONDS * (num_resurrections + 1));
            }
            await corpse.dust(drop_items: TRUE);
        }
        return TRUE;
    }
}
