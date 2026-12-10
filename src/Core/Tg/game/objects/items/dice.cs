// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/dice.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. Every die rolls in the hand or when thrown with tg's dice sound, shows the face it landed on as its
// `<state>-<result>` overlay, says "NAT 20!" or "Ouch, bad luck.", is rigged by a microwave (all but the ebony die and the Die of
// Fate), and the special dice read their faces (the fudge die, the strange d20's eight-ball answers, the 4d d6's cube sides, the
// d00's tens); the d4 is a caltrop; the dice bags hold a set and one odd die, the hazard bag five d6 (now and then an ebony one).
// The Die of Fate (:267-444, its one-use, cursed and stealth kinds) works for ordinary humans only: a roll flares, and a second
// later one of its twenty outcomes happens to the roller. The die's result holds the number or the face it rolled, so the types
// converter types it object (Generator.Members.cs' ObjectHoldingVars). The var blocks are generated (D111).

///holding bag for dice
// tg: code/game/objects/items/dice.dm:6
public partial class obj_item_storage_dice : obj_item_storage
{
    // tg: code/game/objects/items/dice.dm:14
    public override async DmTask PopulateContents()
    {
        Dm.@new<obj_item_dice_d4>(this);
        Dm.@new<obj_item_dice_d6>(this);
        Dm.@new<obj_item_dice_d8>(this);
        Dm.@new<obj_item_dice_d10>(this);
        Dm.@new<obj_item_dice_d12>(this);
        Dm.@new<obj_item_dice_d20>(this);
        object picked = pick(Dm.list(
            typeof(obj_item_dice_d1),
            typeof(obj_item_dice_d2),
            typeof(obj_item_dice_fudge),
            typeof(obj_item_dice_d6_space),
            typeof(obj_item_dice_d00),
            typeof(obj_item_dice_eightbd20),
            typeof(obj_item_dice_fourdd6),
            typeof(obj_item_dice_d100)
        ));
        Dm.@new((Type)picked, this);
    }

    // tg: code/game/objects/items/dice.dm:33
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        user.visible_message(span_suicide(I18n.T("[] is gambling with death! It looks like [] trying to commit suicide!", user, user.p_theyre())));
        return OXYLOSS;
    }
}

// tg: code/game/objects/items/dice.dm:37
public partial class obj_item_storage_dice_hazard : obj_item_storage_dice
{
    // tg: code/game/objects/items/dice.dm:37
    public override async DmTask PopulateContents()
    {
        Dm.@new<obj_item_dice_d6>(this);
        Dm.@new<obj_item_dice_d6>(this);
        Dm.@new<obj_item_dice_d6>(this);
        for (float i = 1, i__end = 2; i <= i__end; i++)
        {
            if (prob(7))
                Dm.@new<obj_item_dice_d6_ebony>(this);
            else
                Dm.@new<obj_item_dice_d6>(this);
        }
    }
}

///this is a prototype for dice, for a real d6 use "/obj/item/dice/d6"
// tg: code/game/objects/items/dice.dm:48
public partial class obj_item_dice : obj_item
{
    // don't produce a comment if the dice has less than this many sides
    // so you don't have d1's and d4's constantly producing comments
    // tg: code/game/objects/items/dice.dm:3  #define MIN_SIDES_ALERT 5 (#undef'd at the file's end)
    private const float MIN_SIDES_ALERT = 5;

