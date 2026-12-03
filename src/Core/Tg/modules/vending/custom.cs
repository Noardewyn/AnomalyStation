// Translated from tgstation (snapshot 1d99bd7f): code/modules/vending/custom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the custom vendor a player links to their bank account with an ID swipe, stocks with priced items through its
// compartment and sells from at the owner's prices (the owner takes them back for free); its refill canister that carries the stock
// when the machine is taken apart, the unlinked deconstruction's self destruct, the indestructible vendor and the greed sect's
// consecrated vendor. The products are keyed by the item hash (name, price and type), not by a typepath; the window is tg's Vending
// one. The var blocks are generated.

// tg: code/modules/vending/custom.dm:5
public partial class obj_machinery_vending_custom : obj_machinery_vending
{
    ///This unique key decides how items are stacked on the UI. We separate them based on name, price & type
    // tg: code/modules/vending/custom.dm:2  #define ITEM_HASH(item) (file-local, #undef at :353)
    public static string ITEM_HASH(obj item) => Dm.str(sanitize_css_class_name(Dm.text("[][][]", item.name, (item as obj_item)?.custom_price, item.type)));

    // tg: code/modules/vending/custom.dm:23
    public override async DmTask<object> on_deconstruction(object disassembled = null)
    {
        obj_item_vending_refill_custom installed_refill = Dm.locate<obj_item_vending_refill_custom>(component_parts);

        if (linked_account != null)
        {
            //we delete the canister so players don't resell our products as their own
            Dm.remove(ref component_parts, installed_refill);
            qdel(installed_refill);

            //self destruct protocol for unauthorized destruction
            await explosion(get_turf(this), devastation_range: -1, light_impact_range: 3);

            return null;
        }

        //copy product hash keys
        installed_refill.products.Cut();
        Dm.combine(ref installed_refill.products, products);

        //move products to canister
        foreach (obj_item stored_item in Dm.each<obj_item>(Dm.sub(contents, component_parts)))
            await stored_item.forceMove(installed_refill);
        return null;
    }

    // tg: code/modules/vending/custom.dm:44
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        if (Dm.truthy(panel_open) && refill_canister != null && istype(held_item, refill_canister))
        {
            context[SCREENTIP_CONTEXT_LMB] = I18n.T("Restock vending machine");
            return CONTEXTUAL_SCREENTIP_SET;
        }

        if (isliving(user) && held_item is obj_item_card_id card_used)
        {
            if (Dm.truthy(card_used.registered_account))
            {
                if (linked_account == null)
                {
                    context[SCREENTIP_CONTEXT_LMB] = I18n.T("Link account");
                    return ITEM_INTERACT_SUCCESS;
                }
                else if (linked_account == card_used.registered_account)
                {
                    context[SCREENTIP_CONTEXT_LMB] = I18n.T("Unlink account");
                    return ITEM_INTERACT_SUCCESS;
                }
            }
        }

