// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/granters/magic/_spell_granter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Immutable;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the spell granter base, the random granter and the true random granter.

// tg: code/game/objects/items/granters/magic/_spell_granter.dm:1
public partial class obj_item_book_granter_action_spell : obj_item_book_granter_action
{
    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:3
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        RegisterSignal(this, COMSIG_ITEM_MAGICALLY_CHARGED, nameof(on_magic_charge));
        return dot;
    }

    /**
     * Signal proc for [COMSIG_ITEM_MAGICALLY_CHARGED]
     *
     * Refreshes uses on our spell granter, or make it quicker to read if it's already infinite use
     */
    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:12
    [SignalHandler]
    public virtual object on_magic_charge(datum source = null, datum_action_cooldown_spell spell = null, mob_living caster = null)
    {
        // What're the odds someone uses 2000 uses of an infinite use book?
        if (uses >= INFINITY - 2000)
        {
            to_chat(caster, span_notice(I18n.T("This book is infinite use and can't be recharged, yet the magic has improved it somehow...")));
            pages_to_mastery = Dm.max(pages_to_mastery - 1, 1);
            return Dm.bitor(COMPONENT_ITEM_CHARGED, COMPONENT_ITEM_BURNT_OUT);
        }

        if (prob(80))
        {
            Waiting.NoSleep(caster.dropItemToGround(this, TRUE));
            visible_message(span_warning(I18n.T("[] catches fire and burns to ash!", this)));
            Dm.@new<obj_effect_decal_cleanable_ash>(drop_location());
            qdel(this);
            return COMPONENT_ITEM_BURNT_OUT;
        }

        uses++;
        return COMPONENT_ITEM_CHARGED;
    }

    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:32
    public override object can_learn(mob_living user = null)
    {
        if (granted_action == null)
            throw Dm.CRASH(Dm.text("Someone attempted to learn [], which did not have a spell set.", type), "code/game/objects/items/granters/magic/_spell_granter.dm", 34);
        if (Dm.locate_type(granted_action, user.actions) != null)
        {
            if (HAS_MIND_TRAIT(user, TRAIT_MAGICALLY_GIFTED))
                to_chat(user, span_warning(I18n.T("You're already far more versed in the spell [] than this flimsy how-to book can provide!", action_name)));
            else
                to_chat(user, span_warning(I18n.T("You've already know the spell []!", action_name)));
            return FALSE;
        }
        return TRUE;
    }

    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:44
    public override async DmTask<object> on_reading_start(mob_living user = null)
    {
        to_chat(user, span_notice(I18n.T("You start reading about casting []...", action_name)));
        return TRUE;
    }

    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:48
    public override async DmTask on_reading_finished(mob_living user = null)
    {
        to_chat(user, span_notice(I18n.T("You feel like you've experienced enough to cast []!", action_name)));
        datum_action_cooldown_spell new_spell = await Dm.new_async(granted_action, (object)user.mind ?? user) as datum_action_cooldown_spell;
        await new_spell.Grant(user);
        user.log_message(Dm.text("learned the spell [] ([])", action_name, new_spell), LOG_ATTACK, color: "orange");
        if (uses <= 0)
            user.visible_message(span_warning(I18n.T("[] glows dark for a second!", this)));
    }

    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:56
    public override async DmTask recoil(mob_living user = null)
    {
        user.visible_message(span_warning(I18n.T("[] glows in a black light!", this)));
    }
}

/// Simple granter that's replaced with a random spell granter on Initialize.
// tg: code/game/objects/items/granters/magic/_spell_granter.dm:60
public partial class obj_item_book_granter_action_spell_random : obj_item_book_granter_action_spell
{
    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:63
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        base.Initialize(mapload, __extra);
        object banned_spells = Dm.add(Dm.list(typeof(obj_item_book_granter_action_spell_true_random)), typesof(typeof(obj_item_book_granter_action_spell_mime)));

        // tg's pick can take this granter itself, which then picks again where it lands.
        var real_type = pick(Dm.sub(subtypesof(typeof(obj_item_book_granter_action_spell)), banned_spells)) as Type;
        Dm.@new(real_type, loc);

        return INITIALIZE_HINT_QDEL;
    }
}

/// A more volatile granter that can potentially have any spell within. Use wisely.
// tg: code/game/objects/items/granters/magic/_spell_granter.dm:75
public partial class obj_item_book_granter_action_spell_true_random : obj_item_book_granter_action_spell
{
    /// A list of schools we probably shouldn't grab, for various reasons
    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:79
    private static readonly ImmutableArray<string> blacklisted_schools = ImmutableArray.Create(SCHOOL_UNSET, SCHOOL_HOLY, SCHOOL_MIME);

    // tg: code/game/objects/items/granters/magic/_spell_granter.dm:81
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        // tg keeps the list in a static var; it is built per book here, which keeps it per world.
        DmList spell_options = subtypesof(typeof(datum_action_cooldown_spell));
        foreach (Type spell in Dm.each<Type>(spell_options))
        {
            if (blacklisted_schools.Contains(Dm.initial(spell, (datum_action_cooldown_spell p) => p.school) as string))
                Dm.remove(spell_options, spell);
            if (Dm.eq(Dm.initial(spell, (datum_action_cooldown_spell p) => p.name), "Spell")) // Abstract types
                Dm.remove(spell_options, spell);
            // DEVIATION(DV1110): a spell whose own code is not ported yet (the antagonists still to come) is not offered.
            else if (spell.IsDefined(typeof(DmInertAttribute), inherit: false))
                Dm.remove(spell_options, spell);
        }

        granted_action = pick(spell_options) as Type;
        action_name = LOWER_TEXT(Dm.initial(granted_action, (datum_action_cooldown_spell p) => p.name));
        return dot;
    }
}

// tg: code/game/objects/items/granters/magic/summon_cheese.dm:1
public partial class obj_item_book_granter_action_spell_summon_cheese : obj_item_book_granter_action_spell
{
    // tg: code/game/objects/items/granters/magic/summon_cheese.dm:23
    public override async DmTask recoil(mob_living user = null)
    {
        to_chat(user, span_warning(I18n.T("\\The [] turns into a wedge of cheese!", this)));
        var book_cheese = Dm.@new<obj_item_food_cheese_wedge>();
        await user.temporarilyRemoveItemFromInventory(this, force: TRUE);
        await user.put_in_hands(book_cheese);
        qdel(this);
    }
}
