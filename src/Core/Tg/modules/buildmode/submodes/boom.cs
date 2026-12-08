// Translated from tgstation (snapshot 1d99bd7f): code/modules/buildmode/submodes/boom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1041): a range is held to BOOM_MAX_RANGE (the mode explodes with ignorecap, and a typed range of a million would
// not end). tg's click passes the "flash" and "flames" ranges to explosion() in the order of its flame_range and flash_range parameters, so the
// "flash" range sets the flames and the "flames" range the flash; the call is as tg's.

// tg: code/modules/buildmode/submodes/boom.dm:8
public partial class datum_buildmode_mode_boom : datum_buildmode_mode
{
    /// <summary>The largest range one explosion of the mode may have.</summary>
    public const int BOOM_MAX_RANGE = 50;

    private const string BOOM_DEVASTATION = "devastation";
    private const string BOOM_HEAVY = "heavy";
    private const string BOOM_LIGHT = "light";
    private const string BOOM_FLASH = "flash";
    private const string BOOM_FLAMES = "flames";

    // tg: code/modules/buildmode/submodes/boom.dm:19
    public override void show_help(client builder = null)
    {
        to_chat(builder, span_purple(boxed_message(
            I18n.T("[] -> Right Mouse Button on buildmode button\n[] -> Mouse Button on obj\n\n[] Using the \"Config/Launch Supplypod\" verb allows you to do this in an IC way (i.e., making a cruise missile come down from the sky and explode wherever you click!)",
                span_bold(I18n.T("Set explosion destructiveness")), span_bold(I18n.T("Kaboom")), span_warning(I18n.T("NOTE:"))))));
    }

    // tg: code/modules/buildmode/submodes/boom.dm:26
    public override async DmTask change_settings(client c = null)
    {
        foreach (object explosion_level in Dm.each(explosions.Copy()))
        {
            object range = await admin_input_number(c, I18n.T("Range of total []. 0 to none", explosion_level), I18n.T("Input"));
            if (range == null || Dm.num(range) < 0)
                explosions[explosion_level] = 0;
            else
                explosions[explosion_level] = Math.Min(Dm.num(range), BOOM_MAX_RANGE);
        }
    }

    // tg: code/modules/buildmode/submodes/boom.dm:32
    public override async DmTask<object> handle_click(client c = null, object @params = null, object @object = null)
    {
        DmList modifiers = params2list(@params);

        bool value_valid = false;
        foreach (object explosion_type in Dm.each(explosions))
        {
            if (Dm.num(explosions[explosion_type]) > 0)
            {
                value_valid = true;
                break;
            }
        }
        if (!value_valid)
            return null;

        if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK)))
        {
            log_admin(Dm.text("Build Mode: [] caused an explosion(dev=[], hvy=[], lgt=[], flash=[], flames=[]) at []", key_name(c), explosions[BOOM_DEVASTATION], explosions[BOOM_HEAVY],
                explosions[BOOM_LIGHT], explosions[BOOM_FLASH], explosions[BOOM_FLAMES], AREACOORD(@object as atom)));
            await explosion(@object as atom, Dm.num(explosions[BOOM_DEVASTATION]), Dm.num(explosions[BOOM_HEAVY]), Dm.num(explosions[BOOM_LIGHT]), explosions[BOOM_FLASH], explosions[BOOM_FLAMES], adminlog: FALSE, ignorecap: TRUE);
        }
        return null;
    }
}
