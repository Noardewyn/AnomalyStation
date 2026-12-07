// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/frog_statue.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/game/objects/items/frog_statue.dm:6
public partial class obj_item_frog_statue : obj_item
{
    // tg: code/game/objects/items/frog_statue.dm:17
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(await base.attack_self(user, modifiers, __extra)))
            return TRUE;
        if (summon_cooldown > Dm.world.time)
        {
            user.balloon_alert(user, I18n.T("recharging!"));
            return TRUE;
        }
        summon_cooldown = Dm.world.time + 300;
        if (contained_frog == null)
            user.balloon_alert(user, I18n.T("no frog linked!"));
        else if (contained_frog.loc == this)
            await release_frog(user);
        else
            recall_frog(user);
        return TRUE;
    }

    // tg: code/game/objects/items/frog_statue.dm:37
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        var dot = await base.examine(user, __extra);
        if (!Dm.truthy(IS_WIZARD(user)))
            return dot;
        if (contained_frog == null)
            Dm.append(ref dot, span_notice(I18n.T("There are currently no frogs linked to this statue!")));
        else
            Dm.append(ref dot, span_notice(I18n.T("Using it will [] the beast!", Dm.@in(contained_frog, contents) ? I18n.T("release") : I18n.T("recall"))));
        return dot;
    }

    ///resummon the frog into its home
    // tg: code/game/objects/items/frog_statue.dm:47
    public virtual void recall_frog(mob user)
    {
        playsound(this, Dm.resource("sound/items/frog_statue_release.ogg"), 20);
        user.Beam(contained_frog, icon_state: "lichbeam", time: 30);
        Dm.animate(contained_frog, Dm.named("transform", Dm.matrix().Scale(0.3f, 0.3f)), Dm.named("time", 30));
        _addtimer(Dm.@new<datum_callback>(contained_frog, nameof(forceMove), this), 30);
    }

    ///release the frog to wreak havoc
    // tg: code/game/objects/items/frog_statue.dm:54
    public virtual async DmTask release_frog(mob user)
    {
        var possible = Dm.list();
        foreach (var tile in Dm.each<turf>(oview(2, user)))
            if (!Dm.truthy(await tile.is_blocked_turf()) && !isopenspaceturf(tile))
                possible.Add(tile);
        playsound(this, Dm.resource("sound/items/frog_statue_release.ogg"), 50, TRUE);
        var destination = possible.len > 0 ? (turf)pick(possible) : get_turf(this);
        user.Beam(destination, icon_state: "lichbeam", time: 30);
        await contained_frog.forceMove(destination);
        Dm.animate(contained_frog, Dm.named("transform", Dm.matrix()), Dm.named("time", 30));
        REMOVE_TRAIT(contained_frog, TRAIT_AI_PAUSED, MAGIC_TRAIT);
    }

    ///set this frog as our inhabitor
    // tg: code/game/objects/items/frog_statue.dm:68
    public virtual void set_new_frog(mob_living frog)
    {
        frog.transform = Dm.matrix(frog.transform).Scale(0.3f, 0.3f);
        contained_frog = frog;
        animate_filter();
        RegisterSignal(frog, COMSIG_QDELETING, nameof(render_obsolete));
    }

    /// we have lost our frog, let out a scream!
    // tg: code/game/objects/items/frog_statue.dm:75
    [SignalHandler]
    public virtual void render_obsolete(datum source)
    {
        contained_frog = null;
        playsound(this, Dm.resource("sound/effects/magic/demon_dies.ogg"), 50, TRUE);
        UnregisterSignal(source, COMSIG_QDELETING);
    }

    // tg: code/game/objects/items/frog_statue.dm:82
    public override async DmTask<object> Entered(atom_movable arrived = null, atom old_loc = null, DmList old_locs = null)
    {
        var result = await base.Entered(arrived, old_loc, old_locs);
        if (arrived == contained_frog && contained_frog != null)
        {
            animate_filter();
            ADD_TRAIT(contained_frog, TRAIT_AI_PAUSED, MAGIC_TRAIT);
            if (contained_frog.health < contained_frog.maxHealth)
                START_PROCESSING(SSobj, this);
        }
        return result;
    }

    // tg: code/game/objects/items/frog_statue.dm:91
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (contained_frog == null)
            return null;
        if (contained_frog.health == contained_frog.maxHealth)
        {
            STOP_PROCESSING(SSobj, this);
            return null;
        }
        if (Dm.eq(contained_frog.stat, DEAD))
            Waiting.NoSleep(contained_frog.revive());
        Waiting.NoSleep(contained_frog.adjust_brute_loss(-5));
        return null;
    }

    // tg: code/game/objects/items/frog_statue.dm:101
    public virtual void animate_filter()
    {
        add_filter("statue_filter", 2, Dm.list(Dm.kv("type", "outline"), Dm.kv("color", "#34b347"), Dm.kv("size", 1)));
        Dm.animate(get_filter("statue_filter"), Dm.named("alpha", 230), Dm.named("time", 20), Dm.named("loop", -1));
        Dm.animate(Dm.named("alpha", 30), Dm.named("time", 5));
    }

    // tg: code/game/objects/items/frog_statue.dm:107
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        var result = await base.Exited(gone, direction);
        if (gone == contained_frog)
            clear_filters();
        return result;
    }
}

