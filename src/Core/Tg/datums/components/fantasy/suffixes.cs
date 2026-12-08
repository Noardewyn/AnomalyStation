// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/fantasy/suffixes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the fantasy suffixes. The var blocks are generated. The words an affix puts into an item's name are part of
// the name, like the item names themselves, so they are not run through I18n; the curse announcements are messages and are.

// tg: code/datums/components/fantasy/suffixes.dm:1
public partial class datum_fantasy_affix_cosmetic_suffixes : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:9
    public override async DmTask New(params object[] __extra)
    {
        goodSuffixes = Dm.list(
            "dexterity",
            "constitution",
            "intelligence",
            "wisdom",
            "charisma",
            "the forest",
            "the hills",
            "the plains",
            "the sea",
            "the sun",
            "the moon",
            "the void",
            "the world",
            "many secrets",
            "many tales",
            "many colors",
            "rending",
            "sundering",
            "the night",
            "the day");
        badSuffixes = Dm.list(
            "draining",
            "burden",
            "discomfort",
            "awkwardness",
            "poor hygiene",
            "timidity");

        weight = (Dm.length(goodSuffixes) + Dm.length(badSuffixes)) * 10;
    }

    // tg starts processing the affix itself, which has no process proc of its own: the base returns PROCESS_KILL and the
    // affix leaves the list on the next fire. Kept as tg has it.
    // tg: code/datums/components/fantasy/suffixes.dm:43
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot;
        if (Dm.gt(comp.quality, 0) || (Dm.eq(comp.quality, 0) && prob(50)))
        {
            dot = Dm.text("[] of []", newName, pick(goodSuffixes));
            if (Dm.ge(comp.quality, 10))
            {
                START_PROCESSING(SSprocessing, this);
                if (Dm.ge(comp.quality, 15))
                    await comp.parent.AddComponent(typeof(datum_component_unusual_effect), Dm.named("color", "#FFEA0030"), Dm.named("include_particles", TRUE));
                else
                    await comp.parent.AddComponent(typeof(datum_component_unusual_effect), Dm.named("color", "#FFBF0030"));
            }
        }
        else
            dot = Dm.text("[] of []", newName, pick(badSuffixes));
        return dot;
    }
}

