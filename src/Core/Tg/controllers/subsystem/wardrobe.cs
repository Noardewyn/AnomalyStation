// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/wardrobe.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file but the admins' speed test (speed_test, cmp_wardrobe_performance: a debugging window).
// The wardrobe preloads the items of the job outfits, the species' organs and the preloaded storages (the belts) while players
// sit in the lobby, hands them out through provide_type, and takes back what the preference preview's dummies shed.
// DEVIATION(DV850): a world without a station map (the toy and harness worlds) does not stock it; provide_type then makes every
// item on request, as tg does for a type it does not stock.

/// This subsystem strives to make loading large amounts of select objects as smooth at execution as possible
/// It preloads a set of types to store, and caches them until requested
/// Doesn't catch everything mind, this is intentional. There's many types that expect to either
/// A: Not sit in a list for 2 hours, or B: have extra context passed into them, or for their parent to be their location
/// You should absolutely not spam this system, it will break things in new and wonderful ways
/// S close enough for government work though.
// tg: code/controllers/subsystem/wardrobe.dm:8 SUBSYSTEM_DEF(wardrobe)
[DmPath("/datum/controller/subsystem/wardrobe")]
public partial class datum_controller_subsystem_wardrobe : datum_controller_subsystem
{
    // tg: code/controllers/subsystem/wardrobe.dm:9-16
    public datum_controller_subsystem_wardrobe()
    {
        name = "Wardrobe";
        wait = 10; // This is more like a queue then anything else
        ss_flags = SS_BACKGROUND;
        runlevels = Dm.bitor(RUNLEVEL_LOBBY, RUNLEVELS_DEFAULT); // We're going to fill up our cache while players sit in the lobby
    }

    /// How much to cache outfit items
    /// Multiplier, 2 would mean cache enough items to stock 1 of each preloaded order twice, etc
    // tg: code/controllers/subsystem/wardrobe.dm:19
    public float cache_intensity = 2;
    /// How many more then the template of a type are we allowed to have before we delete applicants?
    // tg: code/controllers/subsystem/wardrobe.dm:21
    public float overflow_lienency = 2;
    /// List of type -> list(insertion callback, removal callback) callbacks for insertion/removal to use.
    /// Set in setup_callbacks, used in canonization.
    // tg: code/controllers/subsystem/wardrobe.dm:24
    public DmList initial_callbacks;
    /// Canonical list of types required to fill all preloaded stocks once.
    /// Type -> list(count, last inspection timestamp, call on insert, call on removal)
    // tg: code/controllers/subsystem/wardrobe.dm:27
    public DmList canon_minimum;
    /// List of types to load. Type -> count //(I'd do a list of lists but this needs to be refillable)
    // tg: code/controllers/subsystem/wardrobe.dm:29
    public DmList order_list;
    /// List of lists. Contains our preloaded atoms. Type -> list(last inspect time, list(instances))
    // tg: code/controllers/subsystem/wardrobe.dm:31
    public DmList preloaded_stock;
    /// The last time we inspected our stock
    // tg: code/controllers/subsystem/wardrobe.dm:33
    public float last_inspect_time = 0;
    /// How often to inspect our stock, in deciseconds
    // tg: code/controllers/subsystem/wardrobe.dm:35
    public float inspect_delay = 30 * SECONDS;
    /// What we're currently doing
    // tg: code/controllers/subsystem/wardrobe.dm:37
    public float current_task = SSWARDROBE_STOCK;
    /// How many times we've had to generate a stock item on request
    // tg: code/controllers/subsystem/wardrobe.dm:39
    public float stock_miss = 0;
    /// How many times we've successfully returned a cached item
    // tg: code/controllers/subsystem/wardrobe.dm:41
    public float stock_hit = 0;
    /// How many items would we make just by loading the master list once?
    // tg: code/controllers/subsystem/wardrobe.dm:43
    public float one_go_master = 0;
    // Hit/Miss Tracking
    // tg: code/controllers/subsystem/wardrobe.dm:45
    public DmList hit_map;
    // tg: code/controllers/subsystem/wardrobe.dm:46
    public DmList miss_map;
    // tg: code/controllers/subsystem/wardrobe.dm:48
    public static DmList recycle_blacklist => TgState.Current.datum_controller_subsystem_wardrobe__recycle_blacklist ??=
        (DmList)typecacheof(Dm.list(typeof(obj_item_mod_control_pre_equipped)));

