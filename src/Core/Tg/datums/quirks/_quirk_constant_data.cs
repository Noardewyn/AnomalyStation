// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/_quirk_constant_data.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    // tg: code/datums/quirks/_quirk_constant_data.dm:1  GLOBAL_LIST_INIT_TYPED(all_quirk_constant_data, /datum/quirk_constant_data, generate_quirk_constant_data())
    public DmList all_quirk_constant_data;

    // tg: code/datums/quirks/_quirk_constant_data.dm:1  (GLOBAL_MANAGED(all_quirk_constant_data, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalall_quirk_constant_data()
    {
        all_quirk_constant_data = generate_quirk_constant_data();
        Dm.append(ref gvars_datum_init_order, "all_quirk_constant_data");
    }
}

public static partial class GlobalProcs
{
    /// Constructs [GLOB.all_quirk_constant_data] by iterating through a typecache of pregen data, ignoring abstract types, and instantiating the rest.
    // tg: code/datums/quirks/_quirk_constant_data.dm:4
    public static DmList generate_quirk_constant_data()
    {
        DmList all_constant_data = Dm.list();

        foreach (Type iterated_path in Dm.each<Type>(typecacheof(path: typeof(datum_quirk_constant_data), ignore_root_path: TRUE)))
        {
            if (Dm.eq(Dm.initial(iterated_path, (datum_quirk_constant_data p) => p.abstract_type), iterated_path))
                continue;
            Type associated = Dm.initial(iterated_path, (datum_quirk_constant_data p) => p.associated_typepath);
            // PORT: the constant data of a quirk that is not ported yet (an inert type, D112) waits with its quirk, which
            // SSquirks leaves out too.
            if (InertSeam.IsInertType(iterated_path) || (associated != null && InertSeam.IsInertType(associated)))
                continue;
            if (all_constant_data[associated] != null)
            {
                stack_trace(Dm.text("pre-existing pregen data for [] when [] was being considered: []. this is definitely a bug, and is probably because one of the two pregen data have the wrong quirk typepath defined. [] will not be instantiated",
                    associated, iterated_path, all_constant_data[associated], iterated_path), "code/datums/quirks/_quirk_constant_data.dm", 13);

                continue;
            }

            var pregen_data = Dm.@new(iterated_path) as datum_quirk_constant_data;
            all_constant_data[pregen_data.associated_typepath] = pregen_data;
        }

        return all_constant_data;
    }
}

/// A singleton datum representing constant data and procs used by quirks.
// tg: code/datums/quirks/_quirk_constant_data.dm:27
public partial class datum_quirk_constant_data : datum
{
    // tg: code/datums/quirks/_quirk_constant_data.dm:35
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);

        if (!(!Dm.eq(abstract_type, type) && associated_typepath != null))
            throw Dm.CRASH(assertion_message("code/datums/quirks/_quirk_constant_data.dm", 38, "abstract_type != type && !isnull(associated_typepath)",
                Dm.text("associated_typepath null - please set it! occurred on: []", type)), "code/datums/quirks/_quirk_constant_data.dm", 38);
    }

    /// Returns a list of savefile_keys derived from the preference typepaths in [customization_options]. Used in quirks middleware to supply the preferences to render.
    // tg: code/datums/quirks/_quirk_constant_data.dm:41
    public virtual DmList get_customization_data()
    {
        DmList customization_data = Dm.list();

        foreach (Type pref_type in Dm.each<Type>(customization_options))
        {
            var pref_instance = GLOB.preference_entries[pref_type] as datum_preference;
            if (pref_instance == null)
            {
                stack_trace(Dm.text("get_customization_data was called before instantiation of []!", pref_type), "code/datums/quirks/_quirk_constant_data.dm", 49);
                continue; // just in case its a fluke and its only this one that's not instantiated, we'll check the other pref entries
            }

            Dm.append(ref customization_data, pref_instance.savefile_key);
        }

        return customization_data;
    }

    /// Is this quirk customizable? If true, a button will appear within the quirk's description box in the quirks page, and upon clicking it,
    /// will open a customization menu for the quirk.
    // tg: code/datums/quirks/_quirk_constant_data.dm:58
    public virtual object is_customizable()
    {
        return LAZYLEN(customization_options) > 0 ? TRUE : FALSE;
    }

    // tg: code/datums/quirks/_quirk_constant_data.dm:61
    public override object Destroy(float? force = null)
    {
        string error_message = Dm.text("[], a singleton quirk constant data instance, was destroyed! This should not happen!", this);
        if (Dm.truthy(force))
            error_message += " NOTE: This Destroy() was called with force == TRUE. This instance will be deleted and replaced with a new one.";
        stack_trace(error_message, "code/datums/quirks/_quirk_constant_data.dm", 65);

        if (!Dm.truthy(force))
            return QDEL_HINT_LETMELIVE;

        object dot = base.Destroy(force);

        GLOB.all_quirk_constant_data[associated_typepath] = Dm.@new(type); //recover
        return dot;
    }
}