    // tg: code/game/objects/items/dice.dm:62
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (!Dm.truthy(result))
            result = roll(sides);
        update_appearance();
        return dot;
    }

    // tg: code/game/objects/items/dice.dm:68
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        diceroll(user, in_hand: TRUE);
        return null;
    }

    // tg: code/game/objects/items/dice.dm:71
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra)
    {
        mob thrown_by = throwingdatum?.get_thrower() as mob;
        if (thrown_by != null) // istype(thrown_by)
            diceroll(thrown_by);
        return base.throw_impact(hit_atom, throwingdatum, __extra);
    }

    // tg: code/game/objects/items/dice.dm:77
    public virtual object diceroll(mob user = null, float? in_hand = null)
    {
        in_hand ??= FALSE;
        object dot = null;
        result = roll(sides);
        if (rigged != DICE_NOT_RIGGED && !Dm.eq(result, rigged_value))
        {
            if (rigged == DICE_BASICALLY_RIGGED && prob(clamp(Dm.div(1, sides - 1) * 100, 25, 80)))
                result = rigged_value;
            else if (rigged == DICE_TOTALLY_RIGGED)
                result = rigged_value;
        }

        dot = result;
        playsound(this, Dm.resource("sound/items/dice_roll.ogg"), 50, TRUE);

        float fake_result = roll(sides); //Daredevil isn't as good as he used to be
        object comment = "";
        if (sides > MIN_SIDES_ALERT && Dm.eq(result, 1))  // less comment spam
            comment = I18n.T("Ouch, bad luck.");
        if (sides == 20 && Dm.eq(result, 20))
            comment = I18n.T("NAT 20!");
        update_appearance();
        result = manipulate_result(result);
        if (special_faces.len == sides)
        {
            comment = "";  // its not a number
            result = special_faces[result];
            if (!(isnum(result) && round(Dm.num(result)) == Dm.num(result))) // !ISINTEGER(result) (maths.dm:94); DM's round of a text is not the text
                comment = special_faces[result];  // should be a str now
        }

        if (Dm.truthy(in_hand)) //Dice was rolled in someone's hand
        {
            user.visible_message(
                span_notice(I18n.T("[] rolls []. It lands on []. []", user, this, result, comment)),
                span_notice(I18n.T("You roll []. It lands on []. []", this, result, comment)),
                span_hear(I18n.T("You hear [] rolling, it sounds like a [].", this, fake_result)));
        }
        else
            visible_message(span_notice(I18n.T("[] rolls to a stop, landing on []. []", this, result, comment)));

        return dot;
    }

    // tg: code/game/objects/items/dice.dm:114
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);
        Dm.append(ref dot, Dm.text("[]-[]", icon_state, result));
        return dot;
    }

    // tg: code/game/objects/items/dice.dm:118
    public override object microwave_act(obj_machinery_microwave microwave_source = null, mob microwaver = null, object randomize_pixel_offset = null)
    {
        if (Dm.truthy(microwave_riggable))
        {
            rigged = DICE_BASICALLY_RIGGED;
            rigged_value = result;
        }

        return Dm.bitor(base.microwave_act(microwave_source, microwaver, randomize_pixel_offset), COMPONENT_MICROWAVE_SUCCESS);
    }

    /// A proc to modify the displayed result. (Does not affect what the icon_state is passed.)
    // tg: code/game/objects/items/dice.dm:126
    public virtual object manipulate_result(object original = null)
    {
        return original;
    }

    // tg: code/game/objects/items/dice.dm:129
    public override async DmTask<object> suicide_act(mob_living user = null)
    {
        user.visible_message(span_suicide(I18n.T("[] is gambling with death! It looks like [] trying to commit suicide!", user, user.p_theyre())));
        return OXYLOSS;
    }
}

// tg: code/game/objects/items/dice.dm:145
public partial class obj_item_dice_d4 : obj_item_dice
{
    // tg: code/game/objects/items/dice.dm:151
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        // 1d4 damage
        Waiting.NoSleep(AddComponent(typeof(datum_component_caltrop), Dm.named("min_damage", 1), Dm.named("max_damage", 4)));
        return dot;
    }
}

// tg: code/game/objects/items/dice.dm:165
public partial class obj_item_dice_d6_space : obj_item_dice_d6
{
    // tg: code/game/objects/items/dice.dm:170
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (prob(10))
            name = I18n.T("spess cube");
        return dot;
    }
}

// tg: code/game/objects/items/dice.dm:212
public partial class obj_item_dice_d00 : obj_item_dice
{
    // tg: code/game/objects/items/dice.dm:218
    public override object manipulate_result(object original = null)
    {
        return (Dm.num(original) - 1) * 10;  // 10, 20, 30, etc
    }
}

// tg: code/game/objects/items/dice.dm:233
public partial class obj_item_dice_d100 : obj_item_dice
{
    // tg: code/game/objects/items/dice.dm:240
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_blocker)));
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/items/dice.dm:244
public partial class obj_item_dice_eightbd20 : obj_item_dice
{
    // tg: code/game/objects/items/dice.dm:251
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_blocker)));
        return base.Initialize(mapload, __extra);
    }
}

