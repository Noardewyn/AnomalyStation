// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/heretic/heretic_antag.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_antagonist_heretic : datum_antagonist
{
    // tg: code/modules/antagonists/heretic/heretic_antag.dm:428
    public async DmTask disable_blade_breaking()
    {
        if (Dm.truthy(unlimited_blades))
            return;
        var heretic = owner.current;
        unlimited_blades = TRUE;
        to_chat(heretic, span_boldwarning(I18n.T("You have gained a lot of power, the mansus will no longer allow you to break your blades, but you can now make as many as you wish.")));
        heretic.balloon_alert(heretic, I18n.T("blade breaking disabled!"));
        update_heretic_aura();
        if (Dm.locate_type(typeof(datum_action_cooldown_spell_shadow_cloak), heretic.actions) is datum_action cloak)
            await cloak.Remove(heretic);
    }

    // tg: code/modules/antagonists/heretic/heretic_antag.dm:447
    public void update_heretic_aura()
    {
        if (!QDELETED(owner?.current))
            owner.current.update_appearance(UPDATE_OVERLAYS);
    }

    // tg: code/modules/antagonists/heretic/heretic_antag.dm:766
    public async DmTask adjust_knowledge_points(float amount, float update = TRUE)
    {
        knowledge_points = max(0, knowledge_points + amount);
        knowledge_gained += max(0, amount);
        if (knowledge_gained > points_to_aura && !Dm.truthy(unlimited_blades))
            await disable_blade_breaking();
        if (Dm.truthy(update))
            await update_data_for_all_viewers();
    }
}
