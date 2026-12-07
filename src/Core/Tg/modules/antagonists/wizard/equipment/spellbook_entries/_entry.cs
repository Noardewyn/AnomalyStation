// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:12
public partial class datum_spellbook_entry
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:36
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        no_coexistence_typecache = typecacheof(no_coexistence_typecache) as DmList;
        if (ispath(spell_type))
        {
            if (limit == null)
                limit = Dm.initial(spell_type, (datum_action_cooldown_spell p) => p.spell_max_level);
            if (Dm.truthy(Dm.bitand(Dm.initial(spell_type, (datum_action_cooldown_spell p) => p.spell_requirements), SPELL_REQUIRES_WIZARD_GARB)))
                requires_wizard_garb = TRUE;
        }
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:51
    public virtual object can_be_purchased()
    {
        if (!Dm.truthy(name) || !Dm.truthy(desc) || !Dm.truthy(category)) // Erroneously set or abstract
            return FALSE;
        return TRUE;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:65
    public virtual object can_buy(mob_living_carbon_human user, obj_item_spellbook book)
    {
        if (book.uses < cost)
            return FALSE;
        if (limit != null && times >= Dm.num(limit))
            return FALSE;
        foreach (object spell in Dm.each(user.actions))
            if (Dm.truthy(is_type_in_typecache(spell, no_coexistence_typecache)))
                return FALSE;
        if (user.mind.has_antag_datum(typeof(datum_antagonist_wizard)) is not datum_antagonist_wizard wizard_datum)
            return TRUE;
        foreach (object perks in Dm.each(wizard_datum.perks))
            if (Dm.truthy(is_type_in_typecache(perks, no_coexistence_typecache)))
                return FALSE;
        if (Dm.truthy(is_type_in_list(this, wizard_datum.perks)))
        {
            to_chat(user, span_warning(I18n.T("This perk already learned!")));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:93
    public virtual DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null) =>
        grant_learned_spell(user, log_buy ?? TRUE);

    /// <summary>
    /// PORT: the body of <c>buy_spell</c> (_entry.dm:93) typed for any living mob, because tg's
    /// <c>grant_entry</c> (right_and_wrong.dm:394) calls <c>buy_spell</c> on non-human recipients as well.
    /// </summary>
    public async DmTask<object> grant_learned_spell(mob_living user, float log_buy = FALSE)
    {
        // Entries without a spell (perks) reach here only for non-human recipients, whom the human-typed buy_spell slot cannot take (rule 3.3).
        if (spell_type == null)
            return FALSE;
        var existing = Dm.locate_type(spell_type, user.actions) as datum_action_cooldown_spell;
        if (existing != null)
        {
            var before_name = existing.name;
            if (!Dm.truthy(await existing.level_spell()))
            {
                to_chat(user, span_warning(I18n.T("This spell cannot be improved further!")));
                return FALSE;
            }
            to_chat(user, span_notice(I18n.T("You have improved [] into [].", before_name, existing.name)));
            name = existing.name;
            //we'll need to update the cooldowns for the spellbook
            set_spell_info();
            if (Dm.truthy(log_buy))
            {
                log_spellbook(Dm.text("[] improved their knowledge of [] to level [] for [] points", key_name(user),
                    Dm.initial(existing.GetType(), (datum_action p) => p.name), existing.spell_level, cost));
                SSblackbox.record_feedback("nested tally", "wizard_spell_improved", 1, Dm.list(Dm.text("[]", name), Dm.text("[]", existing.spell_level)));
                log_purchase(user.key);
            }
            return existing;
        }
        //No same spell found - just learn it
        var new_spell = (datum_action_cooldown_spell)Dm.@new(spell_type, user.mind ?? (object)user);
        await new_spell.Grant(user);
        to_chat(user, span_notice(I18n.T("You have learned [].", new_spell.name)));
        if (Dm.truthy(log_buy))
        {
            log_spellbook(Dm.text("[] learned [] for [] points", key_name(user), new_spell, cost));
            SSblackbox.record_feedback("tally", "wizard_spell_learned", 1, name);
            log_purchase(user.key);
        }
        return new_spell;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:148
    public virtual object can_refund(mob_living_carbon_human user = null, obj_item_spellbook book = null, params object[] __extra)
    {
        if (HAS_TRAIT(user, TRAIT_SPELLS_LOTTERY))
        {
            to_chat(user, span_notice(I18n.T("No refund.")));
            return FALSE;
        }
        if (!Dm.truthy(refundable))
            return FALSE;
        if (!Dm.truthy(book.refunds_allowed))
            return FALSE;
        foreach (var other_spell in Dm.each<datum_action_cooldown_spell>(user.actions))
            if (Dm.eq(Dm.initial(spell_type, (datum_action p) => p.name), Dm.initial(other_spell.GetType(), (datum_action p) => p.name)))
                return TRUE;
        return FALSE;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:172
    public virtual object refund_spell(mob_living_carbon_human user = null, obj_item_spellbook book = null)
    {
        var wizard_home = GLOB.areas_by_type[typeof(area_centcom_wizard_station)];
        if (get_area(user) != wizard_home)
        {
            to_chat(user, span_warning(I18n.T("You can only refund spells at the wizard lair!")));
            return -1f;
        }
        foreach (var to_refund in Dm.each<datum_action_cooldown_spell>(user.actions))
        {
            if (!Dm.eq(Dm.initial(spell_type, (datum_action p) => p.name), Dm.initial(to_refund.GetType(), (datum_action p) => p.name)))
                continue;
            var amount_to_refund = to_refund.spell_level * cost;
            if (amount_to_refund <= 0)
                return -1f;
            qdel(to_refund);
            name = Dm.initial(this, (datum_spellbook_entry p) => p.name);
            log_spellbook(Dm.text("[] refunded [] for [] points", key_name(user), this, amount_to_refund));
            return amount_to_refund;
        }
        return -1f;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:199
    public virtual void set_spell_info()
    {
        if (spell_type == null)
            return;
        cooldown = Dm.num(Dm.initial(spell_type, (datum_action_cooldown_spell p) => p.cooldown_time)) / 10;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:258
public partial class datum_spellbook_entry_challenge : datum_spellbook_entry
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/_entry.dm:264
    // See, non-purchasable.
    public override object can_buy(mob_living_carbon_human user, obj_item_spellbook book) => FALSE;
}