// tg: code/game/objects/items/frog_statue.dm:113
public partial class obj_item_frog_contract : obj_item
{
    // tg: code/game/objects/items/frog_statue.dm:119
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        if (Dm.truthy(await base.attack_self(user, modifiers, __extra)))
            return TRUE;
        await create_frog(user);
        return TRUE;
    }

    ///customize our own frog and trap it into the statue
    // tg: code/game/objects/items/frog_statue.dm:127
    public virtual async DmTask create_frog(mob user)
    {
        var statue = Dm.@new<obj_item_frog_statue>();
        var new_frog = Dm.@new<mob_living_basic_leaper>(statue);
        statue.set_new_frog(new_frog);
        await new_frog.befriend(user as mob_living);
        ADD_TRAIT(new_frog, TRAIT_AI_PAUSED, MAGIC_TRAIT);
        await select_frog_name(user, new_frog);
        await select_frog_color(user, new_frog);
        // DEVIATION(DV1025): with no client the prompts above end at once. If the contract still exists, it is kept to be signed
        // again and the unfinished frog and statue are removed; if it is gone, the frog is delivered with its default name and colour.
        if (user.client == null && !QDELETED(this))
        {
            qdel(new_frog);
            qdel(statue);
            return;
        }
        await user.put_in_hands(statue);
        qdel(this);
    }

    // tg: code/game/objects/items/frog_statue.dm:140
    public virtual async DmTask select_frog_name(mob user, mob new_frog)
    {
        // DEVIATION(DV1025): with no client the prompt answers at once, so stop instead of asking again.
        if (user.client == null)
            return;
        var frog_name = await sanitize_name(await tgui_input_text(user, I18n.T("Choose your frog's name!"), I18n.T("Name pet toad"), "leaper", MAX_NAME_LEN), allow_numbers: TRUE);
        if (!Dm.truthy(frog_name))
        {
            to_chat(user, span_warning(I18n.T("Please enter a valid name.")));
            await select_frog_name(user, new_frog);
            return;
        }
        new_frog.name = Dm.str(frog_name);
    }

    // tg: code/game/objects/items/frog_statue.dm:148
    public virtual async DmTask select_frog_color(mob user, mob_living_basic_leaper new_frog)
    {
        // DEVIATION(DV1025): with no client the prompt answers at once, so stop instead of asking again.
        if (user.client == null)
            return;
        var frog_color = await tgui_color_picker(user, I18n.T("Select your frog's color!"), I18n.T("Pet toad color"), COLOR_GREEN);
        if (frog_color == null)
        {
            to_chat(user, span_warning(I18n.T("Please choose a valid color.")));
            await select_frog_color(user, new_frog);
            return;
        }
        var hsv_frog = rgb2hsv(frog_color);
        if (Dm.num(hsv_frog[3]) < MINIMUM_COLOR_VALUE)
        {
            to_chat(user, span_danger(I18n.T("This color is too dark!")));
            await select_frog_color(user, new_frog);
            return;
        }
        new_frog.set_color_overlay(frog_color);
    }

    private const int MINIMUM_COLOR_VALUE = 20;
}
