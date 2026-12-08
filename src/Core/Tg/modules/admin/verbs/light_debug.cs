// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/light_debug.dm, code/_globalvars/lighting.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The light debug mode: the flag, the counts told to the admins, the debugged lights (traited, outlined and frozen so nothing changes
// them) and the way back. Not drawn or translated (docs/ai/specs/not-translated.md): the in-world buttons on a debugged light (toggle,
// edit, move: screen objects of the DM client's vis_contents that BYOND clicks), the Spawn Light action with the LightController and
// LightSpawn windows and the light templates they list, the glow overlay of a debugged light and the client-connect hook that grants
// the action. DEVIATION(DV1044).

public partial class datum_controller_global_vars
{
    // tg: code/_globalvars/lighting.dm:1  GLOBAL_VAR_INIT(light_debug_enabled, FALSE)
    public object light_debug_enabled;

    // tg: code/_globalvars/lighting.dm:1
    public virtual void InitGloballight_debug_enabled()
    {
        light_debug_enabled = FALSE;
        Dm.append(ref gvars_datum_init_order, nameof(light_debug_enabled));
    }

    // tg: code/modules/admin/verbs/light_debug.dm:44  GLOBAL_LIST_EMPTY(light_debugged_atoms)
    public DmList light_debugged_atoms;

    // tg: code/modules/admin/verbs/light_debug.dm:44
    public virtual void InitGloballight_debugged_atoms()
    {
        light_debugged_atoms = Dm.list();
        Dm.append(ref gvars_datum_init_order, nameof(light_debugged_atoms));
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/light_debug.dm:1
    public static void debug_light_sources()
    {
        GLOB.light_debug_enabled = TRUE;
        DmList sum = Dm.list();
        float total = 0;
        foreach (datum_light_source source in Dm.each<datum_light_source>().ToList())
        {
            if (source.source_atom == null)
                continue;
            source.source_atom.debug_lights();
            sum[source.source_atom.type] = Dm.num(sum[source.source_atom.type]) + 1;
            total += 1;
        }

        sortTim(sum, associative: TRUE);
        string text = "";
        foreach (object type in Dm.each(sum))
            text += Dm.text("[] = []\n", type, sum[type]);
        text += Dm.text("total iterated: []", total);

        // tg also grants each admin the Spawn Light action and hooks the clients that connect later (deferred, see the top of the file)
        Dm.Deferred("code/modules/admin/verbs/light_debug.dm:15", "debug_light_sources: the Spawn Light action of the admins (LightSpawn window and light templates) and its client-connect hook");
        message_admins(text);
    }

    // tg: code/modules/admin/verbs/light_debug.dm:32
    public static void undebug_light_sources()
    {
        GLOB.light_debug_enabled = FALSE;
        foreach (datum_weakref button_ref in Dm.each<datum_weakref>(GLOB.light_debugged_atoms).ToList())
        {
            var button = button_ref.resolve() as atom;
            if (button == null)
            {
                Dm.remove(ref GLOB.light_debugged_atoms, button_ref);
                continue;
            }
            button.undebug_lights();
        }

        // SEND_GLOBAL_SIGNAL(COMSIG_LIGHT_DEBUG_DISABLED) (__DEFINES/dcs/helpers.dm:7), expanded inline
        if (Dm.truthy(SSdcs._listen_lookup?[COMSIG_LIGHT_DEBUG_DISABLED]))
            SSdcs._SendSignal(COMSIG_LIGHT_DEBUG_DISABLED, Dm.list(SSdcs));
    }
}

public partial class atom
{
    /// Sets up this light source to be debugged, setting up in world buttons to control and move it
    /// Also freezes it, so it can't change in future
    // tg: code/modules/admin/verbs/light_debug.dm:47
    public virtual void debug_lights()
    {
        if (this is turf || HAS_TRAIT(this, TRAIT_LIGHTING_DEBUGGED))
            return;
        ADD_TRAIT(this, TRAIT_LIGHTING_DEBUGGED, LIGHT_DEBUG_TRAIT);
        Dm.append(ref GLOB.light_debugged_atoms, WEAKREF(this));
        add_filter("debug_light", 0, outline_filter(2, COLOR_CENTCOM_BLUE) as DmList);
        // Freeze our light would you please
        light_flags = Dm.bitor(light_flags, LIGHT_FROZEN);
    }

    /// Disables light debugging, so you can let a scene fall to what it visually should be, or just fix admin fuckups
    // tg: code/modules/admin/verbs/light_debug.dm:68
    public virtual void undebug_lights()
    {
        // I don't really want to undebug a light if it's off rn
        // Loses control if we turn it back on again
        if (this is turf || !HAS_TRAIT(this, TRAIT_LIGHTING_DEBUGGED) || light == null)
            return;
        REMOVE_TRAIT(this, TRAIT_LIGHTING_DEBUGGED, LIGHT_DEBUG_TRAIT);
        Dm.remove(ref GLOB.light_debugged_atoms, WEAKREF(this));
        remove_filter("debug_light");
        light_flags = Dm.bitand(light_flags, ~LIGHT_FROZEN);
    }
}
