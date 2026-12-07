// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/smite.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

// tg: code/modules/buildmode/submodes/smite.dm:1
public partial class datum_buildmode_mode_smite : datum_buildmode_mode
{
    // tg: code/modules/buildmode/submodes/smite.dm:5
    public override object Destroy(float? force = null)
    {
        selected_smite = null;
        return base.Destroy(force);
    }

    // tg: code/modules/buildmode/submodes/smite.dm:9
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Right Mouse Button on buildmode button\n[] -> Left Mouse Button on mob/living", span_bold(I18n.T("Select smite to use")), span_bold(I18n.T("Smite the mob"))))));
    }

    // tg: code/modules/buildmode/submodes/smite.dm:15
    public override async DmTask change_settings(client user = null)
    {
        object punishment = await tgui_input_list(user, I18n.T("Choose a punishment"), I18n.T("DIVINE SMITING"), GLOB.smites);
        if (!Dm.truthy(punishment))
            return;
        Type smite_path = GLOB.smites[punishment] as Type;
        if (smite_path == null)
            return;
        datum_smite picking_smite = await Dm.new_async(smite_path) as datum_smite;
        object configuration_success = await picking_smite.configure(user);
        if (configuration_success != null && Dm.eq(configuration_success, FALSE))
            return;
        selected_smite = picking_smite;
    }

    // tg: code/modules/buildmode/submodes/smite.dm:23
    public override async DmTask<object> handle_click(client user = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);

        if (!Dm.truthy(check_rights(R_ADMIN | R_FUN)))
            return null;

        if (!Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
            return null;

        if (!isliving(@object))
            return null;

        if (selected_smite == null)
        {
            to_chat(user, span_notice(I18n.T("No smite selected.")));
            return null;
        }

        await selected_smite.do_effect(user, (mob_living)@object);
        return null;
    }
}
