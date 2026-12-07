// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/persistence/trophies.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the trophy data datum and the admin panel's list (trophy_ui_data). load_trophies, set_up_trophies and collect_trophies read and
// write the trophy file, which is the round persistence (SSpersistence's other loads and saves are not translated): no trophy is
// loaded at round start, so the Trophy Manager lists what an admin or a test put in saved_trophies.

/// trophy data datum, for admin manipulation
// tg: code/controllers/subsystem/persistence/trophies.dm:2
public partial class datum_trophy_data : datum
{
    /// path of the item the trophy will try to mimic, null if path_string is invalid
    // tg: code/controllers/subsystem/persistence/trophies.dm:4
    public object path;

    /// the message that appears under the item
    // tg: code/controllers/subsystem/persistence/trophies.dm:6
    public object message;

    /// the key of the one who placed the item in the trophy case
    // tg: code/controllers/subsystem/persistence/trophies.dm:8
    public object placer_key;

    // tg: code/controllers/subsystem/persistence/trophies.dm:35
    public virtual void load_from_json(DmList json_data = null)
    {
        path = json_data["path"];
        message = json_data["message"];
        placer_key = json_data["placer_key"];
    }

    // tg: code/controllers/subsystem/persistence/trophies.dm:40
    public virtual DmList to_json()
    {
        DmList new_data = Dm.list();
        new_data["path"] = path;
        new_data["message"] = message;
        new_data["placer_key"] = placer_key;
        new_data["is_valid"] = Dm.truthy(text2path(Dm.str(path))) ? TRUE : FALSE;
        return new_data;
    }
}

public partial class datum_controller_subsystem_persistence
{
    /// Returns a list for the admin trophy panel.
    // tg: code/controllers/subsystem/persistence/trophies.dm:49
    public virtual DmList trophy_ui_data()
    {
        DmList ui_data = Dm.list();
        foreach (datum_trophy_data data in Dm.each_cast<datum_trophy_data>(saved_trophies))
        {
            DmList pdata = data.to_json();
            pdata["ref"] = REF(data);
            Dm.append(ref ui_data, Dm.list(pdata));
        }

        return ui_data;
    }
}
