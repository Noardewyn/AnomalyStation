// Translated from tgstation (snapshot 1d99bd7f): code/modules/modular_computers/file_system/programs/betting.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the SpaceBet app, a bet with two to four options that the crew put money on from their ID's bank account, and the
// active bet that holds the money, advertises the bet on the newscaster and pays the winners. The var blocks are generated (D111).

public partial class datum_controller_global_vars
{
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:1  GLOBAL_LIST_EMPTY_TYPED(active_bets, /datum/active_bet)
    public DmList active_bets;

    // tg: code/modules/modular_computers/file_system/programs/betting.dm:1
    public virtual void InitGlobalactive_bets()
    {
        active_bets = Dm.list();
        Dm.append(ref gvars_datum_init_order, "active_bets");
    }
}

// tg: code/modules/modular_computers/file_system/programs/betting.dm:8
public partial class datum_computer_file_program_betting : datum_computer_file_program
{
    ///Max amount of characters you can have in an active bet's title
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:4  #define MAX_LENGTH_TITLE 64 (file-local)
    private const int MAX_LENGTH_TITLE = 64;
    ///Max amount of characters you can have in an active bet's description
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:6  #define MAX_LENGTH_DESCRIPTION 200 (file-local)
    private const int MAX_LENGTH_DESCRIPTION = 200;

