// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/blob_minion.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/datums/components/blob_minion.dm:15
public partial class datum_component_blob_minion : datum_component
{
    // tg: code/datums/components/blob_minion.dm:15
    [DmParams("new_overmind", "on_strain_changed", "new_death_cloud_size", "new_strain")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dot = await base.Initialize(__extra);
        if (parent is not mob_living)
            return COMPONENT_INCOMPATIBLE;
        if (isnum(Dm.arg(__extra, 2)))
            death_cloud_size = Dm.num(Dm.arg(__extra, 2));
        on_strain_changed = Dm.arg(__extra, 1) as datum_callback;
        UpdateStrain(__extra);
        return dot;
    }

    // tg: code/datums/components/blob_minion.dm:32
    [DmParams("new_comp", "i_am_original", "new_overmind", "on_strain_changed", "new_death_cloud_size", "new_strain")]
    public override async DmTask InheritComponent(datum_component C = null, object i_am_original = null, params object[] __extra)
    {
        if (isnum(Dm.arg(__extra, 2)))
            death_cloud_size = Dm.num(Dm.arg(__extra, 2));
        if (Dm.arg(__extra, 1) is datum_callback cb)
            on_strain_changed = cb;
        UpdateStrain(__extra);
    }

    private void UpdateStrain(object[] args)
    {
        var new_overmind = Dm.arg(args, 0) as mob_eye_blob;
        if (Dm.arg(args, 3) is datum_blobstrain new_strain && new_overmind == null)
            strain_properties_changed(null, new_strain);
        if (new_overmind != null)
            register_overlord(new_overmind);
    }

    // tg: code/datums/components/blob_minion.dm:46
    public void register_overlord(mob_eye_blob new_overmind)
    {
        overmind = new_overmind;
        Dm.combine(ref overmind.blob_mobs, parent);
        RegisterSignal(overmind, COMSIG_QDELETING, nameof(overmind_deleted));
        RegisterSignal(overmind, COMSIG_BLOB_SELECTED_STRAIN, nameof(strain_properties_changed));
        strain_properties_changed(overmind, overmind.blobstrain);
        ((mob)parent).pass_flags = Dm.num(Dm.bitor(((mob)parent).pass_flags, PASSBLOB));
    }

    // tg: code/datums/components/blob_minion.dm:56
    [SignalHandler]
    public void overmind_deleted()
    {
        overmind = null;
        strain_properties_changed();
    }

    // tg: code/datums/components/blob_minion.dm:62
    [SignalHandler]
    public void strain_properties_changed(mob_eye_blob changed_overmind = null, datum_blobstrain new_strain = null)
    {
        our_strain = new_strain;
        ((mob_living)parent).update_appearance(UPDATE_ICON);
        if (on_strain_changed != null)
            Waiting.Detach(on_strain_changed.Invoke(changed_overmind, new_strain));
    }

    // tg: code/datums/components/blob_minion.dm:73
    public override async DmTask RegisterWithParent()
    {
        var living_parent = (mob_living)parent;
        living_parent.add_faction(ROLE_BLOB);
        ADD_TRAIT(parent, TRAIT_BLOB_ALLY, REF(this));
        RegisterSignal(parent, COMSIG_MOB_MIND_INITIALIZED, nameof(on_mind_init));
        RegisterSignal(parent, COMSIG_ATOM_UPDATE_ICON, nameof(on_update_appearance));
        RegisterSignal(parent, COMSIG_MOB_GET_STATUS_TAB_ITEMS, nameof(on_update_status_tab));
        RegisterSignal(parent, COMSIG_ATOM_BLOB_ACT, nameof(on_blob_touched));
        RegisterSignal(parent, COMSIG_ATOM_FIRE_ACT, nameof(on_burned));
        RegisterSignal(parent, COMSIG_ATOM_TRIED_PASS, nameof(on_attempted_pass));
        RegisterSignal(parent, COMSIG_MOVABLE_SPACEMOVE, nameof(on_space_move));
        RegisterSignal(parent, COMSIG_MOB_TRY_SPEECH, nameof(on_try_speech));
        RegisterSignal(parent, COMSIG_MOB_CHANGED_TYPE, nameof(on_transformed));
        RegisterSignal(parent, COMSIG_LIVING_DEATH, nameof(on_death));
        RegisterSignal(parent, COMSIG_BASICMOB_MUTATED, nameof(on_mutated));
        RegisterSignal(parent, COMSIG_HOSTILE_PRE_ATTACKINGTARGET, nameof(on_minion_atom_interacted));
        if (overmind != null || our_strain != null)
            strain_properties_changed(overmind, our_strain);
        Dm.combine(ref GLOB.blob_telepathy_mobs, parent);
    }

