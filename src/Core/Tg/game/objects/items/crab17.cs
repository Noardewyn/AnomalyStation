// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/crab17.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: Protocol CRAB-17. The traitor's suspicious phone marks a landing zone at a random station turf; ten seconds later
// the space-coin market falls on it, unfolds its legs and screen, and wanders the station while it drains 5 to 15% of every other
// account every 15 seconds, printing the stolen credits at the phone. A crew member swipes an ID on it to save their funds; destroyed,
// it scatters what it holds as holochips and explodes; it deletes itself after eight minutes. The falling pod effect is var-only.
// The var blocks are generated (D111).

// tg: code/game/objects/items/crab17.dm:2
public partial class obj_item_suspiciousphone : obj_item
{
    // tg: code/game/objects/items/crab17.dm:12
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (!ISADVANCEDTOOLUSER(user))
        {
            to_chat(user, span_warning(I18n.T("This device is too advanced for you!")));
            return null;
        }
        if (Dm.truthy(dumped))
        {
            to_chat(user, span_warning(I18n.T("You already activated Protocol CRAB-17.")));
            return FALSE;
        }
        if (Dm.eq(await tgui_alert(user, I18n.T("Are you sure you want to crash this market with no survivors?"), I18n.T("Protocol CRAB-17"), Dm.list("Yes", "No")), "Yes"))
        {
            if (Dm.truthy(dumped) || QDELETED(this)) //Prevents fuckers from cheesing alert
                return FALSE;
            turf targetturf = get_safe_random_station_turf_equal_weight();
            if (targetturf == null)
                return FALSE;
            DmList accounts_to_rob = assoc_to_values(SSeconomy.bank_accounts_by_id) as DmList;
            mob_living bogdanoff = null;
            if (isliving(user))
            {
                bogdanoff = (mob_living)user;
                accounts_to_rob.Remove(bogdanoff.get_bank_account());
            }
            obj_effect_dumpeet_target dump_machine = Dm.@new<obj_effect_dumpeet_target>(targetturf, bogdanoff, this);
            foreach (datum_bank_account angel_investor in Dm.each<datum_bank_account>(accounts_to_rob))
                angel_investor.dumpeet(dump_machine.dump);

            to_chat(user, span_notice(I18n.T("You have activated Protocol CRAB-17.")));
            user.log_message("activated Protocol CRAB-17.", LOG_GAME);

            dumped = TRUE;
        }
        return null;
    }
}

