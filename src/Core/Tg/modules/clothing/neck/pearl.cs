// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/neck/pearl.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the black pearl necklace swaps its wearer's legs for a cerulean fish tail while they are wet and back when they
// dry (a cerulean gets a pair of legs to swap to); taking it off restores the wearer. The var blocks are generated (D111).

/*
 * an artifact which allows someone to have both legs and a cerulean tail
 * swapping to the latter only when the wearer is wet, and granting control by (un)equipping
 */
// tg: code/modules/clothing/neck/pearl.dm:5
public partial class obj_item_clothing_neck_necklace_pearl : obj_item_clothing_neck_necklace
{
    // tg: code/modules/clothing/neck/pearl.dm:27
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        if (!Dm.eq(slot, ITEM_SLOT_NECK) || !ishuman(user))
            return;

        RegisterSignal(user, SIGNAL_ADDTRAIT(TRAIT_IS_WET), nameof(on_wet));
        RegisterSignal(user, SIGNAL_REMOVETRAIT(TRAIT_IS_WET), nameof(on_dry));

        mob_living_carbon_human human = user as mob_living_carbon_human;
        await set_up(human);
        if (Dm.truthy(human.has_status_effect(typeof(datum_status_effect_fire_handler_wet_stacks))))
            on_wet(human);
        else
            on_dry(human);
    }

    // tg: code/modules/clothing/neck/pearl.dm:41
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        object dot = await base.dropped(user, silent, __extra);
        if (!ishuman(user))
            return dot;

        UnregisterSignal(user, Dm.list(SIGNAL_ADDTRAIT(TRAIT_IS_WET), SIGNAL_REMOVETRAIT(TRAIT_IS_WET)));

        await restore_owner(user as mob_living_carbon_human);
        real_tail = null;
        ephemeral_tail = null;
        ephemeral_limbs = Dm.alist(
            Dm.kv(BODY_ZONE_L_LEG, null),
            Dm.kv(BODY_ZONE_R_LEG, null));
        return dot;
    }

    /// set up our vars and spawn the fake tail or fake legs, whichever is needed
    // tg: code/modules/clothing/neck/pearl.dm:57
    public virtual async DmTask set_up(mob_living_carbon_human user = null)
    {
        if (ephemeral_tail != null || user.dna == null)
            return;

        datum_species species = user.dna.species as datum_species;
        real_tail = user.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL) as obj_item_organ;
        ephemeral_tail = Dm.@new(tail_type) as obj_item_organ;
        foreach (object zone in Dm.each(ephemeral_limbs))
        {
            ephemeral_limbs[zone] = (Dm.truthy(user.get_bodypart((string)zone)) && !istype(real_tail, typeof(obj_item_organ_tail_fish_cerulean))) ? user.get_bodypart((string)zone) : gift_leg(user, zone);
            species.bodypart_overrides[zone] = (ephemeral_limbs[zone] as datum).type;
        }
        update_healthdoll(user);
        await DmTask.CompletedTask;
    }

    /// restore our original appearance and organs/limbs. delete the fake spooky bits
    // tg: code/modules/clothing/neck/pearl.dm:69
    public virtual async DmTask restore_owner(mob_living_carbon_human user = null)
    {
        if (ephemeral_tail != null)
        {
            if (ephemeral_tail.owner != null)
            {
                await ephemeral_tail.Remove(user, TRUE);
                //extra code to prevent deletion if tail and owner broke up and tail found a new relationship
                qdel(ephemeral_tail);
            }
        }

        if (istype(real_tail, typeof(obj_item_organ_tail_fish_cerulean)))
        {
            detach_limbs(user);
            foreach (object zone in Dm.each(ephemeral_limbs))
                //ditto but legs
                qdel(ephemeral_limbs[zone]);
        }
        else
            attach_limbs(user);

        if (real_tail != null)
        {
            if (real_tail.owner == null)
                await real_tail.Insert(user, TRUE);
        }

        clear_mood_events(user);
        datum_species species = user.dna.species as datum_species;
        species.bodypart_overrides = (GLOB.species_prototypes[species.type] as datum_species).bodypart_overrides.Copy();
        await user.regenerate_icons();
        update_healthdoll(user);
    }

    /// if cerulean, or the character has one of their tails, gift a new set of legs. bcuz it wouldnt make sense to have this item useless on ceruleans
    // tg: code/modules/clothing/neck/pearl.dm:94
    public virtual object gift_leg(mob_living_carbon_human user = null, object zone = null)
    {
        float left_or_right = Dm.num(findtext(zone, "l_"));
        Type type_path;
        datum_species species = user.dna.species as datum_species;

        if (Dm.truthy(species.bodypart_overrides[zone]))
        {
            if (Dm.truthy(species.digitigrade_customization) && Dm.eq(user.dna.features[FEATURE_LEGS], DIGITIGRADE_LEGS))
            {
                type_path = Dm.truthy(left_or_right) ? typeof(obj_item_bodypart_leg_left_digitigrade) : typeof(obj_item_bodypart_leg_right_digitigrade); //:steam_happy:
                return Dm.@new(type_path, user);
            }
            else
            {
                type_path = species.bodypart_overrides[zone] as Type;
                return Dm.@new(type_path, user);
            }
        }
        else
        {
            type_path = Dm.truthy(left_or_right) ? typeof(obj_item_bodypart_leg_left) : typeof(obj_item_bodypart_leg_right);
            return Dm.@new(type_path, user);
        }
    }

    /// swap our stuff when we become wet
    // tg: code/modules/clothing/neck/pearl.dm:110
    [SignalHandler]
    public virtual void on_wet(mob_living_carbon_human user = null)
    {
        detach_limbs(user);

        if (real_tail != null)
        {
            if (user.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL) == real_tail)
            {
                Waiting.NoSleep(real_tail.Remove(user, TRUE));
                Waiting.NoSleep(real_tail.moveToNullspace());
            }
        }
        if (ephemeral_tail != null)
        {
            if (ephemeral_tail.owner == null)
                Waiting.NoSleep(ephemeral_tail.Insert(user, TRUE));
        }
        playsound(user, Dm.resource("sound/effects/magic/staff_change.ogg"), 35, TRUE);
        apply_wibbly_filters(user);
        _addtimer(Dm.@new<datum_callback>(this, nameof(remove_wibbly), user), 2 * DECISECONDS, TIMER_DELETE_ME, file: "code/modules/clothing/neck/pearl.dm", line: 124);
        clear_mood_events(user);
        obj_item_bodypart_chest tail_holder = user.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart_chest;
        if (ephemeral_tail.owner == null || tail_holder != ephemeral_tail.owner.get_bodypart(BODY_ZONE_CHEST))
            return;
        if (Dm.truthy(Dm.bitand((user.wear_suit as obj_item)?.bodyshapes_with_variations, BODYSHAPE_CERULEAN)) || Dm.truthy(Dm.bitand((user.wear_suit as obj_item)?.supports_variations_flags, CERULEAN_MASKING)))
        {
            if (tail_holder != null)
                Waiting.NoSleep(tail_holder.remove_bodypart_texture(typeof(datum_bodypart_texture_mesh)));
        }
    }

    /// swap our stuff when we become dry
    // tg: code/modules/clothing/neck/pearl.dm:133
    [SignalHandler]
    public virtual void on_dry(mob_living_carbon_human user = null)
    {
        if (ephemeral_tail != null && user.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL) == ephemeral_tail)
            Waiting.NoSleep(ephemeral_tail.Remove(user, TRUE));
        if (real_tail != null)
        {
            if (real_tail.owner == null && !Dm.@in(TRAIT_BLOCK_ATTACHING_LEGS, real_tail.organ_traits))
                Waiting.NoSleep(real_tail.Insert(user, TRUE));
            else if (istype(real_tail, typeof(obj_item_organ_tail_fish_cerulean)) && user.get_organ_slot(ORGAN_SLOT_EXTERNAL_TAIL) == real_tail)
                Waiting.NoSleep(real_tail.Remove(user, TRUE));
        }
        playsound(user, Dm.resource("sound/effects/magic/staff_change.ogg"), 35, TRUE);
        apply_wibbly_filters(user);
        _addtimer(Dm.@new<datum_callback>(this, nameof(remove_wibbly), user), 2 * DECISECONDS, TIMER_DELETE_ME, file: "code/modules/clothing/neck/pearl.dm", line: 145);
        attach_limbs(user);
        clear_mood_events(user);
    }

    /// the limb attachening
    // tg: code/modules/clothing/neck/pearl.dm:150
    public virtual void attach_limbs(mob_living_carbon_human user = null, obj_item_bodypart_leg ephemeral_limb = null)
    {
        foreach (object zone in Dm.each(ephemeral_limbs))
        {
            ephemeral_limb = ephemeral_limbs[zone] as obj_item_bodypart_leg;
            if (Dm.truthy(user.get_bodypart((string)zone)) || ephemeral_limb == null)
                continue;
            if (!Dm.truthy(ephemeral_limb.can_attach_limb(user, FALSE)))
                continue;
            if (Dm.truthy(Waiting.NoSleep(ephemeral_limb.try_attach_limb(user, TRUE))))
            {
                ephemeral_limb.update_draw_color();
                Waiting.NoSleep(ephemeral_limb.update_limb(FALSE, TRUE));
            }
        }

        Waiting.NoSleep(user.regenerate_icons());
    }

    /// the limb detachening
    // tg: code/modules/clothing/neck/pearl.dm:164
    public virtual void detach_limbs(mob_living_carbon_human user = null, obj_item_bodypart_leg ephemeral_limb = null)
    {
        foreach (object zone in Dm.each(ephemeral_limbs))
        {
            ephemeral_limb = user.get_bodypart((string)zone) as obj_item_bodypart_leg;
            if (ephemeral_limb == null)
                continue;
            Waiting.NoSleep(ephemeral_limb.drop_limb(TRUE, FALSE));
            Waiting.NoSleep(ephemeral_limb.moveToNullspace());
        }

        Waiting.NoSleep(user.regenerate_icons());
    }

    /// why are there so many
    // tg: code/modules/clothing/neck/pearl.dm:175
    public virtual void clear_mood_events(mob_living user = null)
    {
        foreach (Type mood_event in tail_moods)
            user.clear_mood_event(mood_event);
    }

    // var/static/list/tail_moods (pearl.dm:176)
    private static readonly System.Collections.Immutable.ImmutableArray<Type> tail_moods =
    [
        typeof(datum_mood_event_tail_lost),
        typeof(datum_mood_event_tail_balance_lost),
        typeof(datum_mood_event_tail_regained_wrong),
        typeof(datum_mood_event_tail_regained_species),
        typeof(datum_mood_event_tail_regained_right),
    ];

    /// so you can see your legs damage
    // tg: code/modules/clothing/neck/pearl.dm:188
    public virtual void update_healthdoll(mob user = null)
    {
        atom_movable_screen_healthdoll doll = user.hud_used?.screen_objects?[HUD_MOB_HEALTHDOLL] as atom_movable_screen_healthdoll;
        doll?.update_body_zones();
        doll?.update_appearance();
    }

    /// removes the wibbly filter
    // tg: code/modules/clothing/neck/pearl.dm:194
    public virtual void remove_wibbly(mob user = null)
    {
        if (user == null)
            return;
        remove_wibbly_filters(user);
    }
}
