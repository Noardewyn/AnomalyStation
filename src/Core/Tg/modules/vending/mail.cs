// Translated from tgstation (snapshot 1d99bd7f): code/modules/vending/mail.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mail sorter, which holds up to a hundred envelopes and ejects one, dumps them all or sorts out a
// department's. The var block is generated (D111). The emissive light mask and the output arrow's glow are DV12's.

// tg: code/modules/vending/mail.dm:7
public partial class obj_machinery_mailsorter : obj_machinery
{
    // tg: code/modules/vending/mail.dm:1-5
    private const string STATE_SORTING = "sorting";
    private const string STATE_IDLE = "idle";
    private const string STATE_YES = "yes";
    private const string STATE_NO = "no";
    private const int MAIL_CAPACITY = 100;

    /// List of the departments to sort the mail for.
    // tg: code/modules/vending/mail.dm:29
    public static DmList sorting_departments => TgState.Current.obj_machinery_mailsorter__sorting_departments ??= Dm.list(
        DEPARTMENT_ENGINEERING,
        DEPARTMENT_SECURITY,
        DEPARTMENT_MEDICAL,
        DEPARTMENT_SCIENCE,
        DEPARTMENT_CARGO,
        DEPARTMENT_SERVICE,
        DEPARTMENT_COMMAND);
    // tg: code/modules/vending/mail.dm:38
    public static DmList choices => TgState.Current.obj_machinery_mailsorter__choices ??= Dm.list(
        Dm.kv("Eject", image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_eject")),
        Dm.kv("Dump", image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "mail_dump")),
        Dm.kv("Sort", image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "mail_sort")));
    // tg: code/modules/vending/mail.dm:93
    private static DmList accepted_items => TgState.Current.obj_machinery_mailsorter__accepted_items ??= Dm.list(
        typeof(obj_item_mail),
        typeof(obj_item_paper));

    /// Steps one tile in the `output_dir`. Returns `turf`.
    // tg: code/modules/vending/mail.dm:45
    public virtual turf get_unload_turf()
    {
        return get_step(this, output_dir);
    }

    /// Opening the maintenance panel.
    // tg: code/modules/vending/mail.dm:49
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        return default_deconstruction_screwdriver(user, tool);
    }

    /// Deconstructing the mail sorter.
    // tg: code/modules/vending/mail.dm:53
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        return await default_deconstruction_crowbar(user, tool);
    }

    // tg: code/modules/vending/mail.dm:56
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        int count = (int)Dm.length(mail_list);
        Dm.append(ref dot, span_notice(I18n.T("There is[]space for <b>[]</b>envelope\\s inside.", count < 100 ? " " : " no more ", count < 100 ? Dm.text("[] ", 100 - count) : "")));
        Dm.append(ref dot, span_notice(I18n.T("There [] <b>[]</b> envelope\\s inside.", count >= 2 ? "are" : "is", count != 0 ? count : "no")));
        if (Dm.truthy(panel_open))
            Dm.append(ref dot, span_notice(I18n.T("Alt-click to rotate the output direction.")));
        return dot;
    }

    // tg: code/modules/vending/mail.dm:63
    public override object Destroy(float? force = null)
    {
        QDEL_LIST(mail_list);
        return base.Destroy(force);
    }

    // tg: code/modules/vending/mail.dm:67
    public override async DmTask<object> on_deconstruction(object disassembled = null)
    {
        await drop_all_mail();
        return await base.on_deconstruction(disassembled);
    }

    /// Drops all enevlopes on the machine turf.
    // tg: code/modules/vending/mail.dm:72
    public virtual async DmTask drop_all_mail()
    {
        if (!isturf(get_turf(this)))
        {
            QDEL_LIST(mail_list);
            return;
        }
        foreach (obj_item mail in Dm.each<obj_item>(mail_list))
        {
            await mail.forceMove(this);
            Dm.remove(ref mail_list, mail);
        }
    }

    /// Dumps all envelopes on the `unload_turf`.
    // tg: code/modules/vending/mail.dm:81
    public virtual async DmTask dump_all_mail()
    {
        if (!isturf(get_turf(this)))
        {
            QDEL_LIST(mail_list);
            return;
        }
        turf unload_turf = get_unload_turf();
        foreach (obj_item mail in Dm.each<obj_item>(mail_list))
        {
            await mail.forceMove(unload_turf);
            await mail.throw_at(unload_turf, 2, 3);
            Dm.remove(ref mail_list, mail);
        }
    }

    /// Validates whether the inserted item is acceptable.
    // tg: code/modules/vending/mail.dm:92
    public virtual object accept_check(obj_item weapon = null)
    {
        return is_type_in_list(weapon, accepted_items);
    }

    // tg: code/modules/vending/mail.dm:99
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        if (currentstate != STATE_IDLE)
            return null;
        if (Dm.length(mail_list) == 0)
        {
            to_chat(user, span_warning(I18n.T("There's no mail inside!")));
            return null;
        }
        object choice = await show_radial_menu(
            user,
            this,
            choices,
            require_near: HAS_SILICON_ACCESS(user) ? FALSE : TRUE,
            autopick_single_option: FALSE);
        if (!Dm.truthy(choice))
            return null;
        switch (choice as string)
        {
            case "Eject":
                await pick_mail(user);
                break;
            case "Dump":
                playsound(this, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 20, TRUE);
                to_chat(user, span_notice(I18n.T("[] dumps [] envelope\\s on the floor.", this, Dm.length(mail_list))));
                await dump_all_mail();
                break;
            case "Sort":
                await sort_mail(user);
                break;
        }
        return null;
    }

    /// Prompts the player to select a department to sort the mail for. Returns if `null`.
    // tg: code/modules/vending/mail.dm:125
    public virtual async DmTask sort_mail(mob user = null)
    {
        object sorting_dept = await tgui_input_list(user, I18n.T("Choose the department to sort mail for"), I18n.T("Mail Sorting"), sorting_departments);
        if (!Dm.truthy(sorting_dept))
            return;
        currentstate = STATE_SORTING;
        update_appearance(UPDATE_OVERLAYS);
        playsound(this, Dm.resource("sound/machines/mail_sort.ogg"), 20, TRUE);
        _addtimer(Dm.@new<datum_callback>(this, nameof(continue_sort), user, sorting_dept), 5 * SECONDS, file: "code/modules/vending/mail.dm", line: 132);
    }

    /// Sorts the mail based on the picked department. Ejects the sorted envelopes onto the `unload_turf`.
    // tg: code/modules/vending/mail.dm:135
    public virtual async DmTask continue_sort(mob user = null, object sorting_dept = null)
    {
        DmList sorted_mail = Dm.list();
        int total_to_sort = (int)Dm.length(mail_list);
        int sorted = 0;
        int unable_to_sort = 0;

        foreach (obj_item_mail some_mail in Dm.each<obj_item_mail>(mail_list))
        {
            if (some_mail.recipient_ref == null)
            {
                unable_to_sort++;
                continue;
            }
            var some_recipient = some_mail.recipient_ref.resolve() as datum_mind;
            if (some_recipient != null)
            {
                datum_job recipient_job = some_recipient.assigned_role;
                // tg reads department_name through the typepath the job's departments_list holds: the type's value
                var primary_department = recipient_job.departments_list?[1] as Type;
                if (primary_department == null) // permabrig is temporary, tide is forever
                    unable_to_sort++;
                else
                {
                    object main_department = Dm.initial(primary_department, (datum_job_department p) => p.department_name);
                    if (Dm.eq(main_department, sorting_dept))
                    {
                        sorted_mail.Add(some_mail);
                        sorted++;
                    }
                }
            }
            else
                unable_to_sort++;
        }
        if (Dm.length(sorted_mail) == 0)
        {
            currentstate = STATE_NO;
            update_appearance(UPDATE_OVERLAYS);
            playsound(this, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 20, TRUE);
            await say(I18n.T("No mail for the following department: [].", sorting_dept));
        }
        else
        {
            currentstate = STATE_YES;
            update_appearance(UPDATE_OVERLAYS);
            await say(I18n.T("[] envelope\\s sorted successfully.", sorted));
            playsound(this, Dm.resource("sound/machines/ping.ogg"), 20, TRUE);
            to_chat(user, span_notice(I18n.T("[] ejects [] envelope\\s.", this, Dm.length(sorted_mail))));
            turf unload_turf = get_unload_turf();
            foreach (obj_item_mail mail_in_list in Dm.each<obj_item_mail>(sorted_mail))
            {
                await mail_in_list.forceMove(unload_turf);
                Dm.remove(ref sorted_mail, mail_in_list);
                Dm.remove(ref mail_list, mail_in_list);
            }
        }
        // tg passes (unable_to_sort, total_to_sort) to check_sorted(user, unable_to_sort, total_to_sort): each lands one slot early,
        // as in tg, so the sorter reports the whole count as unsorted
        _addtimer(Dm.@new<datum_callback>(this, nameof(check_sorted), unable_to_sort, total_to_sort), 1 * SECONDS, file: "code/modules/vending/mail.dm", line: 174);
    }

    /// Informs the player of the amount of processed envelopes.
    // tg: code/modules/vending/mail.dm:177
    public virtual async DmTask check_sorted(object user = null, object unable_to_sort = null, object total_to_sort = null)
    {
        if (Dm.num(unable_to_sort) > 0)
        {
            playsound(this, Dm.resource("sound/machines/buzz/buzz-sigh.ogg"), 20, TRUE);
            await say(I18n.T("Couldn't sort [] envelope\\s.", unable_to_sort));
        }
        else
        {
            playsound(this, Dm.resource("sound/machines/ping.ogg"), 20, TRUE);
            await say(I18n.T("[] envelope\\s processed.", total_to_sort));
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(update_state_after_sorting)), 1 * SECONDS, file: "code/modules/vending/mail.dm", line: 184);
    }

    // tg: code/modules/vending/mail.dm:186
    public virtual void update_state_after_sorting()
    {
        currentstate = STATE_IDLE;
        update_appearance(UPDATE_OVERLAYS);
    }

    // tg: code/modules/vending/mail.dm:190
    [DmParams("user", "thingy", "params")]
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        obj_item thingy = tool;
        if (thingy is obj_item_storage_bag_mail)
        {
            if (Dm.length(thingy.contents) < 1)
            {
                to_chat(user, span_warning(I18n.T("The [] is empty!", thingy)));
                return null;
            }
            int loaded = 0;
            foreach (obj_item mail in Dm.each<obj_item>(thingy.contents))
            {
                if (!Dm.truthy(Dm.bitand(mail.item_flags, ABSTRACT)) &&
                    !Dm.truthy(Dm.bitand(mail.flags_1, HOLOGRAM_1)) &&
                    Dm.truthy(accept_check(mail)))
                {
                    if (Dm.length(mail_list) + 1 > MAIL_CAPACITY)
                    {
                        to_chat(user, span_warning(I18n.T("There is no space for more mail in []!", this)));
                        return FALSE;
                    }
                    else if (Dm.truthy(await load(mail, user)))
                    {
                        loaded++;
                        Dm.append(ref mail_list, mail);
                    }
                }
            }
            if (loaded != 0)
            {
                user.visible_message(span_notice(I18n.T("[] loads \\the [] with \\the [].", user, this, thingy)),
                    span_notice(I18n.T("You load \\the [] with \\the [].", this, thingy)));
                if (Dm.truthy(Dm.length(thingy.contents)))
                    to_chat(user, span_warning(I18n.T("Some items are refused.")));
                return TRUE;
            }
            else
            {
                to_chat(user, span_warning(I18n.T("There is nothing in \\the [] to put in the []!", thingy, this)));
                return FALSE;
            }
        }
        else if (thingy is obj_item_mail)
        {
            if (Dm.length(mail_list) + 1 > MAIL_CAPACITY)
                to_chat(user, span_warning(I18n.T("There is no space for more mail in []!", this)));
            else
            {
                await thingy.forceMove(this);
                Dm.append(ref mail_list, thingy);
                to_chat(user, span_notice(I18n.T("The [] whizzles as it accepts the [].", this, thingy)));
            }
        }
        return null;
    }

    /// Prompts the user to select an anvelope from the list of all the envelopes inside.
    // tg: code/modules/vending/mail.dm:225
    public virtual async DmTask pick_mail(mob user = null)
    {
        if (!Dm.truthy(Dm.length(mail_list)))
            return;
        var mail_throw = await tgui_input_list(user, I18n.T("Choose the envelope to eject"), I18n.T("Mail Sorting"), mail_list) as obj_item_mail;
        if (mail_throw == null)
            return;
        currentstate = STATE_SORTING;
        update_appearance(UPDATE_OVERLAYS);
        playsound(this, Dm.resource("sound/machines/mail_sort.ogg"), 20, TRUE);
        _addtimer(Dm.@new<datum_callback>(this, nameof(pick_envelope), user, mail_throw), 50, file: "code/modules/vending/mail.dm", line: 234);
    }

    /// Ejects a single envelope the player has picked onto the `unload_turf`.
    // tg: code/modules/vending/mail.dm:237
    public virtual async DmTask pick_envelope(mob user = null, obj_item_mail mail_throw = null)
    {
        to_chat(user, span_notice(I18n.T("[] reluctantly spits out [].", this, mail_throw)));
        turf unload_turf = get_unload_turf();
        await mail_throw.forceMove(unload_turf);
        await mail_throw.throw_at(unload_turf, 2, 3);
        Dm.remove(ref mail_list, mail_throw);
        currentstate = STATE_IDLE;
        update_appearance(UPDATE_OVERLAYS);
    }

    /// Tries to load something into the machine.
    // tg: code/modules/vending/mail.dm:247
    public virtual async DmTask<object> load(obj_item thingy = null, mob user = null)
    {
        if (ismob(thingy.loc))
        {
            mob owner = thingy.loc as mob;
            if (!Dm.truthy(await owner.transferItemToLoc(thingy, this)))
            {
                to_chat(owner, span_warning(I18n.T("\\the [] is stuck to your hand, you cannot put it in \\the []!", thingy, this)));
                return FALSE;
            }
            return TRUE;
        }
        else
        {
            if (thingy.loc.atom_storage != null)
                return thingy.loc.atom_storage.attempt_remove(thingy, this, silent: TRUE);
            else
            {
                await thingy.forceMove(this);
                return TRUE;
            }
        }
    }

    // tg: code/modules/vending/mail.dm:261
    public override async DmTask<object> click_alt(mob user = null, params object[] __extra)
    {
        if (!Dm.truthy(panel_open))
            return CLICK_ACTION_BLOCKING;
        output_dir = turn(output_dir, -90);
        to_chat(user, span_notice(I18n.T("You change []'s I/O settings, setting the output to [].", this, dir2text(output_dir))));
        update_appearance(UPDATE_OVERLAYS);
        return CLICK_ACTION_SUCCESS;
    }

    // tg: code/modules/vending/mail.dm:270
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        if (!Dm.truthy(powered__proc()))
            return dot;
        if (!Dm.truthy(Dm.bitand(machine_stat, BROKEN)))
        {
            image mail_output = image(icon: Dm.resource("icons/obj/doors/airlocks/station/overlays.dmi"), icon_state: Dm.text("unres_[]", output_dir));
            switch (output_dir)
            {
                case NORTH:
                    mail_output.pixel_z = 32;
                    break;
                case SOUTH:
                    mail_output.pixel_z = -32;
                    break;
                case EAST:
                    mail_output.pixel_w = 32;
                    break;
                case WEST:
                    mail_output.pixel_w = -32;
                    break;
            }
            mail_output.color = COLOR_CRAYON_ORANGE;
            // DEVIATION(DV12): light_out = emissive_appearance(mail_output.icon, mail_output.icon_state, ...), the arrow's glow
            Dm.append(ref dot, mail_output);
            // tg writes mutable_appearance(base_icon_state, currentstate): an overlay with no icon file of its own, drawn from the
            // sorter's own sheet, as here
            Dm.append(ref dot, mutable_appearance(icon, currentstate));
        }
        if (Dm.truthy(panel_open))
            Dm.append(ref dot, panel_type);
        // DEVIATION(DV12): if(light_mask && !(machine_stat & BROKEN)) . += emissive_appearance(icon, light_mask, src)
        return dot;
    }

    // tg: code/modules/vending/mail.dm:297
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("[][]", base_icon_state, (Dm.truthy(powered__proc()) && !Dm.truthy(panel_open)) ? null : "-off");
        if (Dm.truthy(Dm.bitand(machine_stat, BROKEN)))
            icon_state = Dm.text("[]-broken", base_icon_state);
        return await base.update_icon_state(__extra);
    }
}

public sealed partial class TgState
{
    internal DmList obj_machinery_mailsorter__sorting_departments;
    internal DmList obj_machinery_mailsorter__choices;
    internal DmList obj_machinery_mailsorter__accepted_items;
}
