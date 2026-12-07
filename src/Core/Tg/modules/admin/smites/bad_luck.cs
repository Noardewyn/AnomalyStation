// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/bad_luck.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Gives the target bad luck, optionally permanently
// tg: code/modules/admin/smites/bad_luck.dm:2
public partial class datum_smite_bad_luck : datum_smite
{
    // tg: code/modules/admin/smites/bad_luck.dm:12
    public override async DmTask<object> configure(client user = null)
    {
        silent = Dm.eq(await tgui_alert(user, "Do you want to apply the omen with a player notification?", "Notify Player?", Dm.list("Notify", "Silent")), "Silent") ? TRUE : FALSE;
        incidents = await tgui_input_number(user, "For how many incidents will the omen last? 0 means permanent.", "Duration?", @default: 0, round_value: 1);
        if (Dm.eq(incidents, 0))
            incidents = INFINITY;
        return null;
    }

    // tg: code/modules/admin/smites/bad_luck.dm:17
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        //if permanent, replace any existing omen
        if (Dm.eq(incidents, INFINITY))
            qdel(target.GetComponent(typeof(datum_component_omen)));
        await target.AddComponent(
            typeof(datum_component_omen),
            Dm.named("incidents_left", incidents),
            Dm.named("on_death", Dm.@new<datum_callback>(this, nameof(on_death))),
            Dm.named("bless_fixable", !Dm.eq(incidents, INFINITY) ? TRUE : FALSE));
        if (Dm.truthy(silent))
            return;
        to_chat(target, span_warning("You get a bad feeling..."));
        if (Dm.eq(incidents, INFINITY))
            to_chat(target, span_warning("A <b>very</b> bad feeling... As if malevolent forces are watching you..."));
    }

    // tg: code/modules/admin/smites/bad_luck.dm:34
    public virtual async DmTask on_death(datum_component_omen omen = null)
    {
        if (omen.incidents_left == INFINITY)
            return;

        mob_living our_guy = omen.parent as mob_living;
        await omen.death_explode(our_guy);
        await our_guy.gib(DROP_ALL_REMAINS);
    }
}
