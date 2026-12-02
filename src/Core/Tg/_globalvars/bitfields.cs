// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/bitfields.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The DEFINE_BITFIELD blocks are generated (Generated/Types/datum.bitfield.g.cs); only the list and the procs are translated here.

public partial class datum_controller_global_vars
{
    // tg: code/_globalvars/bitfields.dm:1  GLOBAL_LIST_INIT(bitfields, generate_bitfields())
    public DmList bitfields;

    // tg: code/_globalvars/bitfields.dm:1  (GLOBAL_MANAGED(bitfields, ...), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalbitfields()
    {
        bitfields = generate_bitfields() as DmList;
        Dm.append(ref gvars_datum_init_order, "bitfields");
    }
}

public static partial class GlobalProcs
{
    /// Turns /datum/bitfield subtypes into a list for use in debugging
    // tg: code/_globalvars/bitfields.dm:12
    public static object generate_bitfields()
    {
        DmList bitfields = Dm.list();
        foreach (object _bitfield in Dm.each(subtypesof(typeof(datum_bitfield))))
        {
            datum_bitfield bitfield = Dm.@new((Type)_bitfield) as datum_bitfield;
            bitfields[bitfield.variable] = bitfield.flags;
        }
        return bitfields;
    }

    /// Returns an associative list of bitflag name -> number for all valid bitflags in the passed in field
    // tg: code/_globalvars/bitfields.dm:20
    public static object get_valid_bitflags(object var_name = null)
    {
        object dot = GLOB.bitfields[var_name];
        return Dm.truthy(dot) ? dot : Dm.list();
    }

    // tg: code/_globalvars/bitfields.dm:23
    public static object get_random_bitflag(object var_name = null)
    {
        DmList flags = get_valid_bitflags(var_name) as DmList;
        if (!Dm.truthy(length(flags)))
            return null;
        object name = pick(flags);
        return flags[name];
    }

    /// Returns null if no such field exists, a list of all matching flags by name otherwise
    // tg: code/_globalvars/bitfields.dm:31
    public static object get_matching_bitflags(object var_name = null, object value = null)
    {
        if (isnum(var_name))
            return null;
        DmList valid_bitflags = get_valid_bitflags(var_name) as DmList;
        if (!Dm.truthy(length(valid_bitflags)))
            return null;

        DmList flags = Dm.list();
        foreach (object bit_name in Dm.each(valid_bitflags))
        {
            if (Dm.truthy(Dm.bitand(value, valid_bitflags[bit_name])))
                Dm.append(flags, bit_name);
        }
        return flags;
    }
}
