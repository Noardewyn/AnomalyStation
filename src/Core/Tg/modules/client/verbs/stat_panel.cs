// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/verbs/stat_panel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg docks the stat panel in the skin's info window (winset of SKIN_INFOWINDOW_CHILD); the port's client shows
// its stat panel window while dm_stat_panel_shown is set.

public partial class client
{
    /// <summary>
    /// What tg's set_stat_panel last wrote into the skin: true when the stat panel is docked (<c>left=statwindow</c>), false when it
    /// is not (<c>left=null</c>). Presentation, like the other skin output: not world state.
    /// </summary>
    [NotHashed]
    public bool dm_stat_panel_shown;

    // tg: code/modules/client/verbs/stat_panel.dm:1  GAME_VERB_HIDDEN(/client, toggle_stat_panel, "Toggle Stat Panel"): the body
    public virtual async DmTask __gvb_toggle_stat_panel(DmList structured_args = null)
    {
        //Flip it
        // DEVIATION(DV1313): flips what the player sees, and needs_stat_panel does not keep it open, so the close button closes it for admins too
        // write_preference takes the saved form (it deserializes it, as tgui's values), and this preference saves "open" as 2, not TRUE
        var statpanel = GLOB.preference_entries[typeof(datum_preference_toggle_statpanel)] as datum_preference;
        prefs.write_preference(statpanel, statpanel.serialize(dm_stat_panel_shown ? FALSE : TRUE));
        dm_stat_panel_shown = Dm.truthy(prefs.read_preference(typeof(datum_preference_toggle_statpanel)));
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/verbs/stat_panel.dm:1  the verb proc
    public virtual void toggle_stat_panel(params object[] __extra)
    {
        Waiting.Detach(__gvb_toggle_stat_panel(Dm.list()));
    }

    ///Sets the stat panel's visibility to the player, depending on whether they need it/have it enabled or not.
    // tg: code/modules/client/verbs/stat_panel.dm:8
    public virtual void set_stat_panel()
    {
        // winset(src, SKIN_INFOWINDOW_CHILD, "left=statwindow") or "left=null"
        // DEVIATION(DV1313): by the preference alone; tg also docks it for whoever needs_stat_panel() (an admin, a mob with status
        // items), which opened the port's floating window over the view at every join
        dm_stat_panel_shown = Dm.truthy(prefs?.read_preference(typeof(datum_preference_toggle_statpanel)));
    }

    ///Returns TRUE if the player has something that necessitates the stat panel.
    // tg: code/modules/client/verbs/stat_panel.dm:15
    public virtual object needs_stat_panel()
    {
        if (Dm.truthy(holder) || Dm.truthy(interviewee))
            return TRUE;
        object dot = mob?.get_status_tab_items();
        return length(dot) >= 2 ? TRUE : FALSE;
    }
}
