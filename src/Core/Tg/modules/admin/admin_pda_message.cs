// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/admin_pda_message.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1038): the sender's name and job and the message must be text within a length limit (tg takes any value), and the
// panel's acts stop for an admin who lost the right.

// tg: code/modules/admin/admin_pda_message.dm:1  ADMIN_VERB(message_pda, R_ADMIN, "PDA Message", ...)
public partial class datum_admin_verb_message_pda : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await user.holder.message_pda();
    }
}

public partial class datum_admins
{
    ///Opens up the PDA Message Panel
    // tg: code/modules/admin/admin_pda_message.dm:8
    public virtual async DmTask message_pda()
    {
        if (!Dm.truthy(check_rights(R_ADMIN)))
            return;

        if (!Dm.truthy(length(GLOB.pda_messengers)))
        {
            to_chat(usr, span_warning("ERROR: There are no users you can send a message to"));
            return;
        }

        var ui = Dm.@new<datum_admin_pda_panel>();
        await ui.ui_interact(usr);
    }
}

/// Panel
// tg: code/modules/admin/admin_pda_message.dm:18
public partial class datum_admin_pda_panel : datum
{
    // the longest sender name, sender job and message the window can send
    private const int MAX_SENDER = 64, MAX_PDA_MESSAGE = 2048;

    // tg: code/modules/admin/admin_pda_message.dm:20
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "AdminPDA");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/admin_pda_message.dm:26
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/admin_pda_message.dm:29
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        DmList available_messengers = Dm.list();
        foreach (datum_computer_file_program_messenger messenger in Dm.each_cast<datum_computer_file_program_messenger>(GLOB.pda_messengers_by_name))
        {
            available_messengers[REF(messenger)] = Dm.list(
                Dm.kv("ref", REF(messenger)),
                Dm.kv("username", get_messenger_name(messenger)),
                Dm.kv("invisible", messenger.invisible));
        }
        data["users"] = available_messengers;
        return data;
    }

    private static string bounded(object text, int max) => text is string s && s.Length <= max ? s : null;

    // tg: code/modules/admin/admin_pda_message.dm:41
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;

        mob user = ui.user;
        if (!Dm.truthy(check_rights_for(user.client, R_ADMIN)))
            return null;

        switch (Dm.str(action))
        {
            case "sendMessage":
            {
                DmList targets = Dm.list();
                object spam = @params["spam"];
                object @ref = @params["ref"];
                object force = @params["force"];
                if (!Dm.truthy(spam) && @ref is string && Dm.@in(@ref, GLOB.pda_messengers))
                    Dm.append(ref targets, GLOB.pda_messengers[@ref]);
                else
                {
                    foreach (datum_computer_file_program_messenger messenger in Dm.each_cast<datum_computer_file_program_messenger>(GLOB.pda_messengers_by_name))
                    {
                        if (Dm.truthy(messenger.invisible) && !Dm.truthy(@params["include_invisible"]))
                            continue;
                        Dm.append(ref targets, messenger);
                    }
                }

                string fakename = bounded(@params["name"], MAX_SENDER);
                string fakejob = bounded(@params["job"], MAX_SENDER);
                string message = bounded(@params["message"], MAX_PDA_MESSAGE);
                if (fakename == null || fakejob == null || message == null)
                {
                    to_chat(user, span_warning("ERROR: The sender's name, job and the message must be text of a sane length."));
                    return FALSE;
                }

                if (!Dm.truthy(length(targets)))
                {
                    to_chat(user, span_warning("ERROR: Target is unavailable."));
                    return FALSE;
                }

                var signal = Dm.@new<datum_signal_subspace_messaging_tablet_message>(null, Dm.list(
                    Dm.kv("fakename", fakename),
                    Dm.kv("fakejob", fakejob),
                    Dm.kv("message", message),
                    Dm.kv("everyone", spam),
                    Dm.kv("ref", null),
                    Dm.kv("targets", targets),
                    Dm.kv("rigged", FALSE),
                    Dm.kv("automated", FALSE)));

                if (Dm.truthy(force))
                    signal.broadcast();
                else
                {
                    signal.levels = SSmapping.levels_by_trait(ZTRAIT_STATION) as DmList;
                    signal.send_to_receivers();
                }

                if (!(Dm.truthy(force) || Dm.truthy(signal.data["reject"])))
                {
                    to_chat(user, span_warning("ERROR: PDA message was rejected by the telecomms setup."));
                    return FALSE;
                }

                object recipient = Dm.truthy(spam) ? "everyone" : get_messenger_name(targets[1] as datum_computer_file_program_messenger);

                message_admins(Dm.text("[] sent a custom PDA message to [].", key_name_admin(user), recipient));
                log_admin(Dm.text("[] sent a custom PDA message to []. Message: [].", key_name(user), recipient, message));
                log_pda(Dm.text("[] sent an admin custom PDA message to []. Message: []", key_name(user), recipient, message));
                return TRUE;
            }
        }
        return null;
    }
}
