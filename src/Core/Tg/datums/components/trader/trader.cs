// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/trader/trader.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a trader NPC's radial menus (buy, sell, talk), its stock and its wants, paid in and out with holochips. The
// file-local defines are inline. The var block is generated.

/**
 * # Trader NPC Component
 * Manages the barks and the stocks of the traders
 * Also manages the interactive radial menu
 */
// tg: code/datums/components/trader/trader.dm:30
public partial class datum_component_trader : datum_component
{
    private const string TRADER_RADIAL_BUY = "TRADER_RADIAL_BUY";
    private const string TRADER_RADIAL_SELL = "TRADER_RADIAL_SELL";
    private const string TRADER_RADIAL_TALK = "TRADER_RADIAL_TALK";
    private const string TRADER_RADIAL_LORE = "TRADER_RADIAL_LORE";
    private const string TRADER_RADIAL_NO = "TRADER_RADIAL_NO";
    private const string TRADER_RADIAL_YES = "TRADER_RADIAL_YES";
    private const string TRADER_RADIAL_OUT_OF_STOCK = "TRADER_RADIAL_OUT_OF_STOCK";
    private const string TRADER_RADIAL_DISCUSS_BUY = "TRADER_RADIAL_DISCUSS_BUY";
    private const string TRADER_RADIAL_DISCUSS_SELL = "TRADER_RADIAL_DISCUSS_SELL";

    private const string TRADER_OPTION_BUY = "Buy";
    private const string TRADER_OPTION_SELL = "Sell";
    private const string TRADER_OPTION_TALK = "Talk";
    private const string TRADER_OPTION_LORE = "Lore";
    private const string TRADER_OPTION_NO = "No";
    private const string TRADER_OPTION_YES = "Yes";
    private const string TRADER_OPTION_BUYING = "Buying?";
    private const string TRADER_OPTION_SELLING = "Selling?";

    //The defines below show the index the info is located in the product_info entry list
    private const int TRADER_PRODUCT_INFO_PRICE = 1;
    private const int TRADER_PRODUCT_INFO_QUANTITY = 2;
    //Only valid for wanted_items
    private const int TRADER_PRODUCT_INFO_PRICE_MOD_DESCRIPTION = 3;

    ///Contains images of all radial icons
    // tg: code/datums/components/trader/trader.dm:63  var/static/list/radial_icons_cache (a type-level static, rules 10.6)
    public static ref DmList radial_icons_cache => ref TgState.Current.datum_component_trader__radial_icons_cache;

