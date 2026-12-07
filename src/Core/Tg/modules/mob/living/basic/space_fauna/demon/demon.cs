// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/demon/demon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/space_fauna/demon/demon.dm:2
public partial class mob_living_basic_demon : mob_living_basic
{
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon.dm:55
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        var loot = grant_loot();
        if (loot.len > 0)
            Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), loot));
        return result;
    }

    /// Proc that adds the necessary loot for the demon. Return an empty list if you don't want to add anything.
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon.dm:62
    public virtual DmList grant_loot() => Dm.list();

    /// Proc that just sets up the demon's antagonism status.
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon.dm:66
    public override async DmTask mind_initialize()
    {
        await base.mind_initialize();
        if (antag_type == null || Dm.truthy(mind.has_antag_datum(antag_type)))
            return;
        mind.set_assigned_role(SSjob.get_job_type(typeof(datum_job_slaughter_demon)) as datum_job);
        await mind.add_antag_datum(antag_type);
        Dm.output_to(this, Dm.resource("sound/effects/magic/demon_dies.ogg"));
        to_chat(this, span_bold(I18n.T("You are currently not currently in the same plane of existence as the station. Use your Blood Crawl ability near a pool of blood to manifest and wreak havoc.")));
    }
}