    // tg: code/modules/modular_computers/file_system/programs/betting.dm:23
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        RegisterSignal(this, COMSIG_COMPUTER_FILE_DELETE, nameof(on_delete));
    }

    ///Called when we're deleted, we'll be taking the bet with us.
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:28
    [SignalHandler]
    public virtual void on_delete(datum source = null, obj_item_modular_computer computer_uninstalling = null)
    {
        if (created_bet == null) // tg calls payout on a null bet here, a runtime that ends the handler
            return;
        Waiting.NoSleep(created_bet.payout());
        QDEL_NULL(ref created_bet);
    }

    // tg: code/modules/modular_computers/file_system/programs/betting.dm:34
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        DmList active_bets = Dm.list();
        foreach (datum_active_bet bets in Dm.each<datum_active_bet>(GLOB.active_bets))
        {
            Dm.append(ref active_bets, Dm.list(Dm.list(
                Dm.kv("name", bets.name),
                Dm.kv("description", bets.description),
                Dm.kv("owner", Dm.num(bets == created_bet)),
                Dm.kv("creator", bets.bet_owner),
                Dm.kv("current_bets", bets.get_bets(computer.stored_id?.registered_account)),
                Dm.kv("locked", bets.locked))));
        }
        data["active_bets"] = active_bets;

        data["can_create_bet"] = Dm.num(created_bet == null);
        if (computer.stored_id == null)
        {
            data["bank_name"] = null;
            data["bank_money"] = null;
        }
        else
        {
            data["bank_name"] = computer.stored_id.registered_account?.account_holder;
            data["bank_money"] = computer.stored_id.registered_account?.account_balance;
        }
        return data;
    }

    // tg: code/modules/modular_computers/file_system/programs/betting.dm:56
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        data["max_title_length"] = MAX_LENGTH_TITLE;
        data["max_description_length"] = MAX_LENGTH_DESCRIPTION;
        return data;
    }

    // tg: code/modules/modular_computers/file_system/programs/betting.dm:62
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        mob user = ui?.user ?? usr;
        if (computer.stored_id == null)
        {
            to_chat(user, span_danger(I18n.T("\\The [] flashes an \"RFID Error - Unable to scan ID\" warning.", computer)));
            return dot;
        }
        datum_bank_account account = computer.stored_id.registered_account;
        if (Dm.eq(action, "create_bet"))
        {
            object title = reject_bad_name(@params["title"], allow_numbers: TRUE, max_length: MAX_LENGTH_TITLE, cap_after_symbols: FALSE);
            object description = reject_bad_name(@params["description"], allow_numbers: TRUE, max_length: MAX_LENGTH_DESCRIPTION, cap_after_symbols: FALSE);
            if (title == null || description == null)
                return dot;
            DmList options = Dm.list(@params["option1"], @params["option2"], @params["option3"], @params["option4"]);
            foreach (object option in Dm.each(options))
            {
                options.Remove(option);
                //remove nulls, empty, and duplicates.
                if (option == null || Dm.eq(option, "") || Dm.truthy(options.Find(option)))
                    continue;
                options.Add(option);
                // option = reject_bad_name(option, ...): tg sanitizes the loop's copy, which the list never sees
            }
            if (Dm.length(options) < 2)
            {
                to_chat(user, span_danger(I18n.T("2 options minimum required to start a bet.")));
                return dot;
            }
            created_bet = Dm.@new<datum_active_bet>(user, title, description, options);
            return TRUE;
        }
        if (Dm.eq(action, "place_bet"))
        {
            datum_active_bet bet_placed_on = null;
            foreach (datum_active_bet bets in Dm.each<datum_active_bet>(GLOB.active_bets))
            {
                if (Dm.eq(bets.name, @params["bet_selected"]))
                    bet_placed_on = bets;
            }
            //can't bet on your own bet
            if (bet_placed_on == null)
                return dot;
            if (bet_placed_on == created_bet)
            {
                to_chat(user, span_danger(I18n.T("You can't bet on your own poll!")));
                return dot;
            }
            object money_betting = @params["money_betting"];
            if (!isnum(money_betting))
                return dot;
            object option = @params["option_selected"];
            if (account == null)
                return dot;
            await bet_placed_on.bet_money(account, money_betting, option);
            return TRUE;
        }
        if (Dm.eq(action, "cancel_bet"))
        {
            datum_active_bet bet_cancelling = null;
            foreach (datum_active_bet bets in Dm.each<datum_active_bet>(GLOB.active_bets))
            {
                if (Dm.eq(bets.name, @params["bet_selected"]))
                    bet_cancelling = bets;
            }
            if (bet_cancelling == null || account == null) // tg: a runtime on no bet
                return dot;
            await bet_cancelling.cancel_bet(account);
            return TRUE;
        }
        if (Dm.eq(action, "select_winner"))
        {
            datum_active_bet bets_ending = null;
            foreach (datum_active_bet bets in Dm.each<datum_active_bet>(GLOB.active_bets))
            {
                if (Dm.eq(bets.name, @params["bet_selected"]))
                    bets_ending = bets;
            }
            if (bets_ending == null || bets_ending != created_bet)
                return dot;
            await created_bet.payout(@params["winning_answer"]);
            QDEL_NULL(ref created_bet);
            return TRUE;
        }
        if (Dm.eq(action, "lock_betting"))
        {
            datum_active_bet bet_locking = null;
            foreach (datum_active_bet bets in Dm.each<datum_active_bet>(GLOB.active_bets))
            {
                if (Dm.eq(bets.name, @params["bet_selected"]))
                    bet_locking = bets;
            }
            if (bet_locking != created_bet)
                return dot;
            bet_locking.locked = TRUE;
        }
        return dot;
    }
}

/**
 * The active bet that our app will create & use, handles following who owns the bet,
 * who is betting, and also takes care of paying out at the end.
 */
// tg: code/modules/modular_computers/file_system/programs/betting.dm:137
public partial class datum_active_bet : datum
{
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:164
    public override async DmTask New(params object[] __extra)
    {
        bet_owner = Dm.arg(__extra, 0);
        name = Dm.arg(__extra, 1);
        description = Dm.arg(__extra, 2);
        options = Dm.arg(__extra, 3) as DmList;
        GLOB.active_bets.Add(this);
        foreach (object option in Dm.each(options))
        {
            if (Dm.length(options[option]) == 0)
                options[option] = Dm.list();
        }
        advertise_bet();
    }

    // tg: code/modules/modular_computers/file_system/programs/betting.dm:175
    public override object Destroy(float? force = null)
    {
        GLOB.active_bets.Remove(this);
        newscaster_message = null;
        return base.Destroy(force);
    }

