// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/duplicating.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

public partial class datum_controller_global_vars
{
    ///List of all vars that will not be copied over when using duplicate_object()
    // tg: code/__HELPERS/duplicating.dm:2  GLOBAL_LIST_INIT(duplicate_forbidden_vars, list(...))
    public DmList duplicate_forbidden_vars;

    // tg: code/__HELPERS/duplicating.dm:2  (GLOBAL_MANAGED(duplicate_forbidden_vars, list(...)), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalduplicate_forbidden_vars()
    {
        duplicate_forbidden_vars = Dm.list(
            "AIStatus", "actions", "active_hud_list", "_active_timers", "appearance", "area", "atmos_adjacent_turfs", "bodyparts", "ckey",
            "_listen_lookup", "computer_id", "contents", "cooldowns", "_datum_components", "group", "hand_bodyparts", "held_items",
            "hud_list", "implants", "important_recursive_contents", "organs", "organs_slot", "key", "lastKnownIP", "loc", "locs",
            "managed_overlays", "managed_vis_overlays", "overlays", "overlays_standing", "parent", "parent_type", "power_supply", "pixloc",
            "quirks", "reagents", "_signal_procs", "stat", "status_effects", "_status_traits", "tag", "tgui_shared_states", "type",
            "update_on_z", "vars", "verbs", "x", "y", "z");
        Dm.append(ref gvars_datum_init_order, "duplicate_forbidden_vars");
        gvars_datum_protected_varlist["duplicate_forbidden_vars"] = TRUE;
    }
}

public static partial class GlobalProcs
{
    /**
     * # duplicate_object
     *
     * Makes a copy of an item and transfers most vars over, barring GLOB.duplicate_forbidden_vars
     * Args:
     * original - Atom being duplicated
     * spawning_location - Turf where the duplicated atom will be spawned at.
     */
    // tg: code/__HELPERS/duplicating.dm:61
    public static async DmTask<atom> duplicate_object(atom original = null, atom spawning_location = null)
    {
        if (original == null)
            return null;

        var made_copy = await Dm.new_async(original.GetType(), spawning_location) as atom;

        foreach (object atom_vars in Dm.each(Dm.var_names(original)))
        {
            if (Dm.@in(atom_vars, GLOB.duplicate_forbidden_vars))
                continue;
            object var_value = Dm.get_var(original, Dm.str(atom_vars));
            if (var_value is datum)
                continue; // this would reference the original's object, that will break when it is used or deleted.

            if (var_value is DmList var_list)
                var_value = var_list.Copy();

            try
            {
                Dm.set_var(made_copy, Dm.str(atom_vars), var_value);
            }
            // DEVIATION(DV1009): the engine's read-only vars (dm_id and the like) are not copied
            catch (DmRuntimeException e) when (e.Message.Contains("read-only", StringComparison.Ordinal))
            {
                // an engine var (the object's id) that DM cannot assign
            }
        }

        if (made_copy is mob_living copied_living)
        {
            var original_living = (mob_living)original;
            if (made_copy is mob_living_carbon copied_carbon)
            {
                var original_carbon = (mob_living_carbon)original;
                //transfer DNA over (also body features), then update skin color.
                await original_carbon.dna.copy_dna(copied_carbon.dna);
                await copied_carbon.updateappearance(mutcolor_update: TRUE);
            }

            //transfer implants, we do this so the original's implants being removed won't destroy ours.
            foreach (obj_item_implant original_implants in Dm.each_cast<obj_item_implant>(original_living.implants))
            {
                var copied_implant = await Dm.new_async(original_implants.GetType()) as obj_item_implant;
                await copied_implant.implant(copied_living, silent: TRUE, force: TRUE);
            }
            //transfer quirks, we do this because transfering the original's quirks keeps the 'owner' as the original.
            foreach (datum_quirk original_quirks in Dm.each_cast<datum_quirk>(original_living.quirks))
                await copied_living.add_quirk(original_quirks.GetType(), announce: FALSE);
        }

        return made_copy;
    }
}
