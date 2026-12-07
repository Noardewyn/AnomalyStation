// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/wizard_spellbook.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:1
[DmPath("/obj/item/spellbook")]
public partial class obj_item_spellbook : obj_item
{
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:24
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        prepare_spells();
        RegisterSignal(this, COMSIG_ITEM_MAGICALLY_CHARGED, nameof(on_magic_charge));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:29
    public override object Destroy(float? force = null)
    {
        owner = null;
        entries.Cut();
        return base.Destroy(force);
    }

    /**
     * Signal proc for [COMSIG_ITEM_MAGICALLY_CHARGED]
     *
     * Has no effect on charge, but gives a funny message to people who think they're clever.
     */
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:39
    [SignalHandler]
    public virtual object on_magic_charge(datum source = null, datum_action_cooldown_spell spell = null, mob_living caster = null)
    {
        to_chat(caster, span_warning(I18n.T("Glowing red letters appear on the front cover...")));
        to_chat(caster, span_red(Dm.str(pick(
            I18n.T("NICE TRY BUT NO!"),
            I18n.T("CLEVER BUT NOT CLEVER ENOUGH!"),
            I18n.T("SUCH FLAGRANT CHEESING IS WHY WE ACCEPTED YOUR APPLICATION!"),
            I18n.T("CUTE! VERY CUTE!"),
            I18n.T("YOU DIDN'T THINK IT'D BE THAT EASY, DID YOU?")))));
        return COMPONENT_ITEM_BURNT_OUT;
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:53
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        if (owner != null)
            Dm.append(ref dot, I18n.T("There is a small signature on the front cover: \"[]\".", owner));
        else
            Dm.append(ref dot, I18n.T("It appears to have no author."));
        return dot;
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:60
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (owner == null)
        {
            if (user.mind == null)
                return null;
            to_chat(user, span_notice(I18n.T("You bind [] to yourself.", this)));
            owner = user.mind;
            return null;
        }
        if (user.mind != owner)
        {
            if (Dm.truthy(IS_WIZARD_APPRENTICE(user)))
                to_chat(user, span_warning(I18n.T("If you got caught sneaking a peek from your teacher's spellbook, you'd likely be expelled from the Wizard Academy. Better not.")));
            else
                to_chat(user, span_warning(I18n.T("[] does not recognize you as its owner and refuses to open!", this)));
            return null;
        }
        return await base.attack_self(user, modifiers, __extra);
    }

    /// Instantiates our list of spellbook entries.
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:112
    public virtual void prepare_spells()
    {
        var entry_types = subtypesof(typeof(datum_spellbook_entry));
        foreach (Type type in Dm.each<Type>(entry_types))
        {
            var possible_entry = (datum_spellbook_entry)Dm.@new(type);
            if (!Dm.truthy(possible_entry.can_be_purchased()))
            {
                qdel(possible_entry);
                continue;
            }
            possible_entry.set_spell_info(); //loads up things for the entry that require checking spell instance.
            Dm.combine(ref entries, possible_entry);
        }
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:123
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "Spellbook");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:129
    public override DmTask<object> ui_data(mob user = null)
    {
        var data = Dm.list();
        data["owner"] = owner;
        data["points"] = uses;
        return DmTask<object>.FromResult(data);
    }