// tg: code/game/objects/items/crab17.dm:41
public partial class obj_structure_checkoutmachine : obj_structure
{
    // tg: code/game/objects/items/crab17.dm:62
    [DmParams("mapload", "user", "evil_phone")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload);
        if (QDELETED(this))
            return dot;
        mob_living user = Dm.arg<mob_living>(__extra, 0);
        obj_item evil_phone = Dm.arg<obj_item>(__extra, 1);
        bogdanoff = WEAKREF(user) as datum_weakref;
        phone = WEAKREF(evil_phone) as datum_weakref;
        internal_account = Dm.@new<datum_bank_account_remote>("CRAB-17", 0, Dm.named("player_account", FALSE));
        return dot;
    }

    // tg: code/game/objects/items/crab17.dm:70
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        Dm.append(ref dot, span_info(I18n.T("It has a flashing [] for convenient cashing out.", Dm.text("<b>[]</b>", I18n.T("ID card reader")))));
        return dot;
    }

    /**
     * Check whether any accounts in the accounts_to_rob list are still being drained.
     * Returns TRUE if no accounts are being drained, FALSE otherwise
     */
    // tg: code/game/objects/items/crab17.dm:78
    public virtual object check_if_finished()
    {
        foreach (datum_bank_account B in Dm.each<datum_bank_account>(accounts_to_rob))
        {
            if (Dm.truthy(LAZYFIND(B.being_dumped, this)))
                return FALSE;
        }
        return TRUE;
    }

    // tg: code/game/objects/items/crab17.dm:84
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(canwalk))
        {
            balloon_alert(user, I18n.T("not ready to accept transactions!"));
            return ITEM_INTERACT_BLOCKING;
        }

        if (Dm.truthy(check_if_finished()))
        {
            qdel(this);
            return ITEM_INTERACT_BLOCKING;
        }

        var card = tool.GetID() as obj_item_card_id;
        if (card == null)
        {
            balloon_alert(user, I18n.T("the reader repels your []", tool.name));

            turf throwtarget = get_step(user, get_dir(this, user));
            await user.safe_throw_at(throwtarget, 1, 1, force: MOVE_FORCE_EXTREMELY_STRONG);
            playsound(get_turf(this), Dm.resource("sound/effects/magic/repulse.ogg"), 100, TRUE);

            return ITEM_INTERACT_BLOCKING;
        }

        if (card.registered_account == null)
        {
            balloon_alert(user, I18n.T("card has no registered account!"));
            return ITEM_INTERACT_BLOCKING;
        }

        if (!Dm.truthy(LAZYFIND(card.registered_account.being_dumped, this)))
        {
            balloon_alert(user, I18n.T("funds are already safe!"));
            return ITEM_INTERACT_BLOCKING;
        }

        to_chat(user, span_warning(I18n.T("You quickly cash out your funds to a more secure banking location. Funds are safu."))); // This is a reference and not a typo
        accounts_to_rob?.Remove(card.registered_account);
        await card.registered_account.stop_dump(this);

        if (Dm.truthy(check_if_finished()))
            qdel(this);

        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/game/objects/items/crab17.dm:120
    public virtual void setup_siphoning()
    {
        add_overlay("flaps");
        add_overlay("hatch");
        add_overlay("legs_retracted");
        _addtimer(Dm.@new<datum_callback>(this, nameof(startUp)), 5 * SECONDS, file: "code/game/objects/items/crab17.dm", line: 124);
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), 8 * MINUTES > GC_FILTER_QUEUE ? (object)WEAKREF(this) : this), 8 * MINUTES, file: "code/game/objects/items/crab17.dm", line: 125); // QDEL_IN(src, 8 MINUTES): self-destruct after 8 min
        ADD_TRAIT(SSeconomy, TRAIT_MARKET_CRASHING, REF(this));
    }

    /**
     * Starts the dumping process and plays a start-up animation before the checkout starts walking.
     */
    // tg: code/game/objects/items/crab17.dm:131
    public virtual async DmTask startUp() //very VERY snowflake code that adds a neat animation when the pod lands.
    {
        start_dumping(); //The machine doesnt move during this time, giving people close by a small window to grab their funds before it starts running around
        await sleep(1 * SECONDS);
        if (QDELETED(this))
            return;
        playsound(this, Dm.resource("sound/machines/click.ogg"), 15, TRUE, -3);
        cut_overlay("flaps");
        await sleep(1 * SECONDS);
        if (QDELETED(this))
            return;
        playsound(this, Dm.resource("sound/machines/click.ogg"), 15, TRUE, -3);
        cut_overlay("hatch");
        await sleep(3 * SECONDS);
        if (QDELETED(this))
            return;
        playsound(this, Dm.resource("sound/machines/beep/twobeep.ogg"), 50, FALSE);
        var hologram = (mutable_appearance)mutable_appearance(icon, "hologram");
        hologram.pixel_z = 16;
        add_overlay(hologram);
        var holosign = (mutable_appearance)mutable_appearance(icon, "holosign");
        holosign.pixel_z = 16;
        add_overlay(holosign);
        add_overlay("legs_extending");
        cut_overlay("legs_retracted");
        pixel_z += 4;
        await sleep(0.5f * SECONDS);
        if (QDELETED(this))
            return;
        add_overlay("legs_extended");
        cut_overlay("legs_extending");
        pixel_z += 4;
        await sleep(2 * SECONDS);
        if (QDELETED(this))
            return;
        add_overlay("screen_lines");
        await sleep(0.5f * SECONDS);
        if (QDELETED(this))
            return;
        cut_overlay("screen_lines");
        await sleep(0.5f * SECONDS);
        if (QDELETED(this))
            return;
        add_overlay("screen_lines");
        add_overlay("screen");
        await sleep(0.5f * SECONDS);
        if (QDELETED(this))
            return;
        playsound(this, Dm.resource("sound/machines/beep/triple_beep.ogg"), 50, FALSE);
        add_overlay("text");
        await sleep(1 * SECONDS);
        if (QDELETED(this))
            return;
        add_overlay("legs");
        cut_overlay("legs_extended");
        cut_overlay("screen");
        add_overlay("screen");
        cut_overlay("screen_lines");
        add_overlay("screen_lines");
        cut_overlay("text");
        add_overlay("text");
        START_PROCESSING(SSfastprocess, this);
        canwalk = TRUE;
    }

    // tg: code/game/objects/items/crab17.dm:194
    public override object Destroy(float? force = null)
    {
        Waiting.NoSleep(stop_dumping());
        STOP_PROCESSING(SSfastprocess, this);
        priority_announce(I18n.T("The credit deposit machine at [] has been destroyed. Station funds have stopped draining!", get_area(this)), sender_override: "CRAB-17 Protocol");
        if (Dm.truthy(internal_account.account_balance))
            Waiting.NoSleep(expel_cash());
        QDEL_NULL(ref internal_account);
        // (a harness world may lack the explosions and economy subsystems: rules 10.6)
        if (SSexplosions != null)
            Waiting.NoSleep(explosion(this, light_impact_range: 1, flame_range: 2));
        if (SSeconomy != null)
            REMOVE_TRAIT(SSeconomy, TRAIT_MARKET_CRASHING, REF(this));
        return base.Destroy(force);
    }

    /**
     * Grabs the accounts to be robbed and puts them in accounts_to_rob, tells the accounts they're being drained and calls dump() to start draining.
     */
    // tg: code/game/objects/items/crab17.dm:208
    public virtual void start_dumping()
    {
        accounts_to_rob = assoc_to_values(SSeconomy.bank_accounts_by_id) as DmList;
        // DEVIATION(DV879): tg reads the account of a phone user who may be gone (a runtime that stops the start-up); here a
        // missing user robs everybody
        var rug_puller = bogdanoff?.resolve() as mob_living;
        accounts_to_rob.Remove(rug_puller?.get_bank_account());
        dump();
    }

    /**
     * For each account being drained, pulls a random percentage of cash out of the account and prints it out as notes
     * Sets a timer to call itself again after an interval.
     */
    // tg: code/game/objects/items/crab17.dm:218
    public virtual void dump()
    {
        float percentage_lost = rand(5, 15) / 100f;
        float total_siphoned = 0;

        foreach (datum_bank_account sucker in Dm.each<datum_bank_account>(accounts_to_rob))
        {
            if (!Dm.truthy(sucker?.being_dumped))
            {
                accounts_to_rob.Remove(sucker);
                continue;
            }
            float amount = round(sucker.account_balance * percentage_lost); // We don't want fractions of a credit stolen. That's just agony for everyone.
            sucker.adjust_money(-amount, "?VIVA¿: !LA CRABBE¡");
            sucker.money_crabbed = Dm.num(sucker.money_crabbed) + amount;
            total_siphoned += amount;
            Waiting.Detach(sucker.bank_card_talk(I18n.T("You have lost []% of your funds! A spacecoin credit deposit machine is located at: [].", percentage_lost * 100, get_area(this))));
        }

        DmList notes_to_print = credits_to_spacecash(total_siphoned);
        if (Dm.truthy(length(notes_to_print)))
        {
            atom drop_atom = (phone?.resolve() as atom) ?? this;
            atom drop_loc = drop_atom.drop_location() as atom;
            foreach (object cash_typepath in Dm.each(notes_to_print))
            {
                var cash = Dm.@new(cash_typepath as Type, drop_loc) as obj_item;
                drop_atom.loc?.atom_storage?.attempt_insert(cash, @override: FALSE, messages: FALSE);
            }

            object sound_range = drop_atom is obj_item ? -14 : MEDIUM_RANGE_SOUND_EXTRARANGE; //Adjacent if it's from a phone
            playsound(drop_atom, Dm.resource("sound/machines/printer.ogg"), 25, FALSE, extrarange: sound_range, ignore_walls: FALSE);
        }

        _addtimer(Dm.@new<datum_callback>(this, nameof(dump)), 15 * SECONDS, file: "code/game/objects/items/crab17.dm", line: 243); //Drain every 15 seconds
    }

    // tg: code/game/objects/items/crab17.dm:245
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        float anydir = Dm.num(pick(GLOB.cardinals));
        if (Dm.truthy(Waiting.NoSleep(Process_Spacemove(anydir))))
            Waiting.NoSleep(Move(get_step(this, anydir), anydir));
        return null;
    }

    /**
     * Goes through accounts_to_rob and tells every account that the drain has stopped.
     */
    // tg: code/game/objects/items/crab17.dm:253
    public virtual async DmTask stop_dumping()
    {
        foreach (datum_bank_account B in Dm.each<datum_bank_account>(accounts_to_rob))
            await B.stop_dump(this);
    }

    /**
     * Splits the balance of the internal_account into several smaller piles of cash and scatters them around the area.
     */
    // tg: code/game/objects/items/crab17.dm:260
    public virtual async DmTask expel_cash()
    {
        float funds_remaining = internal_account.account_balance;
        float safety = funds_remaining + 1; // In the absolute worst case scenario the loop will complete in funds_remaining steps, if this is counter reaches 0 something went terribly wrong and we need to leave
        while (Dm.truthy(floor(funds_remaining)))
        {
            float amount_to_remove = Math.Min(funds_remaining, Dm.num(rand(1, round(internal_account.account_balance) / 8)));
            obj_item_holochip holochip = Dm.@new<obj_item_holochip>(get_turf(this), amount_to_remove);
            funds_remaining -= amount_to_remove;
            await holochip.throw_at(pick(oview(7, get_turf(this))) as atom, 10, 1);
            safety -= 1;
            if (safety <= 0)
                throw Dm.CRASH(Dm.text("/obj/structure/checkoutmachine/proc/expel_cash() did not complete in the theoretical maximum number of steps. Starting value: []. Value at crash: [].", internal_account.account_balance, funds_remaining), "code/game/objects/items/crab17.dm", 271);
        }
    }
}