        return base.add_context(source, context, held_item, user);
    }

    // tg: code/modules/vending/custom.dm:61
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = await base.examine(user, __extra);
        if (linked_account != null)
            Dm.append(ref dot, span_warning(I18n.T("Machine is ID locked. Be sure to unlink before deconstructing the machine.")));
        return dot;
    }

    // tg: code/modules/vending/custom.dm:66
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);

        if (gone is not obj gone_obj)
            return dot;
        string hash_key = ITEM_HASH(gone_obj);
        if (Dm.truthy(products[hash_key]))
        {
            float new_amount = Dm.num(products[hash_key]) - 1;
            if (new_amount == 0)
            {
                Dm.remove(ref products, hash_key);
                await update_static_data_for_all_viewers();
            }
            else
                products[hash_key] = new_amount;
        }
        return dot;
    }

    ///Returns the number of products loaded in this machine
    // tg: code/modules/vending/custom.dm:79
    [DmPrivate]
    public virtual float loaded_items()
    {
        float dot = 0;
        foreach (object product_hash in Dm.each(products))
            dot += Dm.num(products[product_hash]);
        return dot;
    }

    // tg: code/modules/vending/custom.dm:87
    public override object canLoadItem(obj_item loaded_item = null, mob user = null, float? send_message = null)
    {
        send_message ??= TRUE;
        if (Dm.truthy(Dm.bitand(loaded_item.flags_1, HOLOGRAM_1)))
        {
            if (Dm.truthy(send_message))
                Waiting.NoSleep(speak(I18n.T("This vendor cannot accept nonexistent items.")));
            return FALSE;
        }
        if (isstack(loaded_item))
        {
            if (Dm.truthy(send_message))
                Waiting.NoSleep(speak(I18n.T("Loose items may cause problems, try to use it inside wrapping paper.")));
            return FALSE;
        }
        if (!Dm.truthy(loaded_item.custom_price))
        {
            if (Dm.truthy(send_message))
                Waiting.NoSleep(speak(I18n.T("Item needs to have a custom price set.")));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/modules/vending/custom.dm:102
    public override async DmTask<object> loadingAttempt(obj_item inserted_item = null, mob user = null)
    {
        if (!Dm.truthy(canLoadItem(inserted_item, user)))
            return FALSE;

        if (loaded_items() == Dm.num(max_loaded_items))
        {
            await speak(I18n.T("There are too many items in stock."));
            return FALSE;
        }

        if (!Dm.truthy(await user.transferItemToLoc(inserted_item, this)))
        {
            to_chat(user, span_warning(I18n.T("[] is stuck in your hand!", inserted_item)));
            return FALSE;
        }

        //the hash key decides how items stack in the UI. We diffrentiate them based on name & price
        string hash_key = ITEM_HASH(inserted_item);
        if (Dm.truthy(products[hash_key]))
            products[hash_key] = Dm.num(products[hash_key]) + 1;
        else
        {
            products[hash_key] = 1;
            await update_static_data_for_all_viewers();
        }
        return TRUE;
    }

    // tg: code/modules/vending/custom.dm:123
    public override async DmTask<object> RefreshParts()
    {
        // SHOULD_CALL_PARENT(FALSE)
        restock(refill_canister != null ? Dm.locate_type(refill_canister, component_parts) as obj_item_vending_refill : null);
        await DmTask.CompletedTask;
        return null;
    }

    // tg: code/modules/vending/custom.dm:128
    public override float restock(obj_item_vending_refill canister = null)
    {
        float dot = 0;
        if (canister == null) // tg runtimes on a vendor with no canister among its parts
            return dot;
        if (!Dm.truthy(canister.products?.len))
        {
            if (canister.products == null)
                canister.products = Dm.list();
            return dot;
        }

        bool update_static_data = false; // never set, as in tg: a restock that adds a new product does not refresh the open windows
        float available_load = Dm.num(max_loaded_items) - loaded_items();
        foreach (object product_hash in Dm.each(canister.products))
        {
            //get available space
            float load_count = min(Dm.num(canister.products[product_hash]), available_load);
            if (load_count == 0)
                break;
            //update canister record
            canister.products[product_hash] = Dm.num(canister.products[product_hash]) - load_count;
            if (!Dm.truthy(canister.products[product_hash]))
                Dm.remove(ref canister.products, product_hash);
            //update vendor record
            products[product_hash] = Dm.num(products[product_hash]) + load_count;
            //reduce from available space
            available_load -= load_count;

            //update product
            foreach (obj_item product in Dm.each<obj_item>(canister))
            {
                if (load_count == 0)
                    break;
                if (Dm.eq(ITEM_HASH(product), product_hash))
                {
                    dot += 1;
                    Waiting.NoSleep(product.forceMove(this));
                    load_count--;
                }
            }
        }

        if (update_static_data)
            Waiting.NoSleep(update_static_data_for_all_viewers());
        return dot;
    }

    // tg: code/modules/vending/custom.dm:164
    public override async DmTask post_restock(mob_living user = null, float restocked = 0)
    {
        if (restocked == 0)
        {
            to_chat(user, span_warning(I18n.T("There's nothing to restock!")));
            return;
        }

        to_chat(user, span_notice(I18n.T("You loaded [] items in []", restocked, this)));
        await DmTask.CompletedTask;
    }

    // tg: code/modules/vending/custom.dm:171
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        if (linked_account != null)
        {
            visible_message(
                span_warning(I18n.T("Security warning")),
                span_warning(I18n.T("Unauthorized deconstruction of vending machine is prohibited. Please read the warning alert"))
            );
            if (Dm.eq(await tgui_alert(user, I18n.T("Vending machine is ID locked.Deconstruction will result in an catrostrophic self destruct.If you are the owner of this machine please unlink your account with an ID swipe before proceeding.Still proceed?"),
                I18n.T("Vandalism protection protocol"),
                Dm.list(I18n.T("Yes"), I18n.T("No"))), I18n.T("No")))
                return ITEM_INTERACT_FAILURE;
        }

        return await base.crowbar_act(user, tool);
    }

    // tg: code/modules/vending/custom.dm:187
    public override async DmTask<object> compartmentLoadAccessCheck(mob user = null)
    {
        if (!isliving(user))
            return FALSE;
        mob_living living_user = (mob_living)user;
        obj_item_card_id id_card = living_user.get_idcard(FALSE) as obj_item_card_id;
        if (Dm.truthy(id_card?.registered_account) && id_card.registered_account == linked_account)
            return TRUE;
        await DmTask.CompletedTask;
        return FALSE;
    }

    // tg: code/modules/vending/custom.dm:196
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (isliving(user) && tool is obj_item_card_id card_used)
        {
            if (Dm.truthy(card_used.registered_account))
            {
                if (linked_account == null)
                {
                    linked_account = card_used.registered_account as datum_bank_account;
                    await speak(I18n.T("\\The [] has been linked to [].", this, card_used));
                    return ITEM_INTERACT_SUCCESS;
                }
                else if (linked_account == card_used.registered_account)
                {
                    linked_account = null;
                    await speak(I18n.T("account unlinked."));
                    return ITEM_INTERACT_SUCCESS;
                }
                else
                    to_chat(user, I18n.T("verification failed. unlinking process has been cancelled."));
            }
            return ITEM_INTERACT_FAILURE;
        }
        return await base.item_interaction(user, tool, modifiers, __extra);
    }

    // tg: code/modules/vending/custom.dm:213
    public override async DmTask<object> descformat(object input = null, mob_living user = null)
    {
        object dot = input;
        object new_slogan = reject_bad_text(await tgui_input_text(user, I18n.T("Set slogan"), I18n.T("Slogan"), "Epic", max_length: 60));
        if (!Dm.truthy(await user.can_perform_action(this, FORBID_TELEKINESIS_REACH)))
            return null;
        if (Dm.truthy(new_slogan))
        {
            Dm.append(ref slogan_list, new_slogan);
            last_slogan = world.time + rand(0, slogan_delay);
        }
        return dot;
    }

    // tg: code/modules/vending/custom.dm:222
    public override DmList collect_records_for_static_data(DmList records = null, DmList categories = null, float? premium = null)
    {
        DmList dot = Dm.list();
        if (records != product_records) //no coin or hidden stuff only product records
            return dot;

        categories["Products"] = Dm.list(Dm.kv("icon", "cart-shopping"));
        foreach (object stocked_hash in Dm.each(products))
        {
            obj_item target = null;
            foreach (obj_item stored_item in Dm.each<obj_item>(Dm.sub(contents, component_parts)))
            {
                if (Dm.eq(ITEM_HASH(stored_item), stocked_hash))
                {
                    target = stored_item;
                    break;
                }
            }

            // DEVIATION(DV846): tg draws the product from a PNG of the stored item (icon2base64(getFlatIcon(stored_item)), cached in
            // base64_cache); the server reads no .dmi and flattens no icons (D104), so the record carries the item's icon and state
            // and the client's Vending window draws tg's sprite from them, as it does for the other vendors' products (DV500)
            DmList record = Dm.list(
                Dm.kv("path", stocked_hash),
                Dm.kv("name", target?.name),
                Dm.kv("price", target?.custom_price),
                Dm.kv("category", "Products"),
                Dm.kv("ref", stocked_hash),
                Dm.kv("colorable", FALSE),
                Dm.kv("image", "")
            );
            if (target != null)
            {
                record["icon"] = Dm.text("[]", target.icon);
                record["icon_state"] = target.icon_state;
            }
            Dm.append(ref dot, Dm.list(record));
        }
        return dot;
    }

    // tg: code/modules/vending/custom.dm:251
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        if (linked_account == null)
        {
            balloon_alert(user, I18n.T("no registered owner!"));
            return FALSE;
        }
        return await base.ui_interact(user, ui, __extra);
    }

    // tg: code/modules/vending/custom.dm:257
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList dot = await base.ui_data(user) as DmList;

        object is_owner = await compartmentLoadAccessCheck(user);

        DmList stock = Dm.list();
        dot["stock"] = stock;
        foreach (object stocked_hash in Dm.each(products))
        {
            stock[stocked_hash] = Dm.list(
                Dm.kv("amount", products[stocked_hash]),
                Dm.kv("free", is_owner)
            );
        }
        return dot;
    }

    // tg: code/modules/vending/custom.dm:269
    public override async DmTask<object> vend(DmList @params = null, mob user = null, DmList greyscale_colors = null)
    {
        if (!isliving(user))
            return FALSE;
        mob_living living_user = (mob_living)user;
        obj_item dispensed_item = null;
        foreach (obj_item product in Dm.each<obj_item>(Dm.sub(contents, component_parts)))
        {
            if (Dm.eq(ITEM_HASH(product), @params["ref"]))
            {
                dispensed_item = product;
                break;
            }
        }
        // tg keeps the ref text when nothing matches and runtimes on its price below: the port stops here
        if (dispensed_item == null)
            return FALSE;

        obj_item_card_id id_card = living_user.get_idcard(TRUE) as obj_item_card_id;
        if (QDELETED(id_card))
        {
            balloon_alert(user, I18n.T("no card found!"));
            flick(icon_deny, this);
            return FALSE;
        }

        /// Charges the user if its not the owner
        datum_bank_account payee = id_card.registered_account as datum_bank_account;
        if (!Dm.truthy(await compartmentLoadAccessCheck(user)))
        {
            if (istype(id_card, typeof(obj_item_card_id_departmental_budget)))
            {
                balloon_alert(user, I18n.T("invalid payment card"));
                to_chat(user, span_warning(I18n.T("You cannot use a departmental card for this.")));
                return FALSE;
            }
            if (payee == null || !payee.has_money(dispensed_item.custom_price))
            {
                balloon_alert(user, I18n.T("insufficient funds!"));
                return FALSE;
            }
            /// Make the transaction
            // tg passes the reason as a third argument after an empty one (adjust_money(-price, , "Vending: ...")), so the buyer's
            // transaction has no reason: kept
            payee.adjust_money(Dm.neg(dispensed_item.custom_price), null);
            linked_account.adjust_money(dispensed_item.custom_price, I18n.T("Vending: [] Bought", dispensed_item));
            await linked_account.bank_card_talk(I18n.T("[] made a [] [] purchase at your custom vendor.", payee.account_holder, dispensed_item.custom_price, MONEY_SYMBOL));
            /// Log the transaction
            SSblackbox?.record_feedback("amount", "vending_spent", dispensed_item.custom_price);
            log_econ(Dm.text("[] [] were spent on [] buying a [] by [], owned by [].", dispensed_item.custom_price, MONEY_NAME, this, dispensed_item, payee.account_holder, linked_account.account_holder));
            /// Make an alert
            object @ref = REF(user);
            if (!Dm.eq(last_shopper, @ref) || Dm.num(purchase_message_cooldown) < world.time)
            {
                await speak(I18n.T("Thank you for your patronage []!", user));
                purchase_message_cooldown = world.time + 5 * SECONDS;
                last_shopper = @ref;
            }
        }

        /// Remove the item
        await use_energy(active_power_usage);
        await try_put_in_hand(dispensed_item, living_user);
        return TRUE;
    }
}

// tg: code/modules/vending/custom.dm:316
public partial class obj_item_vending_refill_custom : obj_item_vending_refill
{
    // tg: code/modules/vending/custom.dm:321
    public override object get_part_rating()
    {
        float dot = 0;
        foreach (object key in Dm.each(products))
            dot += Dm.num(products[key]);
        return dot;
    }
}

// tg: code/modules/vending/custom.dm:331
public partial class obj_machinery_vending_custom_greed : obj_machinery_vending_custom
{
    // tg: code/modules/vending/custom.dm:341
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        //starts in a state where you can move it
        Waiting.NoSleep(set_anchored(FALSE));
        set_panel_open(TRUE);
        //and references the deity
        name = I18n.T("[]'s Consecrated Vendor", GLOB.deity);
        desc = I18n.T("A vending machine created by [].", GLOB.deity);
        slogan_list = Dm.list(I18n.T("[] says: It's your divine right to buy!", GLOB.deity));
        add_filter("vending_outline", 9, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", COLOR_VERY_SOFT_YELLOW)));
        add_filter("vending_rays", 10, Dm.list(Dm.kv("type", "rays"), Dm.kv("size", 35), Dm.kv("color", COLOR_VIVID_YELLOW)));
        return dot;
    }
}
