// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/middleware/_middleware.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The loadout's middleware (loadout/loadout_menu.cs) is a datum of its own, as tg's: its loadout items are handed it
// as their manager. The other middleware are translated as the preferences' own procs (middleware/*.cs), so their subtypes stay
// generated.

/// Preference middleware is code that helps to decentralize complicated preference features.
// tg: code/modules/client/preferences/middleware/_middleware.dm:2
public partial class datum_preference_middleware : datum
{
    /// The key that will be used for get_constant_data().
    /// If null, will use the typepath minus /datum/preference_middleware.
    // tg: code/modules/client/preferences/middleware/_middleware.dm:8 (text: the converter would type it a typepath)
    public object key;

    // tg: code/modules/client/preferences/middleware/_middleware.dm:15
    [DmParams("preferences")]
    public override async DmTask New(params object[] __extra)
    {
        preferences = Dm.arg(__extra, 0) as datum_preferences;

        if (key == null)
            // + 2 coming from the off-by-one of copytext, and then another from the slash
            key = copytext(Dm.text("[]", type), Dm.length(Dm.text("[]", Dm.parent_type(type))) + 2);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/preferences/middleware/_middleware.dm:22
    public override object Destroy(float? force = null)
    {
        preferences = null;
        return base.Destroy(force);
    }

    /// Append all of these into ui_data
    // tg: code/modules/client/preferences/middleware/_middleware.dm:27
    public virtual DmList get_ui_data(mob user = null)
    {
        return Dm.list();
    }

    /// Append all of these into ui_static_data
    // tg: code/modules/client/preferences/middleware/_middleware.dm:31
    public virtual DmList get_ui_static_data(mob user = null)
    {
        return Dm.list();
    }

    /// Append all of these into ui_assets
    // tg: code/modules/client/preferences/middleware/_middleware.dm:35
    public virtual DmList get_ui_assets()
    {
        return Dm.list();
    }

    /// Append all of these into /datum/asset/json/preferences.
    // tg: code/modules/client/preferences/middleware/_middleware.dm:39
    public virtual DmList get_constant_data()
    {
        return null;
    }

    /// Merge this into the result of compile_character_preferences.
    // tg: code/modules/client/preferences/middleware/_middleware.dm:43
    public virtual DmList get_character_preferences(mob user = null)
    {
        return null;
    }

    /// Called every set_preference, returns TRUE if this handled it.
    // tg: code/modules/client/preferences/middleware/_middleware.dm:47
    public virtual async DmTask<object> pre_set_preference(mob user = null, object preference = null, object value = null)
    {
        await DmTask.CompletedTask;
        return FALSE;
    }

    /// Called when a character is changed.
    // tg: code/modules/client/preferences/middleware/_middleware.dm:51
    public virtual void on_new_character(mob user = null)
    {
        return;
    }

    /// Called after every update_preference
    // tg: code/modules/client/preferences/middleware/_middleware.dm:55
    public virtual void post_set_preference(mob user = null, object preference = null, object value = null)
    {
        return;
    }
}
