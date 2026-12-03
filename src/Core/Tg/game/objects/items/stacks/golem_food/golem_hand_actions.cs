// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/stacks/golem_food/golem_hand_actions.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the hand items a golem gets from eating gibtonite (a fist that launches the primed ore) and bluespace crystals
// (a knot that teleports the golem near where it points). The var blocks are generated.

/// Lets you hold a gibtonite ore in one hand and shoot it like a gun
// tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:8
public partial class obj_item_gibtonite_hand : obj_item
{
    /// How long can you hold onto gibtonite before you need to let it go?
    private const float GIBTONITE_GOLEM_HOLD_TIME = 2 * MINUTES; // tg: golem_hand_actions.dm:2

    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:21
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var held = Dm.arg(__extra, 0) as obj_item_gibtonite;
        object dot = base.Initialize(mapload);
        if (held == null)
            return INITIALIZE_HINT_QDEL;
        ADD_TRAIT(this, TRAIT_NODROP, HAND_REPLACEMENT_TRAIT);
        held_gibtonite = held;
        Waiting.NoSleep(held.forceMove(this));
        _addtimer(Dm.@new<datum_callback>(this, nameof(release_gibtonite)), GIBTONITE_GOLEM_HOLD_TIME, TIMER_DELETE_ME, file: "code/game/objects/items/stacks/golem_food/golem_hand_actions.dm", line: 28);
        return dot;
    }

    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:30
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        return await ranged_interact_with_atom(interacting_with, user, modifiers);
    }

    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:33
    public override async DmTask<object> ranged_interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (held_gibtonite == null)
        {
            to_chat(user, span_warning(I18n.T("[] fizzles, it was a dud!", this)));
            qdel(this);
            return ITEM_INTERACT_BLOCKING;
        }

        playsound(this, Dm.resource("sound/items/weapons/sonic_jackhammer.ogg"), 50, TRUE);
        obj_item_gibtonite bomb = held_gibtonite;
        await bomb.forceMove(get_turf(this));
        bomb.det_time = 2 * SECONDS;
        bomb.GibtoniteReaction(user, Dm.text("A [] has targeted [] with a thrown and primed", this, interacting_with));
        held_gibtonite = null;
        Waiting.Detach(bomb.throw_at(interacting_with, range: 10, speed: 3, thrower: user));
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    /// Called when you can't hold it in any longer and just drop it on the ground
    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:47
    public virtual void release_gibtonite()
    {
        obj_item_gibtonite bomb = held_gibtonite;
        Waiting.NoSleep(bomb.forceMove(get_turf(this)));
        bomb.GibtoniteReaction(isliving(loc) ? loc as mob : null, Dm.text("A [] has dropped and primed a", this));
        held_gibtonite = null;
        qdel(this);
    }

    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:54
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref held_gibtonite);
        return base.Destroy(force);
    }
}

/// Point at a target and teleport somewhere vaguely close to it
// tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:60
public partial class obj_item_bluespace_finger : obj_item
{
    /// ID for a filter we apply so we can remove it again
    private const string BLUESPACE_GLOW_FILTER = "bluespace_glow_filter"; // tg: golem_hand_actions.dm:4

    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:75
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        return await ranged_interact_with_atom(interacting_with, user, modifiers);
    }

    // tg: code/game/objects/items/stacks/golem_food/golem_hand_actions.dm:78
    public override async DmTask<object> ranged_interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        turf target_turf = get_turf(interacting_with);
        if (Dm.num(get_dist(target_turf, get_turf(this))) > Dm.num(teleport_range))
        {
            balloon_alert(user, I18n.T("too far!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(await target_turf.is_blocked_turf(exclude_mobs: TRUE)))
        {
            balloon_alert(user, I18n.T("no room!"));
            return ITEM_INTERACT_BLOCKING;
        }

        var landing_indicator = Dm.@new<obj_effect_temp_visual_teleport_golem>(target_turf);
        user.add_filter(BLUESPACE_GLOW_FILTER, 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", COLOR_BRIGHT_BLUE), Dm.kv("alpha", 0), Dm.kv("size", 1)));
        object filter = user.get_filter(BLUESPACE_GLOW_FILTER);
        Dm.animate(filter, Dm.named("alpha", 200), Dm.named("time", 0.5f * SECONDS), Dm.named("loop", -1));
        Dm.animate(Dm.named("alpha", 0), Dm.named("time", 0.5f * SECONDS));

        object did_teleport = await do_after(user, delay: teleport_time, target: this, interaction_key: REF(this));
        qdel(landing_indicator);
        user.remove_filter(BLUESPACE_GLOW_FILTER);
        if (!Dm.truthy(did_teleport))
            return ITEM_INTERACT_BLOCKING;

        DmList valid_landing_tiles = Dm.list(target_turf);
        foreach (turf potential_landing in Dm.each<turf>(oview(teleport_vary, target_turf)))
        {
            if (Dm.truthy(await potential_landing.is_blocked_turf(exclude_mobs: TRUE)))
                continue;
            valid_landing_tiles.Add(potential_landing);
        }
        var final_destination = pick(valid_landing_tiles) as turf;
        foreach (mob_living telefrag in Dm.each<mob_living>(final_destination))
            await telefrag.Knockdown(2 * SECONDS);
        await do_teleport(user, final_destination, asoundin: Dm.resource("sound/effects/phasein.ogg"), no_effects: TRUE);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }
}