    // tg: code/datums/components/blob_minion.dm:93
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        if (overmind != null)
            Dm.remove(ref overmind.blob_mobs, parent);
        var living_parent = (mob_living)parent;
        living_parent.pass_flags = Dm.num(Dm.bitand(living_parent.pass_flags, ~PASSBLOB));
        living_parent.remove_faction(ROLE_BLOB);
        REMOVE_TRAIT(parent, TRAIT_BLOB_ALLY, REF(this));
        UnregisterSignal(parent, Dm.list(COMSIG_MOB_MIND_INITIALIZED,
            COMSIG_ATOM_UPDATE_ICON,
            COMSIG_MOB_GET_STATUS_TAB_ITEMS,
            COMSIG_ATOM_BLOB_ACT,
            COMSIG_ATOM_FIRE_ACT,
            COMSIG_ATOM_TRIED_PASS,
            COMSIG_MOVABLE_SPACEMOVE,
            COMSIG_MOB_TRY_SPEECH,
            COMSIG_MOB_CHANGED_TYPE,
            COMSIG_LIVING_DEATH,
            COMSIG_BASICMOB_MUTATED,
            COMSIG_HOSTILE_PRE_ATTACKINGTARGET));
        Dm.remove(ref GLOB.blob_telepathy_mobs, parent);
        living_parent.pass_flags = Dm.num(Dm.bitand(living_parent.pass_flags, ~PASSBLOB));
    }

    // tg: code/datums/components/blob_minion.dm:118
    [SignalHandler]
    public void on_mind_init(mob_living minion, datum_mind new_mind)
    {
        if (overmind != null)
            Waiting.Detach(new_mind.add_antag_datum(Dm.@new<datum_antagonist_blob_minion>(overmind)));
    }

    // tg: code/datums/components/blob_minion.dm:126
    [SignalHandler]
    public void on_update_appearance(mob_living minion)
    {
        if (Dm.truthy(our_strain?.color))
            Waiting.Detach(minion.add_atom_colour(our_strain.color, FIXED_COLOUR_PRIORITY));
        else
            Waiting.Detach(minion.remove_atom_colour(FIXED_COLOUR_PRIORITY));
    }

    // tg: code/datums/components/blob_minion.dm:134
    [SignalHandler]
    public void on_update_status_tab(mob_living minion, DmList status_items)
    {
        if (overmind != null)
            status_items.Add(I18n.T("Blobs to Win: []/[]", length(overmind.blobs_legit), overmind.blobwincount));
    }

    // tg: code/datums/components/blob_minion.dm:141
    [SignalHandler]
    public object on_blob_touched(mob_living minion)
    {
        if (minion.stat != DEAD && minion.health < minion.maxHealth)
        {
            for (int i = 1; i <= 2; i++)
                Dm.@new<obj_effect_temp_visual_heal>(get_turf(parent)).color = overmind == null ? COLOR_BLACK : overmind.blobstrain.complementary_color;
            Waiting.Detach(minion.heal_overall_damage(minion.maxHealth * BLOBMOB_HEALING_MULTIPLIER));
        }
        return COMPONENT_CANCEL_BLOB_ACT;
    }

    // tg: code/datums/components/blob_minion.dm:152
    [SignalHandler]
    public void on_burned(mob_living minion, object exposed_temperature = null, object exposed_volume = null) =>
        Waiting.Detach(minion.adjust_fire_loss(exposed_temperature == null ? 5 : clamp(0.01f * Dm.num(exposed_temperature), 1, 5)));

    // tg: code/datums/components/blob_minion.dm:160
    [SignalHandler]
    public object on_attempted_pass(mob_living minion, atom_movable incoming) =>
        incoming is obj_structure_blob ? COMSIG_COMPONENT_PERMIT_PASSAGE : null;

    // tg: code/datums/components/blob_minion.dm:166
    [SignalHandler]
    public object on_space_move(mob_living minion) =>
        Dm.locate_type(typeof(obj_structure_blob), range(1, parent)) != null ? COMSIG_MOVABLE_STOP_SPACEMOVE : null;

    // tg: code/datums/components/blob_minion.dm:173
    [SignalHandler]
    public object on_try_speech(mob_living minion, object message, object ignore_spam = null, object forced = null)
    {
        Waiting.Detach(Dm.Call(this, nameof(send_blob_telepathy), minion, message));
        return COMPONENT_CANNOT_SPEAK;
    }

    // tg: code/datums/components/blob_minion.dm:178
    public void send_blob_telepathy(mob_living minion, object message)
    {
        var mods = Dm.list();
        var adjusted = minion.check_for_custom_say_emote(message, mods);
        minion.log_sayverb_talk(message, mods, tag: "blob hivemind telepathy");
        var rendered = span_blob(Dm.text("<b>[Blob Telepathy] []</b> []", minion.real_name, minion.generate_messagepart(adjusted, message_mods: mods)));
        foreach (var creature in Dm.each<mob>(GLOB.blob_telepathy_mobs))
            to_chat(creature, rendered, type: MESSAGE_TYPE_RADIO, avoid_highlighting: creature == minion ? TRUE : FALSE);
        foreach (var observer in Dm.each<mob>(Dm.add(GLOB.dead_player_list, GLOB.current_observers_list)))
            to_chat(observer, Dm.text("[] []", FOLLOW_LINK(observer, minion), rendered));
    }

    // tg: code/datums/components/blob_minion.dm:188
    [SignalHandler]
    public void on_transformed(mob_living minion, mob_living replacement) =>
        Waiting.Detach(replacement.AddComponent(typeof(datum_component_blob_minion), overmind, null, death_cloud_size, our_strain));

    // tg: code/datums/components/blob_minion.dm:192
    [SignalHandler]
    public void on_death(mob_living minion)
    {
        if (death_cloud_size <= BLOBMOB_CLOUD_NONE)
            return;
        if (our_strain != null)
        {
            if (Dm.hascall(our_strain, "on_sporedeath"))
                Waiting.Detach(Dm.Call(our_strain, "on_sporedeath", minion, death_cloud_size));
        }
        else
        {
            Waiting.Detach(do_chem_smoke(death_cloud_size, minion, get_turf(minion), typeof(datum_reagent_toxin_spore),
                BLOBMOB_CLOUD_REAGENT_VOLUME, smoke_type: typeof(datum_effect_system_fluid_spread_smoke_chem_medium)));
            playsound(minion, Dm.resource("sound/mobs/non-humanoids/blobmob/blob_spore_burst.ogg"), 100);
        }
    }

    // tg: code/datums/components/blob_minion.dm:206
    [SignalHandler]
    public object on_mutated(mob_living minion)
    {
        if (overmind != null || our_strain != null)
            return null;
        var strains = Dm.sub(subtypesof(typeof(datum_blobstrain)), Dm.list(typeof(datum_blobstrain_reagent), typeof(datum_blobstrain_multiplex))) as DmList;
        strain_properties_changed(null, (datum_blobstrain)Dm.@new((Type)pick(strains)));
        minion.name = Dm.text("[] []", lowertext(our_strain.name), minion.name);
        minion.maxHealth *= our_strain.max_mob_health_multiplier;
        minion.health *= our_strain.max_mob_health_multiplier;
        return MUTATED_NO_FURTHER_MUTATIONS;
    }

    // tg: code/datums/components/blob_minion.dm:220
    [SignalHandler]
    public object on_minion_atom_interacted(mob_living minion, atom interacted_atom, object adjacent, object modifiers) =>
        !Dm.hascall(our_strain, "on_blobmob_atom_interacted") ? null : Waiting.NoSleep(Dm.Call(our_strain, "on_blobmob_atom_interacted", minion, interacted_atom, adjacent, modifiers));
}