//////////// Good suffixes
// tg: code/datums/components/fantasy/suffixes.dm:57
public partial class datum_fantasy_affix_bane : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:65  var/static/list/possible_mobtypes
    private static DmList possible_mobtypes
    {
        get => TgState.Current.datum_fantasy_affix_bane__possible_mobtypes;
        set => TgState.Current.datum_fantasy_affix_bane__possible_mobtypes = value;
    }

    // tg: code/datums/components/fantasy/suffixes.dm:62
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        // This is set up to be easy to add to these lists as I expect it will need modifications
        if (!Dm.truthy(possible_mobtypes))
        {
            // The base list of allowed mob/species types
            possible_mobtypes = zebra_typecacheof(Dm.list(
                Dm.kv(typeof(mob_living_simple_animal), TRUE),
                Dm.kv(typeof(mob_living_carbon), TRUE),
                Dm.kv(typeof(datum_species), TRUE),
                // Some types to remove them and their subtypes
                Dm.kv(typeof(mob_living_carbon_human_species), FALSE))) as DmList;
            // Some particular types to disallow if they're too broad/abstract
            // Not in the above typecache generator because it includes subtypes and this doesn't.
            Dm.remove(possible_mobtypes, Dm.list(
                typeof(mob_living_simple_animal_hostile)));
        }

        Type picked_mobtype = pick(possible_mobtypes) as Type;
        // This works even with the species picks since we're only accessing the name

        obj_item master = comp.parent as obj_item;
        // DEVIATION(DV886): tg passes the picked type as the bane's biotype bitfield, where it cannot be used (each hit
        // runtimes and the item has no bane); here a callback limits the bane to the type the name promises.
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_bane),
            Dm.named("should_bane_callback", Dm.@new<datum_callback>(this, nameof(is_slain_type), picked_mobtype)),
            Dm.named("damage_multiplier", 2)));
        return Dm.text("[] of [] slaying", newName, initial_name(picked_mobtype));
    }

    /// Whether a target is of the type an "of <mobtype> slaying" item is made against: a mob of the type, or a human of the
    /// species (DV886).
    [DmCallable]
    public virtual object is_slain_type(Type picked_mobtype = null, atom target = null)
    {
        if (typeof(datum_species).IsAssignableFrom(picked_mobtype))
            return is_species(target, picked_mobtype);
        return istype(target, picked_mobtype) ? TRUE : FALSE;
    }

    // initial(picked_mobtype.name), for a mob or a species type.
    private static object initial_name(Type picked_mobtype)
    {
        if (typeof(datum_species).IsAssignableFrom(picked_mobtype))
            return Dm.initial(picked_mobtype, (datum_species s) => s.name);
        return Dm.initial(picked_mobtype, (atom a) => a.name);
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:88
public partial class datum_fantasy_affix_summoning : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:97  var/static/list/possible_mobtypes
    private static DmList possible_mobtypes
    {
        get => TgState.Current.datum_fantasy_affix_summoning__possible_mobtypes;
        set => TgState.Current.datum_fantasy_affix_summoning__possible_mobtypes = value;
    }

    // tg: code/datums/components/fantasy/suffixes.dm:94
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        // This is set up to be easy to add to these lists as I expect it will need modifications
        if (possible_mobtypes == null)
        {
            possible_mobtypes = Dm.list();
            DmList mob_subtype_whitelist = Dm.list(
                typeof(mob_living_basic),
                typeof(mob_living_carbon),
                typeof(mob_living_simple_animal));
            // DEVIATION(DV887): only the mob types with a translated part (typesof_written), as DV25's boot loops: the
            // summoned mob is created and must run its own code.
            foreach (Type type in Dm.each<Type>(mob_subtype_whitelist))
                Dm.append(possible_mobtypes, typesof_written(valid_subtypesof(type)));

            DmList mob_subtype_blacklist = Dm.list(
                typeof(mob_living_simple_animal_hostile_asteroid_elite),
                typeof(mob_living_simple_animal_hostile_megafauna),
                typeof(mob_living_basic_boss));
            foreach (Type type in Dm.each<Type>(mob_subtype_blacklist))
                Dm.remove(possible_mobtypes, subtypesof(type));

            Dm.remove(possible_mobtypes, GLOB.abstract_mob_types);
        }

        Type picked_mobtype = pick(possible_mobtypes) as Type;
        obj_item master = comp.parent as obj_item;
        float max_mobs = Dm.max(CEILING(Dm.num(comp.quality) / 2, 1), 1);
        float spawn_delay = 30 * SECONDS - (3 * SECONDS * Dm.num(comp.quality));
        comp.appliedComponents.Add(await master.AddComponent(
            typeof(datum_component_summoning),
            Dm.named("mob_types", Dm.list(picked_mobtype)),
            Dm.named("max_mobs", max_mobs),
            Dm.named("spawn_delay", spawn_delay)));
        return Dm.text("[] of [] summoning", newName, Dm.initial(picked_mobtype, (atom a) => a.name));
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:130
public partial class datum_fantasy_affix_shrapnel : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:135
    public override object validate(obj_item attached = null)
    {
        if (isgun(attached))
            return TRUE;
        return FALSE;
    }

    // tg: code/datums/components/fantasy/suffixes.dm:140
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        // higher means more likely
        DmList weighted_projectile_types = Dm.list(
            Dm.kv(typeof(obj_projectile_beam_disabler), 15),
            Dm.kv(typeof(obj_projectile_beam_emitter), 15),
            Dm.kv(typeof(obj_projectile_bullet_honker), 15),
            Dm.kv(typeof(obj_projectile_beam_pulse), 1),
            Dm.kv(typeof(obj_projectile_bullet_incendiary_c9mm), 15),
            Dm.kv(typeof(obj_projectile_energy_nuclear_particle), 1),
            Dm.kv(typeof(obj_projectile_ion), 15),
            Dm.kv(typeof(obj_projectile_magic_door), 15),
            Dm.kv(typeof(obj_projectile_magic_fetch), 15),
            Dm.kv(typeof(obj_projectile_magic_flying), 15),
            Dm.kv(typeof(obj_projectile_magic_locker), 15),
            Dm.kv(typeof(obj_projectile_meteor), 1),
            Dm.kv(typeof(obj_projectile_temp), 15),
            Dm.kv(typeof(obj_projectile_temp_hot), 15));

        Type picked_projectiletype = pick_weight(weighted_projectile_types) as Type;

        obj_item master = comp.parent as obj_item;
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_mirv), picked_projectiletype));
        return Dm.text("[] of [] shrapnel", newName, Dm.initial(picked_projectiletype, (atom a) => a.name));
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:166
public partial class datum_fantasy_affix_strength : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:171
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        obj_item master = comp.parent as obj_item;
        await master.AddElement(typeof(datum_element_knockback), CEILING(Dm.num(comp.quality) / 2, 1), FLOOR(Dm.num(comp.quality) / 10, 1));
        return Dm.text("[] of strength", newName);
    }

    // tg: code/datums/components/fantasy/suffixes.dm:177
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_knockback), CEILING(Dm.num(comp.quality) / 2, 1), FLOOR(Dm.num(comp.quality) / 10, 1));
    }
}

//////////// Bad suffixes

