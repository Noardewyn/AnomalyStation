// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/anonymousnames.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    public datum_anonymous_theme current_anonymous_theme;
}

// tg: code/modules/admin/verbs/anonymousnames.dm:48
public partial class datum_anonymous_theme : datum
{
    // tg: code/modules/admin/verbs/anonymousnames.dm:48
    [DmParams("extras_enabled", "alert_players")]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        extras_enabled = Dm.arg(__extra, 0) ?? FALSE;
        if (Dm.truthy(extras_enabled))
            theme_extras();
        if (Dm.truthy(Dm.arg(__extra, 1) ?? TRUE))
            announce_to_all_players();
        await anonymous_all_players();
    }

    // tg: code/modules/admin/verbs/anonymousnames.dm:57
    public override object Destroy(float? force = null)
    {
        Waiting.NoSleep(restore_all_players());
        return base.Destroy(force);
    }

    // tg: code/modules/admin/verbs/anonymousnames.dm:64
    public virtual void theme_extras() { }
    // tg: code/modules/admin/verbs/anonymousnames.dm:70
    public virtual async DmTask player_extras(mob_living player) { }

    // tg: code/modules/admin/verbs/anonymousnames.dm:78
    public virtual void announce_to_all_players() =>
        priority_announce(I18n.T("A recent bureaucratic error in the Organic Resources Department has resulted in a necessary full recall of all identities and names until further notice."),
            I18n.T("Identity Loss"), ((datum_centcom_announcer)SSstation.announcer).get_rand_alert_sound());

    // tg: code/modules/admin/verbs/anonymousnames.dm:86
    public async DmTask anonymous_all_players()
    {
        foreach (var player in Dm.each<mob_living>(GLOB.player_list))
        {
            if (player.mind == null || (!ishuman(player) && !issilicon(player)) || !Dm.eq(player.mind.assigned_role.faction, FACTION_STATION))
                continue;
            if (issilicon(player))
            {
                await player.fully_replace_character_name(player.real_name, anonymous_ai_name(isAI(player) ? TRUE : FALSE));
                return;
            }
            var human = (mob_living_carbon_human)player;
            var original_name = human.real_name;
            await randomize_human_normie(human);
            await player.fully_replace_character_name(original_name, anonymous_name(player));
            if (Dm.truthy(extras_enabled))
                await player_extras(player);
            human.dna.update_dna_identity();
        }
    }

    // tg: code/modules/admin/verbs/anonymousnames.dm:106
    public async DmTask restore_all_players()
    {
        priority_announce(I18n.T("Names and Identities have been restored."), I18n.T("Identity Restoration"), ((datum_centcom_announcer)SSstation.announcer).get_rand_alert_sound());
        foreach (var player in Dm.each<mob_living>(GLOB.player_list))
        {
            if (player.mind == null || (!ishuman(player) && !issilicon(player)) || !Dm.eq(player.mind.assigned_role.faction, FACTION_STATION))
                continue;
            var old_name = player.real_name;
            if (issilicon(player))
                Waiting.Detach(player.apply_pref_name(isAI(player) ? typeof(datum_preference_name_ai) : typeof(datum_preference_name_cyborg), player.client));
            else
            {
                player.client.prefs.apply_prefs_to((mob_living_carbon_human)player);
                await player.fully_replace_character_name(old_name, player.real_name);
            }
        }
    }

    // tg: code/modules/admin/verbs/anonymousnames.dm:129
    public virtual object anonymous_name(mob target) =>
        generate_random_name_species_based(target.gender, TRUE, target.client.prefs.read_preference(typeof(datum_preference_choiced_species)));

    // tg: code/modules/admin/verbs/anonymousnames.dm:145
    public virtual object anonymous_ai_name(float is_ai = FALSE) => pick(GLOB.ai_names);
}

// tg: code/modules/admin/verbs/anonymousnames.dm:174
public partial class datum_anonymous_theme_wizards : datum_anonymous_theme
{
    // tg: code/modules/admin/verbs/anonymousnames.dm:173
    public override async DmTask player_extras(mob_living player)
    {
        var path = (Type)pick(Dm.list(typeof(obj_item_storage_box_wizard_kit), typeof(obj_item_storage_box_wizard_kit_red),
            typeof(obj_item_storage_box_wizard_kit_yellow), typeof(obj_item_storage_box_wizard_kit_magusred),
            typeof(obj_item_storage_box_wizard_kit_magusblue), typeof(obj_item_storage_box_wizard_kit_black)));
        await player.put_in_hands((obj_item)Dm.@new(path));
    }

    // tg: code/modules/admin/verbs/anonymousnames.dm:184
    public override void announce_to_all_players() =>
        priority_announce(I18n.T("Your station has been caught by a Wizard Federation Memetic Hazard. You are not y0urself, and yo% a2E 34!NOT4--- Welcome to the Academy, apprentices!"),
            I18n.T("Memetic Hazard"), ((datum_centcom_announcer)SSstation.announcer).get_rand_alert_sound());

    // tg: code/modules/admin/verbs/anonymousnames.dm:187
    public override object anonymous_name(mob target) => Dm.text("[] []", pick(GLOB.wizard_first), pick(GLOB.wizard_second));

    // tg: code/modules/admin/verbs/anonymousnames.dm:192
    public override object anonymous_ai_name(float is_ai = FALSE) =>
        Dm.text("Crystallized Knowledge [] +[]", Dm.truthy(is_ai) ? "Nexus" : "Sliver", rand(1, 99));
}
