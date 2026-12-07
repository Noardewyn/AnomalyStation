// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/summons.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/summons.dm:9
public partial class datum_round_event_control_wizard_summonguns : datum_round_event_control_wizard
{
    // tg: code/modules/events/wizard/summons.dm:9
    public override async DmTask New(params object[] __extra)
    {
        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_no_summon_guns))))
            weight = 0;
        await base.New(__extra);
    }
}

// tg: code/modules/events/wizard/summons.dm:14
public partial class datum_round_event_wizard_summonguns : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/summons.dm:14
    public override async DmTask<object> start()
    {
        await Dm.Call(null, "/proc/summon_guns", null, 10);
        return null;
    }
}

// tg: code/modules/events/wizard/summons.dm:24
public partial class datum_round_event_control_wizard_summonmagic : datum_round_event_control_wizard
{
    // tg: code/modules/events/wizard/summons.dm:25
    public override async DmTask New(params object[] __extra)
    {
        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_no_summon_magic))))
            weight = 0;
        await base.New(__extra);
    }
}

// tg: code/modules/events/wizard/summons.dm:29
public partial class datum_round_event_wizard_summonmagic : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/summons.dm:30
    public override async DmTask<object> start()
    {
        await Dm.Call(null, "/proc/summon_magic", null, 10);
        return null;
    }
}
