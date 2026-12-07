// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/tweakcomps.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1013): the rating is held to 0..BUILDMODE_MAX_RATING (tg takes any number the admin types).

// tg: code/modules/buildmode/submodes/tweakcomps.dm:1
public partial class datum_buildmode_mode_tweakcomps : datum_buildmode_mode
{
    /// <summary>The largest rating the mode sets (tg's tiers are 1 to 4, bluespace).</summary>
    public const int BUILDMODE_MAX_RATING = 100;

    // tg: code/modules/buildmode/submodes/tweakcomps.dm:5
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Right Mouse Button on buildmode button\n[] -> Left Mouse Button on machinery",
                span_bold(I18n.T("Choose the rating of the components")), span_bold(I18n.T("Sets the chosen rating of the components on the machinery"))))));
    }

    // tg: code/modules/buildmode/submodes/tweakcomps.dm:11
    public override async DmTask change_settings(client target_client = null)
    {
        object rating_to_choose = await tgui_input_text(target_client, I18n.T("Enter number of rating"), I18n.T("Number"), "1");
        if (rating_to_choose == null)
            return;
        rating_to_choose = text2num(Dm.str(rating_to_choose));
        if (rating_to_choose is not float chosen || float.IsNaN(chosen) || chosen < 0 || chosen > BUILDMODE_MAX_RATING)
        {
            await tgui_alert(target_client, I18n.T("Input a number."));
            return;
        }

        rating = chosen;
    }

    // tg: code/modules/buildmode/submodes/tweakcomps.dm:20
    public override async DmTask<object> handle_click(client target_client = null, object @params = null, object @object = null)
    {
        if (!ismachinery(@object))
        {
            to_chat(target_client, span_warning(I18n.T("This isn't machinery!")));
            return null;
        }
        var machine = (obj_machinery)@object;

        if (machine.component_parts == null || rating == null)
        {
            to_chat(target_client, span_warning(machine.component_parts == null ? I18n.T("This machinery doesn't have components!") : I18n.T("Choose a rating first.")));
            return null;
        }

        foreach (obj_item_stock_parts P in Dm.each<obj_item_stock_parts>(machine.component_parts))
            P.rating = Dm.num(rating);
        await machine.RefreshParts();

        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Machine Upgrade", Dm.text("[]", rating))); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
        return null;
    }
}
