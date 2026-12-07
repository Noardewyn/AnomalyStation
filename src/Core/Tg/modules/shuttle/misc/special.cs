// Translated from tgstation (snapshot 1d99bd7f): code/modules/shuttle/misc/special.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the wabbajack statue (an energy cannon) and its altars, the bardrone, the bar table that kicks off whoever climbs it
// but the barstaff (a Lavaland ruin's and the special shuttles' bar; its turn with a docking shuttle is in
// shuttle_rotate_callbacks.cs), the luxury shuttle's ticket field and the hammer and sickle decal. The fight pit bear has no procs of
// its own. The var blocks are generated.

public sealed partial class TgState
{
    // tg: code/modules/shuttle/misc/special.dm:222 (var/static/list/approved_passengers)
    internal DmList obj_machinery_scanner_gate_luxury_shuttle__approved_passengers;

    // tg: code/modules/shuttle/misc/special.dm:223 (var/static/list/check_times)
    internal DmList obj_machinery_scanner_gate_luxury_shuttle__check_times;

    // tg: code/modules/shuttle/misc/special.dm:181 (var/static/list/loc_connections)
    internal DmList obj_structure_table_wood_shuttle_bar__Initialize__loc_connections;
}

// Wabbajack statue, a sleeping frog statue that shoots bolts of change if
// living carbons are put on its altar/tables

// tg: code/modules/shuttle/misc/special.dm:6
public partial class obj_machinery_power_emitter_energycannon : obj_machinery_power_emitter
{
    // tg: code/modules/shuttle/misc/special.dm:22
    public override DmTask<object> RefreshParts()
    {
        // SHOULD_CALL_PARENT(FALSE)
        return DmTask<object>.FromResult(null);
    }
}

// tg: code/modules/shuttle/misc/special.dm:26
public partial class obj_machinery_power_emitter_energycannon_magical : obj_machinery_power_emitter_energycannon
{
    // tg: code/modules/shuttle/misc/special.dm:39
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (prob(50))
            desc = "Oh no, not again.";
        update_appearance();
        return dot;
    }

    // tg: code/modules/shuttle/misc/special.dm:45
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        icon_state = Dm.truthy(active) ? icon_state_on as string : Dm.initial(this, (obj_machinery_power_emitter_energycannon_magical p) => p.icon_state);
        return dot;
    }

    // tg: code/modules/shuttle/misc/special.dm:49
    public override object process_early(params object[] __extra)
    {
        object dot = base.process_early(__extra);
        if (active_tables.len >= tables_required)
        {
            if (!Dm.truthy(active))
                visible_message(I18n.T("<span class='revenboldnotice'>[] opens its eyes.</span>", this));
            active = TRUE;
        }
        else
        {
            if (Dm.truthy(active))
                visible_message(I18n.T("<span class='revenboldnotice'>[] closes its eyes.</span>", this));
            active = FALSE;
        }
        update_appearance();
        return dot;
    }

    // tg: code/modules/shuttle/misc/special.dm:63
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        return NONE;
    }

    // tg: code/modules/shuttle/misc/special.dm:66
    public override object ex_act(object severity = null, object target = null, params object[] __extra)
    {
        return FALSE;
    }

    // tg: code/modules/shuttle/misc/special.dm:69
    public override async DmTask<object> emag_act(mob user = null, obj_item_card_emag emag_card = null, params object[] __extra)
    {
        return FALSE;
    }
}