// tg: code/datums/components/fantasy/suffixes.dm:183
public partial class datum_fantasy_affix_fool : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:188
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        obj_item master = comp.parent as obj_item;
        DmList sounds = Dm.list();
        sounds[Dm.resource("sound/items/bikehorn.ogg")] = 1;
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_squeak), sounds, 50, Dm.named("falloff_exponent", 20)));
        return Dm.text("[] of the fool", newName);
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:194
public partial class datum_fantasy_affix_curse_of_hunger : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:200
    public override object validate(obj_item attached = null)
    {
        // Curse of hunger can be really unbearable to deal with,
        // so it should not start on someone or in a bag.
        if (!isturf(attached.loc))
            return FALSE;
        return TRUE;
    }

    // tg: code/datums/components/fantasy/suffixes.dm:207
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        obj_item master = comp.parent as obj_item;
        string filter_color = "#8a0c0ca1"; //clarified args
        object new_name = pick(", eternally hungry", " of the glutton", " cursed with hunger", ", consumer of all", " of the feast");
        await master.AddElement(typeof(datum_element_curse_announcement), I18n.T("[] is cursed with the curse of hunger!", master), filter_color, "", comp);
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_curse_of_hunger)));
        return Dm.text("[][]", newName, new_name);
    }

    // tg: code/datums/components/fantasy/suffixes.dm:216
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_curse_announcement)); //just in case
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:220
public partial class datum_fantasy_affix_curse_of_polymorph : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:225
    public override object validate(obj_item attached = null)
    {
        // Don't start on someone so that it doesn't immediately polymorph them.
        if (ismob(attached.loc))
            return FALSE;
        if (!isclothing(attached))
            return FALSE;
        return TRUE;
    }

    // tg: code/datums/components/fantasy/suffixes.dm:233
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        obj_item master = comp.parent as obj_item;
        string filter_color = "#800080a1"; //clarified args
        object new_name = pick(", transforming", " of the polymorph", " cursed with polymorphing", ", changer of all", " of changing");
        DmList possible_results = Dm.list(
            WABBAJACK_MONKEY,
            WABBAJACK_ROBOT,
            WABBAJACK_SLIME,
            WABBAJACK_XENO,
            WABBAJACK_HUMAN,
            WABBAJACK_ANIMAL);
        await master.AddElement(typeof(datum_element_curse_announcement), I18n.T("[] is cursed with the curse of polymorph!", master), filter_color, "", comp);
        comp.appliedComponents.Add(await master.AddComponent(typeof(datum_component_curse_of_polymorph), pick(possible_results)));
        return Dm.text("[][]", newName, new_name);
    }

    // tg: code/datums/components/fantasy/suffixes.dm:250
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.RemoveElement(typeof(datum_element_curse_announcement)); //just in case
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:254
public partial class datum_fantasy_affix_speed : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:259
    public override object validate(obj_item attached = null)
    {
        if (!istype(attached, typeof(obj_item_clothing_shoes)))
            return FALSE;
        return TRUE;
    }

    // tg: code/datums/components/fantasy/suffixes.dm:264
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        obj_item master = comp.parent as obj_item;
        master.slowdown = Dm.min(-Dm.num(comp.quality) / 5, master.slowdown);
        return Dm.text("[] of speed", newName);
    }

    // tg: code/datums/components/fantasy/suffixes.dm:270
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        obj_item master = comp.parent as obj_item;
        master.slowdown = Dm.initial(master, (obj_item i) => i.slowdown);
    }
}

// tg: code/datums/components/fantasy/suffixes.dm:274
public partial class datum_fantasy_affix_doot : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:280
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        object dot = await base.apply(comp, newName);
        await comp.parent.AddElement(typeof(datum_element_spooky), Dm.named("too_spooky", Dm.gt(comp.quality, 17) ? TRUE : FALSE), Dm.named("stam_damage_mult", Dm.num(comp.quality) * 0.15f));
        return Dm.text("[] of []", newName, pick("dooting", "spooks", "rattling", "the bones"));
    }

    // tg: code/datums/components/fantasy/suffixes.dm:285
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        comp.parent.RemoveElement(typeof(datum_element_spooky), Dm.named("too_spooky", Dm.gt(comp.quality, 17) ? TRUE : FALSE), Dm.named("stam_damage_mult", Dm.num(comp.quality) * 0.15f));
    }
}

// On hitting a mob their click cd is slowed marginally
// tg: code/datums/components/fantasy/suffixes.dm:289
public partial class datum_fantasy_affix_windseeker : datum_fantasy_affix
{
    // tg: code/datums/components/fantasy/suffixes.dm:295
    public override async DmTask<object> apply(datum_component_fantasy comp = null, object newName = null)
    {
        await comp.parent.AddElement(typeof(datum_element_slow_target_click_cd_attack), get_cd_penalty(comp));
        return Dm.text("[] of the Windseeker", newName);
    }

    // tg: code/datums/components/fantasy/suffixes.dm:299
    public override async DmTask remove(datum_component_fantasy comp = null)
    {
        comp.parent.RemoveElement(typeof(datum_element_slow_target_click_cd_attack), get_cd_penalty(comp));
    }

    // tg: code/datums/components/fantasy/suffixes.dm:302
    public virtual float get_cd_penalty(datum_component_fantasy comp = null)
    {
        return Dm.min(Dm.round(Dm.sqrt(Dm.num(comp.quality)) * 0.1f, 0.1f), 0.4f); // this gives you a small number, like 0.2 seconds
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/fantasy/suffixes.dm:65  /datum/fantasy_affix/bane: var/static/list/possible_mobtypes
    internal DmList datum_fantasy_affix_bane__possible_mobtypes;

    // tg: code/datums/components/fantasy/suffixes.dm:97  /datum/fantasy_affix/summoning: var/static/list/possible_mobtypes
    internal DmList datum_fantasy_affix_summoning__possible_mobtypes;
}
