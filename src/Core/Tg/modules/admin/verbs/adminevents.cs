// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/adminevents.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.
// BYOND's input(...) as text|null / as num|null prompts are tgui's text and number prompts (DV217, DV340); a text prompt keeps the raw
// text (encode = FALSE) as BYOND's input() does, so an admin may type markup.
// BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).

// tg: code/modules/admin/verbs/adminevents.dm:3  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_subtle_message, R_ADMIN, "Subtle Message", /mob)
public partial class datum_admin_verb_cmd_admin_subtle_message : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_subtle_message), "/datum/admin_verb/cmd_admin_subtle_message/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as mob;
        message_admins(Dm.text("[] has started answering []'s prayer.", key_name_admin(user), ADMIN_LOOKUPFLW(target)));
        object msg = await tgui_input_text(user, "Message:", Dm.text("Subtle PM to []", target.key), encode: FALSE);

        if (!Dm.truthy(msg))
        {
            message_admins(Dm.text("[] decided not to answer []'s prayer", key_name_admin(user), ADMIN_LOOKUPFLW(target)));
            return;
        }

        msg = await user.reformat_narration(msg);

        target.balloon_alert(target, "you hear a voice");
        to_chat(target, Dm.text("<i>You hear a voice in your head... <b>[]</i></b>", msg), confidential: TRUE);

        log_admin(Dm.text("SubtlePM: [] -> [] : []", key_name(user), key_name(target), msg));
        msg = span_adminnotice(Dm.text("<b> SubtleMessage: [] -> [] :</b> []", key_name_admin(user), key_name_admin(target), msg));
        message_admins(msg);
        admin_ticket_log(target, msg);
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:23  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_headset_message, R_ADMIN, "Headset Message", /mob)
public partial class datum_admin_verb_cmd_admin_headset_message : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_headset_message), "/datum/admin_verb/cmd_admin_headset_message/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.admin_headset_message(structured_args["target"] as mob);
    }
}

public partial class client
{
    // tg: code/modules/admin/verbs/adminevents.dm:26
    public virtual async DmTask admin_headset_message(mob target = null, object sender = null)
    {
        mob_living_carbon_human human_recipient = null;
        mob_living_silicon silicon_recipient = null;

        if (!Dm.truthy(check_rights(R_ADMIN)))
            return;

        if (ishuman(target))
        {
            human_recipient = target as mob_living_carbon_human;
            if (!istype(human_recipient.ears, typeof(obj_item_radio_headset)))
            {
                to_chat(usr, "The person you are trying to contact is not wearing a headset.", confidential: TRUE);
                return;
            }
        }
        else if (issilicon(target))
        {
            silicon_recipient = target as mob_living_silicon;
            if (!istype(silicon_recipient.radio, typeof(obj_item_radio)))
            {
                to_chat(usr, "The silicon you are trying to contact does not have a radio installed.", confidential: TRUE);
                return;
            }
        }
        else
        {
            to_chat(usr, "This can only be used on instances of type /mob/living/carbon/human or /mob/living/silicon", confidential: TRUE);
            return;
        }

        if (!Dm.truthy(sender))
        {
            sender = await tgui_input_list(this, "Who is the message from?", "Sender", Dm.list(RADIO_CHANNEL_CENTCOM, RADIO_CHANNEL_SYNDICATE));
            if (!Dm.truthy(sender))
                return;
        }

        message_admins(Dm.text("[] has started answering []'s [] request.", key_name_admin(this), key_name_admin(target), sender));
        object input = await tgui_input_text(this, Dm.text("Please enter a message to reply to [] via their headset.", key_name(target)), Dm.text("Outgoing message from []", sender), "", encode: FALSE);
        if (!Dm.truthy(input))
        {
            message_admins(Dm.text("[] decided not to answer []'s [] request.", key_name_admin(this), key_name_admin(target), sender));
            return;
        }

        input = await reformat_narration(input);

        log_directed_talk(mob, target, input, LOG_ADMIN, "reply");
        message_admins(Dm.text("[] replied to []'s [] message with: \"[]\"", key_name_admin(this), key_name_admin(target), sender, input));
        target.balloon_alert(target, "you hear a voice");
        to_chat(target, span_hear(Dm.text("You hear something crackle in your [] for a moment before a voice speaks. \"Please stand by for a message from []. Message as follows[] <b>[].</b> Message ends.\"", human_recipient != null ? "ears" : "radio receiver", Dm.eq(sender, "Syndicate") ? "your benefactor" : "Central Command", Dm.eq(sender, "Syndicate") ? ", agent." : ":", input)), confidential: TRUE);
    }