// tg: code/modules/shuttle/misc/special.dm:72
public partial class obj_structure_table_abductor_wabbajack : obj_structure_table_abductor
{
    // tg: code/modules/shuttle/misc/special.dm:81
    [DmParams("mapload", "frame_used", "stack_used")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_SCREWDRIVER, TOOL_ACT_PRIMARY));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_WRENCH, TOOL_ACT_PRIMARY));
        START_PROCESSING(SSobj, this);
        return dot;
    }

    // tg: code/modules/shuttle/misc/special.dm:87
    public override object Destroy(float? force = null)
    {
        STOP_PROCESSING(SSobj, this);
        return base.Destroy(force);
    }

    // tg: code/modules/shuttle/misc/special.dm:91
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (our_statue == null)
            our_statue = Dm.locate<obj_machinery_power_emitter_energycannon_magical>(orange(4, this));

        if (our_statue == null)
        {
            name = Dm.text("inert []", Dm.initial(this, (obj_structure_table_abductor_wabbajack p) => p.name));
            return null;
        }

        name = Dm.initial(this, (obj_structure_table_abductor_wabbajack p) => p.name);

        turf T = get_turf(this);
        DmList found = Dm.list();
        foreach (mob_living_carbon C in Dm.each<mob_living_carbon>(T))
        {
            if (!Dm.eq(C.stat, DEAD))
                Dm.append(ref found, C);
        }

        // New sleepers
        foreach (object i in Dm.each(Dm.sub(found, sleepers)))
        {
            mob_living L = i as mob_living;
            Waiting.NoSleep(L.add_atom_colour(COLOR_PURPLE, TEMPORARY_COLOUR_PRIORITY));
            L.visible_message(span_revennotice(I18n.T("A strange purple glow wraps itself around [] as [] suddenly fall[] unconscious.", L, L.p_they(), L.p_s())),
                span_revendanger(Dm.text("[]", desc)));
            // Don't let them sit suround unconscious forever
            _addtimer(Dm.@new<datum_callback>(this, nameof(sleeper_dreams), L), 10 * SECONDS, file: "code/modules/shuttle/misc/special.dm", line: 114);
        }

        // Existing sleepers
        foreach (object i in Dm.each(found))
        {
            mob_living L = i as mob_living;
            Waiting.NoSleep(L.SetSleeping(200));
        }

        // Missing sleepers
        foreach (object i in Dm.each(Dm.sub(sleepers, found)))
        {
            mob_living L = i as mob_living;
            Waiting.NoSleep(L.remove_atom_colour(TEMPORARY_COLOUR_PRIORITY, COLOR_PURPLE));
            L.visible_message(I18n.T("<span class='revennotice'>The glow from [] fades away.</span>", L));
            L.grab_ghost();
        }

        sleepers = found;

        if (sleepers.len != 0)
        {
            Dm.combine(ref our_statue.active_tables, this);
            if (Dm.truthy(never_spoken) || prob(5))
            {
                Waiting.NoSleep(say(desc));
                never_spoken = FALSE;
            }
        }
        else
            Dm.remove(ref our_statue.active_tables, this);
        return null;
    }

    // tg: code/modules/shuttle/misc/special.dm:139
    public virtual void sleeper_dreams(mob_living sleeper = null)
    {
        if (Dm.@in(sleeper, sleepers))
        {
            to_chat(sleeper, span_revennotice(I18n.T("While you slumber, you have the strangest dream, like you can see yourself from the outside.")));
            sleeper.ghostize(TRUE);
        }
    }
}

/**
 * Bar staff, mobs with the TRAIT_GODMODE trait (as long as they stay in the shuttle)
 * that just want to make sure people have drinks and a good shuttle time.
 */
// tg: code/modules/shuttle/misc/special.dm:154
public partial class mob_living_basic_drone_snowflake_bardrone : mob_living_basic_drone_snowflake
{
    // tg: code/modules/shuttle/misc/special.dm:166
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponentFrom(ROUNDSTART_TRAIT, typeof(datum_component_area_based_godmode), typeof(area_shuttle_escape), TRUE));
        return dot;
    }
}