    // tg: code/controllers/subsystem/wardrobe.dm:12, :24-46  the object-creating defaults (rules 10.2)
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        dependencies = Dm.list(
            typeof(datum_controller_subsystem_atoms),
            typeof(datum_controller_subsystem_mapping));
        initial_callbacks = Dm.list();
        canon_minimum = Dm.list();
        order_list = Dm.list();
        preloaded_stock = Dm.list();
        hit_map = Dm.list();
        miss_map = Dm.list();
    }

    // The New() that SUBSYSTEM_DEF(wardrobe) defines (__DEFINES/MC.dm:93-96), with NEW_SS_GLOBAL(SSwardrobe)
    // (__DEFINES/MC.dm:29) expanded inline (it reads src).
    // tg: code/controllers/subsystem/wardrobe.dm:8
    public override async DmTask New(params object[] __extra)
    {
        if (SSwardrobe != this)
        {
            if (SSwardrobe is datum_controller_subsystem_wardrobe)
            {
                Recover();
                qdel(SSwardrobe);
            }
            SSwardrobe = this;
        }
        PreInit();
    }

    // tg: code/controllers/subsystem/wardrobe.dm:52
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        // DEVIATION(DV850): a toy or harness world has no station and no lobby to stock the wardrobe in.
        if (SSmapping?.current_map == null)
            return SS_INIT_NO_NEED;
        setup_callbacks();
        await load_outfits();
        await load_species();
        await load_storage_contents();
        hard_refresh_queue();
        stock_hit = 0;
        stock_miss = 0;
        return SS_INIT_SUCCESS;
    }

    /// Resets the load queue to the master template, accounting for the existing stock
    // tg: code/controllers/subsystem/wardrobe.dm:63
    public virtual void hard_refresh_queue()
    {
        foreach (object type_to_queue in Dm.each(canon_minimum))
        {
            DmList master_info = canon_minimum[type_to_queue] as DmList;
            float amount_to_load = Dm.num(master_info[WARDROBE_CACHE_COUNT]) * cache_intensity;

            DmList stock_info = preloaded_stock[type_to_queue] as DmList;
            if (Dm.truthy(stock_info)) // If we already have stuff, reduce the amount we load
                amount_to_load -= Dm.length(stock_info[WARDROBE_STOCK_CONTENTS]);
            set_queue_item(type_to_queue, amount_to_load);
        }
    }

    // tg: code/controllers/subsystem/wardrobe.dm:73
    public override object stat_entry(object msg = null)
    {
        float total_provided = max(stock_hit + stock_miss, 1);
        float current_max_store = (one_go_master * cache_intensity) + (overflow_lienency * length(canon_minimum));
        msg = Dm.text("[]\n  P:[] Q:[] S:[] I:[] O:[] MAX:[]", msg, length(canon_minimum), length(order_list), length(preloaded_stock), cache_intensity, overflow_lienency, current_max_store);
        msg = Dm.text("[]\n  H:[] M:[] T:[] H/T:[]% M/T:[]%", msg, stock_hit, stock_miss, total_provided, PERCENT(stock_hit / total_provided), PERCENT(stock_miss / total_provided));
        msg = Dm.text("[]\n  ID:[] NI:[]", msg, inspect_delay, last_inspect_time + inspect_delay);
        return base.stat_entry(msg);
    }

    // tg: code/controllers/subsystem/wardrobe.dm:81
    public override async DmTask fire(float? resumed = null, params object[] __extra)
    {
        if (current_task != SSWARDROBE_INSPECT && world.time - last_inspect_time >= inspect_delay)
            current_task = SSWARDROBE_INSPECT;

        switch (current_task)
        {
            case SSWARDROBE_STOCK:
                await stock_wardrobe();
                break;
            case SSWARDROBE_INSPECT:
                await run_inspection();
                if (!Dm.eq(state, SS_RUNNING))
                    return;
                current_task = SSWARDROBE_STOCK;
                last_inspect_time = world.time;
                break;
        }
    }

    // MC_TICK_CHECK (__DEFINES/MC.dm:6), inline (rules 11.3)
    private bool mc_tick_check() =>
        Dm.truthy((world.tick_usage > datum_controller_master.current_ticklimit || !Dm.eq(state, SS_RUNNING)) ? pause() : 0);

    /// Turns the order list into actual loaded items, this is where most work is done
    // tg: code/controllers/subsystem/wardrobe.dm:95
    public virtual async DmTask stock_wardrobe()
    {
        foreach (object type_to_stock in Dm.each(order_list))
        {
            float amount_to_stock = Dm.num(order_list[type_to_stock]);
            for (int i = 1; i <= amount_to_stock; i++)
            {
                if (mc_tick_check())
                {
                    order_list[type_to_stock] = amount_to_stock - (i - 1); // Account for types we've already created
                    return;
                }
                obj_item new_member = await Dm.new_async((Type)type_to_stock) as obj_item;
                await yield_object(new_member);
            }

            Dm.remove(ref order_list, type_to_stock);
            if (mc_tick_check())
                return;
        }
    }

    /// Once every medium while, go through the current stock and make sure we don't have too much of one thing
    /// Or that we're not too low on some other stock
    /// This exists as a failsafe, so the wardrobe doesn't just end up generating too many items or accidentially running out somehow
    // tg: code/controllers/subsystem/wardrobe.dm:113
    public virtual async DmTask run_inspection()
    {
        foreach (object loaded_type in Dm.each(canon_minimum))
        {
            DmList master_info = canon_minimum[loaded_type] as DmList;
            object last_looked_at = master_info[WARDROBE_CACHE_LAST_INSPECT];
            if (Dm.eq(last_looked_at, last_inspect_time))
                continue;

            DmList stock_info = preloaded_stock[loaded_type] as DmList;
            float amount_held = 0;
            if (Dm.truthy(stock_info))
            {
                DmList held_objects = stock_info[WARDROBE_STOCK_CONTENTS] as DmList;
                amount_held = Dm.length(held_objects);
            }

            float target_stock = Dm.num(master_info[WARDROBE_CACHE_COUNT]) * cache_intensity;
            float target_delta = amount_held - target_stock;
            // If we've got too much
            if (target_delta > overflow_lienency)
            {
                unload_stock(loaded_type, target_delta - overflow_lienency);
                if (!Dm.eq(state, SS_RUNNING))
                    return;
            }

            // If we have more then we target, just don't you feel me?
            target_delta = min(target_delta, 0); //I only want negative numbers to matter here

            // If we don't have enough, queue enough to make up the remainder
            // If we have too much in the queue, cull to 0. We do this so time isn't wasted creating and destroying entries
            set_queue_item(loaded_type, abs(target_delta));

            master_info[WARDROBE_CACHE_LAST_INSPECT] = last_inspect_time;

            if (mc_tick_check())
                return;
        }
        await DmTask.CompletedTask;
    }

    /// Takes a path to get the callback owner for
    /// Returns the deepest path in our callback store that matches the input
    /// The hope is this will prevent dumb conflicts, since the furthest down is always going to be the most relevant
    // tg: code/controllers/subsystem/wardrobe.dm:151
    public virtual object get_callback_type(object to_check = null)
    {
        object longest_path = null;
        float longest_path_length = 0;
        foreach (object path in Dm.each(initial_callbacks))
        {
            if (path is Type path_type && ispath(to_check, path_type))
            {
                object stringpath = Dm.text("[]", path);
                float pathlength = Dm.length(splittext(stringpath, "/")); // We get the "depth" of the path
                if (pathlength < longest_path_length)
                    continue;
                longest_path = path;
                longest_path_length = pathlength;
            }
        }
        return longest_path;
    }

    /**
     * Canonizes the type, which means it's now managed by the subsystem, and will be created deleted and passed out to comsumers
     *
     * Arguments:
     * * type to stock - What type exactly do you want us to remember?
     *
    */
    // tg: code/controllers/subsystem/wardrobe.dm:171
    public virtual void canonize_type(object type_to_stock = null, float amount = 1)
    {
        if (!Dm.truthy(type_to_stock))
            return;
        if (!Dm.truthy(ispath(type_to_stock)))
            stack_trace(Dm.text("Non path [] attempted to canonize itself. Something's fucky", type_to_stock), "code/controllers/subsystem/wardrobe.dm", 175);
        DmList master_info = canon_minimum[type_to_stock] as DmList;
        if (!Dm.truthy(master_info))
        {
            master_info = Dm.list_n(WARDROBE_CACHE_CALL_REMOVAL);
            master_info[WARDROBE_CACHE_COUNT] = 0;
            //Decide on the appropriate callbacks to use
            object callback_type = get_callback_type(type_to_stock);
            DmList callback_info = Dm.truthy(callback_type) ? initial_callbacks[callback_type] as DmList : null;
            if (Dm.truthy(callback_info))
            {
                master_info[WARDROBE_CACHE_CALL_INSERT] = callback_info[WARDROBE_CALLBACK_INSERT];
                master_info[WARDROBE_CACHE_CALL_REMOVAL] = callback_info[WARDROBE_CALLBACK_REMOVE];
            }
            canon_minimum[type_to_stock] = master_info;
        }
        master_info[WARDROBE_CACHE_COUNT] = Dm.num(master_info[WARDROBE_CACHE_COUNT]) + amount;
        one_go_master++;
    }

    // tg: code/controllers/subsystem/wardrobe.dm:189
    public virtual void add_queue_item(object queued_type = null, float amount = 0)
    {
        float amount_held = Dm.num(order_list[queued_type] ?? 0);
        set_queue_item(queued_type, amount_held + amount);
    }

    // tg: code/controllers/subsystem/wardrobe.dm:193
    public virtual void remove_queue_item(object queued_type = null, float amount = 0)
    {
        object amount_held = order_list[queued_type];
        if (!Dm.truthy(amount_held))
            return;
        set_queue_item(queued_type, Dm.num(amount_held) - amount);
    }

    // tg: code/controllers/subsystem/wardrobe.dm:199
    public virtual void set_queue_item(object queued_type = null, float amount = 0)
    {
        DmList master_info = canon_minimum[queued_type] as DmList;
        if (!Dm.truthy(master_info))
        {
            stack_trace(Dm.text("We just tried to queue a type [[]] that's not stored in the master canon", queued_type), "code/controllers/subsystem/wardrobe.dm", 202);
            return;
        }

        float target_amount = Dm.num(master_info[WARDROBE_CACHE_COUNT]) * cache_intensity;
        DmList stock_info = preloaded_stock[queued_type] as DmList;
        if (Dm.truthy(stock_info))
            target_amount -= Dm.length(stock_info[WARDROBE_STOCK_CONTENTS]);

        amount = min(amount, target_amount); // If we're trying to set more then we need, don't!

        if (amount <= 0) // If we already have all we need, end it
        {
            Dm.remove(ref order_list, queued_type);
            return;
        }

        order_list[queued_type] = amount;
    }

    /// Take an existing object, and recycle it if we are allowed to by stashing it back into our storage
    // tg: code/controllers/subsystem/wardrobe.dm:218
    public virtual async DmTask recycle_object(obj_item @object = null)
    {
        // Don't restock blacklisted items, instead just delete them
        if (Dm.truthy(is_type_in_typecache(@object, recycle_blacklist)))
        {
            qdel(@object);
            return;
        }
        await yield_object(@object);
    }

    /// Yields an object to the wardrobe subsystem, you no longer own it after calling this proc
    // tg: code/controllers/subsystem/wardrobe.dm:226
    public virtual async DmTask yield_object(obj_item @object = null)
    {
        if (!await stash_object(@object))
            qdel(@object);
    }

    /// Take an existing object, and tries to insert it into our storage
    /// Returns TRUE if we've taken it (you no longer own it), FALSE if we have not
    // tg: code/controllers/subsystem/wardrobe.dm:232
    public virtual async DmTask<bool> stash_object(obj_item @object = null)
    {
        object object_type = @object.type;
        DmList master_info = canon_minimum[object_type] as DmList;
        // I will not permit objects you didn't reserve ahead of time
        if (!Dm.truthy(master_info))
            return false;

        float stock_target = Dm.num(master_info[WARDROBE_CACHE_COUNT]) * cache_intensity;
        float amount_held = 0;
        DmList stock_info = preloaded_stock[object_type] as DmList;
        if (Dm.truthy(stock_info))
            amount_held = Dm.length(stock_info[WARDROBE_STOCK_CONTENTS]);

        // Doublely so for things we already have too much of
        if (amount_held - stock_target >= overflow_lienency)
            return false;
        // Fuck off
        if (QDELETED(@object))
        {
            stack_trace("We tried to stash a qdeleted object, what did you do", "code/controllers/subsystem/wardrobe.dm", 251);
            return false;
        }

        if (!Dm.truthy(stock_info))
        {
            stock_info = Dm.list_n(WARDROBE_STOCK_CALL_REMOVAL);
            stock_info[WARDROBE_STOCK_CONTENTS] = Dm.list();
            stock_info[WARDROBE_STOCK_CALL_INSERT] = master_info[WARDROBE_CACHE_CALL_INSERT];
            stock_info[WARDROBE_STOCK_CALL_REMOVAL] = master_info[WARDROBE_CACHE_CALL_REMOVAL];
            preloaded_stock[object_type] = stock_info;
        }

        if (@object.loc != null)
            await @object.moveToNullspace();
        datum_callback do_on_insert = stock_info[WARDROBE_STOCK_CALL_INSERT] as datum_callback;
        if (do_on_insert != null)
        {
            do_on_insert.@object = @object;
            await do_on_insert.Invoke();
            do_on_insert.@object = null;
        }

        Dm.append(stock_info[WARDROBE_STOCK_CONTENTS] as DmList, @object);
        return true;
    }

    // tg: code/controllers/subsystem/wardrobe.dm:270
    public virtual async DmTask<object> provide_type(Type requested_type = null, atom location = null)
    {
        atom_movable requested_object = null;
        if (!Dm.truthy(canon_minimum[requested_type]))
            return await Dm.new_async(requested_type, location);

        DmList stock_info = preloaded_stock[requested_type] as DmList;
        if (!Dm.truthy(stock_info))
        {
            stock_miss++;
            Dm.inc_at(miss_map, requested_type);
            requested_object = await Dm.new_async(requested_type, location) as atom_movable;
            return requested_object;
        }

        DmList contents = stock_info[WARDROBE_STOCK_CONTENTS] as DmList;
        int contents_length = (int)Dm.length(contents);
        requested_object = contents[contents_length] as atom_movable;
        contents.len--;

        if (QDELETED(requested_object))
        {
            stack_trace(Dm.text("We somehow ended up with a qdeleted or null object in SSwardrobe's stock. Something's weird, likely to do with reinsertion. Typepath of []", requested_type), "code/controllers/subsystem/wardrobe.dm", 288);
            stock_miss++;
            requested_object = await Dm.new_async(requested_type, location) as atom_movable;
            return requested_object;
        }

        if (location != null)
            await requested_object.forceMove(location);

        datum_callback do_on_removal = stock_info[WARDROBE_STOCK_CALL_REMOVAL] as datum_callback;
        if (do_on_removal != null)
        {
            do_on_removal.@object = requested_object;
            await do_on_removal.Invoke();
            do_on_removal.@object = null;
        }

        stock_hit++;
        Dm.inc_at(hit_map, requested_type);
        add_queue_item(requested_type, 1); // Requeue the item, under the assumption we'll never see it again
        if (contents_length - 1 == 0)
            Dm.remove(ref preloaded_stock, requested_type);

        return requested_object;
    }

    /// Unloads an amount of some type we have in stock
    /// Private function, for internal use only
    // tg: code/controllers/subsystem/wardrobe.dm:311
    public virtual void unload_stock(object unload_type = null, float amount = 0, float force = FALSE)
    {
        DmList stock_info = preloaded_stock[unload_type] as DmList;
        if (!Dm.truthy(stock_info))
            return;

        DmList unload_from = stock_info[WARDROBE_STOCK_CONTENTS] as DmList;
        float to_unload = min(amount, Dm.length(unload_from));
        for (int i = 1; i <= to_unload; i++)
        {
            object nuke = unload_from[unload_from.len];
            unload_from.len--;
            qdel(nuke);
            if (!Dm.truthy(force) && mc_tick_check() && Dm.truthy(Dm.length(unload_from)))
                return;
        }

        if (!Dm.truthy(Dm.length(stock_info[WARDROBE_STOCK_CONTENTS])))
            Dm.remove(ref preloaded_stock, unload_type);
    }

    // tg: code/controllers/subsystem/wardrobe.dm:327  speed_test (and /proc/cmp_wardrobe_performance, :392): an admin's
    // debugging measure of the wardrobe's costs shown in a browse() window; not translated (a row of not-translated.md).

    /// Stocks the wardrobe to stock_to items, no more no less
    /// Only usable for testing, will not work well in production as it'll likely just get run over by other code
    // tg: code/controllers/subsystem/wardrobe.dm:403
    public virtual async DmTask force_stock_wardrobe(float stock_to = 0)
    {
        foreach (object loaded_type in Dm.each(canon_minimum))
        {
            DmList stock_info = preloaded_stock[loaded_type] as DmList;
            float amount_held = 0;
            if (Dm.truthy(stock_info))
                amount_held = Dm.length(stock_info[WARDROBE_STOCK_CONTENTS]);

            float target_delta = amount_held - stock_to;

            // If we've got anything over the line, cut it back down
            if (target_delta > 0)
            {
                unload_stock(loaded_type, target_delta, force: TRUE);
                continue;
            }
            // If we have more then we target, just don't you feel me?
            else if (target_delta == 0)
                continue;

            // If we don't have enough, queue enough to make up the remainder
            for (int i = 1; i <= abs(target_delta); i++)
                await yield_object(await Dm.new_async((Type)loaded_type) as obj_item);
        }
    }

    /// Sets up insertion and removal callbacks by typepath
    /// We will always use the deepest path. So /obj/item/blade/knife superceeds the entries of /obj/item and /obj/item/blade
    /// Mind this
    // tg: code/controllers/subsystem/wardrobe.dm:428
    public virtual void setup_callbacks()
    {
        DmList play_with = Dm.list_n(WARDROBE_CALLBACK_REMOVE); // Turns out there's a global list of pdas. Let's work around that yeah?

        play_with = Dm.list_n(WARDROBE_CALLBACK_REMOVE); // Don't want organs rotting on the job
        play_with[WARDROBE_CALLBACK_INSERT] = Dm.@new<datum_callback>(null, nameof(obj_item_organ.enter_wardrobe));
        play_with[WARDROBE_CALLBACK_REMOVE] = Dm.@new<datum_callback>(null, nameof(obj_item_organ.exit_wardrobe));
        initial_callbacks[typeof(obj_item_organ)] = play_with;

        play_with = Dm.list_n(WARDROBE_CALLBACK_REMOVE);
        play_with[WARDROBE_CALLBACK_REMOVE] = Dm.@new<datum_callback>(null, nameof(obj_item_storage_box_survival.apply_overrides));
        initial_callbacks[typeof(obj_item_storage_box_survival)] = play_with;
    }

    // tg: code/controllers/subsystem/wardrobe.dm:441
    public virtual async DmTask load_outfits()
    {
        foreach (Type to_stock in Dm.each_cast<Type>(subtypesof(typeof(datum_outfit))))
        {
            if (!Dm.truthy(Dm.initial(to_stock, (datum_outfit p) => p.preload))) // Clearly not interested
                continue;
            datum_outfit hang_up = await Dm.new_async(to_stock) as datum_outfit;
            foreach (object outfit_item in Dm.each(hang_up.get_types_to_preload()))
                canonize_type(outfit_item);
            CHECK_TICK();
        }
    }

    // tg: code/controllers/subsystem/wardrobe.dm:450
    public virtual async DmTask load_species()
    {
        foreach (Type to_record in Dm.each_cast<Type>(subtypesof(typeof(datum_species))))
        {
            if (!Dm.truthy(Dm.initial(to_record, (datum_species p) => p.preload)))
                continue;
            datum_species fossil_record = await Dm.new_async(to_record) as datum_species;
            foreach (object species_request in Dm.each(fossil_record.get_types_to_preload()))
            {
                // Store 5 of each species, since that seems on par with 1 of each outfit
                canonize_type(species_request, 5);
            }
            CHECK_TICK();
        }
    }

    // tg: code/controllers/subsystem/wardrobe.dm:461
    public virtual async DmTask load_storage_contents()
    {
        foreach (Type crate in Dm.each_cast<Type>(subtypesof(typeof(obj_item_storage))))
        {
            if (!Dm.truthy(Dm.initial(crate, (obj_item_storage p) => p.preload)))
                continue;
            obj_item_storage another_crate = await Dm.new_async(crate) as obj_item_storage;
            //Unlike other uses, I really don't want people being lazy with this one.
            DmList somehow_more_boxes = another_crate.get_types_to_preload() as DmList;
            if (!Dm.truthy(Dm.length(somehow_more_boxes)))
                stack_trace(Dm.text("You appear to have set preload to true on [] without defining get_types_to_preload. Please be more strict about your scope, this stuff is spooky", crate), "code/controllers/subsystem/wardrobe.dm", 472);
            foreach (object a_really_small_box in Dm.each(somehow_more_boxes))
                canonize_type(a_really_small_box);
            qdel(another_crate);
        }
    }
}

public sealed partial class TgState
{
    // tg: code/controllers/subsystem/wardrobe.dm:8  SUBSYSTEM_DEF(wardrobe): GLOBAL_REAL(SSwardrobe, /datum/controller/subsystem/wardrobe)
    internal datum_controller_subsystem_wardrobe SSwardrobe;
    internal DmList datum_controller_subsystem_wardrobe__recycle_blacklist;
}

public static partial class GlobalProcs
{
    public static ref datum_controller_subsystem_wardrobe SSwardrobe => ref TgState.Current.SSwardrobe;
}
