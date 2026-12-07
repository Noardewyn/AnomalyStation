// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_spellbook_entry_summon
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:251
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        if (Dm.truthy(log_buy ?? TRUE))
        {
            log_spellbook(Dm.text("[] cast [] for [] points", key_name(user), this, cost));
            SSblackbox.record_feedback("tally", "wizard_spell_learned", 1, name);
            log_purchase(user.key);
        }
        await book.update_static_data(user); // updates "times" var
        return TRUE;
    }

    // tg's SSdynamic.current_tier.tier is a null-dereference runtime before the tier is set, so the proc returns null and the entry is left out; ?. gives that outcome.
    protected static object HighChaos(Type disabled) => SSdynamic.current_tier?.tier == DYNAMIC_TIER_HIGH &&
        !Dm.truthy(config.Get(disabled)) ? TRUE : FALSE;
}

public partial class datum_spellbook_entry_summon_ghosts
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm:12
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        await summon_ghosts(user);

        playsound(get_turf(user), Dm.resource("sound/effects/ghost2.ogg"), 50, TRUE);
        return await base.buy_spell(user, book, log_buy);
    }
}

public partial class datum_spellbook_entry_summon_guns
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm:22
    public override object can_be_purchased() => HighChaos(typeof(datum_config_entry_flag_no_summon_guns));

    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        summon_guns(user, 10);
        playsound(get_turf(user), Dm.resource("sound/effects/magic/castsummon.ogg"), 50, TRUE);
        return await base.buy_spell(user, book, log_buy);
    }
}

public partial class datum_spellbook_entry_summon_magic
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm:37
    public override object can_be_purchased() => HighChaos(typeof(datum_config_entry_flag_no_summon_magic));

    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        summon_magic(user, 10);
        playsound(get_turf(user), Dm.resource("sound/effects/magic/castsummon.ogg"), 50, TRUE);
        return await base.buy_spell(user, book, log_buy);
    }
}

public partial class datum_spellbook_entry_summon_events
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm:55
    public override object can_be_purchased() => HighChaos(typeof(datum_config_entry_flag_no_summon_events));

    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        summon_events(user);
        playsound(get_turf(user), Dm.resource("sound/effects/magic/castsummon.ogg"), 50, TRUE);
        return await base.buy_spell(user, book, log_buy);
    }
}

public partial class datum_spellbook_entry_summon_curse_of_madness
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm:70
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var message = await tgui_input_text(user, I18n.T("Whisper a secret truth to drive your victims to madness"), I18n.T("Whispers of Madness"), max_length: MAX_MESSAGE_LEN);
        if (!Dm.truthy(message) || QDELETED(user) || QDELETED(book) || !Dm.truthy(can_buy(user, book))) return FALSE;
        await curse_of_madness(user, message);
        playsound(user, Dm.resource("sound/effects/magic/mandswap.ogg"), 50, TRUE);
        return await base.buy_spell(user, book, log_buy);
    }
}

public partial class datum_spellbook_entry_summon_specific_spell
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/summons.dm:87,125,130
    // tg's SSdynamic.current_tier.tier is a null-dereference runtime before the tier is set, so the proc returns null and the entry is left out; ?. gives that outcome.
    public override object can_be_purchased() => SSdynamic.current_tier?.tier == DYNAMIC_TIER_HIGH && GLOB.mass_teaching == null ? TRUE : FALSE;
    public override object can_buy(mob_living_carbon_human user, obj_item_spellbook book) => GLOB.mass_teaching == null ? base.can_buy(user, book) : FALSE;

    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var options = Dm.list();
        foreach (var entry in Dm.each<datum_spellbook_entry>(book.entries))
            if (entry is not datum_spellbook_entry_summon && Dm.truthy(entry.can_be_purchased())) options[entry.name] = entry;
        sortTim(options, nameof(cmp_text_asc));
        var choice = await tgui_input_list(user, I18n.T("Choose a spell (or item) to grant to everyone..."), I18n.T("Wizardly Teaching"), options);
        if (choice == null || QDELETED(user) || QDELETED(book)) return FALSE;
        if (GLOB.mass_teaching != null)
        {
            await tgui_alert(user, I18n.T("Someone's already cast []!", name), I18n.T("Wizardly Teaching"), Dm.list(I18n.T("Shame")));
            return FALSE;
        }
        if (options[choice] is not datum_spellbook_entry selected) return FALSE;
        if (book.uses < cost + selected.cost)
        {
            await tgui_alert(user, I18n.T("You can't afford to grant everyone []! ([] points needed)", choice, cost), I18n.T("Wizardly Teaching"), Dm.list(I18n.T("Shame")));
            return FALSE;
        }
        cost += selected.cost;
        if (!Dm.truthy(can_buy(user, book)))
        {
            cost -= selected.cost;
            return FALSE;
        }
        var taught = (datum_spellbook_entry)Dm.@new(selected.type);
        // DEVIATION(DV1009): Preserve the reward catalog for late joiners.
        if (taught is datum_spellbook_entry_perks_gamble gamble && !gamble.CaptureTeachingPerks(book))
        {
            cost -= selected.cost;
            to_chat(user, span_warning(I18n.T("Gamble has no eligible perks to teach.")));
            return FALSE;
        }
        // tg: summons.dm:112  new(chosen_entry.type); the drawn instance then replaces the controller's own, for DV1009's perk capture.
        var controller = GLOB.mass_teaching = Dm.@new<datum_summon_things_controller_spellbook_entry>(selected.type);
        controller.used_entry = taught;
        controller.equip_all_affected();
        var item_entry = selected is datum_spellbook_entry_item;
        to_chat(user, span_hypnophrase(item_entry ? I18n.T("You have granted everyone the power of []!", choice) : I18n.T("You have taught everyone the ways of []!", choice)));
        message_admins(Dm.text("[] gave everyone the [] \"[]\"!", ADMIN_LOOKUPFLW(user), item_entry ? "item" : "spell", choice));
        user.log_message(Dm.text("has gave everyone the [] \"[]\"!", item_entry ? "item" : "spell", choice), LOG_GAME);
        name = Dm.text("[]: []", name, choice);
        return await base.buy_spell(user, book, log_buy);
    }
}
