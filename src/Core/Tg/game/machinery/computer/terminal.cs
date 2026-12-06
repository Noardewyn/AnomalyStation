// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/computer/terminal.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the ruins' lore terminal, a window of its upper text and its messages (the client's Terminal interface). The var
// block is generated.

//Basic computer meant for basic detailing in ruins and away missions, NOT meant for the station
// tg: code/game/machinery/computer/terminal.dm:2
public partial class obj_machinery_computer_terminal : obj_machinery_computer
{
    // tg: code/game/machinery/computer/terminal.dm:15
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        await base.ui_interact(user, ui, __extra);
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "Terminal", name); //The paper tgui file scares me, so new type of UI
            await ui.open();
        }
        return null;
    }

    // tg: code/game/machinery/computer/terminal.dm:22
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        return Dm.list(
            Dm.kv("messages", content),
            Dm.kv("uppertext", upperinfo),
            Dm.kv("tguitheme", tguitheme));
    }
}
