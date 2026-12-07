// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:3
public partial class datum_spellbook_entry_perks : datum_spellbook_entry
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:11
    public override DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        if (user.mind.has_antag_datum(typeof(datum_antagonist_wizard)) is datum_antagonist_wizard role)
            role.perks.Add(this);
        RegisterSignal(user, COMSIG_MOB_HUD_CREATED, nameof(on_hud_created));
        if (user.hud_used != null)
            on_hud_created(user);
        to_chat(user, span_notice(I18n.T("You got a new perk: [].", name)));
        log_purchase(user.key);
        return DmTask<object>.FromResult(TRUE);
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:22
    [SignalHandler]
    public void on_hud_created(mob_living_carbon_human source)
    {
        var hud = source.hud_used;
        var more = hud.screen_objects[HUD_WIZARD_COMPACT_PERKS] as atom_movable_screen_perk_more ??
            (atom_movable_screen_perk_more)Waiting.NoSleep(hud.add_screen_object(typeof(atom_movable_screen_perk_more),
                HUD_WIZARD_COMPACT_PERKS, HUD_GROUP_INFO, ui_loc: "WEST:28,NORTH-2:20", update_screen: TRUE));
        float index;
        if (source.mind?.has_antag_datum(typeof(datum_antagonist_wizard)) is datum_antagonist_wizard role)
            // DEVIATION(DV1028): this perk's own place in the list, where tg uses length(wizard_datum.perks) (perks.dm:30): the same
            // on a purchase, and on a recreated HUD each perk keeps its own position.
            index = role.perks.Find(this);
        else
        {
            // DEVIATION(DV1028): a taught player who is not a wizard (Mass Teaching) has no perk list, where tg errors and draws
            // nothing; the perk takes the next free position on that HUD, skipping an icon this entry already drew there.
            for (index = 1; hud.screen_objects[Dm.text("wizard_perk:[]", index)] is atom_movable_screen_perk shown; index++)
                if (Dm.eq(shown.name, Dm.str(name)) && Dm.eq(shown.icon_state, Dm.str(hud_icon)))
                    return;
        }
        var key = Dm.text("wizard_perk:[]", index);
        // Express the half-tile offsets in 32-pixel tile coordinates accepted by ScreenLoc.
        // DEVIATION(DV1028): a taken key draws nothing, where tg's add_screen_object CRASHes (hud.dm:160-161).
        if (hud.screen_objects[key] == null && Waiting.NoSleep(hud.add_screen_object(typeof(atom_movable_screen_perk), key,
            HUD_GROUP_INFO, ui_loc: Dm.text("WEST:28,NORTH-2:[]", 20 - index * 16), update_screen: TRUE)) is atom_movable_screen_perk perk)
        {
            perk.name = Dm.str(name);
            perk.icon_state = Dm.str(hud_icon);
            // DEVIATION(DV1028): a new icon follows the compact state; tg does not apply it to a new icon.
            if (Dm.truthy(more.compact))
                perk.SetInvisibility(INVISIBILITY_ABSTRACT, more.GetType());
        }
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:34
public partial class datum_spellbook_entry_perks_fourhands : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:39
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        await user.change_number_of_hands(4);
        return result;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:43
public partial class datum_spellbook_entry_perks_wormborn : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:50
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        await user.AddComponent(typeof(datum_component_wormborn));
        return result;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:54
public partial class datum_spellbook_entry_perks_dejavu : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:59
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        RegisterSignal(user, COMSIG_ENTER_AREA, nameof(give_dejavu));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:63
    [SignalHandler]
    public void give_dejavu(mob_living_carbon_human wizard, area new_area)
    {
        if (new_area is area_centcom)
            return;
        Waiting.NoSleep(wizard.AddComponent(typeof(datum_component_dejavu_wizard), 1, 60 * SECONDS, TRUE));
        UnregisterSignal(wizard, COMSIG_ENTER_AREA);
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:71
public partial class datum_spellbook_entry_perks_spell_lottery : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:76
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        ADD_TRAIT(user, TRAIT_SPELLS_LOTTERY, REF(this));
        return result;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:80
public partial class datum_spellbook_entry_perks_gamble : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:85
    // DEVIATION(DV1009): Draw distinct perks from the entire eligible pool for each recipient.
    public override DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null) =>
        DrawPerks(user, book, log_buy);
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:106
public partial class datum_spellbook_entry_perks_heart_eater : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:114
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        await user.AddComponent(typeof(datum_component_heart_eater));
        return result;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:118
public partial class datum_spellbook_entry_perks_slime_friends : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:124
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        await user.AddComponent(typeof(datum_component_slime_friends));
        return result;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:128
public partial class datum_spellbook_entry_perks_transparence : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:134
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        user.maxHealth *= 0.75f;
        user.alpha = 125;
        ADD_TRAIT(user, TRAIT_UNHITTABLE_BY_PROJECTILES, REF(this));
        RegisterSignal(user, COMSIG_ENTER_AREA, nameof(make_stalker));
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:141
    [SignalHandler]
    public void make_stalker(mob_living_carbon_human wizard, area new_area)
    {
        if (new_area is area_centcom_wizard_station)
            return;
        Waiting.Detach(wizard.gain_trauma(typeof(datum_brain_trauma_magic_stalker), TRAUMA_RESILIENCE_ABSOLUTE));
        UnregisterSignal(wizard, COMSIG_ENTER_AREA);
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:149
public partial class datum_spellbook_entry_perks_magnetism : datum_spellbook_entry_perks
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:155
    public override async DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null)
    {
        var result = await base.buy_spell(user, book, log_buy);
        await Dm.@new<obj_effect_wizard_magnetism>(get_turf(user)).orbit(user, 20);
        return result;
    }
}

// tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:160
public partial class obj_effect_wizard_magnetism : obj_effect
{
    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:167
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        transform = Dm.@new<matrix>(transform).Scale(0.4f);
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:171
    public override async DmTask<object> orbit(atom A = null, float? radius = null, float? clockwise = null,
        float? rotation_speed = null, float? rotation_segments = null, float? pre_rotation = null, params object[] __extra)
    {
        var result = await base.orbit(A, radius, clockwise, rotation_speed, rotation_segments, pre_rotation, __extra);
        if (A is mob_living wizard)
        {
            owner = WEAKREF(wizard) as datum_weakref;
            RegisterSignal(wizard, COMSIG_ENTER_AREA, nameof(check_area));
            RegisterSignal(wizard, COMSIG_LIVING_DEATH, nameof(on_owner_death));
        }
        return result;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:179
    [SignalHandler]
    public void check_area(mob_living wizard, area new_area)
    {
        if (new_area == GLOB.areas_by_type[typeof(area_centcom_wizard_station)])
            return;
        START_PROCESSING(SSprocessing, this);
        UnregisterSignal(wizard, COMSIG_ENTER_AREA);
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:187
    [SignalHandler]
    public void on_owner_death() => Waiting.Detach(stop_orbit());

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:192
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        if (owner?.resolve() is not mob_living wizard)
        {
            Waiting.Detach(stop_orbit());
            return null;
        }
        var things = Dm.sub(orange(5, wizard), orange(1, wizard));
        foreach (var item in Dm.each<obj>(things))
            if (!Dm.truthy(item.anchored))
                Waiting.Detach(step_towards(item, wizard));
        foreach (var living in Dm.each<mob_living>(things))
            if (living != wizard && !Dm.truthy(living.mob_negates_gravity()))
                Waiting.Detach(step_towards(living, wizard));
        return null;
    }

    // tg: code/modules/antagonists/wizard/equipment/spellbook_entries/perks.dm:208
    public override async DmTask stop_orbit(datum_component_orbiter orbits = null, float? refreshing = null)
    {
        if (Dm.truthy(refreshing))
        {
            await base.stop_orbit(orbits, refreshing);
            return;
        }
        STOP_PROCESSING(SSprocessing, this);
        if (!QDELETED(this))
            qdel(this);
    }
}