// Bar table, a wooden table that kicks you in a direction if you're not
// barstaff (defined as someone who was a roundstart bartender or someone
// with CENTCOM_BARSTAFF)
// tg: code/modules/shuttle/misc/special.dm:175
public partial class obj_structure_table_wood_shuttle_bar : obj_structure_table_wood
{
    // tg: code/modules/shuttle/misc/special.dm:179
    [DmParams("mapload", "frame_used", "stack_used")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        DmList loc_connections = TgState.Current.obj_structure_table_wood_shuttle_bar__Initialize__loc_connections ??= Dm.list(
            Dm.kv(COMSIG_ATOM_ENTERED, nameof(on_climbed)));
        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), loc_connections));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_SCREWDRIVER));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_WRENCH));
        return dot;
    }

    // tg: code/modules/shuttle/misc/special.dm:188
    [SignalHandler]
    public virtual void on_climbed(datum source = null, atom_movable AM = null)
    {
        if (AM is mob_living M && !Dm.truthy(M.incorporeal_move) && !Dm.truthy(is_barstaff(M)))
        {
            // No climbing on the bar please
            object throwtarget = get_edge_target_turf(this, boot_dir);
            Waiting.Detach(M.Paralyze(40));
            Waiting.Detach(M.throw_at(throwtarget as atom, 5, 1));
            to_chat(M, span_notice(I18n.T("No climbing on the bar please.")));
        }
    }

    // tg: code/modules/shuttle/misc/special.dm:198
    public virtual object is_barstaff(mob_living user = null)
    {
        if (ishuman(user))
        {
            var human_user = (mob_living_carbon_human)user;
            if (human_user.mind?.assigned_role is datum_job_bartender) // is_bartender_job
                return TRUE;
        }

        if (user is mob_living_basic_drone_snowflake_bardrone)
            return TRUE;

        var ID = user.get_idcard(FALSE) as obj_item_card_id;
        if (ID != null && Dm.@in(ACCESS_CENT_BAR, ID.access))
            return TRUE;
        return FALSE;
    }
}

//Luxury Shuttle Blockers

// tg: code/modules/shuttle/misc/special.dm:214
public partial class obj_machinery_scanner_gate_luxury_shuttle : obj_machinery_scanner_gate
{
    // tg: code/modules/shuttle/misc/special.dm:258 (file-local, #undef at :403)
    private const float LUXURY_MESSAGE_COOLDOWN = 100;

    // tg: code/modules/shuttle/misc/special.dm:222
    private static DmList approved_passengers => TgState.Current.obj_machinery_scanner_gate_luxury_shuttle__approved_passengers ??= Dm.list();

    // tg: code/modules/shuttle/misc/special.dm:223
    private static DmList check_times => TgState.Current.obj_machinery_scanner_gate_luxury_shuttle__check_times ??= Dm.list();

    // tg: code/modules/shuttle/misc/special.dm:226
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        object dot = await base.CanAllowThrough(mover, border_dir);

        if (Dm.@in(mover, approved_passengers))
        {
            set_scanline("scanning", 10);
            if (isvehicle(mover))
            {
                var vehicle = (obj_vehicle)mover;
                foreach (mob_living rat in Dm.each<mob_living>(vehicle.occupants))
                {
                    if (!Dm.@in(rat, approved_passengers))
                    {
                        await say(I18n.T("Stowaway detected. Please exit the vehicle first."));
                        return FALSE;
                    }
                }
            }
            return TRUE;
        }
        if (isitem(mover))
            return TRUE;
        if (isstructure(mover))
        {
            var @struct = (obj_structure)mover;
            foreach (mob_living rat in Dm.each<mob_living>(@struct.contents))
            {
                await say(I18n.T("Stowaway detected. Please exit the structure first."));
                return FALSE;
            }
            return TRUE;
        }

