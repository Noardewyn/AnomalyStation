// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/throwing.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

// tg: code/modules/buildmode/submodes/throwing.dm:1
public partial class datum_buildmode_mode_throwing : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/throwing.dm:6
    public override object Destroy(float? force = null)
    {
        throw_atom = null;
        return base.Destroy(force);
    }

    // tg: code/modules/buildmode/submodes/throwing.dm:10
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Left Mouse Button on turf/obj/mob\n[] -> Right Mouse Button on turf/obj/mob", span_bold(I18n.T("Select")), span_bold(I18n.T("Throw"))))));
    }

    // tg: code/modules/buildmode/submodes/throwing.dm:16
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);

        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
        {
            if (isturf(@object))
                return null;
            throw_atom = @object as atom_movable;
            to_chat(c, I18n.T("Selected object '[]'", throw_atom));
        }
        if (Dm.truthy(LAZYACCESS(modifiers, RIGHT_CLICK)))
        {
            if (throw_atom != null && !QDELETED(throw_atom))
            {
                await throw_atom.throw_at(@object as atom, 10, 1, c.mob);
                log_admin(Dm.text("Build Mode: [] threw [] at [] ([])", key_name(c), throw_atom, @object, AREACOORD(@object as atom)));
            }
        }
        return null;
    }
}
