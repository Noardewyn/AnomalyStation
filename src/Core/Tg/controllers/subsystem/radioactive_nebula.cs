// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/radioactive_nebula.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var block is generated (D111). The green glow of what drifts in the nebula is a drop_shadow filter,
// which the client draws.

/// Controls making objects irradiated when Radioactive Nebula is in effect.
// tg: code/controllers/subsystem/radioactive_nebula.dm:5 SUBSYSTEM_DEF(radioactive_nebula)
public partial class datum_controller_subsystem_radioactive_nebula : datum_controller_subsystem
{
    /// Trait for tracking if something already has the fake irradiation effect, so we don't waste time on effect operations if otherwise unnecessary
    // tg: code/controllers/subsystem/radioactive_nebula.dm:2
    public const string TRAIT_RADIOACTIVE_NEBULA_FAKE_IRRADIATED = "radioactive_nebula_fake_irradiated";

    // List of /atom/movable's that should never be irradiated
    // tg: code/controllers/subsystem/radioactive_nebula.dm:16
    public static DmList blacklisted_atoms => TgState.Current.datum_controller_subsystem_radioactive_nebula__blacklisted_atoms ??= (DmList)typecacheof(Dm.list(
        typeof(atom_movable_mirage_holder),
        typeof(obj_docking_port),
        typeof(obj_effect_landmark),
        typeof(obj_effect_abstract)));

    // The New() that SUBSYSTEM_DEF(radioactive_nebula) defines (__DEFINES/MC.dm:93-96), with NEW_SS_GLOBAL (__DEFINES/MC.dm:29)
    // expanded inline (it reads src).
    // tg: code/controllers/subsystem/radioactive_nebula.dm:5
    public override async DmTask New(params object[] __extra)
    {
        if (SSradioactive_nebula != this)
        {
            if (SSradioactive_nebula is datum_controller_subsystem_radioactive_nebula)
            {
                Recover();
                qdel(SSradioactive_nebula);
            }
            SSradioactive_nebula = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/radioactive_nebula.dm:23
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        radioactive_nebula = Dm.locate_type(typeof(datum_station_trait_nebula_hostile_radiation), SSstation?.station_traits) as datum_station_trait_nebula_hostile_radiation;
        if (radioactive_nebula == null)
        {
            can_fire = FALSE;
            return SS_INIT_NO_NEED;
        }

        // We don't *really* care that this happens by the time the server is ready to play.
        Waiting.Detach(irradiate_everything()); // ASYNC

        // Don't leak that the station trait has been picked
        return SS_INIT_NO_MESSAGE;
    }

    /// Makes something appear irradiated for the purposes of the Radioactive Nebula
    // tg: code/controllers/subsystem/radioactive_nebula.dm:37
    public virtual void fake_irradiate(atom_movable target = null)
    {
        if (HAS_TRAIT(target, TRAIT_RADIOACTIVE_NEBULA_FAKE_IRRADIATED))
            return;

        /// Things that should not be irradiated, like mirage_holders
        if (Dm.truthy(is_type_in_typecache(target, blacklisted_atoms)))
            return;

        ADD_TRAIT(target, TRAIT_RADIOACTIVE_NEBULA_FAKE_IRRADIATED, REF(this));

        if (iscarbon(target)) //Don't actually make EVERY. SINGLE. THING. RADIOACTIVE. Just irradiate people
        {
            Waiting.NoSleep(target.AddComponent(
                typeof(datum_component_radioactive_exposure),
                Dm.named("minimum_exposure_time", NEBULA_RADIATION_MINIMUM_EXPOSURE_TIME),
                Dm.named("irradiation_chance_base", RADIATION_EXPOSURE_NEBULA_BASE_CHANCE),
                Dm.named("irradiation_chance_increment", RADIATION_EXPOSURE_NEBULA_CHANCE_INCREMENT),
                Dm.named("irradiation_interval", RADIATION_EXPOSURE_NEBULA_CHECK_INTERVAL),
                Dm.named("source", this),
                Dm.named("radioactive_areas", radioactive_nebula.radioactive_areas)));
        }
        else if (isobj(target)) //and fake the rest
        {
            //outline clashes too much with other outlines and creates pretty ugly lines
            target.add_filter(GLOW_NEBULA, 2, Dm.list(Dm.kv("type", "drop_shadow"), Dm.kv("color", radioactive_nebula.nebula_radglow), Dm.kv("size", 2)));
        }
    }

    // tg: code/controllers/subsystem/radioactive_nebula.dm:61
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        await irradiate_everything();
    }

    /// Loop through radioactive space (with lag checks) and make it all radioactive!
    // tg: code/controllers/subsystem/radioactive_nebula.dm:65
    public virtual async DmTask irradiate_everything()
    {
        foreach (area area in Dm.each_cast<area>(get_areas(radioactive_nebula.radioactive_areas)))
        {
            foreach (DmList zlevel_turfs in Dm.each_cast<DmList>(area.get_zlevel_turf_lists()))
            {
                foreach (turf area_turf in Dm.each_cast<turf>(zlevel_turfs))
                {
                    foreach (atom_movable target in Dm.each_cast<atom_movable>(area_turf.contents))
                        fake_irradiate(target);
                }

                CHECK_TICK();
            }
        }
        await DmTask.CompletedTask;
    }

    /// Remove the fake radiation. The compontent we add to mobs handles its own removal
    // tg: code/controllers/subsystem/radioactive_nebula.dm:75
    public virtual void fake_unirradiate(atom_movable leaver = null)
    {
        REMOVE_TRAIT(leaver, TRAIT_RADIOACTIVE_NEBULA_FAKE_IRRADIATED, REF(this));
        leaver.remove_filter(GLOW_NEBULA);
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/radioactive_nebula.dm:5  SUBSYSTEM_DEF(radioactive_nebula): GLOBAL_REAL(SSradioactive_nebula, /datum/controller/subsystem/radioactive_nebula)
    internal datum_controller_subsystem_radioactive_nebula SSradioactive_nebula;
    internal DmList datum_controller_subsystem_radioactive_nebula__blacklisted_atoms;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_radioactive_nebula SSradioactive_nebula => ref TgState.Current.SSradioactive_nebula;
}
