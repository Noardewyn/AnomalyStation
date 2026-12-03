// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/curse_of_hunger.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the curse of hunger, an item that sticks to its wearer, makes them clumsy and peaceful, eats the food it carries
// or the wearer has on them, bites the wearer when there is none, and lets go when poisoned food has made it sick enough. The
// living duffel bag carries it; the fantasy affix "of hunger" (fantasy/suffixes.dm) waits for the fantasy component. The var
// block is generated (D111).

/**
 * curse of hunger component; for very hungry items.
 *
 * Used as a rpgloot suffix and wizard spell!
 */
// tg: code/datums/components/curse_of_hunger.dm:11
public partial class datum_component_curse_of_hunger : datum_component
{
    ///the point where you can notice the item is hungry on examine.
    // tg: code/datums/components/curse_of_hunger.dm:2  #define HUNGER_THRESHOLD_WARNING 25
    public const int HUNGER_THRESHOLD_WARNING = 25;
    ///the point where the item has a chance to eat something on every tick. possibly you!
    // tg: code/datums/components/curse_of_hunger.dm:4  #define HUNGER_THRESHOLD_TRY_EATING 50
    public const int HUNGER_THRESHOLD_TRY_EATING = 50;

    // tg: code/datums/components/curse_of_hunger.dm:23
    [DmParams("add_dropdel", "max_health")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object add_dropdel = Dm.arg(__extra, 0) ?? FALSE;
        object max_health = Dm.arg(__extra, 1) ?? 2;
        object dot = await base.Initialize(__extra);
        if (!isitem(parent))
            return COMPONENT_INCOMPATIBLE;
        this.add_dropdel = add_dropdel;
        this.max_health = Dm.num(max_health);
        this.current_health = Dm.num(max_health);
        return dot;
    }

    // tg: code/datums/components/curse_of_hunger.dm:31
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        obj_item cursed_item = (obj_item)parent;
        RegisterSignal(cursed_item, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignal(cursed_item, COMSIG_ITEM_EQUIPPED, nameof(on_equip));
    }

