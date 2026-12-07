// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/copy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

// tg: code/modules/buildmode/submodes/copy.dm:1
public partial class datum_buildmode_mode_copy : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/copy.dm:5
    public override object Destroy(float? force = null)
    {
        stored = null;
        return base.Destroy(force);
    }

    // tg: code/modules/buildmode/submodes/copy.dm:9
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Left Mouse Button on obj/turf/mob\n[] -> Right Mouse Button on obj/mob",
                span_bold(I18n.T("Spawn a copy of selected target")), span_bold(I18n.T("Select target to copy"))))));
    }

    // tg: code/modules/buildmode/submodes/copy.dm:15
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);

        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
        {
            turf T = get_turf(@object);
            if (stored != null && !QDELETED(stored))
            {
                await duplicate_object(stored, spawning_location: T);
                log_admin(Dm.text("Build Mode: [] copied [] to []", key_name(c), stored, AREACOORD(@object as atom)));
            }
        }
        else if (Dm.truthy(LAZYACCESS(modifiers, RIGHT_CLICK)))
        {
            if (ismovable(@object)) // No copying turfs for now.
            {
                to_chat(c, span_notice(I18n.T("[] set as template.", @object)));
                stored = @object as atom_movable;
            }
        }
        return null;
    }
}
