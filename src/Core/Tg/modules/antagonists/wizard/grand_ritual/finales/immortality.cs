// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale_immortality : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:20
    public override DmTask trigger(mob_living invoker)
    {
        Dm.@new<obj_effect_temp_visual_immortality_blast>(get_turf(invoker));
        Dm.output_to(world, sound(Dm.resource("sound/effects/magic/teleport_diss.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        foreach (var living in Dm.each<mob_living>(GLOB.mob_living_list))
        {
            Dm.@new<obj_effect_temp_visual_immortality_pulse>(get_turf(living));
            if (living.mind != null)
                to_chat(living, span_notice(I18n.T("You feel <b>extremely</b> healthy.")));
        }
        RegisterSignal(SSdcs, COMSIG_GLOB_MOB_DEATH, nameof(something_died));
        return DmTask.CompletedTask;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:31
    public async DmTask something_died(datum source, mob_living died, object gibbed)
    {
        if (died.stat != DEAD || HAS_TRAIT(died, TRAIT_PERMANENTLY_MORTAL) || Dm.truthy(Dm.bitand(died.flags_1, HOLOGRAM_1)))
            return;
        var location = get_turf(died);
        var nearby = Dm.list();
        var safe = Dm.list();
        foreach (var tile in Dm.each<turf>(circle_view_turfs(location, 2)))
        {
            if (Dm.truthy(await tile.is_blocked_turf(exclude_mobs: TRUE, source_atom: died)))
                continue;
            nearby.Add(tile);
            if (tile is not (turf_open_lava or turf_open_chasm))
                safe.Add(tile);
        }
        if (safe.len > 0 || nearby.len > 0)
            location = Dm.pick(safe.len > 0 ? safe : nearby) as turf;
        datum_human_appearance_profile profile = null;
        if (died is mob_living_carbon_human human)
        {
            profile = (datum_human_appearance_profile)await Dm.new_async(typeof(datum_human_appearance_profile), human);

        }
        var mind = HAS_TRAIT(died, TRAIT_SUICIDED) ? null : died.mind;
        if (mind != null)
            to_chat(died, span_boldnotice(I18n.T("Your spirit surges! You will return to life in [].", DisplayTimeText(60 * SECONDS))));
        animate(died, Dm.named("alpha", died.alpha), Dm.named("time", 10 * SECONDS / 2), Dm.named("flags", ANIMATION_PARALLEL));
        animate(Dm.named("alpha", 0), Dm.named("time", 10 * SECONDS / 2), Dm.named("easing", (int)SINE_EASING | (int)EASE_IN));
        _addtimer(Dm.@new<datum_callback>(this, nameof(reverse_death), died, mind, location, died.type, profile), 10 * SECONDS, TIMER_DELETE_ME);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:62
    public async DmTask reverse_death(mob_living died, datum_mind mind, turf location, Type body_type, datum_human_appearance_profile profile)
    {
        if (died.stat != DEAD)
            return;
        var path = typeof(mob_living_carbon_human).IsAssignableFrom(body_type) ? typeof(obj_effect_spectre_of_resurrection_human) : typeof(obj_effect_spectre_of_resurrection);
        var spectre = (obj_effect_spectre_of_resurrection)Dm.@new(path, location);
        var body = QDELETED(died) ? (mob_living)Dm.@new(body_type, spectre) : died;
        if (profile != null)
            body.real_name = profile.name;
        body.alpha = Dm.initial(body, (mob_living initialBody) => initialBody.alpha);
        body.add_traits(Dm.list(TRAIT_NO_TELEPORT, TRAIT_AI_PAUSED), MAGIC_TRAIT);
        await body.apply_status_effect(typeof(datum_status_effect_grouped_stasis), MAGIC_TRAIT);
        await spectre.set_up_resurrection(body, mind, profile);
    }
}

public partial class datum_human_appearance_profile : datum
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:101
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (__extra.Length > 0 && __extra[0] is mob_living_carbon_human target)
            await copy_from(target);
    }

    public async DmTask copy_from(mob_living_carbon_human target)
    {
        target.dna.real_name = target.real_name;
        dna = (datum_dna)Dm.@new(target.dna.type);
        await target.dna.copy_dna(dna);
        name = Dm.text("[]", target.real_name);
        age = target.age;
        physique = target.physique;
        foreach (var quirk in Dm.each<datum_quirk>(target.quirks))
            quirks.Add(quirk.type);
        voice = target.voice;
        voice_filter = target.voice_filter;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:117
    public async DmTask apply_to(mob_living_carbon_human target)
    {
        target.real_name = name;
        target.age = Dm.num(age);
        target.physique = physique as string;
        target.voice = voice;
        target.voice_filter = voice_filter;
        foreach (var path in Dm.each<Type>(quirks))
            await target.add_quirk(path);
        await dna.copy_dna(target.dna, COPY_DNA_SE | COPY_DNA_SPECIES);
        foreach (var limb in Dm.each<obj_item_bodypart>(target.get_bodyparts()))
            await limb.update_limb(is_creating: TRUE);
        await target.updateappearance(mutcolor_update: TRUE);
        await target.domutcheck();
        await target.regenerate_icons();
    }
}

public partial class obj_effect_spectre_of_resurrection : obj_effect
{
    protected mob_living stored_corpse;

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:152
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        animate(this, Dm.named("alpha", 150), Dm.named("time", 2 * SECONDS));
        return result;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:157
    public virtual async DmTask set_up_resurrection(mob_living body, datum_mind mind, datum_human_appearance_profile profile)
    {
        stored_corpse = body;
        dead_mind = mind;
        await stored_corpse.forceMove(this);
        name = I18n.T("spectre of []", stored_corpse);
        setup_icon(body);
        RegisterSignal(stored_corpse, COMSIG_LIVING_REVIVE, nameof(on_corpse_revived));
        RegisterSignal(stored_corpse, COMSIG_QDELETING, nameof(on_corpse_deleted));
        if (mind != null)
            RegisterSignal(mind, COMSIG_QDELETING, nameof(on_mind_lost));
        _addtimer(Dm.@new<datum_callback>(this, nameof(revive)), 50 * SECONDS, TIMER_DELETE_ME);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:175
    public virtual void setup_icon(mob_living body)
    {
        icon = Dm.initial(body, (mob_living living) => living.icon);
        icon_state = Dm.initial(body, (mob_living living) => living.icon_state);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:179
    public override object Destroy(float? force = null)
    {
        qdel(stored_corpse);
        stored_corpse = null;
        dead_mind = null;
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:186
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        var result = await base.Exited(gone, direction);
        if (stored_corpse != null && Dm.eq(gone, stored_corpse))
        {
            UnregisterSignal(stored_corpse, Dm.list(COMSIG_LIVING_REVIVE, COMSIG_QDELETING));
            stored_corpse = null;
            qdel(this);
        }
        return result;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:195
    public async DmTask revive()
    {
        if (stored_corpse == null)
            return;
        if (dead_mind != null)
        {
            if (Dm.eq(dead_mind.current, stored_corpse))
                dead_mind.grab_ghost(TRUE);
            else
                await dead_mind.transfer_to(stored_corpse, TRUE);
        }
        await stored_corpse.revive(HEAL_ALL);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:204
    public virtual async DmTask on_corpse_revived(datum source)
    {
        if (stored_corpse == null)
            return;
        visible_message(span_boldnotice(I18n.T("[] suddenly shudders to life!", stored_corpse)));
        stored_corpse.remove_traits(Dm.list(TRAIT_NO_TELEPORT, TRAIT_AI_PAUSED), MAGIC_TRAIT);
        stored_corpse.remove_status_effect(typeof(datum_status_effect_grouped_stasis), MAGIC_TRAIT);
        await stored_corpse.forceMove(loc);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:214
    public void on_corpse_deleted(datum source) => qdel(this);

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:219
    public void on_mind_lost(datum source) => dead_mind = null;
}


public partial class obj_effect_spectre_of_resurrection_human : obj_effect_spectre_of_resurrection
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:226
    public override async DmTask set_up_resurrection(mob_living body, datum_mind mind, datum_human_appearance_profile profile)
    {
        await base.set_up_resurrection(body, mind, profile);
        human_appearance = profile;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:231
    public override void setup_icon(mob_living body) { }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:235
    public override async DmTask on_corpse_revived(datum source)
    {
        if (human_appearance != null && stored_corpse is mob_living_carbon_human human)
            await human_appearance.apply_to(human);
        await base.on_corpse_revived(source);
    }
}

public partial class obj_effect_temp_visual_immortality_pulse : obj_effect_temp_visual
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:266
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        transform = matrix().Scale(0);
        animate(this, Dm.named("transform", matrix().Scale(1.5f)), Dm.named("alpha", 0), Dm.named("time", SECONDS), Dm.named("easing", (int)SINE_EASING | (int)EASE_OUT));
        return result;
    }
}

public partial class obj_effect_temp_visual_immortality_blast : obj_effect_temp_visual
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/immortality.dm:252
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        transform = matrix().Scale(0);
        animate(this, Dm.named("transform", matrix()), Dm.named("time", 15), Dm.named("easing", ELASTIC_EASING));
        animate(Dm.named("transform", matrix().Scale(3)), Dm.named("time", SECONDS), Dm.named("alpha", 0), Dm.named("easing", (int)SINE_EASING | (int)EASE_OUT));
        return result;
    }
}