// tg: code/game/objects/items/dice.dm:255
public partial class obj_item_dice_fourdd6 : obj_item_dice
{
    // tg: code/game/objects/items/dice.dm:262
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_update_icon_blocker)));
        return base.Initialize(mapload, __extra);
    }
}

// Die of fate stuff
// tg: code/game/objects/items/dice.dm:267
public partial class obj_item_dice_d20_fate : obj_item_dice_d20
{
    // tg: code/game/objects/items/dice.dm:306
    public override object diceroll(mob user = null, float? in_hand = null)
    {
        in_hand ??= FALSE;
        if (!(roll_cd <= world.time)) // COOLDOWN_FINISHED(src, roll_cd), inline
        {
            to_chat(user, span_warning(I18n.T("Hold on, [] isn't caught up with your last roll!", this)));
            return null;
        }

        object dot = base.diceroll(user, in_hand);
        if (Dm.truthy(used))
            return dot;

        if (!ishuman(user) || user.mind == null || Dm.truthy(IS_WIZARD(user)))
        {
            to_chat(user, span_warning(I18n.T("You feel the magic of the dice is restricted to ordinary humans!")));
            return dot;
        }

        if (!Dm.truthy(reusable))
            used = TRUE;

        var selected_turf = get_turf(this) as turf;
        selected_turf.visible_message(span_userdanger(I18n.T("[] flares briefly.", this)));

        _addtimer(Dm.@new<datum_callback>(this, nameof(effect), user, dot), 1 * SECONDS, file: "code/game/objects/items/dice.dm", line: 325);
        roll_cd = world.time + 2.5f * SECONDS; // COOLDOWN_START(src, roll_cd, 2.5 SECONDS), inline
        return dot;
    }

