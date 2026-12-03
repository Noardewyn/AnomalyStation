// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/radioactive_exposure.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The other vars are generated (D111); source and radioactive_areas are declared here, wider than the
// generator's guess: tg passes the irradiating datum and an area typepath.

/// For directly applying to carbons to irradiate them, without pulses
// tg: code/datums/components/radioactive_exposure.dm:2
public partial class datum_component_radioactive_exposure : datum_component
{
    /// The source of irradiation, for logging
    // tg: code/datums/components/radioactive_exposure.dm:14
    public object source;
    /// Area's where the component isnt removed if we cross to them
    // tg: code/datums/components/radioactive_exposure.dm:16
    public object radioactive_areas;

    // tg: code/datums/components/radioactive_exposure.dm:3
    public datum_component_radioactive_exposure()
    {
        dupe_mode = COMPONENT_DUPE_ALLOWED;
    }

    // tg: code/datums/components/radioactive_exposure.dm:18
    [DmParams("minimum_exposure_time", "irradiation_chance_base", "irradiation_chance_increment", "irradiation_interval", "source", "radioactive_areas")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object minimum_exposure_time = Dm.arg(__extra, 0);
        object irradiation_chance_base = Dm.arg(__extra, 1);
        object irradiation_chance_increment = Dm.arg(__extra, 2);
        object irradiation_interval = Dm.arg(__extra, 3);
        object source = Dm.arg(__extra, 4);
        object radioactive_areas = Dm.arg(__extra, 5);

        if (!iscarbon(parent))
            return COMPONENT_INCOMPATIBLE;

        this.irradiation_chance_base = irradiation_chance_base;
        this.irradiation_chance = irradiation_chance_base;
        this.irradiation_chance_increment = irradiation_chance_increment;
        this.irradiation_interval = irradiation_interval;
        this.source = source;
        this.radioactive_areas = radioactive_areas;

        // We use generally long times, so it's probably easier and more interpretable to just use a timer instead of processing the component
        _addtimer(Dm.@new<datum_callback>(this, nameof(attempt_irradiate)), Dm.num(minimum_exposure_time), file: "code/datums/components/radioactive_exposure.dm", line: 38);

        RegisterSignal(parent, COMSIG_MOVABLE_EXITED_AREA, nameof(on_exited));

        var living_parent = parent as mob_living;
        living_parent.throw_alert(ALERT_RADIOACTIVE_AREA, typeof(atom_movable_screen_alert_radioactive_area));
        return null;
    }

    /// Try and irradiate them. If we chance fail, we come back harder
    // tg: code/datums/components/radioactive_exposure.dm:46
    public virtual void attempt_irradiate()
    {
        // tg passes any carbon; only humans wear clothing, so a carbon of another kind is never protected by it
        if (!(parent is mob_living_carbon_human human && Dm.truthy(SSradiation.wearing_rad_protected_clothing(human))) && Dm.truthy(SSradiation.can_irradiate_basic(parent as atom)))
        {
            if (prob(Dm.num(irradiation_chance)))
            {
                SSradiation.irradiate(parent as atom);
                var atom = parent as atom;
                atom.investigate_log(Dm.text("was irradiated by [].", source), INVESTIGATE_RADIATION);
            }
            else
                irradiation_chance = Dm.num(irradiation_chance) + Dm.num(irradiation_chance_increment);
        }
        else // we're immune, either through species, clothing, already being irradiated, etcetera
        {
            // we slowly decrease the prob chance untill we hit the base probability again
            irradiation_chance = max(Dm.num(irradiation_chance) - Dm.num(irradiation_chance_increment), Dm.num(irradiation_chance_base));
        }

        // Even if they are immune, or got irradiated plan a new check in-case they lose their protection or irradiation
        _addtimer(Dm.@new<datum_callback>(this, nameof(attempt_irradiate)), Dm.num(irradiation_interval), file: "code/datums/components/radioactive_exposure.dm", line: 59);
    }

    // tg: code/datums/components/radioactive_exposure.dm:61
    [SignalHandler]
    public virtual void on_exited(atom_movable also_parent = null, area old_area = null, object direction = null)
    {
        // SIGNAL_HANDLER

        if (istype(get_area(parent as atom), radioactive_areas as Type)) //we left to another area that is also radioactive, so dont do anything
            return;

        qdel(this);
    }

    // tg: code/datums/components/radioactive_exposure.dm:69
    public override object Destroy(float? force = null)
    {
        var human_parent = parent as mob_living;
        human_parent?.clear_alert(ALERT_RADIOACTIVE_AREA);

        return base.Destroy(force);
    }
}