    /*
    Can accept both a type path, and an instance of a datum. Type path has priority.
    */
    // tg: code/datums/components/trader/trader.dm:71
    [DmParams("trader_data_path", "trader_data")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object trader_data_path = Dm.arg(__extra, 0);
        datum_trader_data trader_data = Dm.arg<datum_trader_data>(__extra, 1);
        await base.Initialize(__extra);
        if (!isliving(parent))
            return COMPONENT_INCOMPATIBLE;

        if (ispath(trader_data_path, typeof(datum_trader_data)))
            trader_data = Dm.@new((Type)trader_data_path) as datum_trader_data;
        if (trader_data == null)
            throw Dm.CRASH("Initialised trader component with no trader data.", "code/datums/components/trader/trader.dm", 79);

        this.trader_data = trader_data;

        radial_icons_cache = Dm.list(
            Dm.kv(TRADER_RADIAL_BUY, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_buy")),
            Dm.kv(TRADER_RADIAL_SELL, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_sell")),
            Dm.kv(TRADER_RADIAL_TALK, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_talk")),
            Dm.kv(TRADER_RADIAL_LORE, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_lore")),
            Dm.kv(TRADER_RADIAL_DISCUSS_BUY, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_buying")),
            Dm.kv(TRADER_RADIAL_DISCUSS_SELL, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_selling")),
            Dm.kv(TRADER_RADIAL_YES, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_yes")),
            Dm.kv(TRADER_RADIAL_NO, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_no")),
            Dm.kv(TRADER_RADIAL_OUT_OF_STOCK, image(icon: Dm.resource("icons/hud/radial.dmi"), icon_state: "radial_center")));

        restock_products();
        renew_item_demands();
        return null;
    }

    // tg: code/datums/components/trader/trader.dm:99
    public override async DmTask RegisterWithParent()
    {
        await DmTask.CompletedTask;
        RegisterSignal(parent, COMSIG_ATOM_ATTACK_HAND, nameof(on_attack_hand));
    }

    // tg: code/datums/components/trader/trader.dm:102
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await DmTask.CompletedTask;
        UnregisterSignal(parent, COMSIG_ATOM_ATTACK_HAND);
    }

    ///If our trader is alive, and the customer left clicks them with an empty hand without combat mode
    // tg: code/datums/components/trader/trader.dm:106
    [SignalHandler]
    public virtual object on_attack_hand(atom source = null, mob_living_carbon customer = null, params object[] __extra)
    {
        if (!can_trade(customer) || Dm.truthy(customer.combat_mode))
            return null;
        DmList npc_options = Dm.list();
        if (Dm.truthy(length(products)))
            npc_options[TRADER_OPTION_BUY] = radial_icons_cache[TRADER_RADIAL_BUY];
        if (Dm.truthy(length(wanted_items)))
            npc_options[TRADER_OPTION_SELL] = radial_icons_cache[TRADER_RADIAL_SELL];
        if (Dm.truthy(length(trader_data.say_phrases)))
            npc_options[TRADER_OPTION_TALK] = radial_icons_cache[TRADER_RADIAL_TALK];
        if (!Dm.truthy(length(npc_options)))
            return null;

        var trader = (mob_living)parent;
        trader.face_atom(customer);

        Waiting.Detach(open_npc_options(customer, npc_options)); // INVOKE_ASYNC

        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    /**
     * Generates a radial of the initial radials of the NPC
     * Called via asynch, due to the sleep caused by show_radial_menu
     * Arguments:
     * * customer - (Mob REF) The mob trying to buy something
     */
    // tg: code/datums/components/trader/trader.dm:133
    public virtual async DmTask open_npc_options(mob_living_carbon customer = null, DmList npc_options = null)
    {
        if (!can_trade(customer))
            return;
        object npc_result = await show_radial_menu(customer, parent as atom, npc_options, custom_check: Dm.@new<datum_callback>(this, nameof(check_menu), customer), require_near: TRUE, tooltips: TRUE);
        if (Dm.eq(npc_result, TRADER_OPTION_BUY))
            await buy_item(customer);
        else if (Dm.eq(npc_result, TRADER_OPTION_SELL))
            await try_sell(customer);
        else if (Dm.eq(npc_result, TRADER_OPTION_TALK))
            await discuss(customer);
    }

    /**
     * Checks if the customer is ok to use the radial
     *
     * Checks if the customer is not a mob or is incapacitated or not adjacent to the source of the radial, in those cases returns FALSE, otherwise returns TRUE
     * Arguments:
     * * customer - (Mob REF) The mob checking the menu
     */
    // tg: code/datums/components/trader/trader.dm:152
    public virtual object check_menu(mob customer = null)
    {
        if (!ismob(customer))
            return FALSE;
        if (Dm.truthy(customer.incapacitated) || !Dm.truthy(Waiting.NoSleep(customer.Adjacent(parent as atom))))
            return FALSE;
        return TRUE;
    }

    /**
     * Generates a radial of the items the NPC sells and lets the user try to buy one
     * Arguments:
     * * customer - (Mob REF) The mob trying to buy something
     */
    // tg: code/datums/components/trader/trader.dm:164
    public virtual async DmTask buy_item(mob customer = null)
    {
        if (!can_trade(customer))
            return;

        if (!Dm.truthy(LAZYLEN(products)))
            return;

        DmList display_names = Dm.list();
        DmList items = Dm.list();
        DmList product_info;

        foreach (Type thing in Dm.each_cast<Type>(products))
        {
            string thing_name = Dm.text("[]", Dm.initial(thing, (obj_item p) => p.name));
            display_names[thing_name] = thing;

            if (!Dm.truthy(radial_icons_cache[thing]))
            {
                object preview = Dm.initial(thing, (obj p) => p.icon_state_preview);
                radial_icons_cache[thing] = image(icon: Dm.initial(thing, (atom p) => p.icon), icon_state: Dm.truthy(preview) ? preview : Dm.initial(thing, (atom p) => p.icon_state));
            }

            image item_image = radial_icons_cache[thing] as image;
            product_info = products[thing] as DmList;

            if (Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) <= 0) //out of stock
                Dm.append(item_image.overlays, radial_icons_cache[TRADER_RADIAL_OUT_OF_STOCK]);

            Dm.append(ref items, Dm.list(Dm.kv(thing_name, item_image)));
        }

        object pick = await show_radial_menu(customer, parent as atom, items, custom_check: Dm.@new<datum_callback>(this, nameof(check_menu), customer), require_near: TRUE, tooltips: TRUE);
        if (!Dm.truthy(pick) || !can_trade(customer))
            return;

        Type item_to_buy = display_names[pick] as Type;
        var trader = (mob_living)parent;
        trader.face_atom(customer);
        product_info = products[item_to_buy] as DmList;

        if (!Dm.truthy(product_info[TRADER_PRODUCT_INFO_QUANTITY]))
        {
            await trader.say(I18n.T("[] appears to be out of stock.", Dm.initial(item_to_buy, (obj_item p) => p.name)));
            return;
        }

        await trader.say(I18n.T("It will cost you [] [] to buy \\the []. Are you sure you want to buy it?", product_info[TRADER_PRODUCT_INFO_PRICE], trader_data.currency_name, Dm.initial(item_to_buy, (obj_item p) => p.name)));
        DmList npc_options = Dm.list(
            Dm.kv(TRADER_OPTION_YES, radial_icons_cache[TRADER_RADIAL_YES]),
            Dm.kv(TRADER_OPTION_NO, radial_icons_cache[TRADER_RADIAL_NO]));

        object buyer_will_buy = await show_radial_menu(customer, trader, npc_options, custom_check: Dm.@new<datum_callback>(this, nameof(check_menu), customer), require_near: TRUE, tooltips: TRUE);
        if (!Dm.eq(buyer_will_buy, TRADER_OPTION_YES) || !can_trade(customer))
            return;

        trader.face_atom(customer);

        if (!Dm.truthy(spend_buyer_offhand_money(customer, product_info[TRADER_PRODUCT_INFO_PRICE])))
        {
            await trader.say(trader_data.return_trader_phrase(NO_CASH_PHRASE));
            return;
        }

        obj_item bought = Dm.@new(item_to_buy, get_turf(customer)) as obj_item;
        await customer.put_in_hands(bought);
        playsound(trader, trader_data.sell_sound, 50, TRUE);
        log_econ(Dm.text("[] has been sold to [] (typepath used for product info; []) by [] for [] cash.", bought, customer, bought.type, trader, product_info[TRADER_PRODUCT_INFO_PRICE]));
        product_info[TRADER_PRODUCT_INFO_QUANTITY] = Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) - 1;
        await trader.say(trader_data.return_trader_phrase(BUY_PHRASE));
    }

    ///Calculates the value of money in the hand of the buyer and spends it if it's sufficient
    // tg: code/datums/components/trader/trader.dm:223
    public virtual object spend_buyer_offhand_money(mob customer = null, object the_cost = null)
    {
        float value = 0;
        obj_item_holochip cash = customer.is_holding_item_of_type(typeof(obj_item_holochip)) as obj_item_holochip;
        if (cash != null)
            value += Dm.num(cash.credits);
        if ((value >= Dm.num(the_cost)) && cash != null)
            return cash.spend(the_cost);
        return FALSE; //Purchase unsuccessful
    }

    /**
     * Tries to call sell_item on one of the customer's held items, if fail gives a chat message
     *
     * Gets both items in the customer's hands, and then tries to call sell_item on them, if both fail, he gives a chat message
     * Arguments:
     * * customer - (Mob REF) The mob trying to sell something
     */
    // tg: code/datums/components/trader/trader.dm:240
    public virtual async DmTask try_sell(mob customer = null)
    {
        if (!can_trade(customer))
            return;
        bool sold_item = false;
        foreach (obj_item an_item in Dm.each<obj_item>(customer.held_items))
        {
            if (Dm.truthy(await sell_item(customer, an_item)))
            {
                sold_item = true;
                break;
            }
        }
        if (!sold_item && can_trade(customer)) //only talk if you are not dead or in combat
        {
            var trader = (mob_living)parent;
            await trader.say(trader_data.return_trader_phrase(ITEM_REJECTED_PHRASE));
        }
    }

    /**
     * Checks if an item is in the list of wanted items and if it is after a Yes/No radial returns generate_cash with the value of the item for the NPC
     * Arguments:
     * * customer - (Mob REF) The mob trying to sell something
     * * selling - (Item REF) The item being sold
     */
    // tg: code/datums/components/trader/trader.dm:260
    public virtual async DmTask<object> sell_item(mob customer = null, obj_item selling = null)
    {
        if (selling == null)
            return FALSE;
        DmList product_info = null;
        //Keep track of the typepath; rather mundane but it's required for correctly modifying the wanted_items
        //should a product be sellable because even if it doesn't have a entry because it's a child of a parent that is present on the list
        object typepath_for_product_info = null;

        if (Dm.@in(selling.type, wanted_items))
        {
            product_info = wanted_items[selling.type] as DmList;
            typepath_for_product_info = selling.type;
        }
        else //Assume wanted_items is setup in the correct way; read wanted_items documentation for more info
        {
            foreach (object typepath in Dm.each_cast<object>(wanted_items))
            {
                if (!istype(selling, (Type)typepath))
                    continue;

                product_info = wanted_items[typepath] as DmList;
                typepath_for_product_info = typepath;
                break;
            }
        }

        if (product_info == null) //Nothing interesting to sell
            return FALSE;

        var trader = (mob_living)parent;

        if (Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) <= 0)
        {
            await trader.say(trader_data.return_trader_phrase(TRADER_HAS_ENOUGH_ITEM_PHRASE));
            return FALSE;
        }

        float cost = Dm.num(apply_sell_price_mods(selling, product_info[TRADER_PRODUCT_INFO_PRICE]));
        if (cost <= 0)
        {
            await trader.say(trader_data.return_trader_phrase(ITEM_IS_WORTHLESS_PHRASE));
            return FALSE;
        }

        await trader.say(trader_data.return_trader_phrase(INTERESTED_PHRASE));
        await trader.say(I18n.T("You will receive [] [] for the [].", cost, trader_data.currency_name, selling));
        DmList npc_options = Dm.list(
            Dm.kv(TRADER_OPTION_YES, radial_icons_cache[TRADER_RADIAL_YES]),
            Dm.kv(TRADER_OPTION_NO, radial_icons_cache[TRADER_RADIAL_NO]));

        trader.face_atom(customer);

        object npc_result = await show_radial_menu(customer, trader, npc_options, custom_check: Dm.@new<datum_callback>(this, nameof(check_menu), customer), require_near: TRUE, tooltips: TRUE);
        if (!can_trade(customer))
            return null;
        if (!Dm.eq(npc_result, TRADER_OPTION_YES))
        {
            await trader.say(trader_data.return_trader_phrase(ITEM_SELLING_CANCELED_PHRASE));
            return TRUE;
        }

        await trader.say(trader_data.return_trader_phrase(ITEM_SELLING_ACCEPTED_PHRASE));
        playsound(trader, trader_data.sell_sound, 50, TRUE);
        log_econ(Dm.text("[] has been sold to [] (typepath used for product info; []) by [] for [] cash.", selling, trader, typepath_for_product_info, customer, cost));
        await exchange_sold_items(selling, cost, typepath_for_product_info);
        await generate_cash(cost, customer);
        return TRUE;
    }

    /**
     * Modifies the 'base' price of a item based on certain variables
     *
     * Arguments:
     * * Reference to the item; this is the item being sold
     * * Original cost; the original cost of the item, to be manipulated depending on the variables of the item, one example is using item.amount if it's a stack
     */
    // tg: code/datums/components/trader/trader.dm:325
    public virtual object apply_sell_price_mods(obj_item selling = null, object original_cost = null)
    {
        if (isstack(selling))
        {
            var stackoverflow = (obj_item_stack)selling;
            original_cost = Dm.num(original_cost) * Dm.num(stackoverflow.amount);
        }
        return original_cost;
    }

    /**
     * Handles modifying/deleting the items to ensure that a proper amount is converted into cash; put into its own proc to make the children of this not override a 30+ line sell_item()
     *
     * Arguments:
     * * selling - (Item REF) this is the item being sold
     * * value_exchanged_for - (Number) the "value", useful for a scenario where you want to remove enough items equal to the value
     * * original_typepath - (Typepath) For scenarios where a children of a parent is being sold but we want to modify the parent's product information
     */
    // tg: code/datums/components/trader/trader.dm:339
    public virtual async DmTask exchange_sold_items(obj_item selling = null, object value_exchanged_for = null, object original_typepath = null)
    {
        DmList product_info = wanted_items[original_typepath] as DmList;
        if (isstack(selling))
        {
            var the_stack = (obj_item_stack)selling;
            float actually_sold = Math.Min(Dm.num(the_stack.amount), Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]));
            await the_stack.use(actually_sold);
            product_info[TRADER_PRODUCT_INFO_QUANTITY] = Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) - actually_sold;
        }
        else
        {
            qdel(selling);
            product_info[TRADER_PRODUCT_INFO_QUANTITY] = Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) - 1;
        }
    }

    /**
     * Creates an item equal to the value set by the proc and puts it in the user's hands if possible
     * Arguments:
     * * value - A number; The amount of cash that will be on the holochip
     * * customer - Reference to a mob; The mob we put the holochip in hands of
     */
    // tg: code/datums/components/trader/trader.dm:357
    public virtual async DmTask generate_cash(object value = null, mob customer = null)
    {
        obj_item_holochip chip = Dm.@new<obj_item_holochip>(get_turf(customer), value);
        await customer.put_in_hands(chip);
    }

    ///Talk about what items are being sold/wanted by the trader and in what quantity or lore
    // tg: code/datums/components/trader/trader.dm:362
    public virtual async DmTask discuss(mob customer = null)
    {
        DmList npc_options = Dm.list(
            Dm.kv(TRADER_OPTION_LORE, radial_icons_cache[TRADER_RADIAL_LORE]),
            Dm.kv(TRADER_OPTION_SELLING, radial_icons_cache[TRADER_RADIAL_DISCUSS_SELL]),
            Dm.kv(TRADER_OPTION_BUYING, radial_icons_cache[TRADER_RADIAL_DISCUSS_BUY]));
        object pick = await show_radial_menu(customer, parent as atom, npc_options, custom_check: Dm.@new<datum_callback>(this, nameof(check_menu), customer), require_near: TRUE, tooltips: TRUE);
        if (!can_trade(customer))
            return;
        if (Dm.eq(pick, TRADER_OPTION_LORE))
        {
            var trader = (mob_living)parent;
            await trader.say(trader_data.return_trader_phrase(TRADER_LORE_PHRASE));
        }
        else if (Dm.eq(pick, TRADER_OPTION_BUYING))
            await trader_buys_what(customer);
        else if (Dm.eq(pick, TRADER_OPTION_SELLING))
            await trader_sells_what(customer);
    }

    ///Displays to the customer what the trader is willing to buy and how much until a restock happens
    // tg: code/datums/components/trader/trader.dm:381
    public virtual async DmTask trader_buys_what(mob customer = null)
    {
        if (!can_trade(customer))
            return;
        if (!Dm.truthy(length(wanted_items)))
        {
            var trader = (mob_living)parent;
            await trader.say(trader_data.return_trader_phrase(TRADER_NOT_BUYING_ANYTHING));
            return;
        }

        DmList buy_info = Dm.list(span_green(I18n.T("I'm willing to buy the following:")));

        DmList product_info;
        foreach (Type thing in Dm.each_cast<Type>(wanted_items))
        {
            product_info = wanted_items[thing] as DmList;
            object thing_name = Dm.initial(thing, (obj_item p) => p.name);
            bool infinite = Dm.eq(product_info[TRADER_PRODUCT_INFO_QUANTITY], INFINITY);
            string tern_op_result = infinite ? I18n.T("as many as I can.") : Dm.text("[]", product_info[TRADER_PRODUCT_INFO_QUANTITY]); //Coder friendly string concat
            if (Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) <= 0) //Zero demand
                Dm.append(ref buy_info, span_notice(I18n.T("&bull; [] [] for [] [][]; willing to buy [] more.", span_red(I18n.T("(DOESN'T WANT MORE)")), thing_name, product_info[TRADER_PRODUCT_INFO_PRICE], trader_data.currency_name, product_info[TRADER_PRODUCT_INFO_PRICE_MOD_DESCRIPTION], span_red(tern_op_result))));
            else
                Dm.append(ref buy_info, span_notice(I18n.T("&bull; [] for [] [][]; willing to buy []", thing_name, product_info[TRADER_PRODUCT_INFO_PRICE], trader_data.currency_name, product_info[TRADER_PRODUCT_INFO_PRICE_MOD_DESCRIPTION], span_green(tern_op_result))));
        }

        to_chat(customer, boxed_message(buy_info.Join("\n")));
    }