    ///Reformats a narration message. First provides a prompt asking if the user wants to reformat their message, then allows them to pick from a list of spans to use.
    // tg: code/modules/admin/verbs/adminevents.dm:211
    public virtual async DmTask<object> reformat_narration(object input = null)
    {
        if (Dm.eq(await tgui_alert(mob, "Set a custom text format?", "Make it snazzy!", Dm.list("Yes", "No")), "Yes"))
        {
            object text_span = await tgui_input_list(mob, "Select a span!", "Immersion! Yeah!", GLOB.spanname_to_formatting);
            if (text_span == null) //In case the user just quit the prompt.
                return text_span;
            text_span = GLOB.spanname_to_formatting[text_span];
            input = Dm.text("<span class='[]'>", text_span) + Dm.str(input) + "</span>";
        }

        return input;
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:58  ADMIN_VERB(cmd_admin_world_narrate, R_ADMIN, "Global Narrate", ...)
public partial class datum_admin_verb_cmd_admin_world_narrate : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object msg = await tgui_input_text(user, "Message:", "Enter the text you wish to appear to everyone:", encode: FALSE);
        if (!Dm.truthy(msg))
            return;
        msg = await user.reformat_narration(msg);
        to_chat(world, Dm.text("[]", msg), confidential: TRUE);
        log_admin(Dm.text("GlobalNarrate: [] : []", key_name(user), msg));
        message_admins(span_adminnotice(Dm.text("[] Sent a global narrate", key_name_admin(user))));
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:68  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_local_narrate, R_ADMIN, "Local Narrate", /atom)
public partial class datum_admin_verb_cmd_admin_local_narrate : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_local_narrate), "/datum/admin_verb/cmd_admin_local_narrate/proc/__avd_do_verb", "locale", VERB_ARG_TYPE_ATOM, typeof(atom), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var locale = structured_args["locale"] as atom;
        object range = await tgui_input_number(user, "Range:", "Narrate to mobs within how many tiles:", 7);
        if (!Dm.truthy(range))
            return;
        object msg = await tgui_input_text(user, "Message:", "Enter the text you wish to appear to everyone within view:", encode: FALSE);
        if (!Dm.truthy(msg))
            return;
        msg = await user.reformat_narration(msg);
        foreach (mob M in Dm.each<mob>(view(range, locale)))
            to_chat(M, msg, confidential: TRUE);

        log_admin(Dm.text("LocalNarrate: [] at []: []", key_name(user), AREACOORD(locale), msg));
        message_admins(span_adminnotice(Dm.text("<b> LocalNarrate: [] at []:</b> []<BR>", key_name_admin(user), ADMIN_VERBOSEJMP(locale), msg)));
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:85  ADMIN_VERB_ONLY_CONTEXT_MENU(cmd_admin_direct_narrate, R_ADMIN, "Direct Narrate", /mob)
public partial class datum_admin_verb_cmd_admin_direct_narrate : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_cmd_admin_direct_narrate), "/datum/admin_verb/cmd_admin_direct_narrate/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var target = structured_args["target"] as mob;
        object msg = await tgui_input_text(user, "Message:", "Enter the text you wish to appear to your target:", encode: FALSE);

        if (!Dm.truthy(msg))
            return;

        msg = await user.reformat_narration(msg);

        to_chat(target, msg, confidential: TRUE);
        log_admin(Dm.text("DirectNarrate: [] to ([]): []", key_name(user), key_name(target), msg));
        msg = span_adminnotice(Dm.text("<b> DirectNarrate: [] to ([]):</b> []<BR>", key_name_admin(user), key_name_admin(target), msg));
        message_admins(msg);
        admin_ticket_log(target, msg);
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:111  ADMIN_VERB(cmd_admin_add_freeform_ai_law, R_ADMIN, "Add Custom AI Law", ...)
public partial class datum_admin_verb_cmd_admin_add_freeform_ai_law : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object input = await tgui_input_text(user, "Please enter anything you want the AI to do. Anything. Serious.", "What?", "", encode: FALSE);
        if (!Dm.truthy(input))
            return;

        log_admin(Dm.text("Admin [] has added a new AI law - []", key_name(user), input));
        message_admins(Dm.text("Admin [] has added a new AI law - []", key_name_admin(user), input));

        object show_log = await tgui_alert(user, "Show ion message?", "Message", Dm.list("Yes", "No"));
        float announce_ion_laws = Dm.eq(show_log, "Yes") ? 100 : 0;

        var ion = await Dm.new_async<datum_round_event_ion_storm>();
        ion.announce_chance = announce_ion_laws;
        ion.ionMessage = input;
        ion.replaceLawsetChance = 0;
        ion.removeRandomLawChance = 0;
        ion.removeDontImproveChance = 0;
        ion.shuffleLawsChance = 0;
        ion.botEmagChance = 0;
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:133  ADMIN_VERB(toggle_nuke, R_DEBUG|R_ADMIN, "Toggle Nuke", ...)
public partial class datum_admin_verb_toggle_nuke : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList nukes = Dm.list();
        foreach (obj_machinery_nuclearbomb bomb in Dm.each<obj_machinery_nuclearbomb>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_nuclearbomb))))
            Dm.append(nukes, bomb);
        var nuke = await tgui_input_list(user, "", "Toggle Nuke", nukes) as obj_machinery_nuclearbomb;
        if (nuke == null)
            return;
        if (!Dm.truthy(nuke.timing))
        {
            object newtime = await tgui_input_number(user, "Set activation timer.", "Activate Nuke", nuke.timer_set);
            if (!Dm.truthy(newtime))
                return;
            nuke.timer_set = Dm.num(newtime);
        }
        nuke.toggle_nuke_safety();
        nuke.toggle_nuke_armed();

        log_admin(Dm.text("[] [] a nuke at [].", key_name(user), Dm.truthy(nuke.timing) ? "activated" : "deactivated", AREACOORD(nuke)));
        message_admins(Dm.text("[] [] a nuke at [].", ADMIN_LOOKUPFLW(user), Dm.truthy(nuke.timing) ? "activated" : "deactivated", ADMIN_VERBOSEJMP(nuke)));
        // SSblackbox.record_feedback("nested tally", "admin_toggle", ...): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:152  ADMIN_VERB(change_sec_level, R_ADMIN, "Set Security Level", ...)