    //This is a MASSIVE amount of data, please be careful if you remove it from static.
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:136
    public override DmTask<object> ui_static_data(mob user = null)
    {
        var data = Dm.list();
        // Collect all info from each intry.
        var entry_data = Dm.list();
        foreach (var entry in Dm.each<datum_spellbook_entry>(entries))
        {
            var individual_entry_data = Dm.list();
            individual_entry_data["name"] = entry.name;
            individual_entry_data["desc"] = entry.desc;
            individual_entry_data["ref"] = REF(entry);
            individual_entry_data["requires_wizard_garb"] = entry.requires_wizard_garb;
            individual_entry_data["cost"] = entry.cost;
            individual_entry_data["times"] = entry.times;
            individual_entry_data["cooldown"] = entry.cooldown;
            individual_entry_data["cat"] = entry.category;
            individual_entry_data["refundable"] = entry.refundable;
            individual_entry_data["buyword"] = entry.buy_word;
            // DEVIATION(DV1017): each row carries the existing action, item or perk art shown beside its description.
            var item_path = (entry as datum_spellbook_entry_item)?.item_path;
            individual_entry_data["icon"] = entry.spell_type != null ? Dm.initial(entry.spell_type, (datum_action a) => a.button_icon)
                : item_path != null ? Dm.initial(item_path, (atom a) => a.icon) : entry is datum_spellbook_entry_perks ? "icons/hud/perks.dmi" : null;
            individual_entry_data["icon_state"] = entry.spell_type != null ? Dm.initial(entry.spell_type, (datum_action a) => a.button_icon_state)
                : item_path != null ? Dm.initial(item_path, (atom a) => a.icon_state) : (entry as datum_spellbook_entry_perks)?.hud_icon;
            Dm.append(entry_data, Dm.list(individual_entry_data));
        }
        data["entries"] = entry_data;
        data["semi_random_bonus"] = Dm.num(Dm.initial(this, (obj_item_spellbook p) => p.uses)) + semi_random_bonus;
        data["full_random_bonus"] = Dm.num(Dm.initial(this, (obj_item_spellbook p) => p.uses)) + full_random_bonus;
        return DmTask<object>.FromResult(data);
    }

    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:159
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        var dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        if (usr is not mob_living_carbon_human wizard)
        {
            to_chat(usr, span_warning(I18n.T("The book doesn't seem to listen to lower life forms.")));
            return FALSE;
        }

        // Actions that are always available
        if (Dm.eq(action, "purchase"))
        {
            var entry = Dm.locate_ref(@params["spellref"]) is datum_spellbook_entry found && Dm.@in(found, entries) ? found : null;
            return await purchase_entry(entry, wizard);
        }
        if (Dm.eq(action, "refund"))
        {
            if (Dm.locate_ref(@params["spellref"]) is not datum_spellbook_entry entry || !Dm.@in(entry, entries))
                throw Dm.CRASH(Dm.text("[] had an invalid ref to a spell passed in refund.", type),
                    "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 177);
            if (!Dm.truthy(entry.can_refund(wizard, this)))
                return FALSE;
            var result = entry.refund_spell(wizard, this);
            if (Dm.num(result) <= 0)
                return FALSE;
            entry.times = 0;
            uses += Dm.num(result);
            return TRUE;
        }

        if (uses < Dm.num(Dm.initial(this, (obj_item_spellbook p) => p.uses)))
        {
            to_chat(wizard, span_warning(I18n.T("You need to have all your spell points to do this!")));
            return FALSE;
        }

        // Actions that are only available if you have full spell points
        if (Dm.eq(action, "semirandomize"))
        {
            await semirandomize(wizard, semi_random_bonus);
            return TRUE;
        }
        if (Dm.eq(action, "randomize"))
        {
            await randomize(wizard, full_random_bonus);
            return TRUE;
        }
        if (Dm.eq(action, "purchase_loadout"))
        {
            await wizard_loadout(wizard, @params["id"]);
            return TRUE;
        }
        return null;
    }

