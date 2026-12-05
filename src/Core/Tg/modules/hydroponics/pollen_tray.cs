// The port's own particle set (DV934): a hydroponics tray's pollination pollen, tg's /particles/pollen (code/game/objects/effects/particles/plant.dm:2)
// calmed for a first-person view.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;

[assembly: DmPortType(typeof(Anomaly.Core.Tg.particles_pollen_tray))]

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV934): tg's pollen rises from one point at 0.95 px a tick squared and reads as fire up close; a tray's drifts up slowly from all over
/// the basin, a few at a time, each a little off straight up.
/// </summary>
[DmPath("/particles/pollen/tray")]
public partial class particles_pollen_tray : particles_pollen
{
    public particles_pollen_tray()
    {
        spawning = 1;
        lifespan = 20;
    }

    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        gravity = Dm.list(0, 0);
        // x and z across the basin (z is the tray's depth in 3D), y a little over the water
        position = Dm.generator("box", Dm.list(-14, -2, -12), Dm.list(14, 4, 12));
        velocity = Dm.generator("box", Dm.list(-0.15f, 0.2f, -0.15f), Dm.list(0.15f, 0.5f, 0.15f));
        drift = Dm.generator("box", Dm.list(-0.04f, -0.02f, -0.04f), Dm.list(0.04f, 0.02f, 0.04f));
    }
}