// tg: code/game/objects/items/crab17.dm:284
public partial class obj_effect_dumpeet_target : obj_effect
{
    // tg: code/game/objects/items/crab17.dm:293
    [DmParams("mapload", "user", "phone")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload);
        object user = Dm.arg(__extra, 0);
        object phone = Dm.arg(__extra, 1);
        dump = Dm.@new<obj_structure_checkoutmachine>(null, user, phone);
        _addtimer(Dm.@new<datum_callback>(this, nameof(startLaunch)), 10 * SECONDS, file: "code/game/objects/items/crab17.dm", line: 296);
        sound_to_playing_players(Dm.resource("sound/items/dump_it.ogg"), 20);
        deadchat_broadcast(I18n.T("Protocol CRAB-17 has been activated. A space-coin market has been launched at the station!"), turf_target: get_turf(this), message_type: DEADCHAT_ANNOUNCEMENT);
        return dot;
    }

    /**
     * Sets up the falling animation for the checkout machine.
     */
    // tg: code/game/objects/items/crab17.dm:303
    public virtual async DmTask startLaunch()
    {
        DF = Dm.@new<obj_effect_dumpeet_fall>(drop_location());
        dump.setup_siphoning();
        priority_announce(I18n.T("The spacecoin bubble has popped! Get to the credit deposit machine at [] and cash out before you lose all of your funds!", get_area(this)), sender_override: "CRAB-17 Protocol");
        animate(DF, Dm.named("pixel_z", -8), Dm.named("time", 5), Dm.named("easing", LINEAR_EASING));
        playsound(this, Dm.resource("sound/items/weapons/mortar_whistle.ogg"), 70, TRUE, 6);
        _addtimer(Dm.@new<datum_callback>(this, nameof(end_launch)), 5, TIMER_CLIENT_TIME, file: "code/game/objects/items/crab17.dm", line: 309); //Go onto the last step after a very short falling animation
    }

    /**
     * Cleans up after the falling animation.
     */
    // tg: code/game/objects/items/crab17.dm:314
    public virtual async DmTask end_launch()
    {
        QDEL_NULL(ref DF); //Delete the falling machine effect, because at this point its animation is over. We dont use temp_visual because we want to manually delete it as soon as the pod appears
        playsound(this, SFX_EXPLOSION, 80, TRUE);
        await dump.forceMove(get_turf(this));
        qdel(this); //The target's purpose is complete. It can rest easy now
    }
}