    /// Attempts to purchased the passed entry [to_buy] for [user].
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:207
    public virtual async DmTask<object> purchase_entry(datum_spellbook_entry to_buy = null, mob_living_carbon_human user = null)
    {
        if (to_buy == null)
            throw Dm.CRASH(Dm.text("Spellbook attempted to buy an invalid entry. Got: []", "null"),
                "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 209);
        if (!Dm.truthy(to_buy.can_buy(user, this)))
            return FALSE;
        if (!Dm.truthy(await to_buy.buy_spell(user, this)))
            return FALSE;
        to_buy.times++;
        if (HAS_TRAIT(user, TRAIT_SPELLS_LOTTERY))
        {
            if (Dm.truthy(prob(50 / to_buy.cost)))
            {
                to_chat(user, span_notice(I18n.T("This spell was given to you for free!")));
                return TRUE;
            }
        }
        uses -= to_buy.cost;
        return TRUE;
    }

    /// Purchases a wizard loadout [loadout] for [wizard].
    // tg: code/modules/antagonists/wizard/equipment/wizard_spellbook.dm:224
    public virtual async DmTask wizard_loadout(mob_living_carbon_human wizard = null, object loadout = null)
    {
        DmList wanted_spells = null;
        switch (loadout as string)
        {
            case WIZARD_LOADOUT_CLASSIC: //(Fireball>2, MM>2, Smite>2, Jauntx2>4) = 10
                wanted_spells = Dm.list(
                    Dm.kv(typeof(datum_spellbook_entry_fireball), 1),
                    Dm.kv(typeof(datum_spellbook_entry_magicm), 1),
                    Dm.kv(typeof(datum_spellbook_entry_disintegrate), 1),
                    Dm.kv(typeof(datum_spellbook_entry_jaunt), 2));
                break;
            case WIZARD_LOADOUT_MJOLNIR: //(Mjolnir>2, Summon Itemx1>1, Mutate>2, Force Wall>1, Blink>2, tesla>2) = 10
                wanted_spells = Dm.list(
                    Dm.kv(typeof(datum_spellbook_entry_item_mjolnir), 1),
                    Dm.kv(typeof(datum_spellbook_entry_summonitem), 1),
                    Dm.kv(typeof(datum_spellbook_entry_mutate), 1),
                    Dm.kv(typeof(datum_spellbook_entry_forcewall), 1),
                    Dm.kv(typeof(datum_spellbook_entry_blink), 1),
                    Dm.kv(typeof(datum_spellbook_entry_teslablast), 1));
                break;
            case WIZARD_LOADOUT_WIZARMY: //(Soulstones>2, Staff of Change>2, A Necromantic Stone>2, Teleport>2, Ethereal Jaunt>2) = 10
                wanted_spells = Dm.list(
                    Dm.kv(typeof(datum_spellbook_entry_item_soulstones), 1),
                    Dm.kv(typeof(datum_spellbook_entry_item_staffchange), 1),
                    Dm.kv(typeof(datum_spellbook_entry_item_necrostone), 1),
                    Dm.kv(typeof(datum_spellbook_entry_teleport), 1),
                    Dm.kv(typeof(datum_spellbook_entry_jaunt), 1));
                break;
            case WIZARD_LOADOUT_SOULTAP: //(Soul Tap>1, Smite>2, Flesh to Stone>2, Mindswap>2, Knock>1, Teleport>2) = 10
                wanted_spells = Dm.list(
                    Dm.kv(typeof(datum_spellbook_entry_tap), 1),
                    Dm.kv(typeof(datum_spellbook_entry_disintegrate), 1),
                    Dm.kv(typeof(datum_spellbook_entry_fleshtostone), 1),
                    Dm.kv(typeof(datum_spellbook_entry_mindswap), 1),
                    Dm.kv(typeof(datum_spellbook_entry_knock), 1),
                    Dm.kv(typeof(datum_spellbook_entry_teleport), 1));
                break;
        }

        if (!Dm.truthy(length(wanted_spells)))
        {
            stack_trace(Dm.text("Wizard Loadout \"[]\" did not find a loadout that existed.", loadout),
                "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 262);
            return;
        }

        foreach (object entry in Dm.each(wanted_spells))
        {
            if (!ispath(entry, typeof(datum_spellbook_entry)))
            {
                stack_trace(Dm.text("Wizard Loadout \"[]\" had a non-spellbook_entry type in its wanted spells list. ([])", loadout, entry),
                    "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 267);
                continue;
            }
            if (Dm.locate_type((Type)entry, entries) is not datum_spellbook_entry to_buy)
            {
                stack_trace(Dm.text("Wizard Loadout \"[]\" had an invalid entry in its wanted spells list. ([])", loadout, entry),
                    "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 272);
                continue;
            }
            for (var i = 1; i <= Dm.num(wanted_spells[entry]); i++)
            {
                if (!Dm.truthy(await purchase_entry(to_buy, wizard)))
                {
                    stack_trace(Dm.text("Wizard Loadout \"[]\" was unable to buy a spell for []. ([])", loadout, wizard, entry),
                        "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 277);
                    message_admins(Dm.text("Wizard [] purchased Loadout \"[]\" but was unable to purchase one of the entries ([]) for some reason.", wizard, loadout, to_buy));
                    break;
                }
            }
        }

        refunds_allowed = FALSE;

        if (uses > 0)
            stack_trace(Dm.text("Wizard Loadout \"[]\" does not use 10 wizard spell slots (used: []). Stop scamming players out.", loadout,
                Dm.num(Dm.initial(this, (obj_item_spellbook p) => p.uses)) - uses), "code/modules/antagonists/wizard/equipment/wizard_spellbook.dm", 284);
    }
}
