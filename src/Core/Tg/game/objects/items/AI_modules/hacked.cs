// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/AI_modules/hacked.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the hacked law module, and the infected AI module, which a traitor uses on an AI core or on a core law rack to make its
// AI (the first one linked that is not malfunctioning yet) a malfunctioning AI serving them, after which the board is broken.

// tg: code/game/objects/items/AI_modules/hacked.dm:1
public partial class obj_item_ai_module_law_syndicate : obj_item_ai_module_law
{
    // tg: code/game/objects/items/AI_modules/hacked.dm:6
    public override async DmTask<object> configure(mob user = null)
    {
        object dot = TRUE;
        object targName = await tgui_input_text(user, "Enter a new law for the AI", "Freeform Law Entry", laws[1], max_length: config.Get(typeof(datum_config_entry_number_max_law_len)), multiline: TRUE);
        if (!Dm.truthy(targName) || !Dm.truthy(user.is_holding(this)))
            return dot;
        if (Dm.truthy(is_ic_filtered(targName)))
        {
            to_chat(user, span_warning(I18n.T("Error: Law contains invalid text.")));
            return dot;
        }
        DmList soft_filter_result = is_soft_ooc_filtered(targName);
        if (soft_filter_result != null)
        {
            if (!Dm.eq(await tgui_alert(user, Dm.text("Your law contains \"[]\". \"[]\", Are you sure you want to use it?", soft_filter_result[CHAT_FILTER_INDEX_WORD], soft_filter_result[CHAT_FILTER_INDEX_REASON]), "Soft Blocked Word", Dm.list("Yes", "No")), "Yes"))
                return dot;
            message_admins(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term for an AI law. Law: \"[]\"", ADMIN_LOOKUPFLW(user), soft_filter_result[CHAT_FILTER_INDEX_WORD], html_encode(targName)));
            log_admin_private(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term for an AI law. Law: \"[]\"", key_name(user), soft_filter_result[CHAT_FILTER_INDEX_WORD], targName));
        }
        laws[1] = targName;
        return dot;
    }

    // tg: code/game/objects/items/AI_modules/hacked.dm:21
    public override void apply_to_combined_lawset(datum_ai_laws combined_lawset = null)
    {
        combined_lawset.add_hacked_law(laws[1]);
    }
}

/// Makes the AI Malf, as well as give it syndicate laws.
// tg: code/game/objects/items/AI_modules/hacked.dm:27
public partial class obj_item_malf_board : obj_item
{
    // tg: code/game/objects/items/AI_modules/hacked.dm:47
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (Dm.truthy(IS_TRAITOR(user)) && isliving(user) && Dm.truthy(functional))
        {
            dot.Add(span_alert(I18n.T("You can use this on an AI core to infect it with a virus, causing it to malfunction.")));
            dot.Add(span_alert(I18n.T("It can alternatively be used on a core module rack to infect the first AI linked to it, if any.")));
        }
        return dot;
    }

    // tg: code/game/objects/items/AI_modules/hacked.dm:53
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        bool blocking = ismachinery(interacting_with) || issilicon(interacting_with);
        if (!Dm.truthy(IS_TRAITOR(user)))
        {
            if (blocking)
            {
                to_chat(user, span_warning(I18n.T("You have no clue how to use this thing.")));
                return ITEM_INTERACT_BLOCKING;
            }
            return NONE;
        }
        if (!Dm.truthy(functional))
        {
            if (blocking)
            {
                to_chat(user, span_warning(I18n.T("It's broken and non-functional, what do you want from it?")));
                return ITEM_INTERACT_BLOCKING;
            }
            return NONE;
        }

        mob_living_silicon_ai target_ai = interacting_with as mob_living_silicon_ai;
        if (interacting_with is obj_machinery_ai_law_rack_base_core rack)
        {
            // find the first non-malf ai linked, but also allow a malf ai to be selected if it's the only one
            foreach (object linked in Dm.each(assoc_to_values(rack.linked_mobs) as DmList))
            {
                if (linked is not mob_living_silicon_ai linked_ai)
                    continue;
                if (!Dm.truthy(target_ai?.mind?.has_antag_datum(typeof(datum_antagonist_malf_ai))))
                    break;
                target_ai = linked_ai;
            }
        }

        if (!isAI(target_ai))
        {
            to_chat(user, span_warning(I18n.T("You can only use this on an AI or a core module rack connected to an AI.")));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(target_ai.mind?.has_antag_datum(typeof(datum_antagonist_malf_ai))))
        {
            to_chat(user, span_warning(I18n.T("An unknown error has occured. Upload cancelled.")));
            return ITEM_INTERACT_BLOCKING;
        }

        datum_antagonist_malf_ai_infected malf_datum = Dm.@new<datum_antagonist_malf_ai_infected>(TRUE, user.mind);
        await target_ai.mind.add_antag_datum(malf_datum);
        target_ai.malf_picker.processing_time += 50;
        to_chat(target_ai, span_notice(I18n.T("The virus has enhanced your system, overclocking your CPU 50-fold.")));
        to_chat(user, span_notice(I18n.T("You upload the virus to [] successfully.", target_ai)));

        functional = FALSE;
        update_appearance();
        return ITEM_INTERACT_BLOCKING;
    }

    // tg: code/game/objects/items/AI_modules/hacked.dm:93
    public override object update_name(float? updates = null)
    {
        object dot = base.update_name(updates);
        if (!Dm.truthy(functional))
            name = I18n.T("Broken AI Module");
        return dot;
    }

    // tg: code/game/objects/items/AI_modules/hacked.dm:98
    public override object update_desc(float? updates = null)
    {
        object dot = base.update_desc(updates);
        if (!Dm.truthy(functional))
            desc = I18n.T("A law upload module, it is broken and non-functional.");
        return dot;
    }

    // tg: code/game/objects/items/AI_modules/hacked.dm:103
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        if (!Dm.truthy(functional))
            dot.Add("damaged");
        return dot;
    }
}