    /// Place a feed article advertising our bet.
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:181
    public virtual void advertise_bet()
    {
        datum_feed_channel betting_channel = GLOB.news_network.network_channels_by_name[NEWSCASTER_SPACE_BETTING] as datum_feed_channel;
        if (betting_channel == null)
            return;
        // We'll only advertise it on the first bet of the round, as to not make this overly annoying.
        bool should_alert = Dm.length(betting_channel.messages) == 0;
        newscaster_message = GLOB.news_network.submit_article(I18n.T("The bet [] has started, place your bets now!", name), "NtOS Space Betting App", NEWSCASTER_SPACE_BETTING, null, update_alert: should_alert ? TRUE : FALSE);
    }

    /// Reply to our previously placed advertisement feed article.
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:190
    public virtual void reply_to_feed(object winning_option = null)
    {
        if (newscaster_message == null)
            return;
        GLOB.news_network.submit_comment(
            comment_text: I18n.T("The bet [] has ended, the winner was []!", name, winning_option),
            newscaster_username: "NtOS Betting Results",
            current_message: newscaster_message);
    }

    ///Returns how many bets there is per option
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:200
    public virtual DmList get_bets(datum_bank_account user_account = null)
    {
        DmList bets_per_option = Dm.list();
        foreach (object option in Dm.each(options))
        {
            float amount_personally_invested = 0;
            float total_amount = 0;
            foreach (DmList existing_bets in Dm.each<DmList>(options[option]))
            {
                float existing_bet_amount = Dm.num(text2num(existing_bets[2]));
                if (user_account != null && existing_bets[1] == user_account)
                    amount_personally_invested = existing_bet_amount;
                total_amount += existing_bet_amount;
            }
            Dm.append(ref bets_per_option, Dm.list(Dm.list(Dm.kv("option_name", option), Dm.kv("amount", total_amount), Dm.kv("personally_invested", amount_personally_invested))));
        }
        return bets_per_option;
    }

    ///Pays out the loser's money equally to all the winners, or refunds it all if no winning option was given.
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:214
    public virtual async DmTask payout(object winning_option = null)
    {
        if (winning_option == null || !Dm.@in(winning_option, options))
        {
            //no winner was selected (likely the host's PDA was destroyed or attempted href exploit), so let's refund everyone.
            // tg's `for(var/list/option in options)` skips the options' names (text), so it refunds nobody; the port refunds as it says
            foreach (object option in Dm.each(options))
            {
                foreach (DmList existing_bets in Dm.each<DmList>(options[option]))
                {
                    var refunded_account = existing_bets[1] as datum_bank_account;
                    refunded_account?.adjust_money(text2num(existing_bets[2]), I18n.T("Refund: [] gamble cancelled.", name));
                }
            }
            return;
        }

        reply_to_feed(winning_option);
        DmList winners = options[winning_option] as DmList;
        if (Dm.length(winners) == 0)
            return;
        foreach (DmList winner in Dm.each<DmList>(winners))
        {
            //they aren't winning their own money, so people betting a ton of money won't lose their money to those who bet few.
            total_amount_bet = Dm.num(total_amount_bet) - Dm.num(text2num(winner[2]));
        }
        foreach (DmList winner in Dm.each<DmList>(winners))
        {
            var winner_account = winner[1] as datum_bank_account;
            float money_won = Dm.num(text2num(winner[2])) + Dm.num(total_amount_bet) / Dm.length(winners);
            winner_account.adjust_money(money_won, I18n.T("Won gamble: []", name)); //give them their money back & whatever they won.
            //they only made their money back, don't tell them they won anything.
            if (money_won - Dm.num(text2num(winner[2])) == 0)
                continue;
            await winner_account.bank_card_talk(I18n.T("You won [][] from having a correct guess on []!", money_won, MONEY_SYMBOL, name));
        }
    }