    // tg: code/datums/components/curse_of_hunger.dm:37
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, Dm.list(
            COMSIG_ATOM_EXAMINE,
            COMSIG_ITEM_EQUIPPED,
            COMSIG_ITEM_DROPPED));
    }

    ///signal called on parent being examined
    // tg: code/datums/components/curse_of_hunger.dm:46
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        if (!Dm.truthy(awakened))
            return; //we should not reveal we are cursed until equipped
        if (current_health < max_health)
            examine_list.Add(span_notice(I18n.T("[] looks sick from something it ate.", parent)));
        if (hunger > HUNGER_THRESHOLD_WARNING)
            examine_list.Add(span_danger(I18n.T("[] hungers for something to eat...", parent)));
    }

    ///signal called from equipping parent
    // tg: code/datums/components/curse_of_hunger.dm:56
    [SignalHandler]
    public virtual void on_equip(datum source = null, mob equipper = null, object slot = null)
    {
        obj_item at_least_item = (obj_item)parent;
        // Items with no slot flags curse on pickup (because hand slot)
        if (Dm.truthy(at_least_item.slot_flags) && !Dm.truthy(Dm.bitand(at_least_item.slot_flags, slot)))
            return;
        the_curse_begins(equipper);
    }

    ///signal called from dropping parent
    // tg: code/datums/components/curse_of_hunger.dm:65
    [SignalHandler]
    public virtual void on_drop(datum source = null, mob dropper = null)
    {
        Waiting.NoSleep(the_curse_ends(dropper));
    }

    // tg: code/datums/components/curse_of_hunger.dm:70
    public virtual void the_curse_begins(mob cursed)
    {
        obj_item cursed_item = (obj_item)parent;
        awakened = TRUE;
        START_PROCESSING(SSobj, this);
        ADD_TRAIT(cursed_item, TRAIT_NODROP, CURSED_ITEM_TRAIT(cursed_item.type));
        cursed.add_traits(Dm.list(TRAIT_CLUMSY, TRAIT_PACIFISM), CURSED_ITEM_TRAIT(cursed_item.type));
        if (Dm.truthy(add_dropdel))
            cursed_item.item_flags = Dm.num(Dm.bitor(cursed_item.item_flags, DROPDEL));

        RegisterSignal(cursed_item, COMSIG_ITEM_DROPPED, nameof(on_drop));
    }

    // tg: code/datums/components/curse_of_hunger.dm:81
    public virtual async DmTask the_curse_ends(mob uncursed)
    {
        obj_item cursed_item = (obj_item)parent;
        STOP_PROCESSING(SSobj, this);
        REMOVE_TRAIT(cursed_item, TRAIT_NODROP, CURSED_ITEM_TRAIT(cursed_item.type));
        uncursed.remove_traits(Dm.list(TRAIT_CLUMSY, TRAIT_PACIFISM), CURSED_ITEM_TRAIT(cursed_item.type));
        //remove either one of the signals that could have called this proc
        UnregisterSignal(cursed_item, COMSIG_ITEM_DROPPED);

        turf vomit_turf = get_turf(cursed_item);
        playsound(vomit_turf, Dm.resource("sound/effects/splat.ogg"), 50, TRUE);
        Dm.@new<obj_effect_decal_cleanable_vomit>(vomit_turf);

        await uncursed.dropItemToGround(cursed_item, force: TRUE);
        if (!QDELING(cursed_item)) //gives a head start for the person to get away from the cursed item before it begins hunting again!
            _addtimer(Dm.@new<datum_callback>(this, nameof(seek_new_target)), 10 * SECONDS, file: "code/datums/components/curse_of_hunger.dm", line: 96);
    }

    ///proc called after a timer to awaken the AI in the cursed item if it doesn't have a target already.
    // tg: code/datums/components/curse_of_hunger.dm:98
    public virtual async DmTask seek_new_target()
    {
        obj_item cursed_item = (obj_item)parent;
        if (iscarbon(cursed_item.loc))
            return;
        else if (!isturf(cursed_item.loc))
            await cursed_item.forceMove(get_turf(cursed_item));
        //only taking the most reasonable slot is fine since it unequips what is there to equip itself.
        // tg reads the item's slot_equipment_priority, which most items leave null; only a curse that is not dropdel (the
        // fantasy affix's) gets here, the living duffel bag is deleted when it lets go.
        await cursed_item.AddElement(typeof(datum_element_cursed), cursed_item.slot_equipment_priority[1]);
        cursed_item.visible_message(span_warning(I18n.T("[] begins to move on [] own...", cursed_item, cursed_item.p_their())));
    }

    // tg: code/datums/components/curse_of_hunger.dm:109
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        obj_item cursed_item = (obj_item)parent;
        mob_living_carbon cursed = cursed_item.loc as mob_living_carbon;
        ///check hp
        if (current_health <= 0)
        {
            Waiting.NoSleep(the_curse_ends(cursed));
            return null;
        }

        hunger += Dm.num(seconds_per_tick);
        if ((hunger <= HUNGER_THRESHOLD_TRY_EATING) || prob(80))
            return null;

        playsound(cursed_item, Dm.resource("sound/items/eatfood.ogg"), 20, TRUE);
        hunger = 0;

        //check hungry enough to eat something!
        foreach (obj_item food in Dm.each<obj_item>(Dm.add(cursed_item.contents, cursed.contents)))
        {
            if (!IS_EDIBLE(food))
                continue;
            Waiting.NoSleep(food.forceMove(cursed.loc));
            ///poisoned food damages it
            if (Dm.locate<datum_reagent_toxin>((food.reagents as datum_reagents).reagent_list) != null)
            {
                object sick_word = pick("queasy", "sick", "iffy", "unwell");
                cursed.visible_message(
                    span_notice(I18n.T("[] eats something from [], and looks [] afterwards!", cursed_item, cursed, sick_word)),
                    span_notice(I18n.T("[] eats your [] to sate [] hunger, and looks [] afterwards!", cursed_item, food.name, cursed_item.p_their(), sick_word)));
                current_health--;
            }
            else
            {
                cursed.visible_message(
                    span_warning(I18n.T("[] eats something from [] to sate [] hunger.", cursed_item, cursed, cursed_item.p_their())),
                    span_warning(I18n.T("[] eats your [] to sate [] hunger.", cursed_item, food.name, cursed_item.p_their())));
            }
            Waiting.NoSleep(cursed.temporarilyRemoveItemFromInventory(food, force: TRUE));
            qdel(food);
            return null;
        }

        ///no food found, but you're dead: it bites you slightly, and doesn't regain health.
        if (Dm.eq(cursed.stat, DEAD))
        {
            cursed.visible_message(span_danger(I18n.T("[] nibbles on [].", cursed_item, cursed)), span_userdanger(I18n.T("[] nibbles on you!", cursed_item)));
            Waiting.NoSleep(cursed.apply_damage(10, BRUTE, BODY_ZONE_CHEST));
            return null;
        }

        ///no food found: it bites you and regains some health.
        cursed.visible_message(span_danger(I18n.T("[] bites []!", cursed_item, cursed)), span_userdanger(I18n.T("[] bites you to sate [] hunger!", cursed_item, cursed_item.p_their())));
        Waiting.NoSleep(cursed.apply_damage(60, BRUTE, BODY_ZONE_CHEST, wound_bonus: -20, exposed_wound_bonus: 20));
        current_health = min(current_health + 1, max_health);
        return null;
    }
}