    // tg: code/game/objects/items/dice.dm:328
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (!ishuman(user) || user.mind == null || Dm.truthy(IS_WIZARD(user)))
        {
            to_chat(user, span_warning(I18n.T("You feel the magic of the dice is restricted to ordinary humans! You should leave it alone.")));
            await user.dropItemToGround(this);
        }
    }

    // tg: code/game/objects/items/dice.dm:335
    public virtual async DmTask effect(mob_living_carbon_human user = null, object roll = null)
    {
        var selected_turf = get_turf(this) as turf;
        switch (Dm.num(roll))
        {
            case 1:
                //Dust
                selected_turf.visible_message(span_userdanger(I18n.T("[] turns to dust!", user)));
                user.investigate_log("has been dusted by a die of fate.", INVESTIGATE_DEATHS);
                await user.dust();
                break;
            case 2:
                //Death
                selected_turf.visible_message(span_userdanger(I18n.T("[] suddenly dies!", user)));
                user.investigate_log("has been killed by a die of fate.", INVESTIGATE_DEATHS);
                await user.death();
                break;
            case 3:
                //Swarm of creatures
                selected_turf.visible_message(span_userdanger(I18n.T("A swarm of creatures surrounds []!", user)));
                foreach (object direction in Dm.each(GLOB.alldirs))
                {
                    var stepped_turf = get_step(get_turf(user), Dm.num(direction)) as turf;
                    do_sparks(3, FALSE, stepped_turf);
                    Dm.@new<mob_living_basic_creature>(stepped_turf);
                }
                break;
            case 4:
                //Destroy Equipment
                selected_turf.visible_message(span_userdanger(I18n.T("Everything [] is holding and wearing disappears!", user)));
                object belongings = user.get_all_gear(NONE); //don't delete prosthetics or abstract items.
                QDEL_LIST(belongings);
                break;
            case 5:
                //Monkeying
                selected_turf.visible_message(span_userdanger(I18n.T("[] transforms into a monkey!", user)));
                user.monkeyize();
                break;
            case 6:
                //Cut speed
                selected_turf.visible_message(span_userdanger(I18n.T("[] starts moving slower!", user)));
                await user.add_movespeed_modifier(typeof(datum_movespeed_modifier_die_of_fate));
                break;
            case 7:
            {
                //Throw
                selected_turf.visible_message(span_userdanger(I18n.T("Unseen forces throw []!", user)));
                await user.Stun(60);
                await user.adjust_brute_loss(50);
                object throw_dir = pick(GLOB.cardinals);
                var throw_target = get_edge_target_turf(user, throw_dir) as atom;
                await user.throw_at(throw_target, 200, 4);
                break;
            }
            case 8:
                //Fuel tank Explosion
                selected_turf.visible_message(span_userdanger(I18n.T("An explosion bursts into existence around []!", user)));
                await explosion(get_turf(user) as atom, devastation_range: -1, light_impact_range: 2, flame_range: 2, explosion_cause: this);
                break;
            case 9:
            {
                //Cold
                var cold = Dm.@new<datum_disease_cold>();
                selected_turf.visible_message(span_userdanger(I18n.T("[] looks a little under the weather!", user)));
                await user.ForceContractDisease(cold, FALSE, TRUE);
                break;
            }
            case 10:
                //Nothing
                selected_turf.visible_message(span_userdanger(I18n.T("Nothing seems to happen.")));
                break;
            case 11:
            {
                //Cookie
                selected_turf.visible_message(span_userdanger(I18n.T("A cookie appears out of thin air!")));
                var ooh_a_cookie = Dm.@new<obj_item_food_cookie>(drop_location());
                await do_smoke(0, this, drop_location());
                ooh_a_cookie.name = I18n.T("Cookie of Fate");
                break;
            }
            case 12:
                //Healing
                selected_turf.visible_message(span_userdanger(I18n.T("[] looks very healthy!", user)));
                await user.revive(ADMIN_HEAL_ALL);
                break;
            case 13:
            {
                //Mad Dosh
                selected_turf.visible_message(span_userdanger(I18n.T("Mad dosh shoots out of []!", this)));
                var Start = get_turf(this);
                foreach (object direction in Dm.each(GLOB.alldirs))
                {
                    var dirturf = get_step(Start, Dm.num(direction));
                    if (prob(50))
                    {
                        Dm.@new<obj_item_stack_spacecash_c1000>(dirturf);
                        continue;
                    }
                    var bag_money = Dm.@new<obj_item_storage_bag_money>(dirturf);
                    float coins = Dm.num(rand(5, 50));
                    for (float i = 1; i <= coins; i++)
                        Dm.@new<obj_item_coin_gold>(bag_money);
                }
                break;
            }
            case 14:
                //Free Gun
                selected_turf.visible_message(span_userdanger(I18n.T("An impressive gun appears!")));
                await do_smoke(0, this, drop_location());
                Dm.@new<obj_item_gun_ballistic_revolver_mateba>(drop_location());
                break;
            case 15:
                //Random One-use spellbook
                selected_turf.visible_message(span_userdanger(I18n.T("A magical looking book drops to the floor!")));
                await do_smoke(0, this, drop_location());
                Dm.@new<obj_item_book_granter_action_spell_random>(drop_location());
                break;
            case 16:
            {
                //Servant & Servant Summon
                selected_turf.visible_message(span_userdanger(I18n.T("[] ripples with newfound magical power!", user)));
                var summon_servant = await Dm.new_async(typeof(datum_action_cooldown_spell_summon_mob_dice), (object)user.mind ?? user) as datum_action_cooldown_spell_summon_mob_dice;
                await summon_servant.Grant(user);
                break;
            }
            case 17:
                //Tator Kit
                selected_turf.visible_message(span_userdanger(I18n.T("A suspicious box appears!")));
                Dm.@new<obj_item_storage_box_syndicate_bundle_a>(drop_location());
                await do_smoke(0, this, drop_location());
                break;
            case 18:
                //Captain ID
                selected_turf.visible_message(span_userdanger(I18n.T("A golden identification card appears!")));
                Dm.@new<obj_item_card_id_advanced_gold_captains_spare>(drop_location());
                await do_smoke(0, this, drop_location());
                break;
            case 19:
                //Instrinct Resistance
                selected_turf.visible_message(span_userdanger(I18n.T("[] looks very robust!", user)));
                MODIFY_PHYSIOLOGY(user, BRUTE, 0.5f);
                MODIFY_PHYSIOLOGY(user, BURN, 0.5f);
                break;
            case 20:
                //Free wizard!
                selected_turf.visible_message(span_userdanger(I18n.T("Magic flows out of [] and into []!", this, user)));
                await user.mind.make_wizard();
                break;
        }
    }
}