    ///Displays to the customer what the trader is selling and how much is in stock
    // tg: code/datums/components/trader/trader.dm:402
    public virtual async DmTask trader_sells_what(mob customer = null)
    {
        if (!can_trade(customer))
            return;
        var trader = (mob_living)parent;
        if (!Dm.truthy(length(products)))
        {
            await trader.say(trader_data.return_trader_phrase(TRADER_NOT_SELLING_ANYTHING));
            return;
        }
        DmList sell_info = Dm.list(span_green(I18n.T("I'm currently selling the following:")));
        DmList product_info;
        foreach (Type thing in Dm.each_cast<Type>(products))
        {
            product_info = products[thing] as DmList;
            object thing_name = Dm.initial(thing, (obj_item p) => p.name);
            bool infinite = Dm.eq(product_info[TRADER_PRODUCT_INFO_QUANTITY], INFINITY);
            string tern_op_result = infinite ? I18n.T("an infinite amount") : Dm.text("[]", product_info[TRADER_PRODUCT_INFO_QUANTITY]); //Coder friendly string concat
            if (Dm.num(product_info[TRADER_PRODUCT_INFO_QUANTITY]) <= 0) //Out of stock
                Dm.append(ref sell_info, span_notice(I18n.T("&bull; [] [] for [] []; [] left in stock", span_red(I18n.T("(OUT OF STOCK)")), thing_name, product_info[TRADER_PRODUCT_INFO_PRICE], trader_data.currency_name, span_red(tern_op_result))));
            else
                Dm.append(ref sell_info, span_notice(I18n.T("&bull; [] for [] []; [] left in stock", thing_name, product_info[TRADER_PRODUCT_INFO_PRICE], trader_data.currency_name, span_green(tern_op_result))));
        }
        to_chat(customer, boxed_message(sell_info.Join("\n")));
    }

    ///Sets quantity of all products to initial(quanity); this proc is currently called during initialize
    // tg: code/datums/components/trader/trader.dm:420
    public virtual void restock_products()
    {
        products = trader_data.initial_products.Copy();
    }

    ///Sets quantity of all wanted_items to initial(quanity);  this proc is currently called during initialize
    // tg: code/datums/components/trader/trader.dm:424
    public virtual void renew_item_demands()
    {
        wanted_items = trader_data.initial_wanteds.Copy();
    }

    ///Returns if the trader is conscious and its combat mode is disabled.
    // tg: code/datums/components/trader/trader.dm:428
    public virtual bool can_trade(mob customer = null)
    {
        var trader = (mob_living)parent;
        if (Dm.truthy(trader.combat_mode))
        {
            trader.balloon_alert(customer, "in combat!");
            return false;
        }
        if (Dm.truthy(trader.incapacitated))
        {
            trader.balloon_alert(customer, "indisposed!");
            return false;
        }
        return true;
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/trader/trader.dm:63  var/static/list/radial_icons_cache
    internal DmList datum_component_trader__radial_icons_cache = Dm.list();
}