        return FALSE;
    }

    // tg: code/modules/shuttle/misc/special.dm:249
    public override async DmTask auto_scan(atom_movable AM)
    {
        return;
    }

    // tg: code/modules/shuttle/misc/special.dm:252
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        return NONE;
    }

    // tg: code/modules/shuttle/misc/special.dm:255
    public override async DmTask<object> emag_act(mob user = null, obj_item_card_emag emag_card = null, params object[] __extra)
    {
        return FALSE;
    }

    // tg: code/modules/shuttle/misc/special.dm:259
    // set waitfor = FALSE (inherited from /atom/Bumped): the body sleeps through the gate's speech and beeps, so it is the wrapper of
    // waiting-model.md 5.4 (the body never sets . before a sleep: no box).
    public override object Bumped(atom_movable AM = null)
    {
        return Waiting.WaitforFalse(Bumped__body(AM, null), null);
    }

    private async DmTask<object> Bumped__body(atom_movable AM, DotBox<object> dot)
    {
        ///If the atom entering the gate is a vehicle, we store it here to add to the approved list to enter/leave the scanner gate.
        obj_vehicle vehicle = null;
        ///We store the driver of vehicles separately so that we can add them to the approved list once payment is fully processed.
        mob_living driver_holdout = null;
        if (!isliving(AM) && !isvehicle(AM))
        {
            await alarm_beep(null);
            return base.Bumped(AM);
        }

        datum_bank_account account = null;
        if (AM.pulling is obj_item_card_id)
        {
            var I = (obj_item_card_id)AM.pulling;
            if (I.registered_account != null)
                account = I.registered_account as datum_bank_account;
            else if (!Dm.truthy(check_times[AM]) || Dm.num(check_times[AM]) < world.time) //Let's not spam the message
            {
                to_chat(AM, span_notice(I18n.T("This ID card doesn't have an owner associated with it!")));
                check_times[AM] = world.time + LUXURY_MESSAGE_COOLDOWN;
            }
        }
        else if (isliving(AM))
        {
            var L = (mob_living)AM;
            account = L.get_bank_account() as datum_bank_account;
        }

        else if (isvehicle(AM))
        {
            vehicle = (obj_vehicle)AM;
            foreach (object passenger in Dm.each(vehicle.occupants))
            {
                if (!isliving(passenger))
                    continue;
                var rider = (mob_living)passenger;
                if (vehicle.is_driver(rider))
                {
                    driver_holdout = rider;
                    var id = rider.get_idcard(TRUE) as obj_item_card_id;
                    account = id?.registered_account as datum_bank_account;
                    break;
                }
            }
        }

        if (account != null)
        {
            if (account.account_balance < Dm.num(threshold) - Dm.num(payees[AM]))
            {
                account.adjust_money(-account.account_balance, "Scanner Gate: Entry Fee");
                Dm.append_at(payees, AM, account.account_balance);
            }
            else
            {
                float money_owed = Dm.num(threshold) - Dm.num(payees[AM]);
                account.adjust_money(-money_owed, "Scanner Gate: Partial Entry Fee");
                Dm.append_at(payees, AM, money_owed);
            }
        }

        //Here is all the possible paygate payment methods.
        DmList counted_money = Dm.list();
        foreach (obj_item_coin C in Dm.each<obj_item_coin>(AM.get_all_contents())) //Coins.
        {
            if (Dm.num(payees[AM]) >= Dm.num(threshold))
                break;
            Dm.append_at(payees, AM, C.value);
            Dm.append(ref counted_money, C);
        }
        foreach (obj_item_stack_spacecash S in Dm.each<obj_item_stack_spacecash>(AM.get_all_contents())) //Paper Cash
        {
            if (Dm.num(payees[AM]) >= Dm.num(threshold))
                break;
            Dm.append_at(payees, AM, Dm.num(S.value) * Dm.num(S.amount));
            Dm.append(ref counted_money, S);
        }
        foreach (obj_item_holochip H in Dm.each<obj_item_holochip>(AM.get_all_contents())) //Holocredits
        {
            if (Dm.num(payees[AM]) >= Dm.num(threshold))
                break;
            Dm.append_at(payees, AM, H.credits);
            Dm.append(ref counted_money, H);
        }

        if (Dm.num(payees[AM]) < Dm.num(threshold) && AM.pulling is obj_item_coin) //Coins(Pulled).
        {
            var C = (obj_item_coin)AM.pulling;
            Dm.append_at(payees, AM, C.value);
            Dm.append(ref counted_money, C);
        }

        else if (Dm.num(payees[AM]) < Dm.num(threshold) && AM.pulling is obj_item_stack_spacecash) //Cash(Pulled).
        {
            var S = (obj_item_stack_spacecash)AM.pulling;
            Dm.append_at(payees, AM, Dm.num(S.value) * Dm.num(S.amount));
            Dm.append(ref counted_money, S);
        }

        else if (Dm.num(payees[AM]) < Dm.num(threshold) && AM.pulling is obj_item_holochip) //Holocredits(pulled).
        {
            var H = (obj_item_holochip)AM.pulling;
            Dm.append_at(payees, AM, H.credits);
            Dm.append(ref counted_money, H);
        }

        if (Dm.num(payees[AM]) < Dm.num(threshold)) //Suggestions for those with no arms/simple animals.
        {
            object armless = null;
            if (!ishuman(AM) && !isslime(AM))
                armless = TRUE;
            else
            {
                var H = (mob_living)AM; // tg types it human, but a slime gets here too: mob/living.get_bodypart gives null
                if (!Dm.truthy(H.get_bodypart(BODY_ZONE_L_ARM)) && !Dm.truthy(H.get_bodypart(BODY_ZONE_R_ARM)))
                    armless = TRUE;
            }

            if (Dm.truthy(armless))
            {
                if (AM.pulling == null || !iscash(AM.pulling) && AM.pulling is not obj_item_card_id)
                {
                    if (!Dm.truthy(check_times[AM]) || Dm.num(check_times[AM]) < world.time) //Let's not spam the message
                    {
                        to_chat(AM, span_notice(I18n.T("Try pulling a valid ID, space cash, holochip or coin into \\the []!", this)));
                        check_times[AM] = world.time + LUXURY_MESSAGE_COOLDOWN;
                    }
                }
            }
        }

        if (Dm.num(payees[AM]) >= Dm.num(threshold))
        {
            foreach (obj I in Dm.each<obj>(counted_money))
                qdel(I);
            Dm.remove_at(payees, AM, threshold);

            float change = FALSE;
            if (Dm.num(payees[AM]) > 0)
            {
                change = TRUE;
                var holocred = Dm.@new<obj_item_holochip>(AM.loc, payees[AM]); //Change is made in holocredits exclusively.
                if (ishuman(AM))
                {
                    var H = (mob_living_carbon_human)AM;
                    if (!Dm.truthy(await H.put_in_hands(holocred)))
                        AM.pulling = holocred;
                }
                else
                    AM.pulling = holocred;
                payees[AM] = Dm.num(payees[AM]) - Dm.num(payees[AM]);
            }

            await say(I18n.T("Welcome to first class, []![]", driver_holdout != null ? Dm.text("[]", driver_holdout) : Dm.text("[]", AM), Dm.truthy(change) ? I18n.T(" Here is your change.") : ""));
            DmList approved = approved_passengers;
            Dm.combine(ref approved, AM);
            if (vehicle != null)
                Dm.combine(ref approved, vehicle);
            if (driver_holdout != null)
                Dm.combine(ref approved, driver_holdout);

            DmList times = check_times;
            Dm.remove(ref times, AM);
            return null;
        }
        else if (Dm.num(payees[AM]) > 0)
        {
            foreach (obj I in Dm.each<obj>(counted_money))
                qdel(I);
            if (!Dm.truthy(check_times[AM]) || Dm.num(check_times[AM]) < world.time) //Let's not spam the message
            {
                to_chat(AM, span_notice(I18n.T("[] [] received. You need [] [] more.", payees[AM], MONEY_SYMBOL, Dm.num(threshold) - Dm.num(payees[AM]), MONEY_SYMBOL)));
                check_times[AM] = world.time + LUXURY_MESSAGE_COOLDOWN;
            }
            await alarm_beep(null);
            return base.Bumped(AM);
        }
        else
        {
            await alarm_beep(null);
            return base.Bumped(AM);
        }
    }
}

// tg: code/modules/shuttle/misc/special.dm:387 (the fight pit bear has no procs of its own: its var block is generated)

// tg: code/modules/shuttle/misc/special.dm:392
public partial class obj_effect_decal_hammerandsickle : obj_effect_decal
{
    // tg: code/modules/shuttle/misc/special.dm:400
    public override async DmTask shuttleRotate(object rotation = null, float? @params = null)
    {
        await setDir(angle2dir(Dm.num(rotation) + Dm.num(dir2angle(dir)))); // No parentcall, rest of the rotate code breaks the pixel offset.
    }
}