public partial class datum_admin_verb_change_sec_level : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object level = await tgui_input_list(user, "Select Security Level:", "Set Security Level", SSsecurity_level.available_levels);

        if (!Dm.truthy(level))
            return;

        SSsecurity_level.set_level(level);

        log_admin(Dm.text("[] changed the security level to []", key_name(user), level));
        message_admins(Dm.text("[] changed the security level to []", key_name_admin(user), level));
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:164  ADMIN_VERB(command_report_footnote, R_ADMIN, "Command Report Footnote", ...)
public partial class datum_admin_verb_command_report_footnote : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var command_report_footnote = Dm.@new<datum_command_footnote>();
        GLOB.communications_controller.block_command_report += 1; //Add a blocking condition to the counter until the inputs are done.

        command_report_footnote.message = await tgui_input_text(user, "This message will be attached to the bottom of the roundstart threat report.", "P.S.");
        if (!Dm.truthy(command_report_footnote.message))
        {
            GLOB.communications_controller.block_command_report -= 1;
            qdel(command_report_footnote);
            return;
        }

        command_report_footnote.signature = await tgui_input_text(user, "Whose signature will appear on this footnote?", "Also sign here, here, aaand here.");

        if (!Dm.truthy(command_report_footnote.signature))
            command_report_footnote.signature = "Classified";

        Dm.append(GLOB.communications_controller.command_report_footnotes, command_report_footnote);
        GLOB.communications_controller.block_command_report -= 1;

        message_admins(Dm.text("[] has added a footnote to the command report: [], signed []", user, command_report_footnote.message, command_report_footnote.signature));
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:196  ADMIN_VERB(command_report_content, R_FUN, "Command Report Content", ...)
public partial class datum_admin_verb_command_report_content : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        GLOB.communications_controller.block_command_report += 1;
        GLOB.communications_controller.command_report_main_content = Dm.str(await tgui_input_text(user, "This message will be the main content of the roundstart command report, above the threat report (if enabled).", "To Whom It May Concern"));
        GLOB.communications_controller.block_command_report -= 1;
        message_admins(Dm.text("[] has [] the main content of the roundstart command report.", key_name_admin(user), Dm.truthy(GLOB.communications_controller.command_report_main_content) ? "set" : "cleared"));
    }
}

// tg: code/modules/admin/verbs/adminevents.dm:206  ADMIN_VERB(delay_command_report, R_FUN, "Delay Command Report", ...)
public partial class datum_admin_verb_delay_command_report : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // tg: block_command_report = !block_command_report (a counter that is 0 or 1 here)
        GLOB.communications_controller.block_command_report = Dm.truthy(GLOB.communications_controller.block_command_report) ? 0 : 1;
        message_admins(Dm.text("[] has [] the roundstart command report.", key_name_admin(user), Dm.truthy(GLOB.communications_controller.block_command_report) ? "delayed" : "sent"));
        await DmTask.CompletedTask;
    }
}