    ///Puts a bank account's money bet on a given option.
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:238
    public virtual async DmTask bet_money(datum_bank_account better = null, object money_betting = null, object option_betting = null)
    {
        if (Dm.truthy(locked))
            return;
        float betting = Dm.num(money_betting);
        foreach (object option in Dm.each(options))
        {
            foreach (DmList existing_bets in Dm.each<DmList>(options[option]))
            {
                if (existing_bets[1] != better)
                    continue;
                float existing_amount = Dm.num(text2num(existing_bets[2]));
                //We're already betting, but now we're betting on another one, clear our previous and we'll bet on the new.
                if (!Dm.eq(option, option_betting))
                {
                    better.adjust_money(existing_amount, I18n.T("Refunded: changed bet for [].", name));
                    (options[option] as DmList).Remove(Dm.list(existing_bets)); // -= list(existing_bets): the bet itself, a list
                }
                //We're already betting on the same one, we'll add it together instead of making it a separate bet, or the user is taking money out.
                else
                {
                    //putting more money in
                    if (existing_amount < betting)
                    {
                        float money_adding_in = betting - existing_amount;
                        if (!Dm.truthy(better.adjust_money(-money_adding_in, I18n.T("Gambling on [].", name))))
                            return;
                        total_amount_bet = Dm.num(total_amount_bet) + money_adding_in;
                        await better.bank_card_talk(I18n.T("Additional [][] deducted for your bet on [].", money_adding_in, MONEY_SYMBOL, name));
                        existing_bets[2] = Dm.text("[]", money_betting);
                        return;
                    }
                    //taking it all out, we remove them from the list so they aren't a winner with bets of 0.
                    if (betting == 0)
                    {
                        float money_taking_out = existing_amount;
                        total_amount_bet = Dm.num(total_amount_bet) - money_taking_out;
                        better.adjust_money(money_taking_out, I18n.T("Refunded: changed bet for [].", name));
                        (options[option] as DmList).Remove(Dm.list(existing_bets)); // -= list(existing_bets): the bet itself, a list
                        return;
                    }
                    //taking money out
                    if (existing_amount > betting)
                    {
                        if (betting < 0)
                            return;
                        float money_taking_out = existing_amount - betting;
                        total_amount_bet = Dm.num(total_amount_bet) - money_taking_out;
                        await better.bank_card_talk(I18n.T("Refunded [][] for taking money out of your bet on [].", money_taking_out, MONEY_SYMBOL, name));
                        better.adjust_money(money_taking_out, I18n.T("Refund from gambling on [].", name));
                        existing_bets[2] = Dm.text("[]", money_betting);
                        return;
                    }
                }
            }
        }

        if (betting <= 0 || !Dm.truthy(better.adjust_money(-betting, I18n.T("Gambling on []", name))))
            return;
        total_amount_bet = Dm.num(total_amount_bet) + betting;
        (options[option_betting] as DmList)?.Add(Dm.list(Dm.list(better, Dm.text("[]", money_betting))));
        await better.bank_card_talk(I18n.T("Deducted [][] for your bet on [].", money_betting, MONEY_SYMBOL, name));
    }

    ///Cancels your bet, removing your bet and refunding your money.
    // tg: code/modules/modular_computers/file_system/programs/betting.dm:283
    public virtual async DmTask cancel_bet(datum_bank_account better = null)
    {
        foreach (object option in Dm.each(options))
        {
            foreach (DmList existing_bets in Dm.each<DmList>(options[option]))
            {
                if (existing_bets[1] != better)
                    continue;
                float money_refunding = Dm.num(text2num(existing_bets[2]));
                total_amount_bet = Dm.num(total_amount_bet) - money_refunding;
                await better.bank_card_talk(I18n.T("Refunded [][] for cancelling your bet on [].", money_refunding, MONEY_SYMBOL, name));
                better.adjust_money(money_refunding, I18n.T("Refunded: changed bet for [].", name));
                (options[option] as DmList).Remove(Dm.list(existing_bets)); // -= list(existing_bets): the bet itself, a list
            }
        }
    }
}
